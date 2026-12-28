using System;
using System.Collections.Generic;
using System.Linq;

namespace Astera.Battle
{
    public enum Phase { Promise, Act, Won, Lost }

    public class Unit
    {
        public UnitDef Def;
        public int Hp, Tough, MaxTough, MarkRounds, Steps = 10;
        public float MarkValue = 1, Weaken = 1;
        public float GearAtk = 1;   // 서울의 물건이라 경계가 중앙이나 서울 쪽일 때만 듣는다
        public bool Acted, Broken, Summoned, Watched;   // Watched: 마탑 파수가 붙인 감시 표식. 잿빛 기사가 노린다
        public Unit GuardedBy;
        public SkillDef Intent;
        public Unit IntentTarget;
        public bool Alive { get { return Hp > 0; } }
    }

    public class BattleEvent { public string Type; public Unit Src, Dst; public int Round, Amount, HpAfter; public bool Weak; public string Text; }

    /// 화면을 모르는 전투 규칙. 라운드 시작에서만 무작위를 쓰므로 적 행동의 결과를 미리 계산할 수 있다.
    public class BattleEngine
    {
        public readonly BattleData Data;
        public readonly StageDef Stage;
        public readonly Dictionary<string, SkillDef> Skills;   // 특기가 적용된 기술
        readonly Dictionary<string, float> perks;
        public List<Unit> Party = new List<Unit>(), Foes = new List<Unit>();
        public Phase Phase;
        public int Round, Mana, Bond, Wave;
        /// 카이엔이 대신 맞은 피해. 카이엔 최대 체력의 oathGoal 만큼 차면 유대 1이 된다
        public int Oath;
        /// 약속을 하지 않았거나 깬 라운드 수. 별 목표 "약속을 하나도 깨지 않기"에 쓴다
        public int Missed;
        /// 플레이 테스트 기록. 화면에서 시작한 전투만 켠다(자동 플레이가 만드는 복제본은 기록하지 않는다)
        public List<string> Record;
        /// 경계의 위치. +면 서울 쪽(적이 약해지고, 끝까지 가면 마력이 덜 찬다), -면 아스테라 쪽(적이 강해진다).
        public int Edge;
        public List<PromiseDef> Offers = new List<PromiseDef>();
        public PromiseDef Promise;
        public Unit ProtectTarget;
        public int ManaSpent, DamageDealt, Kills, Breaks;
        /// 바로 앞 판정에서 깨진 약속의 이름과 이유. 지켰거나 약속하지 않았으면 null
        public string BrokenName, BrokenWhy;
        int damageBase;   // 이번 라운드 "피해 합계" 약속의 기준
        public HashSet<Unit> Hurt = new HashSet<Unit>();
        public List<BattleEvent> Events = new List<BattleEvent>();
        uint rng;

        public BattleEngine(BattleData data, StageDef stage, uint seed, Loadout team = null)
        {
            Data = data; Stage = stage; team = team ?? Progress.New(data).Loadout(); Skills = team.Skills; perks = team.Perks;
            rng = seed * 2654435761u + 1;
            foreach (var d in team.Party) Party.Add(new Unit { Def = d, Hp = d.Hp, GearAtk = team.GearAtk[d.Id] });
            foreach (var id in stage.Waves[0]) AddFoe(id);
            Mana = (int)Rule("startMana") + team.Mana; Bond = team.Bond; Edge = stage.Edge;
            StartRound();
        }

        BattleEngine(BattleEngine o)
        {
            Data = o.Data; Stage = o.Stage; Skills = o.Skills; perks = o.perks; Phase = o.Phase; Round = o.Round; Wave = o.Wave; Mana = o.Mana; Bond = o.Bond; Oath = o.Oath; Missed = o.Missed; Edge = o.Edge; Promise = o.Promise;
            Offers = o.Offers; ManaSpent = o.ManaSpent; DamageDealt = o.DamageDealt; Kills = o.Kills; Breaks = o.Breaks; damageBase = o.damageBase; rng = o.rng;
            var map = new Dictionary<Unit, Unit>();
            foreach (var u in o.Party.Concat(o.Foes))
                map[u] = new Unit { Def = u.Def, Hp = u.Hp, Tough = u.Tough, MaxTough = u.MaxTough, MarkRounds = u.MarkRounds, MarkValue = u.MarkValue, GearAtk = u.GearAtk, Weaken = u.Weaken, Acted = u.Acted, Broken = u.Broken, Summoned = u.Summoned, Watched = u.Watched, Intent = u.Intent, Steps = u.Steps };
            foreach (var p in map)
            {
                if (p.Key.GuardedBy != null) p.Value.GuardedBy = map[p.Key.GuardedBy];
                if (p.Key.IntentTarget != null) p.Value.IntentTarget = map[p.Key.IntentTarget];
            }
            Party = o.Party.Select(u => map[u]).ToList();
            Foes = o.Foes.Select(u => map[u]).ToList();
            foreach (var u in o.Hurt) Hurt.Add(map[u]);
            if (o.ProtectTarget != null) ProtectTarget = map[o.ProtectTarget];
        }
        void AddFoe(string id) { var u = Data.Units[id].Scaled(Stage.Power, Stage.Power); Foes.Add(new Unit { Def = u, Hp = u.Hp, Tough = u.Tough, MaxTough = u.Tough }); }
        public BattleEngine Clone() { return new BattleEngine(this); }

        /// 살아 있는 주인의 소지품이나 짝 효과. 없으면 0.
        float Perk(string owner, string effect) { float v; return perks.TryGetValue(owner + ":" + effect, out v) && Party.Any(u => u.Alive && u.Def.Id == owner) ? v : 0; }
        float Perks(string effect) { return Party.Sum(u => Perk(u.Def.Id, effect)); }
        public float Rule(string id) { return Stage.Twist != null && Stage.Twist.Rule == id ? Stage.Twist.Value : Data.Rules[id]; }
        int Rand(int n) { rng = rng * 1664525u + 1013904223u; return (int)((rng >> 8) % (uint)n); }
        void Log(string type, Unit src, Unit dst, int amount, bool weak, string text)
        {
            Events.Add(new BattleEvent { Round = Round, Type = type, Src = src, Dst = dst, Amount = amount, Weak = weak, Text = text, HpAfter = dst == null ? 0 : dst.Hp });
        }

        public void StartRecord() { Record = new List<string>(); NoteRound(); }
        void Note(string s) { if (Record != null) Record.Add(Round + "\t" + s); }
        /// 적은 이름이 겹치므로 번호를 붙인다 (균열 조각1, 균열 조각2)
        string Name(Unit u) { return u == null ? "전체" : Foes.Contains(u) ? u.Def.Name + (Foes.IndexOf(u) + 1) : u.Def.Name; }
        void NoteRound()
        {
            foreach (var f in Foes.Where(f => f.Alive)) Note("의도\t" + Name(f) + "\t" + f.Intent.Name + "\t" + Name(f.IntentTarget) + "\t" + f.Intent.Power);
            foreach (var u in Party.Where(u => u.Alive && u.Watched)) Note("표식\t" + u.Def.Name);
        }

        void StartRound()
        {
            Round++;
            if (Round > (int)Rule("roundLimit")) { Phase = Phase.Lost; return; }
            if (Round > 1) Mana = Math.Min((int)Rule("maxMana"), Mana + (int)Rule("manaPerRound") - Math.Max(0, (int)(Edge * Rule("edgeMana"))));
            if (Foes.All(f => !f.Alive)) { Foes.Clear(); foreach (var id in Stage.Waves[++Wave]) AddFoe(id); }   // 앞 무리가 모두 쓰러지면 다음 라운드에 다음 무리가 온다
            ManaSpent = DamageDealt = Kills = Breaks = 0;
            Hurt.Clear(); Promise = null; ProtectTarget = null;
            foreach (var u in Party) { u.Acted = false; u.GuardedBy = null; }
            if (!Foes.Any(f => f.Alive && f.Def.Id == "ward")) foreach (var u in Party) u.Watched = false;   // 표식을 붙인 파수가 사라지면 표식도 꺼진다
            foreach (var f in Foes.Where(f => f.Alive)) ChooseIntent(f);
            MakeOffers();
            Phase = Phase.Promise;
            NoteRound();
        }

        void ChooseIntent(Unit f)
        {
            var rule = Data.Ai.First(a => a.Foe == f.Def.Id && Matches(a, f));
            f.Intent = Data.Skills[rule.Skill];
            var alive = Party.Where(u => u.Alive).ToList();
            var byAtk = alive.OrderByDescending(u => u.Def.Atk).First();
            switch (rule.Target)
            {
                case "all": f.IntentTarget = null; break;
                case "random": f.IntentTarget = alive[Rand(alive.Count)]; break;
                case "watched": f.IntentTarget = alive.First(u => u.Watched); break;
                case "lowestHp": f.IntentTarget = alive.OrderBy(u => u.Hp).First(); break;
                case "highestAtk": f.IntentTarget = byAtk; break;
                default: f.IntentTarget = alive.FirstOrDefault(u => u.Def.Id == rule.Target) ?? byAtk; break;
            }
        }

        bool Matches(AiRule a, Unit f)
        {
            switch (a.Cond.Split(':')[0])   // markFor:knight 처럼 짝이 되는 적을 붙인다
            {
                case "always": return true;
                case "every": return Round % (int)a.Value == 0;
                case "hpBelow": return f.Hp <= f.Def.Hp * a.Value;
                case "hpBelowOnce": return !f.Summoned && f.Hp <= f.Def.Hp * a.Value;
                case "stepsZero": return f.Steps <= 0;
                case "watched": return Party.Any(u => u.Alive && u.Watched);
                case "markFor": return Foes.Any(o => o.Alive && o.Def.Id == a.Cond.Split(':')[1]) && !Party.Any(u => u.Alive && u.Watched);
                default: throw new FormatException("ai.csv 의 조건을 알 수 없습니다: " + a.Cond);
            }
        }

        void MakeOffers()
        {
            var threatened = Foes.Where(f => f.Alive && f.IntentTarget != null).Select(f => f.IntentTarget).Where(u => u.Def.Id != "kaien").Distinct().ToList();
            damageBase = Whole(Party.Where(u => u.Alive).Sum(u => u.Def.Atk) * Foes.Where(f => f.Alive).Max(f => f.Def.Armor));
            var pool = Data.Promises.Where(p => Party.Any(u => u.Alive && u.Def.Id == p.Speaker)).Where(p =>
                p.Id == "protect" ? threatened.Count > 0 :
                p.Id == "kill" ? Foes.Any(f => f.Alive && f.Hp <= 500 * Stage.Power) :
                p.Id == "damage" ? Foes.Where(f => f.Alive).Sum(f => f.Hp) >= Goal(p) : true).ToList();
            if (threatened.Count > 0) ProtectTarget = threatened[Rand(threatened.Count)];
            Offers = new List<PromiseDef>();
            while (Offers.Count < (int)Rule("offerCount") && pool.Count > 0) { int i = Rand(pool.Count); Offers.Add(pool[i]); pool.RemoveAt(i); }
        }

        /// 피해 합계 약속의 목표. 살아 있는 우리 공격력 합계의 Value% 이고, 갑옷 입은 적만 있으면 그만큼 낮다. 적의 세기에 맞추면 못 지킬 목표가 나온다.
        public int Goal(PromiseDef p) { return p.Id == "damage" ? (int)Math.Round(p.Value * damageBase / 1000f) * 10 : p.Value; }

        /// 지킬 사람이나 목표 숫자를 채운 이름
        public string PromiseName(PromiseDef p) { return string.Format(p.Name, p.Id == "protect" ? ProtectTarget.Def.Name : Goal(p).ToString()); }

        /// null 이면 이번 라운드는 약속하지 않는다.
        public void ChoosePromise(PromiseDef p)
        {
            if (Phase != Phase.Promise || (p != null && !Offers.Contains(p))) throw new InvalidOperationException("지금 고를 수 없는 약속입니다.");
            Promise = p; Phase = Phase.Act; Note("약속\t" + (p == null ? "없음" : PromiseName(p)));
        }

        public bool CanUse(Unit u, SkillDef s)
        {
            if (Phase != Phase.Act || !u.Alive || u.Acted || s.Owner != u.Def.Id || s.Cost > Mana || s.Bond > Bond || Targets(u, s).Count == 0) return false;
            if (s.Partner == "") return true;
            var p = Party.First(x => x.Def.Id == s.Partner);
            return p.Alive && !p.Acted;
        }

        public List<Unit> Targets(Unit u, SkillDef s)
        {
            if (s.Target == "foe") return Foes.Where(f => f.Alive).ToList();
            if (s.Target == "ally") return Party.Where(a => a.Alive && (s.Effect != "guard" || a != u)).ToList();
            return s.Target == "foes" && Foes.All(f => !f.Alive) ? new List<Unit>() : new List<Unit> { null };
        }

        public void Act(Unit u, SkillDef s, Unit target)
        {
            if (!CanUse(u, s) || !Targets(u, s).Contains(target)) throw new InvalidOperationException("쓸 수 없는 행동입니다: " + s.Name);
            Note("행동\t" + u.Def.Name + "\t" + s.Name + "\t" + Name(target) + "\t" + (target != null && target.Broken ? "그로기" : ""));
            Mana -= s.Cost; ManaSpent += s.Cost; Bond -= s.Bond; u.Acted = true;
            if (s.Partner != "") Party.First(x => x.Def.Id == s.Partner).Acted = true;
            Log("skill", u, target, 0, false, s.Name);

            var foes = s.Target == "foe" ? new List<Unit> { target } : s.Target == "foes" ? Foes.Where(f => f.Alive).ToList() : new List<Unit>();
            foreach (var f in foes) Strike(u, s, f);
            if (s.Effect == "heal") Heal(u, target, s.Value);
            if (s.Effect == "healall") foreach (var a in Party.Where(a => a.Alive)) Heal(u, a, s.Value);
            if (s.Effect == "guard") { target.GuardedBy = u; Log("guard", u, target, 0, false, s.Name); }
            if (Foes.All(f => !f.Alive) && Wave + 1 == Stage.Waves.Length) Phase = Phase.Won;
        }

        void Heal(Unit src, Unit dst, float ratio)
        {
            int n = Math.Min(dst.Def.Hp - dst.Hp, Whole(dst.Def.Hp * ratio));
            dst.Hp += n; Log("heal", src, dst, n, false, null);
        }

        void Strike(Unit u, SkillDef s, Unit f)
        {
            bool weak = f.Def.Weak.Contains(u.Def.Star);
            float dmg = u.Def.Atk * s.Power * (weak ? Rule("weakDamage") + Perk(u.Def.Id, "weak") : 1) * f.MarkValue * (Edge >= 0 ? u.GearAtk : 1);
            if (f.Broken) dmg *= Rule("brokenDamage") * (1 + Perk(u.Def.Id, "broken")) * (s.Effect == "exec" ? s.Value : 1);
            else dmg *= f.Def.Armor;
            int n = Math.Min(f.Hp, Whole(dmg));
            f.Hp -= n; DamageDealt += n; Log("hit", u, f, n, weak, null);
            if (!f.Alive) { Kills++; Log("down", u, f, 0, false, null); return; }
            if (s.Effect == "mark") { f.MarkValue = s.Value; f.MarkRounds = 2; }
            if (s.Effect == "weaken") f.Weaken = s.Value;
            if (f.Broken) return;
            f.Tough -= s.Break + (weak ? (int)Rule("weakBreak") : 0);
            if (f.Tough > 0) return;
            f.Tough = 0; f.Broken = true; f.Steps = 10; Breaks++;
            Log("break", u, f, 0, false, null);
        }

        /// 적이 예고대로 행동하고, 약속을 판정하고, 다음 라운드를 연다.
        public void EndTurn()
        {
            EnemyPhase();
            if (Phase == Phase.Act) StartRound();
        }

        /// 화면에서 "이대로 끝내면 받을 피해"를 보여 줄 때도 복제본에 이 함수를 돌린다.
        public void EnemyPhase()
        {
            if (Phase != Phase.Act) throw new InvalidOperationException("행동 차례가 아닙니다.");
            var facing = Foes.Where(f => f.Alive).ToList();   // 적의 차례에 새로 불려 온 적은 약속을 못 지킨 이유가 아니다
            foreach (var f in facing)
            {
                if (f.Broken) { Log("stunned", f, f, 0, false, null); continue; }
                Log("skill", f, f.IntentTarget, 0, false, f.Intent.Name);
                var targets = f.IntentTarget == null ? Party : new List<Unit> { f.IntentTarget };
                foreach (var t in targets)
                {
                    if (!t.Alive) continue;
                    bool guarded = t.GuardedBy != null && t.GuardedBy.Alive;
                    var hit = guarded ? t.GuardedBy : t;
                    int n = Math.Min(hit.Hp, Whole(f.Def.Atk * f.Intent.Power * f.Weaken * (guarded ? Skills["k_guard"].Value * (1 - Perks("guard")) : 1) * (1 - Rule("edgeDamage") * Edge)));
                    if (n <= 0) continue;
                    hit.Hp -= n; Hurt.Add(hit); Log("hit", f, hit, n, false, guarded ? "guard" : null);   // guard: 대신 맞은 피해
                    if (guarded) Swear(hit, n);
                    if (!hit.Alive) Log("down", f, hit, 0, false, null);
                }
                if (f.Intent.Effect == "step") f.Steps = Math.Max(0, f.Steps - (int)f.Intent.Value);
                if (f.Intent.Effect == "summon") { f.Summoned = true; for (int i = 0; i < (int)f.Intent.Value; i++) AddFoe(f.Intent.Partner); }
                if (f.Intent.Effect == "watch" && f.IntentTarget != null && f.IntentTarget.Alive) f.IntentTarget.Watched = true;
                if (f.Intent.Effect == "unwatch" && f.IntentTarget != null) f.IntentTarget.Watched = false;
                if (f.Intent.Effect == "stepreset") f.Steps = (int)f.Intent.Value;
            }
            JudgePromise(facing);
            foreach (var f in Foes)
            {
                f.Weaken = 1;
                if (f.MarkRounds > 0 && --f.MarkRounds == 0) f.MarkValue = 1;
                if (f.Broken) { f.Broken = false; f.MaxTough += f.Def.ToughGrow; f.Tough = f.MaxTough; }
            }
            if (Party.All(u => !u.Alive)) Phase = Phase.Lost;
        }

        /// 별 세 개: 이기기, 약속을 하나도 깨지 않기, 정해진 라운드 안에 끝내기. 이겨야 나머지도 얻는다
        public bool[] Stars() { bool w = Phase == Phase.Won; return new[] { w, w && Missed == 0, w && Round <= Stage.Par }; }

        /// 막은 피해가 맹세로 쌓이고, 다 차면 유대가 된다. 유대가 가득이면 맹세는 찬 채로 기다린다
        public int OathGoal(Unit kaien) { return Whole(kaien.Def.Hp * Rule("oathGoal")); }
        void Swear(Unit kaien, int n)
        {
            int goal = OathGoal(kaien); Oath += Whole(n * (1 + Perks("oath")));
            while (Oath >= goal && Bond < (int)Rule("maxBond")) { Oath -= goal; Bond++; }
            Oath = Math.Min(Oath, goal);
        }

        /// 이번 라운드에 지금까지 한 행동만으로 본 약속의 상태.
        public bool PromiseKept()
        {
            switch (Promise.Id)
            {
                case "protect": return !Hurt.Contains(ProtectTarget);
                case "break": return Breaks > 0;
                case "kill": return Kills > 0;
                case "calm": return ManaSpent == 0;
                case "safe": return Hurt.Count <= Promise.Value;
                case "damage": return DamageDealt >= Goal(Promise);
                default: throw new FormatException("promises.csv 의 id를 알 수 없습니다: " + Promise.Id);
            }
        }

        /// 소수점 오차로 117이 116.99999가 되어 1이 깎이는 일을 막는다.
        static int Whole(float v) { return (int)Math.Floor(v + 0.01f); }

        void MoveEdge(int d) { int m = (int)Rule("maxEdge"); Edge = Math.Max(-m, Math.Min(m, Edge + d)); }

        /// 받침이 있으면 a, 없으면 b
        public static string With(string w, string a, string b) { return w + ((w[w.Length - 1] - 0xAC00) % 28 > 0 ? a : b); }

        /// 약속을 못 지킨 이유. PromiseKept 와 같은 값을 읽으므로 판정과 어긋나지 않는다
        string Why(List<Unit> facing)
        {
            switch (Promise.Id)
            {
                case "protect": return With(ProtectTarget.Def.Name, "이", "가") + " 맞음";
                case "break": return facing.Count == 0 ? "그로기 전에 쓰러뜨림" : "흰 칸이 " + facing.Min(f => f.Tough) + "칸 남음";
                case "kill": return "적의 체력이 " + facing.Min(f => f.Hp) + " 남음";
                case "calm": return "마력을 " + ManaSpent + " 씀";
                case "safe": return Hurt.Count + "명이 맞음";
                default: return "피해가 " + (Goal(Promise) - DamageDealt) + " 모자람";
            }
        }

        /// 진 이유와 다음에 해 볼 것. 처음 쓰러진 사람을 졌다고 정해진 순간으로 본다
        public string[] Verdict()
        {
            var fall = Events.FirstOrDefault(e => e.Type == "down" && Party.Contains(e.Dst));
            if (Party.Any(u => u.Alive)) return new[] { (int)Rule("roundLimit") + "라운드 안에 적을 모두 쓰러뜨리지 못했습니다.", "그로기인 적에게 큰 기술을 모으면 더 빨리 끝낼 수 있습니다." };
            var before = Events.Take(Events.IndexOf(fall)).ToList();
            string line = fall.Round + "라운드에 " + With(fall.Dst.Def.Name, "이", "가") + " 먼저 쓰러졌습니다. " + fall.Src.Def.Name + "의 「" + before.Last(e => e.Type == "skill").Text + "」 피해 " + before.Last(e => e.Type == "hit").Amount;
            bool open = fall.Dst.Def.Id != "kaien" && !Events.Any(e => e.Type == "guard" && e.Round == fall.Round);
            return new[] { line, open ? "이 라운드에는 카이엔의 「" + Skills["k_guard"].Name + "」를 쓰지 않았습니다." : Missed * 2 >= Round ? Round + "라운드 가운데 " + Missed + "번은 지킨 약속이 없어 그림자가 다가왔습니다." : "체력이 낮은 사람을 먼저 회복해 보세요." };
        }

        void JudgePromise(List<Unit> facing)
        {
            BrokenName = BrokenWhy = null;
            Note("판정\t" + (Promise == null ? "없음" : PromiseKept() ? "지킴" : "깸"));
            if (Promise == null) { MoveEdge(-1); Missed++; return; }   // 버티지 않으면 그림자가 밀고 들어온다
            if (PromiseKept())
            {
                Mana = Math.Min((int)Rule("maxMana"), Mana + Promise.Mana);
                Bond = Math.Min((int)Rule("maxBond"), Bond + 1);
                MoveEdge(1);
                Log("kept", null, null, Promise.Mana, false, Promise.Name);
                float glow = Perks("kept"); if (glow > 0) foreach (var u in Party.Where(u => u.Alive)) Heal(null, u, glow);
                return;
            }
            BrokenName = PromiseName(Promise); BrokenWhy = Why(facing);
            MoveEdge(-1); Missed++;
            Log("backlash", null, null, 0, false, Promise.Name);
            foreach (var u in Party.Where(u => u.Alive))
            {
                int n = Math.Min(u.Hp - 1, Whole(u.Def.Hp * Rule("backlash") * (1 - Perks("firm"))));   // 역류로는 쓰러지지 않는다
                u.Hp -= n; Log("hit", null, u, n, false, null);
            }
        }
    }
}

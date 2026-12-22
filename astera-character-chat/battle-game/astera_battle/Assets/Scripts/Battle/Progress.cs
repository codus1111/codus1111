using System;
using System.Collections.Generic;
using System.Linq;

namespace Astera.Battle
{
    [Serializable] public class Member { public string Id, Trait = "", Gear = ""; public int Level = 1, Bond; }
    [Serializable] public class Owned { public string Id; public int Count, Plus; }

    /// 전투에 들고 들어가는 것. 전투 규칙은 성장을 모르고 이 결과만 받는다.
    public class Loadout
    {
        public List<UnitDef> Party = new List<UnitDef>();
        public Dictionary<string, float> GearAtk = new Dictionary<string, float>();
        public Dictionary<string, SkillDef> Skills;
        public Dictionary<string, float> Perks = new Dictionary<string, float>();   // 전투 규칙에 반응하는 소지품. 열쇠는 "주인:효과"
        public int Mana, Bond;
    }

    /// 밤과 낮 사이에 남는 것. 밤에 얻는 아스테르는 사람을, 낮에 버는 은화은 물건을 키운다. 화면을 모른다.
    [Serializable]
    public class Progress
    {
        public int Day = 1, Light, Money, Nights, Lost, Kept, Seed = 1, Dry;   // Dry: 소지품이 안 나온 연속 뽑기 수
        public bool Rested = true;   // 첫날은 바로 밤이다
        public string Food = "", Pair = "", Title = "new", Face = "serafin";
        public List<string> Cleared = new List<string>(), Stars = new List<string>(), Done = new List<string>(), Recipes = new List<string>();
        public List<Member> Members = new List<Member>();
        public List<Owned> Bag = new List<Owned>();
        [NonSerialized] public BattleData Data;

        public static Progress New(BattleData d)
        {
            return new Progress { Data = d, Members = d.Units.Values.Where(u => u.Side == "ally").Select(u => new Member { Id = u.Id }).ToList() };
        }

        float Rule(string id) { return Data.Rules[id]; }
        public Member Of(string id) { return Members.First(m => m.Id == id); }
        public Owned Has(string item) { return Bag.FirstOrDefault(o => o.Id == item && o.Count > 0); }
        static void Need(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); }

        // ── 밤 ──
        public bool Open(StageDef s) { int i = Data.Stages.IndexOf(s); return i == 0 || Cleared.Contains(Data.Stages[i - 1].Id); }
        public StageDef Next { get { return Data.Stages.FirstOrDefault(s => !Cleared.Contains(s.Id)) ?? Data.Stages[Data.Stages.Count - 1]; } }

        /// 간식은 들고 나간 밤에 먹어 없어진다.
        public Loadout Depart()
        {
            var l = Loadout();
            if (Food != "") { Has(Food).Count--; Food = ""; }
            return l;
        }

        /// 싸우다 그만둔 밤은 없던 일로 하고 간식을 돌려준다.
        public void Refund(string food) { Add(food, 1); Food = food; }

        /// 이기든 지든 날이 밝는다. 져도 아스테르를 조금 얻으므로 막히지 않는다. 돌려주는 값은 얻은 아스테르.
        /// 이 밤에서 얻은 별 수. 별은 "2-7#2"처럼 밤과 번호로 적는다
        public int StarCount(StageDef s) { return (Cleared.Contains(s.Id) ? 1 : 0) + Stars.Count(x => x.StartsWith(s.Id + "#")); }

        public int Return(StageDef s, bool won, int kept, bool[] stars = null)
        {
            float share = !won ? Rule("lossReward") : Cleared.Contains(s.Id) ? Rule("replayReward") : 1;
            int gain = (int)(s.Reward * share) + kept * (int)Rule("keptReward");
            Light += gain; Kept += kept; Nights++; if (!won) Lost++;
            if (won && !Cleared.Contains(s.Id)) Cleared.Add(s.Id);
            if (stars != null) for (int i = 1; i < stars.Length; i++) if (stars[i] && !Stars.Contains(s.Id + "#" + (i + 1))) Stars.Add(s.Id + "#" + (i + 1));   // 별은 힘이 아니라 칭호로 보상한다. 아스테르를 주면 초보까지 쉬워진다
            Day++; Rested = false;
            return gain;
        }

        // ── 낮 ──
        /// 사람마다 다음에 볼 이야기 하나와, 몇 번이든 할 수 있는 일(step 0).
        public List<DayDef> Today() { return Members.Select(m => Data.Days.FirstOrDefault(d => d.Owner == m.Id && d.Step > 0 && !Done.Contains(d.Id))).Where(d => d != null).Concat(Data.Days.Where(d => d.Step == 0)).ToList(); }

        public void Spend(DayDef d)
        {
            Need(!Rested && Today().Contains(d), "오늘은 할 수 없는 활동입니다: " + d.Id);
            Rested = true; Money += d.Money;
            if (d.Step > 0) { Done.Add(d.Id); Of(d.Owner).Bond++; }
            if (d.Gear != "") { Add(d.Gear, 1); if (Of(d.Owner).Gear == "") Of(d.Owner).Gear = d.Gear; }
            if (d.Food != "") Add(d.Food, d.Count);
        }
        void Add(string id, int n) { var o = Bag.FirstOrDefault(x => x.Id == id); if (o == null) Bag.Add(o = new Owned { Id = id }); o.Count += n; }

        // ── 조합 ──
        public bool CanPair(PairDef x) { return Of(x.A).Bond > 0 && Of(x.B).Bond > 0; }
        public void Join(PairDef x) { Need(CanPair(x), "아직 짝을 지을 수 없습니다: " + x.Id); Pair = Pair == x.Id ? "" : x.Id; }

        public bool CanCook(string a, string b) { return a != "" && b != "" && a != b && Has(a) != null && Has(b) != null; }
        /// 간식 두 개를 섞는다. 조합표에 없으면 정체불명의 간식이 된다.
        public ItemDef Cook(string a, string b)
        {
            Need(CanCook(a, b), "섞을 수 없는 간식입니다."); Has(a).Count--; Has(b).Count--; if (Food != "" && Has(Food) == null) Food = "";
            var r = Data.Recipes.FirstOrDefault(x => x.A == a && x.B == b || x.A == b && x.B == a);
            if (r != null && !Recipes.Contains(r.Result)) Recipes.Add(r.Result);
            string made = (r ?? Data.Recipes.Last()).Result; Add(made, 1); return Data.Items[made];
        }

        // ── 칭호 ── 전투에는 영향이 없다
        public bool Earned(TitleDef t)
        {
            switch (t.Kind)
            {
                case "nights": return Nights >= t.Value;
                case "kept": return Kept >= t.Value;
                case "cleared": return Cleared.Count >= t.Value;
                case "stars": return Cleared.Count + Stars.Count >= t.Value;
                case "lost": return Lost >= t.Value;
                case "recipes": return Recipes.Count >= t.Value;
                case "gear": return Bag.Count(o => Data.Items[o.Id].Kind == "gear") >= t.Value;
                default: throw new FormatException("titles.csv 의 kind를 알 수 없습니다: " + t.Kind);
            }
        }

        // ── 사람 ──
        public int LevelCost(Member m) { return (int)(Rule("levelCost") + Rule("levelCostUp") * (m.Level - 1)); }
        public bool CanRaise(Member m) { return m.Level < Rule("maxLevel") && Light >= LevelCost(m); }
        public void Raise(Member m) { Need(CanRaise(m), "아스테르가 모자랍니다."); Light -= LevelCost(m); m.Level++; }
        public bool CanTrait(Member m) { return m.Level >= Rule("traitLevel"); }
        /// 한 사람의 낮 이야기를 모두 보면 특기 두 개를 함께 쓴다.
        public bool Both(Member m) { return CanTrait(m) && m.Bond >= Rule("bothBond"); }
        public void Choose(Member m, TraitDef t) { Need(CanTrait(m) && t.Owner == m.Id, "아직 고를 수 없는 특기입니다."); m.Trait = m.Trait == t.Id ? "" : t.Id; }

        // ── 물건 ──
        public bool CanBuy(ItemDef i) { return i.Price > 0 && Money >= i.Price && (i.Kind == "food" || Has(i.Id) == null); }
        public void Buy(ItemDef i) { Need(CanBuy(i), "살 수 없는 물건입니다: " + i.Id); Money -= i.Price; Add(i.Id, 1); if (i.Kind == "gear" && Of(i.Owner).Gear == "") Of(i.Owner).Gear = i.Id; }
        public bool CanDraw { get { return Money >= Rule("capsulePrice"); } }
        public bool Sure { get { return Dry >= Rule("capsulePity"); } }   // 다음은 소지품 확정
        /// 캡슐 뽑기. 현금 없이 은화로만 뽑는다. 이미 있는 소지품이 또 나오면 한 단계 강해지고, 끝까지 강한 것이면 아스테르로 바뀐다.
        public ItemDef Draw(out string result)
        {
            Need(CanDraw, "은화가 모자랍니다."); Money -= (int)Rule("capsulePrice");
            var pool = Data.Capsules.Where(c => !Sure || Data.Items[c.Key].Kind == "gear").ToList();
            Seed = (int)((uint)Seed * 1664525u + 1013904223u);   // 결과를 저장하므로 다시 켜도 같은 것이 나온다
            int at = (int)(((uint)Seed >> 8) % (uint)pool.Sum(c => c.Value)), k = 0; while (at >= pool[k].Value) at -= pool[k++].Value;
            var i = Data.Items[pool[k].Key]; var had = Has(i.Id);
            if (i.Kind == "food") { Dry++; Add(i.Id, 1); result = "간식을 얻었습니다."; return i; }
            Dry = 0;
            if (had == null) { Add(i.Id, 1); if (Of(i.Owner).Gear == "") Of(i.Owner).Gear = i.Id; result = "새 소지품입니다!"; }
            else if (had.Plus < Rule("maxPlus")) { had.Plus++; result = "이미 있는 물건이라 +" + had.Plus + "로 강해졌습니다."; }
            else { Light += (int)Rule("capsuleLight"); result = "더 강해질 수 없어 아스테르 " + Rule("capsuleLight") + "개로 바뀌었습니다."; }
            return i;
        }
        public int PlusCost(Owned o) { return (int)(Rule("plusCost") + Rule("plusCostUp") * o.Plus); }
        public bool CanPlus(Owned o) { return o.Plus < Rule("maxPlus") && Money >= PlusCost(o); }
        public void Strengthen(Owned o) { Need(Data.Items[o.Id].Kind == "gear" && CanPlus(o), "더 다듬을 수 없습니다: " + o.Id); Money -= PlusCost(o); o.Plus++; }
        public void Wear(Member m, ItemDef i) { Need(Has(i.Id) != null && i.Owner == m.Id, "지닐 수 없는 물건입니다: " + i.Id); m.Gear = m.Gear == i.Id ? "" : i.Id; }
        public void Pack(ItemDef i) { Need(Has(i.Id) != null && i.Kind == "food", "가진 간식이 아닙니다: " + i.Id); Food = Food == i.Id ? "" : i.Id; }

        // ── 전투력 ──
        /// 물건 하나가 주는 효과의 크기. 다듬으면 grow 가 단계만큼 더해진다.
        public float Gives(ItemDef i, string effect) { var o = Has(i.Id); return (i.Effect == effect ? i.Value : 0) + (o != null && i.GrowEffect == effect ? i.GrowValue * o.Plus : 0); }

        public Loadout Loadout()
        {
            var l = new Loadout { Skills = new Dictionary<string, SkillDef>(Data.Skills) };
            var food = Food == "" ? null : Data.Items[Food];
            if (food != null && food.Effect == "mana") l.Mana += (int)food.Value;
            foreach (var m in Members)
            {
                float grow = 1 + Rule("levelStat") * (m.Level - 1) + Rule("bondStat") * m.Bond, hp = 1, atk = 1, gear = 1;
                if (food != null && food.Hate != m.Id)
                {
                    if (food.Effect == "hp") hp += food.Value; if (food.Effect == "atk") atk += food.Value;
                    if (food.Owner == m.Id && food.FavEffect == "hp") hp += food.FavValue; if (food.Owner == m.Id && food.FavEffect == "atk") atk += food.FavValue;
                }
                if (m.Gear != "") { var g = Data.Items[m.Gear]; hp += Gives(g, "hp"); gear += Gives(g, "atk"); l.Mana += (int)Gives(g, "mana"); l.Bond += (int)Gives(g, "bond"); if (g.Effect != "hp" && g.Effect != "atk" && g.Effect != "mana" && g.Effect != "bond") AddPerk(l, m.Id, g.Effect, g.Value); }
                var u = Data.Units[m.Id].Scaled(grow * hp, grow * atk);
                l.Party.Add(u); l.GearAtk[u.Id] = gear;
                foreach (var t in Data.Traits.Values.Where(t => t.Id == m.Trait || t.Owner == m.Id && Both(m))) { l.Skills[t.Skill] = Data.Skills[t.Skill].With(t); }
            }
            var x = Data.Pairs.FirstOrDefault(y => y.Id == Pair);
            if (x != null)
            {
                if (x.Effect == "mana") l.Mana += (int)x.Value; else if (x.Effect == "bond") l.Bond += (int)x.Value;
                else { AddPerk(l, x.A, x.Effect, x.Value); if (x.Effect == "weak" || x.Effect == "broken") AddPerk(l, x.B, x.Effect, x.Value); }   // 두 사람이 때리는 효과만 양쪽에 붙는다
            }
            return l;
        }
        static void AddPerk(Loadout l, string who, string effect, float v) { float o; l.Perks.TryGetValue(who + ":" + effect, out o); l.Perks[who + ":" + effect] = o + v; }

        static int Power(UnitDef u, float gear) { return (int)Math.Round(u.Hp * .2f + u.Atk * gear * 2); }
        public int Power(Member m) { var l = Loadout(); return Power(l.Party.First(u => u.Id == m.Id), l.GearAtk[m.Id]); }
        public int Power() { var l = Loadout(); return l.Party.Sum(u => Power(u, l.GearAtk[u.Id])); }
        public int Advised(StageDef s) { return (int)Math.Round(Data.Units.Values.Where(u => u.Side == "ally").Sum(u => Power(u, 1)) * (1 + Rule("levelStat") * (s.Level - 1)) / 10) * 10; }
    }
}

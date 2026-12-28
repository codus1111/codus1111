// 기획서의 "하나씩 고정해 비교" 실험. 규칙은 게임 코드(Assets/Scripts/Battle)를 그대로 쓴다.
// 실행: dotnet run -c Release -- pairs|foods 표폴더 판수 [방식 0~3] [권장보다 낮은 레벨]  또는  offers 표폴더 판수 [방식]  또는  week 표폴더 판수 [적 배율] [전투 사이 회복] [금기,금기]
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Astera.Battle;

static class Lab
{
    class Style { public string Name; public double Mistake; public bool Plan, Promise = true; }
    static readonly Style[] Styles = { new Style { Name = "초보", Mistake = .5 }, new Style { Name = "보통", Mistake = .25 }, new Style { Name = "숙련" }, new Style { Name = "고수", Plan = true }, new Style { Name = "숙련, 약속 안 함", Promise = false } };
    static string dir;
    static BattleData Load() { return BattleData.Load(n => File.ReadAllText(Path.Combine(dir, n + ".csv"))); }

    /// 레벨과 소지품이 같은 팀. 특기는 씨앗마다 다르게 해서 한 조합에만 맞는 결과를 피한다.
    static Progress Team(BattleData d, int level, int plus, int seed)
    {
        var g = Progress.New(d); var r = new Random(seed);
        foreach (var m in g.Members)
        {
            m.Level = Math.Clamp(level, 1, 10); m.Bond = 1; m.Gear = new Dictionary<string, string> { { "serafin", "g_umbrella" }, { "kaien", "g_ring" }, { "noel", "g_sticker" }, { "iris", "g_blog" } }[m.Id];
            g.Bag.Add(new Owned { Id = m.Gear, Count = 1, Plus = plus });
            if (g.CanTrait(m)) { var t = d.Traits.Values.Where(x => x.Owner == m.Id).ToList(); m.Trait = t[r.Next(t.Count)].Id; }
        }
        return g;
    }
    static AutoPlayer Player(Style k, int seed) { return new AutoPlayer(seed) { Mistake = k.Mistake, Plan = k.Plan, UsePromise = k.Promise }; }
    static double Left(BattleEngine b) { return b.Party.Sum(u => (double)Math.Max(0, u.Hp)) / b.Party.Sum(u => u.Def.Hp); }

    /// 짝(또는 간식) 하나만 바꾸고 나머지는 같은 씨앗으로 2장과 3장을 싸운다.
    static void Compare(bool foods, int games, int style, int below)
    {
        var d0 = Load(); var names = new List<string> { "" }; names.AddRange(foods ? d0.Items.Values.Where(i => i.Kind == "food").Select(i => i.Id) : d0.Pairs.Select(p => p.Id));
        foreach (var k in new[] { Styles[style] })
        {
            int n = games; double[] basis = null; var stages = d0.Stages.Where(s => s.Chapter != "1").ToList(); var table = new Dictionary<string, double[]>();
            Console.WriteLine($"[{k.Name}] 권장 레벨 -{below}, 밤 15개 x {n}판");
            foreach (var id in names)
            {
                var got = new double[n][]; var per = new double[n][];
                Parallel.For(0, n, i =>
                {
                    var d = Load(); double w = 0, rounds = 0, left = 0; int wins = 0; per[i] = new double[15]; int at = 0;
                    foreach (var st in d.Stages.Where(s => s.Chapter != "1"))
                    {
                        var g = Team(d, Math.Min(10, st.Level) - below, 0, i); if (foods) { if (id != "") { g.Bag.Add(new Owned { Id = id, Count = 1 }); g.Food = id; } } else g.Pair = id;
                        var b = new BattleEngine(d, st, (uint)(i * 97 + 13), g.Depart()); var p = Player(k, i * 31 + 7); while (b.Phase == Phase.Promise) p.PlayRound(b);
                        if (b.Phase == Phase.Won) { w++; wins++; rounds += b.Round; left += Left(b); per[i][at] = 1; } at++;
                    }
                    got[i] = new[] { w / 15, rounds, left, wins };
                });
                var win = got.Select(x => x[0]).ToArray(); if (basis == null) basis = win; double ws = got.Sum(x => x[3]);
                var diff = win.Select((x, i) => x - basis[i]).ToArray(); double mean = diff.Average(), se = n > 1 ? Math.Sqrt(diff.Sum(x => (x - mean) * (x - mean)) / (n - 1) / n) : 0;
                table[id] = Enumerable.Range(0, 15).Select(x => 100 * per.Average(v => v[x])).ToArray();
                string name = id == "" ? "없음" : foods ? d0.Items[id].Name : d0.Pairs.First(p => p.Id == id).Name;
                Console.WriteLine($"{name}\t승률 {100 * win.Average():F1}%\t차이 {100 * mean:+0.0;-0.0;0.0} (±{196 * se:F1})\t이긴 판 {got.Sum(x => x[1]) / ws:F2}라운드\t남은 체력 {100 * got.Sum(x => x[2]) / ws:F1}%");
            }
            Console.WriteLine("밤\t" + string.Join("\t", names.Select(x => x == "" ? "없음" : x)));
            for (int x = 0; x < 15; x++) Console.WriteLine(stages[x].Id + "\t" + string.Join("\t", names.Select(id => table[id][x].ToString("F0"))));
        }
    }

    /// 「끝나지 않은 밤」: 다섯 전투를 이어서. 체력은 이어지고, 쓰러진 사람은 rise 만큼으로 일어난다. 금기는 규칙 하나를 바꾼다.
    static readonly string[] Taboos = { "없음", "되풀이 금지", "무거운 약속", "줄어든 말", "마른 별", "기울어진 경계", "빈손 금지", "식는 약속", "빈손 금지+되풀이 금지", "빈손 금지+식는 약속", "빈손 금지+무거운 약속", "없음(다른 씨앗)" };
    static void Forbid(BattleData d, string taboo)
    {
        if (taboo.Contains("무거운 약속")) d.Rules["backlash"] = .2f;
        if (taboo.Contains("줄어든 말")) d.Rules["offerCount"] = 2;
        if (taboo.Contains("마른 별")) d.Rules["manaPerRound"] = 1;
        if (taboo.Contains("기울어진 경계")) d.Rules["edgeDamage"] = .2f;
    }
    static readonly string[][] Week = { new[] { "ward|knight|shard" }, new[] { "echo|echo|echo|echo" }, new[] { "ward|ward|echo" }, new[] { "knight|knight|shard" }, new[] { "knight|ward|echo", "echo|echo" } };

    /// 약속을 반드시 골라야 하는 금기. 자동 플레이어의 셈법은 그대로 쓰고 "약속 안 함"만 후보에서 뺀다.
    static readonly System.Reflection.MethodInfo Best = typeof(AutoPlayer).GetMethod("Best", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance), After = typeof(AutoPlayer).GetMethod("After", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
    static void Forced(BattleEngine b, AutoPlayer p, double mistake, Random r)
    {
        PromiseDef best = b.Offers[r.Next(b.Offers.Count)];
        if (r.NextDouble() >= mistake) { double top = double.MinValue; foreach (var o in b.Offers) { var c = b.Clone(); c.ChoosePromise(o); while ((bool)Best.Invoke(p, new object[] { c, true })) { } double v = (double)After.Invoke(null, new object[] { c }); if (v > top) { top = v; best = o; } } }
        b.ChoosePromise(best); while (p.Step(b)) { } if (b.Phase == Phase.Act) b.EndTurn();
    }

    static void Weekly(int games, float power, float rest, string[] taboos)
    {
        const float rise = .3f;
        foreach (var k in Styles.Take(4))
        {
            int n = k.Plan ? Math.Max(1, games / 4) : games; Dictionary<string, double> basis = null;
            Console.WriteLine($"[{k.Name}] {n}판, 적 배율 {power}, 사이 회복 {rest}");
            foreach (var taboo in taboos)
            {
                var clear = new int[n]; var picks = new List<string>[n]; var kept = new int[n]; var rounds = new int[n];
                Parallel.For(0, n, i =>
                {
                    var d = Load(); Forbid(d, taboo); picks[i] = new List<string>(); var g = Team(d, 10, 3, i); float[] hp = null; var p = Player(k, i * 31 + 7); var luck = new Random(i * 53 + 3);
                    for (int s = 0; s < Week.Length; s++)
                    {
                        var st = new StageDef { Id = "w" + s, Name = "", Chapter = "3", Waves = Week[s].Select(x => x.Split('|')).ToArray(), Edge = 0, Power = power * (1 + .05f * s), Level = 10, Par = 9 };
                        var b = new BattleEngine(d, st, (uint)(i * 97 + s + (taboo.Contains("다른") ? 500000 : 0)), g.Loadout()); string last = null; var used = new Dictionary<string, int>();
                        if (hp != null) for (int u = 0; u < 4; u++) b.Party[u].Hp = Math.Max(1, (int)(b.Party[u].Def.Hp * hp[u]));
                        while (b.Phase == Phase.Promise)
                        {
                            if (taboo.Contains("되풀이 금지") && last != null) b.Offers.RemoveAll(o => o.Id == last);
                            if (taboo.Contains("식는 약속")) b.Offers = b.Offers.Select(o => new PromiseDef { Id = o.Id, Speaker = o.Speaker, Name = o.Name, How = o.How, Value = o.Value, Mana = Math.Max(0, o.Mana - used.GetValueOrDefault(o.Id)) }).ToList();
                            int seen = b.Events.Count; string id = null; bool one = true;
                            var c = p; c.OnAct = _ => { if (one) { id = b.Promise == null ? "약속 안 함" : b.Promise.Id; one = false; } };
                            if (taboo.Contains("빈손 금지") && k.Promise && b.Offers.Count > 0) Forced(b, c, k.Mistake, luck); else c.PlayRound(b);
                            picks[i].Add(id ?? "약속 안 함"); last = id; if (id != null) used[id] = used.GetValueOrDefault(id) + 1; rounds[i]++;
                            kept[i] += b.Events.Skip(seen).Count(e => e.Type == "kept");
                        }
                        if (b.Phase != Phase.Won) break;
                        clear[i]++; hp = b.Party.Select(u => u.Hp <= 0 ? rise : Math.Min(1, (float)u.Hp / u.Def.Hp + rest)).ToArray();
                    }
                });
                var all = picks.SelectMany(x => x).ToList(); var share = all.GroupBy(x => x).ToDictionary(x => x.Key, x => (double)x.Count() / all.Count); if (basis == null) basis = share;
                double moved = share.Keys.Union(basis.Keys).Sum(x => Math.Abs(share.GetValueOrDefault(x) - basis.GetValueOrDefault(x))) / 2;   // 고른 약속이 "없음"과 얼마나 달라졌나
                Console.WriteLine($"{taboo}\t완주 {100.0 * clear.Count(x => x == 5) / n:F0}%\t평균 {clear.Average():F2}전투\t지킨 비율 {100.0 * kept.Sum() / Math.Max(1, all.Count):F0}%\t달라진 선택 {100 * moved:F0}%\t" + string.Join(" ", share.OrderByDescending(x => x.Value).Select(x => x.Key + " " + (100 * x.Value).ToString("F0"))));
            }
        }
    }

    /// 나온 약속을 지킬 길이 하나라도 있는가. 네 사람의 순서와 기술을 모두 해 본다. 적은 한 명만 노리고, 막기는 누구에게나.
    static bool Can(BattleEngine b, PromiseDef p)
    {
        if (p.Id == "calm") return true;
        var s = b.Clone(); s.ChoosePromise(p); bool calm = p.Id == "protect" || p.Id == "safe";
        Func<BattleEngine, int, bool> go = null;
        go = (c, f) =>
        {
            if (!calm && c.PromiseKept()) return true;
            if (c.Phase != Phase.Act) return c.Phase == Phase.Won;
            if (calm) { var e = c.Clone(); e.EnemyPhase(); if (e.Phase == Phase.Won || !e.Events.Skip(c.Events.Count).Any(x => x.Type == "backlash")) return true; }
            foreach (var u in c.Party.Where(u => u.Alive && !u.Acted).ToList()) foreach (var k in c.Skills.Values.Where(k => k.Owner == u.Def.Id && k.Effect != "heal"))
            {
                if (!c.CanUse(u, k)) continue;
                foreach (var t in k.Target == "foe" ? new List<Unit> { c.Foes[f] } : k.Target == "ally" ? calm ? c.Targets(u, k) : new List<Unit>() : new List<Unit> { null })
                {
                    if (t != null && !t.Alive) continue;
                    var n = c.Clone(); n.Act(n.Party[c.Party.IndexOf(u)], k, t == null ? null : k.Target == "foe" ? n.Foes[f] : n.Party[c.Party.IndexOf(t)]); if (go(n, f)) return true;
                }
            }
            return false;
        };
        return Enumerable.Range(0, s.Foes.Count).Any(f => s.Foes[f].Alive && go(s, f));
    }
    static void Offers(int games, int style)
    {
        var all = new System.Collections.Concurrent.ConcurrentBag<(string Stage, string Id, bool Ok)>(); var none = new System.Collections.Concurrent.ConcurrentBag<(string Stage, bool Bad)>();
        Parallel.For(0, games, i =>
        {
            var d = Load(); var k = Styles[style];
            foreach (var st in d.Stages)
            {
                var b = new BattleEngine(d, st, (uint)(i * 97 + 13), Team(d, st.Level, 0, i).Depart()); var p = Player(k, i * 31 + 7);
                while (b.Phase == Phase.Promise)
                {
                    var ok = b.Offers.Select(o => Can(b, o)).ToList(); for (int x = 0; x < ok.Count; x++) all.Add((st.Id, b.Offers[x].Id, ok[x]));
                    none.Add((st.Id, !ok.Any(x => x))); p.PlayRound(b);
                }
            }
        });
        Console.WriteLine($"[{Styles[style].Name}] {games}판, 라운드 {none.Count}. 지킬 수 있는 약속이 하나도 없는 라운드 {100.0 * none.Count(x => x.Bad) / none.Count:F1}%");
        foreach (var g in all.GroupBy(x => x.Id).OrderBy(g => g.Key)) Console.WriteLine($"{g.Key}\t나온 수 {g.Count()}\t못 지킴 {100.0 * g.Count(x => !x.Ok) / g.Count():F1}%");
        Console.WriteLine("밤마다 못 지킬 약속의 비율: " + string.Join("  ", all.GroupBy(x => x.Stage).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + (100.0 * g.Count(x => !x.Ok) / g.Count()).ToString("F0"))));
    }

    static void Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8; dir = a[1]; int games = int.Parse(a[2]);
        if (a[0] == "offers") Offers(games, a.Length > 3 ? int.Parse(a[3]) : 1); else if (a[0] == "week") Weekly(games, a.Length > 3 ? float.Parse(a[3]) : 2.3f, a.Length > 4 ? float.Parse(a[4]) : .2f, a.Length > 5 ? a[5].Split(',') : Taboos); else Compare(a[0] == "foods", games, a.Length > 3 ? int.Parse(a[3]) : 1, a.Length > 4 ? int.Parse(a[4]) : 2);
    }
}

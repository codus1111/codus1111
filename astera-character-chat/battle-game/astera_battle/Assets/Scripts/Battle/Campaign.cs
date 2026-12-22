using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Astera.Battle
{
    /// 밸런스 점검용 자동 플레이. 게임과 같은 규칙과 표로 첫 밤부터 마지막 밤까지 낮의 성장까지 하며 플레이한다.
    /// 실행 파일에 "-balance 결과파일 방식 첫씨앗 판수" 를 붙이면 한 방식씩 잰다(Sim/balance.py).
    public static class Campaign
    {
        public class Style { public string Name; public double Mistake; public bool Promise = true, Grow = true, Shop = true, Plan; public string Only; }
        public static readonly Style[] Styles = {
            new Style { Name = "초보(절반 실수)", Mistake = .5 }, new Style { Name = "보통(4번에 1번 실수)", Mistake = .25 }, new Style { Name = "숙련" },
            new Style { Name = "숙련, 약속 안 함", Promise = false }, new Style { Name = "숙련, 성장 안 함", Grow = false }, new Style { Name = "보통, 성장 안 함", Mistake = .25, Grow = false },
            new Style { Name = "보통, 세라핀만 키움", Mistake = .25, Only = "serafin" }, new Style { Name = "보통, 상점 안 씀", Mistake = .25, Shop = false }, new Style { Name = "고수(라운드 계획)", Plan = true } };
        const int Limit = 45;

        /// 낮에는 사람들과 하루를 보내고, 아스테르는 낮은 레벨부터(또는 한 사람에게만) 쓴다. 은화는 강화와 뽑기에 쓴다.
        static void Daytime(BattleData d, Progress g, Style k, Random r)
        {
            if (!k.Grow) return;
            if (!g.Rested) { var t = g.Today(); g.Spend(k.Only != null ? t.FirstOrDefault(x => x.Owner == k.Only && x.Step > 0) ?? t.Last() : t[r.Next(t.Count)]); }
            while (true) { var m = g.Members.Where(x => k.Only == null || x.Id == k.Only).OrderBy(x => x.Level).First(); if (!g.CanRaise(m)) break; g.Raise(m); }
            foreach (var m in g.Members) if (g.CanTrait(m) && m.Trait == "") { var t = d.Traits.Values.Where(x => x.Owner == m.Id).ToList(); g.Choose(m, t[r.Next(t.Count)]); }
            var pairs = d.Pairs.Where(g.CanPair).ToList(); if (pairs.Count > 0) { g.Pair = ""; g.Join(pairs[r.Next(pairs.Count)]); }
            if (!k.Shop) return;
            foreach (var o in g.Bag.Where(o => g.Members.Any(m => m.Gear == o.Id))) while (g.CanPlus(o)) g.Strengthen(o);
            string how; while (g.Money >= 9) g.Draw(out how);
            var food = g.Bag.Where(o => o.Count > 0 && d.Items[o.Id].Kind == "food").ToList(); if (food.Count > 0 && g.Food == "") g.Pack(d.Items[food[r.Next(food.Count)].Id]);
        }

        public static string Run(BattleData d, int style, int from, int games)
        {
            var k = Styles[style]; int stages = d.Stages.Count, done = 0, nights = 0;
            int[] won = new int[stages], tried = new int[stages], rounds = new int[stages], first = new int[stages]; var level = new double[stages];
            var dmg = new Dictionary<string, double>(); var use = new Dictionary<string, double>(); var prom = new Dictionary<string, double>(); var ok = new Dictionary<string, double>(); var block = new Dictionary<string, double>(); var star = new Dictionary<string, double>();
            Action<Dictionary<string, double>, string, double> add = (t, key, v) => { double o; t.TryGetValue(key, out o); t[key] = o + v; };
            for (int i = from; i < from + games; i++)
            {
                var r = new Random(i); var g = Progress.New(d); g.Seed = i * 7919; int n = 0, before = -1;
                while (g.Cleared.Count < stages && n < Limit)
                {
                    Daytime(d, g, k, r); n++;
                    var st = g.Next; int x = d.Stages.IndexOf(st); level[x] += g.Members.Average(m => m.Level);
                    var b = new BattleEngine(d, st, (uint)(i * 97 + n), g.Depart());
                    var p = new AutoPlayer(i * 31 + n) { UsePromise = k.Promise, Mistake = k.Mistake, Plan = k.Plan, OnAct = s => add(use, s.Name, 1) };
                    while (b.Phase == Phase.Promise) p.PlayRound(b);
                    bool w = b.Phase == Phase.Won; tried[x]++; if (w) { won[x]++; rounds[x] += b.Round; if (before != x) first[x]++; } before = x;
                    foreach (var e in b.Events)
                    {
                        if (e.Type == "hit" && e.Src != null && e.Src.Def.Side == "ally") add(dmg, e.Src.Def.Name, e.Amount);
                        if (e.Type == "hit" && e.Src != null && e.Src.Def.Side == "foe") add(block, e.Text == "guard" ? "막음" : "그냥 맞음", e.Amount);   // 카이엔은 준 피해가 아니라 막은 피해로 본다
                        if (e.Type == "kept" || e.Type == "backlash") { add(prom, e.Text, 1); if (e.Type == "kept") add(ok, e.Text, 1); }
                    }
                    var got = b.Stars(); if (w) { add(star, st.Id + " 승", 1); if (got[1]) add(star, st.Id + " 약속", 1); if (got[2]) add(star, st.Id + " 라운드", 1); if (got[1] && got[2]) add(star, st.Id + " 셋", 1); add(star, st.Id + " R" + b.Round, 1); }
                    g.Return(st, w, b.Events.Count(e => e.Type == "kept"), got);
                }
                nights += n; if (g.Cleared.Count == stages) done++;
            }
            // 뒤에서 여러 조각을 더할 수 있게 비율이 아니라 센 값을 적는다: 밤, 도전, 승리, 첫 도전 승리, 레벨 합, 라운드 합
            var o2 = new StringBuilder("방식\t" + k.Name + "\n판\t" + games + "\t" + done + "\t" + nights + "\n");
            for (int i = 0; i < stages; i++) o2.Append("밤\t" + d.Stages[i].Id + "\t" + tried[i] + "\t" + won[i] + "\t" + first[i] + "\t" + level[i] + "\t" + rounds[i] + "\n");
            foreach (var t in new[] { new KeyValuePair<string, Dictionary<string, double>>("피해", dmg), new KeyValuePair<string, Dictionary<string, double>>("막음", block), new KeyValuePair<string, Dictionary<string, double>>("별", star), new KeyValuePair<string, Dictionary<string, double>>("행동", use), new KeyValuePair<string, Dictionary<string, double>>("약속", prom), new KeyValuePair<string, Dictionary<string, double>>("지킴", ok) })
                foreach (var v in t.Value) o2.Append(t.Key + "\t" + v.Key + "\t" + v.Value + "\n");
            return o2.ToString();
        }
    }
}

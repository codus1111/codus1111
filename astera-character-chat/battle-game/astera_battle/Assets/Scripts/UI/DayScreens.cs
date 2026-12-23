using System;
using System.Collections;
using System.Linq;
using Astera.Battle;
using UnityEngine;

namespace Astera.UI
{
    /// 밤과 밤 사이의 화면: 홈, 인물, 상점, 밤 고르기. 규칙은 Progress 에만 있다.
    public partial class GameUI
    {
        static readonly Color Card0 = new Color32(20, 24, 46, 232), Card1 = new Color32(12, 14, 30, 222), On0 = new Color32(38, 48, 98, 250), On1 = new Color32(18, 22, 52, 250);
        string who = "";   // 마지막으로 본 인물
        string drawn = "", mixA = "", mixB = "";   // 마지막 뽑기 결과

        void Page(string name, string art, float dark, string title, string sub)
        {
            Clear(name);
            Ui.Picture(screen, art, 0, 0, 1920, 1080, .5f); Veil(.03f, .04f, .1f, dark);
            Ui.Serif(screen, title, 70, 36, 1200, 70, 50, Ui.White);
            Ui.Label(screen, sub, 70, 108, 1300, 40, 25, Ui.Dim);
            Ui.Picture(screen, "aster", 1384, 46, 48, 48); Ui.Picture(screen, "coin", 1636, 48, 44, 44);
            Ui.Bold(screen, "아스테르 " + p.Light, 1438, 48, 200, 44, 30, Ui.Gold); Ui.Bold(screen, Coin(p.Money), 1688, 48, 200, 44, 30, Ui.White);
            Tabs(name == "낮" || name == "프로필" ? "홈" : name == "간식" ? "밤" : name);
        }

        /// 전투 밖의 모든 화면 아래에 늘 있는 메뉴. 지금 있는 곳은 금색, 할 일이 남은 곳은 별이 붙는다.
        void Tabs(string here)
        {
            var acts = new (string Name, bool Todo, Action Go)[]
            {
                ("홈", false, Home), ("인물", p.Members.Any(NeedsCare), () => Person(p.Members.First(m => m.Id == (who == "" ? p.Face : who)))),
                ("활동", !p.Rested, Activities), ("짝", p.Pair == "" && data.Pairs.Any(p.CanPair), Pairing),
                ("부엌", false, () => { drawn = mixA = mixB = ""; Kitchen(); }), ("상점", false, () => { drawn = ""; Shop(); }), ("밤", false, () => { stage = stage ?? p.Next; Night(); }),
            };
            const float W = 1920 / 7f;
            for (int i = 0; i < acts.Length; i++)
            {
                bool on = acts[i].Name == here; var g = Ui.Ribbon(screen, "메뉴", i * W, 984, W, 96, 0, on ? On0 : new Color32(9, 11, 26, 250), on ? On1 : new Color32(9, 11, 26, 250)); var t = g.transform;
                Ui.Box(t, "선", 0, 0, W, on ? 3 : 1, on ? Ui.Gold : new Color(.6f, .68f, .9f, .3f), false);
                Ui.Serif(t, acts[i].Name, 0, 0, W, 94, 30, on ? Ui.Gold : Ui.White, TextAnchor.MiddleCenter);
                if (acts[i].Todo) Ui.Picture(t, "bond", W / 2 + 38, 18, 26, 26).color = Ui.Gold;
                Ui.Click(g, "메뉴 " + acts[i].Name, acts[i].Go);
            }
        }
        bool NeedsCare(Member m) { return p.CanRaise(m) || p.CanTrait(m) && m.Trait == "" && !p.Both(m); }
        static string Coin(int n) { return "은화 " + n + "닢"; }

        /// 고를 수 있는 칸. on 이면 밤하늘 바탕에 금색 테두리, act 가 없으면 어둡게 꺼진다.
        /// 잠긴 곳은 글자 대신 자물쇠. right 는 오른쪽 끝
        static void Lock(Transform t, float right, float y, float size) { Ui.Picture(t, "lock", right - size, y, size, size).color = Ui.Dim; }

        RectTransform Card(string key, float x, float y, float w, float h, bool on, string title, string badge, string effect, string desc, Action act)
        {
            var g = Ui.Ribbon(screen, "칸", x, y, w, h, 0, on ? On0 : Card0, on ? On1 : Card1); var t = g.rectTransform; bool can = act != null;
            Ui.Frame(t, w, h, on ? Ui.Gold : new Color(.6f, .68f, .9f, .16f));
            Ui.Label(t, title, 20, 12, w - 40, 34, 24, on ? Ui.Gold : can ? Ui.White : Ui.Dim, TextAnchor.UpperLeft, true);
            if (badge == "잠김") Lock(t, w - 18, 14, 26); else if (badge != "") Ui.Serif(t, badge, w - 180, 12, 162, 30, 20, Ui.Gold, TextAnchor.UpperRight);
            Ui.Label(t, effect, 20, 48, w - 36, 60, 19, can ? Ui.Green : Ui.Dim);
            Ui.Label(t, desc, 20, 48 + 27 * (effect == "" ? 0 : effect.Split('\n').Length) + 4, w - 36, 54, 18, Ui.Dim);
            Ui.Click(g, key, act ?? (() => { }), can); return t;
        }

        // ───────── 홈 ─────────
        /// 여기서 바로 밤으로 나갈 수 있다. 왼쪽은 대표 인물, 오른쪽은 오늘 밤과 네 사람과 낮의 활동
        void Home()
        {
            Save();
            Page("낮", "day_home", .5f, p.Day + "일째  <size=26>" + Ui.Hex(Ui.Gold, data.Titles.First(t => t.Id == p.Title).Name) + "</size>", "지킨 밤 " + p.Cleared.Count + " / " + data.Stages.Count + "     모은 별 " + (p.Cleared.Count + p.Stars.Count) + " / " + data.Stages.Count * 3);
            Ui.TextButton(screen, "처음 화면", 1690, 104, 170, 50, 21, false, Title);

            Ui.Picture(screen, p.Face + "_day", 60, 150, 860, 820, 0, true); Color c = Ui.Star(data.Units[p.Face].Star);
            var say = Ui.Ribbon(screen, "한마디", 60, 806, 860, 144, 0, new Color(.03f, .04f, .1f, .94f), new Color(.03f, .04f, .1f, .8f)).transform; Ui.Ribbon(say, "선", 0, 0, 860, 3, 0, c, Ui.A(c, 0));
            Ui.Serif(say, data.Units[p.Face].Name, 28, 16, 400, 46, 32, c);
            string mood = p.Nights == 0 ? "first" : p.Rested ? "ready" : "rest"; Ui.Label(say, data.Story.First(l => l.Stage == "home" && l.When == mood && l.Speaker == p.Face).Line, 28, 74, 810, 60, 27, Ui.White);
            Ui.TextButton(say, "프로필", 690, 14, 150, 46, 21, false, Profile);

            const float X = 960, W = 890; var s = stage ?? p.Next; bool again = p.Cleared.Contains(s.Id);
            var r = Ui.Node(screen, "오늘 밤", X, 170, W, 404); Ui.Picture(r, "seoul" + s.Chapter, 0, 0, W, 404, .4f).color = new Color(.5f, .52f, .66f); Ui.Ribbon(r, "그늘", 0, 0, W, 404, 0, new Color(.03f, .04f, .1f, .9f), new Color(.03f, .04f, .1f, .3f)); Ui.Frame(r, W, 404, new Color(.6f, .68f, .9f, .3f));
            Ui.Serif(r, "오늘 밤", 28, 18, 300, 36, 24, Ui.Gold); Ui.Serif(r, s.Id + "  " + s.Name, 28, 52, 700, 60, 42, Ui.White);
            Ui.Label(r, (again ? Ui.Hex(Ui.Gold, new string('★', p.StarCount(s)) + new string('☆', 3 - p.StarCount(s))) + "   " : "") + (s.Twist != null ? s.Twist.Name + "  " + s.Twist.Desc : data.Chapters.First(x => x.Id == s.Chapter).Name), 30, 116, 820, 34, 22, Ui.Dim);
            var foes = s.Waves.SelectMany(v => v).ToList(); float step = Mathf.Min(130, 430f / foes.Count);
            for (int i = 0; i < foes.Count; i++) { float h = foes[i] == "shard" ? 100 : foes[i] == "boss" ? 160 : 140; Ui.Picture(r, foes[i], W - 24 - (foes.Count - i) * step, 288 - h, step, h, 0, true); }
            Ui.Bold(r, Powers(s), 28, 238, 420, 40, 25, Ui.White);
            var pair = data.Pairs.FirstOrDefault(y => y.Id == p.Pair);
            Ui.Label(r, "간식  " + (p.Food == "" ? "먹지 않음" : data.Items[p.Food].Name) + "\n짝  " + (pair == null ? "없음" : pair.Name), 28, 296, 360, 80, 23, Ui.White);
            Ui.TextButton(r, "밤 고르기", 396, 306, 170, 72, 23, false, () => { stage = s; Night(); });
            Ui.TextButton(r, "출발", 586, 300, 280, 84, 38, true, () => { stage = s; StartCoroutine(Begin()); });

            int k = 0;
            foreach (var m in p.Members)
            {
                var u = data.Units[m.Id]; Color star = Ui.Star(u.Star); var x = m;
                var g = Ui.Ribbon(screen, "칸", X + k++ * 226, 594, 212, 232, 0, Ui.A(Color.Lerp(star, Color.black, .72f), .95f), Card1); var t = g.transform;
                Ui.Picture(t, m.Id + "_day", 0, 0, 212, 128, .12f); Ui.Ribbon(t, "선", 0, 128, 212, 3, 0, star, Ui.A(star, 0)); Ui.Picture(t, "star_" + m.Id, 164, 84, 42, 42);
                Ui.Serif(t, u.Name, 12, 134, 120, 36, 25, Ui.White); Ui.Bold(t, "레벨 " + m.Level, 100, 138, 100, 30, 20, Ui.White, TextAnchor.UpperRight); Ui.Label(t, "전투력 " + p.Power(m), 12, 168, 188, 28, 19, Ui.Dim);
                if (NeedsCare(m)) Ui.Serif(t, p.CanRaise(m) ? "성장할 수 있음" : "특기를 고를 수 있음", 12, 194, 192, 30, 19, Ui.Gold);
                Ui.Click(g, "인물 " + m.Id, () => Person(x));
            }
            var day = Ui.Ribbon(screen, "칸", X, 846, W, 104, 0, p.Rested ? Card0 : On0, p.Rested ? Card1 : On1); Ui.Frame(day.transform, W, 104, p.Rested ? new Color(.6f, .68f, .9f, .16f) : Ui.A(Ui.Gold, .6f));
            Ui.Serif(day.transform, "오늘의 활동", 28, 12, 400, 44, 28, p.Rested ? Ui.Dim : Ui.Gold); Ui.Label(day.transform, p.Nights == 0 ? "첫 밤을 보낸 다음 날부터 고를 수 있습니다." : p.Rested ? "오늘은 마쳤습니다. 준비가 되면 밤으로 나가세요." : "아직 안 했습니다. 누구와 낮을 보낼지 고르세요.", 28, 58, 830, 36, 22, Ui.White);
            Ui.Click(day, "오늘의 활동", Activities);
            Guide();
        }
        /// 권장보다 10% 안쪽으로 모자라면 금색, 더 모자라면 빨강
        string Powers(StageDef s) { int mine = p.Power(), need = p.Advised(s); return "우리 전투력  " + Ui.Hex(mine >= need ? Ui.Green : mine >= need * .9f ? Ui.Gold : Ui.Red, mine.ToString()) + "      권장  " + need; }

        void Activities()
        {
            Page("활동", "day_home", .78f, "오늘의 활동", p.Rested ? "오늘은 더 할 수 없습니다. 다음 날에 다시 고르세요." : "하루에 하나만 고를 수 있습니다."); int k = 0;
            foreach (var d in p.Today())
            {
                var day = d; bool with = d.Step > 0; var g = Ui.Ribbon(screen, "칸", 70 + k++ * 358, 190, 346, 620, 0, Card0, Card1); var t = g.transform; Ui.Frame(t, 346, 620, new Color(.6f, .68f, .9f, .16f));
                Ui.Picture(t, d.Art, 2, 2, 342, 270, .3f).color = p.Rested ? new Color(.45f, .45f, .5f) : Color.white; Ui.Picture(t, "face_" + d.Owner, 258, 228, 74, 74);
                Ui.Serif(t, d.Name, 20, 312, 310, 44, 28, p.Rested ? Ui.Dim : Ui.White); Ui.Label(t, d.Desc, 20, 360, 306, 70, 21, Ui.Dim);
                Ui.Label(t, (with ? data.Units[d.Owner].Name + " 능력 +" + Percent(data.Rules["bondStat"]) + "\n" : "") + (d.Gear != "" ? data.Items[d.Gear].Name + "\n" : d.Food != "" ? data.Items[d.Food].Name + " " + d.Count + "개\n" : "") + Coin(d.Money), 20, 456, 306, 120, 24, p.Rested ? Ui.Dim : Ui.Green);
                Ui.Click(g, "활동 " + d.Id, () => StartCoroutine(Spend(day)), !p.Rested);
            }
        }

        void Pairing()
        {
            Save();
            Page("짝", "day_home", .78f, "오늘 밤의 짝", "두 사람 모두와 낮을 한 번 이상 함께 보내면 짝을 지을 수 있습니다. 짝은 한 쌍만 고릅니다."); int k = 0;
            foreach (var x in data.Pairs)
            {
                var pair = x; bool can = p.CanPair(x), on = p.Pair == x.Id; var tint = can ? Color.white : new Color(.35f, .35f, .42f);
                var g = Ui.Ribbon(screen, "칸", 70 + k % 3 * 600, 180 + k++ / 3 * 380, 580, 364, 0, on ? On0 : Card0, on ? On1 : Card1); var t = g.transform;
                Ui.Picture(t, x.A + "_day", 2, 2, 287, 230, .16f).color = tint; Ui.Picture(t, x.B + "_day", 291, 2, 287, 230, .16f).color = tint; Ui.Frame(t, 580, 364, on ? Ui.Gold : new Color(.6f, .68f, .9f, .16f));
                Ui.Serif(t, x.Name, 24, 248, 400, 50, 34, on ? Ui.Gold : can ? Ui.White : Ui.Dim); if (on || can) Ui.Serif(t, on ? "오늘 밤의 짝" : "", 340, 256, 216, 36, 22, on ? Ui.Gold : Ui.Dim, TextAnchor.UpperRight); else Lock(t, 556, 258, 30);
                Ui.Label(t, x.Desc, 24, 306, 540, 36, 24, can ? Ui.Green : Ui.Dim);
                Ui.Click(g, "짝 " + x.Id, () => { p.Join(pair); Pairing(); }, can);
            }
        }

        IEnumerator Spend(DayDef d)
        {
            p.Spend(d); Save();
            string got = (d.Gear != "" ? With(data.Items[d.Gear].Name, "을", "를") + " 얻었다. " : d.Food != "" ? data.Items[d.Food].Name + " " + d.Count + "개를 얻었다. " : "하루 종일 계산대를 지켰다. ") + (d.Step > 0 ? data.Units[d.Owner].Name + "의 체력과 공격력이 " + Percent(data.Rules["bondStat"]) + " 올랐다." : Coin(d.Money) + "을 벌었다.");
            var lines = data.Story.Where(l => l.Stage == d.Id).ToList(); lines.Add(new StoryLine { Speaker = "narr", Line = got });
            yield return Talk(lines, d.Art, !d.Cg, true, .2f);
            Home();
        }

        /// 받침이 있으면 a, 없으면 b
        static string With(string w, string a, string b) { return w + ((w[w.Length - 1] - 0xAC00) % 28 > 0 ? a : b); }
        static string Percent(float v) { return Mathf.RoundToInt(v * 100) + "%"; }
        string Plus(string item) { var o = p.Has(item); return o == null || o.Plus == 0 ? "" : " +" + o.Plus; }
        string Effect(ItemDef i)
        {
            if (i.Kind == "food") return (i.Effect == "mana" ? "" : "모두 ") + Amount(i.Effect, i.Value) + "\n" + data.Units[i.Owner].Name + " " + Amount(i.FavEffect, i.FavValue) + " 더";
            string s = i.Effect == "hp" || i.Effect == "atk" ? "" : Amount(i.Effect, i.Value);
            foreach (var e in new[] { "atk", "hp" }) { float v = p.Gives(i, e); if (v > 0) s += (s == "" ? "" : "\n") + Amount(e, v) + (e == "atk" ? " (경계가 밀리면 꺼짐)" : ""); }
            return s;
        }
        static string Amount(string e, float v)
        {
            switch (e)
            {
                case "mana": return "시작 마력 +" + v;
                case "bond": return "시작 유대 +" + v;
                case "broken": return "그로기인 적에게 주는 피해 +" + Percent(v);
                case "guard": return "대신 맞을 때 받는 피해 -" + Percent(v);
                case "kept": return "약속을 지키면 모두 체력 " + Percent(v) + " 회복";
                case "firm": return "약속이 깨질 때 받는 피해 -" + Percent(v);
                default: return (e == "atk" ? "공격력 +" : "체력 +") + Percent(v);
            }
        }

        // ───────── 인물 ─────────
        void Person(Member m)
        {
            Save(); who = m.Id;
            var u = data.Units[m.Id]; Color c = Ui.Star(u.Star); var now = p.Loadout().Party.First(x => x.Id == m.Id);
            Page("인물", "day_home", .78f, u.Name, "아스테르는 사람을, 은화는 물건을 키웁니다.");
            Ui.Picture(screen, m.Id + "_day", 40, 160, 560, 780, 0, true); Ui.Picture(screen, "star_" + m.Id, 500, 180, 84, 84);
            const float X = 640, W = 1210;
            var g = Ui.Ribbon(screen, "성장", X, 170, W, 150, 0, Card0, Card1); Ui.Frame(g.transform, W, 150, new Color(.6f, .68f, .9f, .16f));
            Ui.Serif(g.transform, "레벨 " + m.Level, 28, 18, 300, 50, 36, c); Ui.Bold(g.transform, "전투력 " + p.Power(m), 28, 86, 300, 40, 28, Ui.White);
            float up = data.Rules["levelStat"] / (1 + data.Rules["levelStat"] * (m.Level - 1) + data.Rules["bondStat"] * m.Bond); bool max = m.Level >= data.Rules["maxLevel"];
            Ui.Label(g.transform, "체력  " + now.Hp + (max ? "" : "  →  " + Ui.Hex(Ui.Green, Mathf.RoundToInt(now.Hp * (1 + up)).ToString())) + "\n공격  " + now.Atk + (max ? "" : "  →  " + Ui.Hex(Ui.Green, Mathf.RoundToInt(now.Atk * (1 + up)).ToString())), 360, 34, 420, 90, 28, Ui.White);
            Ui.TextButton(g.transform, max ? "다 자랐습니다" : "성장  아스테르 " + p.LevelCost(m), 860, 36, 320, 78, 28, p.CanRaise(m), () => { p.Raise(m); Person(m); }, p.CanRaise(m)).name = "성장";

            bool open = p.CanTrait(m); int k = 0;
            Ui.Serif(screen, "특기", X, 340, 200, 44, 30, Ui.Gold); Ui.Label(screen, p.Both(m) ? "세 번의 낮을 함께 보내 두 특기를 모두 씁니다." : open ? "하나를 고릅니다. 낮 이야기를 모두 보면(" + m.Bond + " / " + data.Rules["bothBond"] + ") 둘 다 씁니다." : "레벨 " + data.Rules["traitLevel"] + "부터 고를 수 있습니다.", X + 90, 348, 800, 34, 21, Ui.Dim);
            foreach (var t in data.Traits.Values.Where(t => t.Owner == m.Id)) { var x = t; bool on = m.Trait == t.Id || p.Both(m); Card("특기 " + t.Id, X + k++ * 611, 390, 599, 128, on, t.Name, on ? "선택" : "", data.Skills[t.Skill].Name, t.Desc, open && !p.Both(m) ? () => { p.Choose(m, x); Person(m); } : (Action)null); }

            Ui.Serif(screen, "소지품", X, 540, 200, 44, 30, Ui.Gold); Ui.Label(screen, "하나만 지닙니다. 강화할수록 효과가 커집니다.", X + 116, 548, 800, 34, 21, Ui.Dim); k = 0;
            foreach (var it in data.Items.Values.Where(t => t.Kind == "gear" && t.Owner == m.Id))
            {
                var o = p.Has(it.Id); var item = it; bool on = m.Gear == it.Id; float x = X + k++ * 407;
                string from = it.Price > 0 ? "상점에서 살 수 있음" : data.Days.Any(d => d.Gear == it.Id) ? With(u.Name, "과", "와") + " 보내는 낮에 얻음" : "캡슐 뽑기에서 나옴";
                Card("물건 " + it.Id, x, 590, 396, 180, on, it.Name + Plus(it.Id), on ? "지님" : "", Effect(it), o == null ? from : it.Desc, o == null ? (Action)null : () => { p.Wear(m, item); Person(m); });
                if (o != null) Ui.TextButton(screen, o.Plus >= data.Rules["maxPlus"] ? "강화 끝" : "강화  " + Coin(p.PlusCost(o)), x + 38, 788, 320, 62, 24, false, () => { p.Strengthen(o); Person(m); }, p.CanPlus(o)).name = "강화 " + it.Id;
            }
            k = 0;
            foreach (var other in p.Members)
            {
                var x = other; bool on = other == m; var t = Ui.Ribbon(screen, "칸", X + k++ * 306, 880, 292, 76, 0, on ? On0 : Card0, on ? On1 : Card1); if (on) Ui.Frame(t.transform, 292, 76, Ui.Gold);
                Ui.Picture(t.transform, "face_" + other.Id, 14, 8, 60, 60); Ui.Serif(t.transform, data.Units[other.Id].Name, 90, 14, 150, 46, 28, on ? Ui.Gold : Ui.White); if (NeedsCare(other)) Ui.Picture(t.transform, "bond", 252, 24, 26, 26).color = Ui.Gold;
                Ui.Click(t, "인물 " + other.Id, () => Person(x));
            }
            Guide();
        }

        // ───────── 상점 ─────────
        void Shop()
        {
            Save();
            Page("상점", "seoul2", .7f, "이리스의 편의점", "이리스는 은빛 서약단의 옛 은화도 받아 줍니다. 문 앞의 캡슐도 뽑을 수 있습니다.");
            Ui.Picture(screen, "iris_day", 20, 170, 500, 760, 0, true);
            const float X = 540; int k = 0;
            Ui.Serif(screen, "소지품", X, 168, 300, 44, 30, Ui.Gold);
            foreach (var it in data.Items.Values.Where(t => t.Kind == "gear" && t.Price > 0)) { var i = it; bool had = p.Has(it.Id) != null; Card("상품 " + it.Id, X + k++ * 330, 216, 320, 160, false, it.Name, "", Effect(it).Replace(" (경계가 밀리면 꺼짐)", ""), data.Units[it.Owner].Name + "의 물건\n" + (had ? "샀습니다" : Coin(it.Price)), p.CanBuy(it) ? () => { p.Buy(i); Shop(); } : (Action)null); }
            Ui.Serif(screen, "간식", X, 396, 200, 44, 30, Ui.Gold); Ui.Label(screen, "밤에 하나를 먹고 나가면 없어집니다.", X + 90, 404, 800, 34, 21, Ui.Dim); k = 0;
            foreach (var it in data.Items.Values.Where(t => t.Kind == "food" && t.Price > 0)) { var i = it; var o = p.Has(it.Id); Card("상품 " + it.Id, X + k++ * 264, 444, 254, 170, false, it.Name, o == null ? "" : o.Count + "개", Effect(it), Coin(it.Price), p.CanBuy(it) ? () => { p.Buy(i); Shop(); } : (Action)null); }

            var g = Ui.Ribbon(screen, "캡슐", X, 640, 1310, 286, 0, new Color32(30, 34, 74, 240), Card1); Ui.Frame(g.transform, 1310, 286, new Color(.6f, .68f, .9f, .24f));
            Ui.Serif(g.transform, "캡슐 뽑기", 28, 18, 400, 50, 34, Ui.Gold);
            float all = data.Capsules.Sum(c => c.Value); Func<string, string> rate = kind => string.Join(", ", data.Capsules.Where(c => data.Items[c.Key].Kind == kind).Select(c => data.Items[c.Key].Name + " " + Percent(c.Value / all)).ToArray());
            Ui.Label(g.transform, "뽑기에서만 나오는 소지품  " + Percent(data.Capsules.Where(c => data.Items[c.Key].Kind == "gear").Sum(c => c.Value) / all), 28, 78, 800, 32, 22, Ui.White, TextAnchor.UpperLeft, true); Ui.Label(g.transform, rate("gear"), 28, 108, 800, 32, 20, Ui.Dim);
            Ui.Label(g.transform, "간식  " + Percent(data.Capsules.Where(c => data.Items[c.Key].Kind == "food").Sum(c => c.Value) / all), 28, 146, 800, 32, 22, Ui.White, TextAnchor.UpperLeft, true); Ui.Label(g.transform, rate("food"), 28, 176, 860, 32, 20, Ui.Dim);
            Ui.Label(g.transform, p.Sure ? Ui.Hex(Ui.Gold, "다음 캡슐은 소지품 확정입니다.") : "소지품이 " + data.Rules["capsulePity"] + "번 연속 안 나오면 다음은 확정입니다. (지금 " + p.Dry + "번)", 28, 214, 860, 32, 20, Ui.Dim);
            Ui.Label(g.transform, "이미 있는 소지품이 또 나오면 한 단계 강해집니다.", 28, 242, 860, 32, 20, Ui.Dim);
            Ui.Serif(g.transform, drawn, 850, 30, 436, 130, 25, Ui.White, TextAnchor.MiddleCenter);
            Ui.TextButton(g.transform, "뽑기  " + Coin((int)data.Rules["capsulePrice"]), 900, 176, 336, 80, 30, p.CanDraw, () => { string how; var it = p.Draw(out how); drawn = Ui.Hex(Ui.Gold, it.Name) + "\n<size=20>" + how + "</size>"; Shop(); }, p.CanDraw).name = "뽑기";
        }

        // ───────── 부엌 ─────────
        void Kitchen()
        {
            Save();
            Page("부엌", "day_fridge", .85f, "셰어하우스 부엌", "간식 두 개를 섞어 새 간식을 만듭니다. 어떤 조합이 맛있는지는 직접 찾아야 합니다."); int k = 0;
            Ui.Serif(screen, "섞을 간식", 70, 180, 400, 50, 32, Ui.Gold);
            foreach (var it in data.Items.Values.Where(t => t.Kind == "food" && t.Price > 0))
            {
                var i = it; var o = p.Has(it.Id); bool on = mixA == it.Id || mixB == it.Id;
                Card("재료 " + it.Id, 70 + k++ * 358, 236, 346, 180, on, it.Name, o == null ? "없음" : o.Count + "개", Effect(it), it.Desc, o == null ? (Action)null : () => { if (mixA == i.Id) mixA = ""; else if (mixB == i.Id) mixB = ""; else if (mixA == "") mixA = i.Id; else mixB = i.Id; Kitchen(); });
            }
            Func<string, string> name = id => id == "" ? "?" : data.Items[id].Name;
            Ui.Serif(screen, name(mixA) + "   +   " + name(mixB), 0, 452, 1920, 60, 40, Ui.White, TextAnchor.MiddleCenter);
            Ui.TextButton(screen, "섞기", 780, 530, 360, 84, 34, p.CanCook(mixA, mixB), () => { var made = p.Cook(mixA, mixB); drawn = Ui.Hex(Ui.Gold, With(made.Name, "을", "를")) + " 만들었습니다.  " + made.Desc; mixA = mixB = ""; Kitchen(); }, p.CanCook(mixA, mixB));
            Ui.Label(screen, drawn, 0, 630, 1920, 40, 25, Ui.White, TextAnchor.MiddleCenter);
            Ui.Serif(screen, "찾아낸 조합  " + p.Recipes.Count + " / " + (data.Recipes.Count - 1), 70, 690, 600, 50, 32, Ui.Gold); k = 0;
            foreach (var r in data.Recipes.Where(r => r.A != "")) { bool know = p.Recipes.Contains(r.Result); var it = data.Items[r.Result]; Card("조합 " + r.Result, 70 + k++ * 448, 746, 434, 170, false, know ? it.Name : "???", "", know ? Effect(it) : "", know ? name(r.A) + " + " + name(r.B) : "아직 찾지 못한 조합", null); }
        }

        // ───────── 프로필 ─────────
        void Profile()
        {
            Save();
            Page("프로필", "day_home", .78f, "계약자 프로필", "대표 인물과 칭호를 고릅니다. 전투력에는 영향을 주지 않습니다."); int k = 0;
            Ui.Picture(screen, p.Face + "_day", 40, 160, 560, 780, 0, true);
            const float X = 640; Ui.Serif(screen, data.Titles.First(t => t.Id == p.Title).Name, X, 176, 1200, 60, 44, Ui.Gold);
            Ui.Label(screen, p.Day + "일째    나간 밤 " + p.Nights + "번    지킨 밤 " + p.Cleared.Count + " / " + data.Stages.Count + "    지킨 약속 " + p.Kept + "번    돌아선 밤 " + p.Lost + "번", X, 246, 1200, 40, 25, Ui.White);
            Ui.Serif(screen, "대표 인물", X, 312, 400, 50, 30, Ui.Gold);
            foreach (var m in p.Members) { var x = m; var t = Card("대표 " + m.Id, X + k++ * 306, 362, 294, 90, p.Face == m.Id, data.Units[m.Id].Name, "", "함께 보낸 낮 " + m.Bond + "번", "", () => { p.Face = x.Id; Profile(); }); Ui.Picture(t, "face_" + m.Id, 214, 12, 66, 66); }
            Ui.Serif(screen, "칭호", X, 480, 400, 50, 30, Ui.Gold); k = 0;
            foreach (var t in data.Titles) { var x = t; bool got = p.Earned(t); Card("칭호 " + t.Id, X + k % 3 * 408, 530 + k++ / 3 * 108, 396, 100, p.Title == t.Id, t.Name, got ? "" : "잠김", "", t.Desc, got ? () => { p.Title = x.Id; Profile(); } : (Action)null); }
        }

        // ───────── 밤 고르기 ─────────
        /// 한 화면에는 한 장만 보인다. 왼쪽에서 밤을 고르고 오른쪽에서 오늘 만날 그림자를 본다.
        void Night()
        {
            Save();
            var ch = data.Chapters.First(x => x.Id == stage.Chapter); int n = 0;
            Page("밤", "seoul" + stage.Chapter, .74f, ch.Id + "장  " + ch.Name, p.Day + "일째 밤. " + ch.Teach + ".");
            foreach (var s in data.Stages.Where(s => s.Chapter == ch.Id))
            {
                var st = s; bool open = p.Open(s), on = stage == s;
                var g = Ui.Ribbon(screen, "칸", 70, 180 + n++ * 82, 640, 74, 0, on ? On0 : Card0, on ? On1 : Card1); if (on) Ui.Frame(g.transform, 640, 74, Ui.Gold);
                Ui.Serif(g.transform, s.Id, 24, 16, 90, 44, 28, open ? Ui.Gold : Ui.Dim); Ui.Bold(g.transform, s.Name, 118, 18, 380, 44, 27, open ? Ui.White : Ui.Dim);
                if (open) Ui.Serif(g.transform, p.Cleared.Contains(s.Id) ? new string('★', p.StarCount(s)) + new string('☆', 3 - p.StarCount(s)) : "", 470, 21, 148, 36, 22, Ui.Gold, TextAnchor.UpperRight); else Lock(g.transform, 618, 21, 30);
                Ui.Click(g, "밤 " + s.Id, () => { stage = st; Night(); }, open);
            }
            const float X = 760, W = 1090; bool again = p.Cleared.Contains(stage.Id);
            var r = Ui.Ribbon(screen, "오늘 밤", X, 180, W, 776, 0, new Color(.03f, .04f, .1f, .72f), new Color(.03f, .04f, .1f, .5f)).transform; Ui.Frame(r, W, 776, new Color(.6f, .68f, .9f, .16f));
            Ui.Serif(r, stage.Id + "  " + stage.Name, 32, 22, 800, 60, 40, Ui.White); Ui.Serif(r, "아스테르 " + (again ? (int)(stage.Reward * data.Rules["replayReward"]) + " (다시 지킴)" : stage.Reward.ToString()), 700, 32, 358, 44, 28, Ui.Gold, TextAnchor.UpperRight);
            if (stage.Twist != null) Ui.Label(r, Ui.Hex(Ui.Gold, stage.Twist.Name) + "   " + stage.Twist.Desc, 32, 92, 1000, 40, 25, Ui.White);
            System.Func<bool, string, string> goal = (got, t) => Ui.Hex(got ? Ui.Gold : Ui.Dim, (got ? "★ " : "☆ ") + t);   // 별 목표. 얻은 별은 금색
            Ui.Node(r, "별칸", 24, stage.Twist != null ? 128 : 84, 960, 48);   // 길잡이가 비출 자리
            Ui.Label(r, goal(again, "이기기") + "     " + goal(p.Stars.Contains(stage.Id + "#2"), "약속을 하나도 깨지 않기") + "     " + goal(p.Stars.Contains(stage.Id + "#3"), stage.Par + "라운드 안에 끝내기"), 32, stage.Twist != null ? 136 : 92, 1030, 36, 23, Ui.White);
            int all = stage.Waves.Sum(v => v.Length); float step = Mathf.Min(230, (W - 60f) / (all + (stage.Waves.Length - 1) * .5f)), at = (W - step * (all + (stage.Waves.Length - 1) * .5f)) / 2;
            for (int v = 0; v < stage.Waves.Length; v++)
            {
                if (v > 0) { Ui.Serif(r, "→", at, 290, step * .5f, 60, 40, Ui.Gold, TextAnchor.MiddleCenter); at += step * .5f; }
                foreach (var f in stage.Waves[v]) { float h = f == "shard" ? 200 : f == "boss" ? 320 : 280; Ui.Picture(r, f, at, 470 - h, step, h, 0, true); Ui.Label(r, data.Units[f].Name, at, 480, step, 34, 21, Ui.Dim, TextAnchor.UpperCenter); at += step; }
            }
            Ui.Ribbon(r, "선", 32, 536, W - 64, 2, 0, new Color(.6f, .68f, .9f, .3f), new Color(.6f, .68f, .9f, .05f));
            var food = p.Food == "" ? null : data.Items[p.Food]; var x2 = data.Pairs.FirstOrDefault(y => y.Id == p.Pair);
            Ui.Bold(r, "간식", 32, 562, 90, 40, 25, Ui.Gold); Ui.Label(r, food == null ? "먹지 않음" : food.Name + "   " + Effect(food).Replace("\n", ", "), 130, 563, 660, 40, 24, Ui.White); Ui.TextButton(r, "간식 고르기", 800, 552, 258, 60, 24, false, Snacks);
            Ui.Bold(r, "짝", 32, 622, 90, 40, 25, Ui.Gold); Ui.Label(r, x2 == null ? "없음" : x2.Name + "   " + x2.Desc, 130, 623, 660, 40, 24, Ui.White);
            Ui.Bold(r, Powers(stage), 32, 692, 680, 44, 28, Ui.White); n = 0;
            foreach (var o in data.Chapters)
            {
                var go = data.Stages.Where(s => s.Chapter == o.Id && p.Open(s)).ToList(); bool on = o == ch; var t = Ui.Ribbon(screen, "칸", 70 + n++ * 216, 880, 208, 76, 0, on ? On0 : Card0, on ? On1 : Card1); if (on) Ui.Frame(t.transform, 208, 76, Ui.Gold);
                Ui.Serif(t.transform, o.Id + "장", 0, 0, go.Count > 0 ? 208 : 170, 74, 28, on ? Ui.Gold : go.Count > 0 ? Ui.White : Ui.Dim, TextAnchor.MiddleCenter); if (go.Count == 0) Lock(t.transform, 150, 24, 26);
                Ui.Click(t, o.Id + "장", () => { stage = go.FirstOrDefault(s => !p.Cleared.Contains(s.Id)) ?? go[0]; Night(); }, go.Count > 0);
            }
            Ui.TextButton(r, "출발", 726, 670, 332, 88, 38, true, () => StartCoroutine(Begin()));
            Guide();
        }

        void Snacks()
        {
            Save();
            Page("간식", "seoul" + stage.Chapter, .78f, "간식 고르기", "하나를 골라 다 같이 먹습니다. 먹은 간식은 없어집니다."); int k = 0;
            foreach (var it in data.Items.Values.Where(t => t.Kind == "food" && p.Has(t.Id) != null)) { var i = it; Card("간식 " + it.Id, 70 + k % 4 * 448, 190 + k++ / 4 * 220, 434, 200, p.Food == it.Id, it.Name, p.Has(it.Id).Count + "개", Effect(it), it.Desc, () => { p.Pack(i); Night(); }); }
            if (k == 0) Ui.Label(screen, "가진 간식이 없습니다. 낮 활동과 상점, 부엌에서 얻을 수 있습니다.", 70, 200, 1200, 50, 28, Ui.White);
        }
    }
}

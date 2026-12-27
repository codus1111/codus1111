using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Astera.Battle;
using UnityEngine;

namespace Astera.UI
{
    /// 밤과 밤 사이의 화면: 홈, 인물, 상점, 지난 전투. 규칙은 Progress 에만 있다.
    public partial class GameUI
    {
        static readonly Color Card0 = new Color32(20, 24, 46, 232), Card1 = new Color32(12, 14, 30, 222), On0 = new Color32(58, 76, 160, 255), On1 = new Color32(34, 44, 102, 255);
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
            if (name != "낮") Tabs(name == "프로필" ? "홈" : name == "간식" ? "홈" : name);
        }

        /// 옮겨 갈 수 있는 곳. 홈에서는 오른쪽 묶음으로, 다른 화면에서는 오른쪽 아래에 작게 띄운다. Todo 면 별이 붙는다.
        (string Name, bool Todo, Action Go)[] Places()
        {
            return new (string, bool, Action)[]
            {
                ("홈", false, Home), ("인물", p.Members.Any(NeedsCare), () => Person(p.Members.FirstOrDefault(m => m.Id == (who == "" ? p.Face : who)) ?? p.Members[0])),
                ("활동", !p.Rested, Activities), ("짝", p.Pair == "" && data.Pairs.Any(p.CanPair), Pairing),
                ("부엌", false, () => { drawn = mixA = mixB = ""; Kitchen(); }), ("상점", false, () => { drawn = ""; Shop(); }), ("밤", false, () => { stage = data.Stages.LastOrDefault(s => p.Cleared.Contains(s.Id)) ?? p.Next; Night(); }),
            };
        }
        static readonly Dictionary<string, string> Icons = new Dictionary<string, string> { { "홈", "m_home" }, { "인물", "m_people" }, { "활동", "m_day" }, { "짝", "m_pair" }, { "부엌", "m_cook" }, { "상점", "m_shop" }, { "밤", "m_night" } };
        void Tabs(string here)
        {
            var all = Places().Where(a => a.Name != "밤" || p.Cleared.Count > 0).ToArray(); const float W = 116; float x = 1850 - W * all.Length;
            Ui.Ribbon(screen, "메뉴판", x - 60, 988, 1920 - x + 60, 80, 24, new Color(.045f, .055f, .13f, .92f), new Color(.045f, .055f, .13f, .92f));
            foreach (var a in all)
            {
                bool on = a.Name == here; var g = Ui.Box(screen, "메뉴", x, 992, W, 72, on ? new Color(.2f, .26f, .52f, .9f) : Clear0); var t = g.transform; x += W;
                Ui.Picture(t, Icons[a.Name], W / 2 - 17, 7, 34, 34).color = on ? Ui.Gold : Ui.White; Ui.Label(t, a.Name == "밤" ? "지난 전투" : a.Name, 0, 42, W, 28, 20, on ? Ui.Gold : Ui.White, TextAnchor.MiddleCenter);
                if (a.Todo) Ui.Picture(t, "bond", W / 2 + 20, 4, 20, 20).color = Ui.Gold;
                Ui.Click(g, "메뉴 " + a.Name, a.Go);
            }
        }
        bool NeedsCare(Member m) { return p.CanRaise(m) || p.CanTrait(m) && m.Trait == "" && !p.Both(m); }
        static string Coin(int n) { return "은화 " + n + "닢"; }

        /// 고를 수 있는 칸. on 이면 밤하늘 바탕에 금색 테두리, act 가 없으면 어둡게 꺼진다.
        /// 잠긴 곳은 글자 대신 자물쇠. right 는 오른쪽 끝
        static void Lock(Transform t, float right, float y, float size) { Ui.Picture(t, "lock", right - size, y, size, size).color = Ui.Dim; }

        /// 지금 쓰는 것에는 글자 대신 금색 체크
        static void Check(Transform t, float right, float y, float size) { Ui.Picture(t, "m_check", right - size, y, size, size).color = Ui.Gold; }

        RectTransform Card(string key, float x, float y, float w, float h, bool on, string title, string badge, string effect, string desc, Action act)
        {
            var g = Ui.Ribbon(screen, "칸", x, y, w, h, 0, on ? On0 : Card0, on ? On1 : Card1); var t = g.rectTransform; bool can = act != null;
            Ui.Frame(t, w, h, on ? Ui.Gold : new Color(.6f, .68f, .9f, .38f), on ? 3 : 2);
            Ui.Label(t, title, 20, 10, w - 40, 36, 25, on ? Ui.Gold : can ? Ui.White : Ui.Dim, TextAnchor.UpperLeft, true);
            if (badge == "잠김") Lock(t, w - 18, 14, 26); else { if (on) Check(t, w - 12, 10, 34); if (badge != "") Ui.Label(t, badge, w - (on ? 214 : 180), 13, 162, 30, 21, Ui.Gold, TextAnchor.UpperRight, true); }
            Ui.Label(t, effect, 20, 48, w - 32, 60, 21, can ? Ui.Green : Ui.Dim);
            Ui.Label(t, desc, 20, 48 + 30 * (effect == "" ? 0 : effect.Split('\n').Length) + 2, w - 32, 54, 20, can ? Ui.A(Ui.White, .82f) : Ui.Dim);
            Ui.Click(g, key, act ?? (() => { }), can); return t;
        }

        // ───────── 홈 ─────────
        /// 셰어하우스 거실. 방과 대표 인물이 화면을 다 쓰고, 단추는 모서리와 오른쪽 묶음에만 둔다. 밤으로 나가는 단추가 가장 크다.
        void Home()
        {
            Save();
            bool all = p.Face == "all"; string talker = all ? p.Members[p.Day % p.Members.Count].Id : p.Face;   // 다 함께면 날마다 다른 사람이 말한다
            Page("낮", all ? "home_all" : "home", 0, "", ""); Color c = Ui.Star(data.Units[talker].Star), night = new Color(.03f, .04f, .1f, .86f), line = new Color(.7f, .77f, .98f, .3f);
            bool cut = p.Face == "kaien" || p.Face == "iris";   // 원본이 정수리에서 잘린 그림은 화면 위 끝에 붙인다
            if (!all) Ui.Picture(screen, p.Face + "_day", 300, cut ? -38 : 70, 860, cut ? 1250 : 1170, 0, true).transform.SetSiblingIndex(2);   // 배경 바로 앞, 글자 뒤
            Ui.Ribbon(screen, "재화판", 1350, 40, 510, 60, 0, Ui.A(night, .7f), Ui.A(night, .7f)).transform.SetSiblingIndex(all ? 2 : 3);

            // 왼쪽 위: 나. 누르면 프로필
            var me = Ui.Ribbon(screen, "나", 96, 40, 400, 104, 26, night, Ui.A(night, .7f)); var t = me.transform; Ui.Picture(screen, "face_" + p.Face, 40, 32, 120, 120);
            Ui.Serif(t, p.Day + "일째", 80, 8, 150, 50, 32, Ui.White); Ui.Label(t, data.Titles.First(x => x.Id == p.Title).Name, 196, 20, 186, 34, 21, Ui.Gold, TextAnchor.UpperRight);
            Ui.Box(t, "막대", 80, 64, 200, 8, new Color(1, 1, 1, .16f), false); Ui.Box(t, "막대", 80, 64, 200f * p.Cleared.Count / data.Stages.Count, 8, Ui.Gold, false); Ui.Label(t, "이긴 전투 " + p.Cleared.Count + " / " + data.Stages.Count, 80, 74, 220, 28, 19, Ui.White);
            Ui.Click(me, "프로필", Profile);

            // 왼쪽: 가끔 들르는 곳
            var go = Places().ToDictionary(x => x.Name); int k = 0;
            Action<string, string, string, bool, Action> round = (name, key, icon, todo, act) =>
            {
                float y = 176 + k++ * 128; var g = Ui.Picture(screen, "m_disc", 56, y, 84, 84); g.color = Ui.A(night, .9f); Ui.Picture(g.transform, "m_ring", 0, 0, 84, 84).color = Ui.A(Ui.Gold, .75f); Ui.Picture(g.transform, icon, 20, 20, 44, 44);
                if (todo) Ui.Picture(g.transform, "bond", 62, -4, 26, 26).color = Ui.Gold; Ui.Serif(screen, name, 28, y + 82, 140, 32, 21, Ui.White, TextAnchor.UpperCenter); Ui.Click(g, key, act);
            };
            foreach (var n in new[] { "상점", "부엌", "짝" }) round(n, "메뉴 " + n, Icons[n], go[n].Todo, go[n].Go);
            round("게임 방법", "게임 방법", "m_help", false, Help);
            round("처음 화면", "처음 화면", "m_exit", false, Title);

            // 아래: 대표 인물의 한마디
            string mood = p.Nights == 0 ? "first" : p.Rested ? "ready" : "rest"; var say = Ui.Ribbon(screen, "한마디", 230, 900, 940, 116, 0, night, Ui.A(night, .1f)).transform; Ui.Box(say, "선", 0, 0, 4, 116, c, false);
            Ui.Serif(say, data.Units[talker].Name, 30, 12, 400, 40, 27, c); Ui.Label(say, data.Story.First(l => l.Stage == "home" && l.When == mood && l.Speaker == talker).Line, 30, 58, 880, 44, 28, Ui.White);

            // 오른쪽: 매일 하는 일. 자주 누를수록 크다
            const float X = 1270, W = 590; var s = p.Next;
            Func<string, float, float, float, float, string, RectTransform> tile = (key, x, y, w, h, art) =>
            {
                var g = Ui.Ribbon(screen, "단추", x, y, w, h, 0, night, night); if (art != "") Ui.Picture(g.transform, art, 0, 0, w, h, .35f).color = new Color(.78f, .8f, .92f);
                Ui.Ribbon(g.transform, "그늘", 0, 0, w, h, 0, night, Ui.A(night, .1f)); Ui.Frame(g.transform, w, h, key == "출발" ? Ui.Gold : line, key == "출발" ? 3 : 2);
                string n = key.Replace("메뉴 ", ""); if (go.ContainsKey(n) && go[n].Todo) Ui.Picture(g.transform, "bond", w - 40, 12, 28, 28).color = Ui.Gold;
                Ui.Click(g, key, key == "출발" ? () => { stage = p.Next; StartCoroutine(Begin()); } : key == "간식 고르기" ? () => Snacks(Home) : go[n].Go, key != "메뉴 밤" || p.Cleared.Count > 0); return g.rectTransform;
            };
            var r = tile("출발", X, 392, W, 250, "seoul" + s.Chapter);
            Ui.Serif(r, (p.Cleared.Contains(s.Id) ? "마지막 전투   " : "다음 전투   ") + s.Id, 30, 24, 400, 36, 24, Ui.Gold); Ui.Serif(r, s.Name, 30, 60, 530, 56, 40, Ui.White); Ui.Bold(r, Powers(s), 30, 122, 530, 36, 23, Ui.White);
            if (s.Twist != null) Ui.Label(r, Ui.Hex(Ui.Gold, s.Twist.Name) + "\n" + s.Twist.Desc, 30, 172, 370, 60, 20, Ui.White);
            Ui.Serif(r, "출발", 30, 166, W - 94, 70, 52, Ui.Gold, TextAnchor.MiddleRight); Ui.Picture(r, "bond", W - 56, 188, 30, 30).color = Ui.Gold;
            r = tile("메뉴 인물", X, 656, 346, 170, ""); Ui.Serif(r, "인물", 26, 18, 200, 48, 34, Ui.White); k = 0; foreach (var m in p.Members) Ui.Picture(r, "face_" + m.Id, 22 + k++ * 77, 84, 68, 68);
            r = tile("메뉴 활동", X + 360, 656, 230, 170, "day_cafe"); Ui.Serif(r, "활동", 24, 18, 160, 48, 34, Ui.White); Ui.Label(r, p.Nights == 0 ? "내일부터" : p.Rested ? "오늘은 마침" : "하루에 한 번", 26, 124, 190, 32, 20, p.Rested ? Ui.Dim : Ui.Gold);
            r = tile("간식 고르기", X, 840, 288, 92, ""); Ui.Picture(r, "m_cook", 20, 26, 40, 40); Ui.Serif(r, "간식", 76, 8, 200, 42, 27, Ui.White); Ui.Label(r, p.Food == "" ? "안 먹고 나가기" : data.Items[p.Food].Name, 77, 52, 205, 30, 20, p.Food == "" ? Ui.Dim : Ui.Gold);
            r = tile("메뉴 밤", X + 302, 840, 288, 92, ""); Ui.Picture(r, "m_night", 20, 26, 40, 40); Ui.Serif(r, "지난 전투", 76, 8, 200, 42, 27, Ui.White); Ui.Label(r, p.Cleared.Count == 0 ? "이기면 열립니다" : "모은 별 " + (p.Cleared.Count + p.Stars.Count) + " / " + data.Stages.Count * 3, 77, 52, 205, 30, 20, p.Cleared.Count == 0 ? Ui.Dim : Ui.Gold);
            Guide();
        }
        /// 권장보다 10% 안쪽으로 모자라면 금색, 더 모자라면 빨강
        string Powers(StageDef s) { int mine = p.Power(), need = p.Advised(s); return "우리 전투력 " + Ui.Hex(mine >= need ? Ui.Green : mine >= need * .9f ? Ui.Gold : Ui.Red, mine.ToString()) + "     권장 " + need; }

        void Activities()
        {
            Page("활동", "day_home", .78f, "오늘의 활동", p.Nights == 0 ? "첫 전투를 마치면 내일부터 할 수 있습니다." : p.Rested ? "오늘은 이미 활동을 마쳤습니다. 전투를 한 번 다녀오면 다시 할 수 있습니다." : "하루에 하나만 할 수 있습니다. 누르면 바로 시작합니다."); int k = 0;
            foreach (var d in p.Today())
            {
                var day = d; bool with = d.Step > 0; var g = Ui.Ribbon(screen, "칸", 70 + k++ * 358, 190, 346, 620, 0, Card0, Card1); var t = g.transform; Ui.Frame(t, 346, 620, new Color(.6f, .68f, .9f, .38f));
                Ui.Picture(t, d.Art, 2, 2, 342, 270, .3f).color = p.Rested ? new Color(.45f, .45f, .5f) : Color.white; Ui.Picture(t, "face_" + d.Owner, 258, 228, 74, 74);
                Ui.Serif(t, d.Name, 20, 312, 310, 44, 28, p.Rested ? Ui.Dim : Ui.White); Ui.Label(t, d.Desc, 20, 360, 306, 70, 21, Ui.Dim);
                Ui.Label(t, (with ? data.Units[d.Owner].Name + " 능력 +" + Percent(data.Rules["bondStat"]) + "\n" : "") + (d.Gear != "" ? data.Items[d.Gear].Name + "\n" : d.Food != "" ? data.Items[d.Food].Name + " " + d.Count + "개\n" : "") + Coin(d.Money), 20, 456, 306, 120, 24, p.Rested ? Ui.Dim : Ui.Green);
                Ui.Click(g, "활동 " + d.Id, () => StartCoroutine(Spend(day)), !p.Rested);
            }
        }

        void Pairing()
        {
            Save();
            Page("짝", "day_home", .78f, "짝", "두 사람과 활동을 한 번씩 하면 짝으로 묶을 수 있습니다. 고른 한 쌍은 전투에서 추가 효과를 받습니다."); int k = 0;
            foreach (var x in data.Pairs)
            {
                var pair = x; bool can = p.CanPair(x), on = p.Pair == x.Id; var tint = can ? Color.white : new Color(.35f, .35f, .42f);
                var g = Ui.Ribbon(screen, "칸", 70 + k % 3 * 600, 180 + k++ / 3 * 380, 580, 364, 0, on ? On0 : Card0, on ? On1 : Card1); var t = g.transform;
                Ui.Picture(t, x.A + "_day", 2, 2, 287, 230, .16f).color = tint; Ui.Picture(t, x.B + "_day", 291, 2, 287, 230, .16f).color = tint; Ui.Frame(t, 580, 364, on ? Ui.Gold : new Color(.6f, .68f, .9f, .38f));
                Ui.Serif(t, x.Name, 24, 248, 400, 50, 34, on ? Ui.Gold : can ? Ui.White : Ui.Dim); if (on || can) { if (on) Check(t, 562, 250, 44); } else Lock(t, 556, 258, 30);
                Ui.Label(t, x.Desc, 24, can ? 306 : 294, 540, 36, 24, can ? Ui.Green : Ui.Dim);
                if (!can) Ui.Label(t, "먼저 할 활동: " + string.Join(", ", p.Members.Where(m => (m.Id == x.A || m.Id == x.B) && m.Bond == 0).Select(m => data.Units[m.Id].Name)), 24, 326, 540, 28, 19, Ui.Gold);
                Ui.Click(g, "짝 " + x.Id, () => { p.Join(pair); Pairing(); }, can);
            }
        }

        IEnumerator Spend(DayDef d)
        {
            p.Spend(d); Save();
            string got = (d.Gear != "" ? With(data.Items[d.Gear].Name, "을", "를") + " 얻었다. " : d.Food != "" ? data.Items[d.Food].Name + " " + d.Count + "개를 얻었다. " : "하루 종일 계산대를 봤다. ") + (d.Step > 0 ? data.Units[d.Owner].Name + "의 체력과 공격력이 " + Percent(data.Rules["bondStat"]) + " 올랐다." : Coin(d.Money) + "을 벌었다.");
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
            foreach (var e in new[] { "atk", "hp" }) { float v = p.Gives(i, e); if (v > 0) s += (s == "" ? "" : "\n") + Amount(e, v) + (e == "atk" ? " (그림자가 밀고 오면 꺼짐)" : ""); }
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
            Page("인물", "day_home", .78f, u.Name, "아스테르로 레벨을 올리고, 은화로 소지품을 강화합니다.");
            Ui.Picture(screen, m.Id + "_day", 40, 160, 560, 780, 0, true); Ui.Picture(screen, "star_" + m.Id, 500, 180, 84, 84);
            const float X = 640, W = 1210;
            var g = Ui.Ribbon(screen, "성장", X, 170, W, 150, 0, Card0, Card1); Ui.Frame(g.transform, W, 150, new Color(.6f, .68f, .9f, .38f));
            Ui.Serif(g.transform, "레벨 " + m.Level, 28, 18, 300, 50, 36, c); Ui.Bold(g.transform, "전투력 " + p.Power(m), 28, 86, 300, 40, 28, Ui.White);
            float up = data.Rules["levelStat"] / (1 + data.Rules["levelStat"] * (m.Level - 1) + data.Rules["bondStat"] * m.Bond); bool max = m.Level >= data.Rules["maxLevel"];
            Ui.Label(g.transform, "체력  " + now.Hp + (max ? "" : "  →  " + Ui.Hex(Ui.Green, Mathf.RoundToInt(now.Hp * (1 + up)).ToString())) + "\n공격  " + now.Atk + (max ? "" : "  →  " + Ui.Hex(Ui.Green, Mathf.RoundToInt(now.Atk * (1 + up)).ToString())), 360, 34, 420, 90, 28, Ui.White);
            Ui.TextButton(g.transform, max ? "최고 레벨" : p.CanRaise(m) ? "레벨 올리기   아스테르 " + p.LevelCost(m) : "아스테르가 " + (p.LevelCost(m) - p.Light) + " 부족합니다", 840, 36, 340, 78, 25, p.CanRaise(m), () => { p.Raise(m); Person(m); }, p.CanRaise(m)).name = "성장";

            bool open = p.CanTrait(m); int k = 0;
            Ui.Serif(screen, "특기", X, 340, 200, 44, 30, Ui.Gold); Ui.Label(screen, p.Both(m) ? "활동을 세 번 함께해서 두 특기를 모두 씁니다." : open ? "하나를 고르세요. 활동을 " + data.Rules["bothBond"] + "번 함께하면 둘 다 쓸 수 있습니다. (지금 " + m.Bond + "번)" : "레벨 " + data.Rules["traitLevel"] + "이 되면 고를 수 있습니다.", X + 90, 348, 800, 34, 21, Ui.Dim);
            foreach (var t in data.Traits.Values.Where(t => t.Owner == m.Id)) { var x = t; bool on = m.Trait == t.Id || p.Both(m); Card("특기 " + t.Id, X + k++ * 611, 390, 599, 128, on, t.Name, "", data.Skills[t.Skill].Name, t.Desc, open && !p.Both(m) ? () => { p.Choose(m, x); Person(m); } : (Action)null); }

            Ui.Serif(screen, "소지품", X, 540, 200, 44, 30, Ui.Gold); Ui.Label(screen, "하나만 골라 쓸 수 있습니다. 강화하면 효과가 커집니다.", X + 116, 548, 800, 34, 21, Ui.Dim); k = 0;
            foreach (var it in data.Items.Values.Where(t => t.Kind == "gear" && t.Owner == m.Id))
            {
                var o = p.Has(it.Id); var item = it; bool on = m.Gear == it.Id; float x = X + k++ * 407;
                string from = it.Price > 0 ? "상점에서 살 수 있음" : data.Days.Any(d => d.Gear == it.Id) ? With(u.Name, "과", "와") + " 활동하면 얻음" : "캡슐 뽑기에서 나옴";
                Card("물건 " + it.Id, x, 590, 396, 180, on, it.Name + Plus(it.Id), "", Effect(it), o == null ? from : it.Desc, o == null ? (Action)null : () => { p.Wear(m, item); Person(m); });
                if (o != null) Ui.TextButton(screen, o.Plus >= data.Rules["maxPlus"] ? "강화 완료" : p.CanPlus(o) ? "강화  " + Coin(p.PlusCost(o)) : "강화하려면 " + (p.PlusCost(o) - p.Money) + "닢 부족", x + 38, 788, 320, 62, 24, false, () => { p.Strengthen(o); Person(m); }, p.CanPlus(o)).name = "강화 " + it.Id;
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
        string Price(ItemDef i) { return Coin(i.Price) + (p.Money < i.Price ? Ui.Hex(Ui.Red, "  (" + (i.Price - p.Money) + "닢 부족)") : ""); }
        void Shop()
        {
            Save();
            Page("상점", "seoul2", .7f, "이리스의 편의점", "은화로 소지품과 간식을 삽니다. 문 앞에서 캡슐도 뽑을 수 있습니다.");
            Ui.Picture(screen, "iris_day", 20, 170, 500, 760, 0, true);
            const float X = 540; int k = 0;
            Ui.Serif(screen, "소지품", X, 168, 300, 44, 30, Ui.Gold);
            foreach (var it in data.Items.Values.Where(t => t.Kind == "gear" && t.Price > 0)) { var i = it; bool had = p.Has(it.Id) != null; Card("상품 " + it.Id, X + k++ * 330, 216, 320, 160, false, it.Name, "", Effect(it).Replace(" (그림자가 밀고 오면 꺼짐)", ""), data.Units[it.Owner].Name + " 전용\n" + (had ? "이미 샀습니다" : Price(it)), p.CanBuy(it) ? () => { p.Buy(i); Shop(); } : (Action)null); }
            Ui.Serif(screen, "간식", X, 396, 200, 44, 30, Ui.Gold); Ui.Label(screen, "전투에 나가기 전에 하나를 먹을 수 있습니다. 먹으면 없어집니다.", X + 90, 404, 800, 34, 21, Ui.Dim); k = 0;
            foreach (var it in data.Items.Values.Where(t => t.Kind == "food" && t.Price > 0)) { var i = it; var o = p.Has(it.Id); Card("상품 " + it.Id, X + k++ * 264, 444, 254, 170, false, it.Name, o == null ? "" : o.Count + "개", Effect(it), Price(it), p.CanBuy(it) ? () => { p.Buy(i); Shop(); } : (Action)null); }

            var g = Ui.Ribbon(screen, "캡슐", X, 640, 1310, 286, 0, new Color32(30, 34, 74, 240), Card1); Ui.Frame(g.transform, 1310, 286, new Color(.6f, .68f, .9f, .24f));
            Ui.Serif(g.transform, "캡슐 뽑기", 28, 18, 400, 50, 34, Ui.Gold);
            float all = data.Capsules.Sum(c => c.Value); Func<string, string> rate = kind => string.Join(", ", data.Capsules.Where(c => data.Items[c.Key].Kind == kind).Select(c => data.Items[c.Key].Name + " " + Percent(c.Value / all)).ToArray());
            Ui.Label(g.transform, "뽑기에서만 나오는 소지품  " + Percent(data.Capsules.Where(c => data.Items[c.Key].Kind == "gear").Sum(c => c.Value) / all), 28, 78, 800, 32, 22, Ui.White, TextAnchor.UpperLeft, true); Ui.Label(g.transform, rate("gear"), 28, 108, 800, 32, 20, Ui.Dim);
            Ui.Label(g.transform, "간식  " + Percent(data.Capsules.Where(c => data.Items[c.Key].Kind == "food").Sum(c => c.Value) / all), 28, 146, 800, 32, 22, Ui.White, TextAnchor.UpperLeft, true); Ui.Label(g.transform, rate("food"), 28, 176, 860, 32, 20, Ui.Dim);
            Ui.Label(g.transform, p.Sure ? Ui.Hex(Ui.Gold, "다음 캡슐에서는 소지품이 반드시 나옵니다.") : "소지품이 " + data.Rules["capsulePity"] + "번 연속으로 안 나오면 다음에는 반드시 나옵니다. (지금 " + p.Dry + "번)", 28, 214, 860, 32, 20, Ui.Dim);
            Ui.Label(g.transform, "이미 있는 소지품이 또 나오면 한 단계 강해집니다.", 28, 242, 860, 32, 20, Ui.Dim);
            Ui.Serif(g.transform, drawn, 850, 30, 436, 130, 25, Ui.White, TextAnchor.MiddleCenter);
            Ui.TextButton(g.transform, "뽑기  " + Coin((int)data.Rules["capsulePrice"]), 900, 176, 336, 80, 30, p.CanDraw, () => { string how; var it = p.Draw(out how); drawn = Ui.Hex(Ui.Gold, it.Name) + "\n<size=20>" + how + "</size>"; Shop(); }, p.CanDraw).name = "뽑기";
        }

        // ───────── 부엌 ─────────
        void Kitchen()
        {
            Save();
            Page("부엌", "day_fridge", .85f, "셰어하우스 부엌", "간식 두 개를 섞으면 더 좋은 간식이 됩니다. 어떤 조합이 되는지는 직접 섞어 보세요."); int k = 0;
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
            foreach (var r in data.Recipes.Where(r => r.A != "")) { bool know = p.Recipes.Contains(r.Result); var it = data.Items[r.Result]; Card("조합 " + r.Result, 70 + k++ * 448, 746, 434, 170, false, know ? it.Name : "???", "", know ? Effect(it) : "", know ? name(r.A) + " + " + name(r.B) : "아직 못 찾은 조합", null); }
        }

        // ───────── 프로필 ─────────
        void Profile()
        {
            Save();
            Page("프로필", "day_home", .78f, "계약자 프로필", "홈에 세울 인물과 칭호를 고릅니다. 전투력은 바뀌지 않습니다."); int k = 0;
            if (p.Face == "all") { var g = Ui.Picture(screen, "home_all", 50, 290, 550, 407); g.uvRect = new Rect(0, 0, .76f, 1); Ui.Frame(g.transform, 550, 407, Ui.A(Ui.Gold, .6f)); }   // 사람이 있는 왼쪽만
            else Ui.Picture(screen, p.Face + "_day", 40, 160, 560, 780, 0, true);
            const float X = 640; Ui.Serif(screen, data.Titles.First(t => t.Id == p.Title).Name, X, 176, 1200, 60, 44, Ui.Gold);
            Ui.Label(screen, p.Day + "일째    전투 " + p.Nights + "번    이긴 전투 " + p.Cleared.Count + " / " + data.Stages.Count + "    지킨 약속 " + p.Kept + "번    진 전투 " + p.Lost + "번", X, 246, 1200, 40, 25, Ui.White);
            Ui.Serif(screen, "대표 인물", X, 312, 400, 50, 30, Ui.Gold);
            foreach (var m in p.Members) { var x = m; var t = Card("대표 " + m.Id, X + k++ * 243, 362, 235, 90, p.Face == m.Id, data.Units[m.Id].Name, "", "함께한 활동 " + m.Bond + "번", "", () => { p.Face = x.Id; Profile(); }); Ui.Picture(t, "face_" + m.Id, 160, 12, 66, 66); if (p.Face == m.Id) Check(t, 233, 2, 30); }
            var every = Card("대표 all", X + k * 243, 362, 235, 90, p.Face == "all", "다 함께", "", "네 사람 모두", "", () => { p.Face = "all"; Profile(); }); Ui.Picture(every, "face_all", 160, 12, 66, 66); if (p.Face == "all") Check(every, 233, 2, 30);
            Ui.Serif(screen, "칭호", X, 480, 400, 50, 30, Ui.Gold); k = 0;
            foreach (var t in data.Titles) { var x = t; bool got = p.Earned(t); Card("칭호 " + t.Id, X + k % 3 * 408, 530 + k++ / 3 * 108, 396, 100, p.Title == t.Id, t.Name, got ? "" : "잠김", "", t.Desc, got ? () => { p.Title = x.Id; Profile(); } : (Action)null); }
        }

        // ───────── 지난 전투 ─────────
        /// 이긴 전투를 다시 하며 별을 채우는 곳. 다음 전투는 홈의 출발이 바로 시작하므로 여기 들를 필요가 없다.
        void Night()
        {
            Save();
            var ch = data.Chapters.First(x => x.Id == stage.Chapter); int n = 0;
            Page("밤", "seoul" + stage.Chapter, .74f, ch.Id + "장  " + ch.Name, "이긴 전투를 다시 해서 별과 아스테르를 더 모읍니다. 다음 전투는 홈의 출발을 누르면 바로 시작합니다.");
            foreach (var s in data.Stages.Where(s => s.Chapter == ch.Id))
            {
                var st = s; bool open = p.Open(s), on = stage == s;
                var g = Ui.Ribbon(screen, "칸", 70, 180 + n++ * 82, 640, 74, 0, on ? On0 : Card0, on ? On1 : Card1); if (on) Ui.Frame(g.transform, 640, 74, Ui.Gold);
                Ui.Serif(g.transform, s.Id, 24, 16, 90, 44, 28, open ? Ui.Gold : Ui.Dim); Ui.Bold(g.transform, s.Name, 118, 18, 380, 44, 27, open ? Ui.White : Ui.Dim);
                if (open) Ui.Serif(g.transform, p.Cleared.Contains(s.Id) ? new string('★', p.StarCount(s)) + new string('☆', 3 - p.StarCount(s)) : "", 470, 21, 148, 36, 22, Ui.Gold, TextAnchor.UpperRight); else Lock(g.transform, 618, 21, 30);
                Ui.Click(g, "밤 " + s.Id, () => { stage = st; Night(); }, open);
            }
            const float X = 760, W = 1090; bool again = p.Cleared.Contains(stage.Id);
            var r = Ui.Ribbon(screen, "오늘 밤", X, 180, W, 776, 0, new Color(.03f, .04f, .1f, .72f), new Color(.03f, .04f, .1f, .5f)).transform; Ui.Frame(r, W, 776, new Color(.6f, .68f, .9f, .38f));
            Ui.Serif(r, stage.Id + "  " + stage.Name, 32, 22, 800, 60, 40, Ui.White); Ui.Serif(r, "아스테르 " + (again ? (int)(stage.Reward * data.Rules["replayReward"]) + " (다시 하면 절반)" : stage.Reward.ToString()), 700, 32, 358, 44, 28, Ui.Gold, TextAnchor.UpperRight);
            if (stage.Twist != null) Ui.Label(r, Ui.Hex(Ui.Gold, stage.Twist.Name) + "   " + stage.Twist.Desc, 32, 92, 1000, 40, 25, Ui.White);
            System.Func<bool, string, string> goal = (got, t) => Ui.Hex(got ? Ui.Gold : Ui.Dim, (got ? "★ " : "☆ ") + t);   // 별 목표. 얻은 별은 금색
            Ui.Node(r, "별칸", 24, stage.Twist != null ? 128 : 84, 960, 48);   // 길잡이가 비출 자리
            Ui.Label(r, goal(again, "승리") + "     " + goal(p.Stars.Contains(stage.Id + "#2"), "모든 라운드에서 약속 지키기") + "     " + goal(p.Stars.Contains(stage.Id + "#3"), stage.Par + "라운드 안에 끝내기"), 32, stage.Twist != null ? 136 : 92, 1030, 36, 23, Ui.White);
            int all = stage.Waves.Sum(v => v.Length); float step = Mathf.Min(230, (W - 60f) / (all + (stage.Waves.Length - 1) * .5f)), at = (W - step * (all + (stage.Waves.Length - 1) * .5f)) / 2;
            for (int v = 0; v < stage.Waves.Length; v++)
            {
                if (v > 0) { Ui.Serif(r, "→", at, 290, step * .5f, 60, 40, Ui.Gold, TextAnchor.MiddleCenter); at += step * .5f; }
                foreach (var f in stage.Waves[v]) { float h = f == "shard" ? 200 : f == "boss" ? 320 : 280; Ui.Picture(r, f, at, 470 - h, step, h, 0, true); Ui.Label(r, data.Units[f].Name, at, 480, step, 34, 21, Ui.Dim, TextAnchor.UpperCenter); at += step; }
            }
            Ui.Ribbon(r, "선", 32, 536, W - 64, 2, 0, new Color(.6f, .68f, .9f, .3f), new Color(.6f, .68f, .9f, .05f));
            var food = p.Food == "" ? null : data.Items[p.Food]; var x2 = data.Pairs.FirstOrDefault(y => y.Id == p.Pair);
            Ui.Bold(r, "간식", 32, 562, 90, 40, 25, Ui.Gold); Ui.Label(r, food == null ? "안 먹음" : food.Name + "   " + Effect(food).Replace("\n", ", "), 130, 563, 660, 40, 24, Ui.White); Ui.TextButton(r, "간식 고르기", 800, 552, 258, 60, 24, false, () => Snacks(Night));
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

        void Snacks(Action back)
        {
            Save();
            Page("간식", "seoul" + (stage ?? p.Next).Chapter, .78f, "간식 고르기", "하나를 고르면 다음 전투 동안 효과를 받습니다. 고른 간식을 다시 누르면 취소됩니다."); int k = 0;
            foreach (var it in data.Items.Values.Where(t => t.Kind == "food" && p.Has(t.Id) != null)) { var i = it; Card("간식 " + it.Id, 70 + k % 4 * 448, 190 + k++ / 4 * 220, 434, 200, p.Food == it.Id, it.Name, p.Has(it.Id).Count + "개", Effect(it), it.Desc, () => { p.Pack(i); back(); }); }
            if (k == 0) Ui.Label(screen, "가진 간식이 없습니다. 상점에서 사거나 활동에서 얻을 수 있습니다.", 70, 200, 1200, 50, 28, Ui.White);
        }
    }
}

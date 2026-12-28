using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Astera.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace Astera.UI
{
    public partial class GameUI
    {
        class View { public RawImage Art; public Slant Bar; public Text Hp; public float Width; public Vector2 Hit, Base, Push, Center, Feet; public float Tilt, Land, H; public bool Alive, Out; public RectTransform Root, Shade; public RawImage Mirror; public List<RawImage> Stars = new List<RawImage>(); public string Id; }

        static readonly Dictionary<string, string> StarOwner = new Dictionary<string, string> { { "새벽", "serafin" }, { "맹세", "kaien" }, { "등불", "noel" }, { "저울", "iris" } };
        static readonly Color Ink = new Color32(8, 9, 22, 235), Clear0 = new Color(0, 0, 0, 0);

        readonly Dictionary<Unit, View> views = new Dictionary<Unit, View>();
        RectTransform seoul, crack, tip;
        Unit actor;
        SkillDef skill; public SkillDef Held { get { return skill; } }
        float edgeShown;

        static float BorderX(float edge) { return 960 + edge * 150; }

        /// 지금 이대로 끝내면 벌어질 일. 복제본에 적의 차례를 미리 돌려 본다.
        BattleEngine Preview()
        {
            var c = b.Clone();
            if (c.Phase == Phase.Promise) c.ChoosePromise(null);
            if (c.Phase == Phase.Act) c.EnemyPhase();
            return c;
        }

        void Draw()
        {
            Clear("전투"); Sound.Music(b.Foes.Any(f => f.Def.Id == "boss") ? "boss" : "battle");
            zoom = 1; zoomId++; quiet.Clear();
            var after = Preview();
            field = Ui.Node(screen, "장면", 0, 0, 1920, 1080);
            // 왼쪽은 서울, 오른쪽은 아스테라
            Ui.Picture(field, "astera", 560, 0, 1360, 1080, .72f);
            seoul = Ui.Node(field, "서울", 0, 0, BorderX(edgeShown), 1080); seoul.gameObject.AddComponent<RectMask2D>();
            Ui.Picture(seoul, "seoul" + stage.Chapter, 0, 0, 1360, 1080, .5f);
            Ui.Box(field, "어둡게", 0, 0, 1920, 1080, new Color(.02f, .03f, .1f, .12f), false);
            Ui.Shade(field, 600, 330, new Color(.02f, .02f, .08f, 0), new Color(.02f, .02f, .08f, .55f));
            crack = Ui.Picture(field, "crack", BorderX(edgeShown) - 120, 0, 240, 1080).rectTransform;
            var back = Ui.Node(field, "먼지", 0, 0, 1920, 1080); under = fx = back; Dust();

            hud = Ui.Node(screen, "메뉴", 0, 0, 1920, 1080).gameObject.AddComponent<CanvasGroup>();
            var menu = (RectTransform)hud.transform;
            var foes = b.Foes.Where(f => f.Alive).ToList();
            // 뒤에 선 사람부터 그린다
            for (int i = 0; i < foes.Count; i++) DrawFoe(foes[i], after, new Vector2(1420 + (i - (foes.Count - 1) / 2f) * Mathf.Min(290, 840f / foes.Count), foes.Count == 1 || i % 2 == 1 ? 722 : 660));
            foreach (int i in Enumerable.Range(0, 4).OrderBy(i => Stand[i].y)) DrawAlly(b.Party[i], Stand[i]);
            fx = Ui.Node(field, "효과", 0, 0, 1920, 1080);

            var dark = new Color(.015f, .02f, .07f, 1);
            var plates = Ui.Node(screen, "명패", 0, 0, 1920, 1080); Ui.Shade(plates, 880, 60, Ui.A(dark, 0), Ui.A(dark, .9f)); Ui.Shade(plates, 940, 140, Ui.A(dark, .9f), dark);
            Ui.Shade(menu, 0, 150, Ui.A(dark, .8f), Ui.A(dark, 0));
            var whole = screen; screen = plates;
            for (int i = 0; i < 4; i++) DrawPlate(b.Party[i], after.Party[i], i);
            menu.SetAsLastSibling(); screen = menu;
            DrawTop(after);
            tip = Ui.Node(screen, "설명", 0, 0, 1920, 1080);
            if (b.Phase == Phase.Promise) DrawPromises(); else if (b.Phase == Phase.Act) DrawSkills();
            screen = whole;
            Ui.TextButton(screen, FastText, 40, 162, 150, 46, 20, false, Fast).name = "빠르기"; Ui.TextButton(screen, "게임 방법", 200, 162, 150, 46, 20, false, Help); Ui.TextButton(screen, "중단하기", 360, 162, 150, 46, 20, false, Pause);   // 오른쪽에 두면 적이 셋 이상일 때 예고를 가린다
            over = Ui.Node(screen, "알림판", 0, 0, 1920, 1080);
            if (Screen == "전투" && !opening) Guide();
        }

        /// 단축키: Esc 는 중단 메뉴를 열고 닫고, Space 는 차례를 끝낸다
        public void Keys(bool esc, bool space, bool enter)
        {
            if (Screen == "이야기" && (space || enter)) { var on = root.Find("이야기/다음"); if (on != null) on.GetComponent<Button>().onClick.Invoke(); return; }
            var help = screen == null ? null : screen.Find("도움말"); if (help != null) { if (esc) Drop((RectTransform)help); return; }
            if (esc && Screen != "이야기" && screen != null && screen.Find("메뉴 홈") != null && screen.Find("길잡이") == null) { Home(); return; }   // 전투 밖에서는 홈으로
            if (Screen == "전환" && space) { pass = true; return; }
            if (Screen != "전투" || b == null || Busy) return;
            if (esc) Pause();
            else if (space && b.Phase == Phase.Act && screen.Find("중단") == null && screen.Find("길잡이") == null) StartCoroutine(End());
        }

        void Pause()
        {
            if (Busy) return;
            var open = screen.Find("중단"); if (open != null) { Destroy(open.gameObject); return; }   // Esc 를 다시 누르면 닫힌다
            var veil = Ui.Box(screen, "중단", 0, 0, 1920, 1080, new Color(.02f, .02f, .07f, .82f), false); veil.raycastTarget = true; var t = veil.transform;
            Ui.Serif(t, "잠시 멈춤", 0, 250, 1920, 90, 64, Ui.White, TextAnchor.MiddleCenter);
            Ui.Label(t, "나가면 이번 전투는 사라지고 간식은 돌려받습니다.", 0, 350, 1920, 44, 25, Ui.Dim, TextAnchor.MiddleCenter);
            Ui.TextButton(t, "계속하기", 760, 450, 400, 96, 36, true, () => Destroy(veil.gameObject));
            Ui.TextButton(t, "다시 하기", 760, 576, 400, 84, 30, false, () => { WriteLog("중단"); GiveBack(); StartCoroutine(Begin()); });
            Ui.TextButton(t, "홈으로 나가기", 760, 686, 400, 84, 30, false, () => { WriteLog("중단"); GiveBack(); stage = null; Home(); });
            Ui.TextButton(t, "게임 방법", 760, 796, 400, 84, 30, false, Help); Sound.Buttons(t, 760, 906, 192, 72, 208, 0);
        }
        void GiveBack() { if (ate != "") { p.Refund(ate); ate = ""; Save(); } }

        void DrawTop(BattleEngine after)
        {
            Ui.Bold(screen, stage.Id + "  " + stage.Name, 40, 22, 600, 40, 28, Ui.White);
            Ui.Bold(screen, "<size=44>" + b.Round + "</size>  라운드" + (b.Rule("roundLimit") < data.Rules["roundLimit"] ? " / " + b.Rule("roundLimit") : "") + (stage.Waves.Length > 1 ? "     적 무리 " + (b.Wave + 1) + " / " + stage.Waves.Length : ""), 40, 58, 460, 60, 24, Ui.Gold);
            if (stage.Twist != null) Ui.Shade(Ui.Label(screen, stage.Twist.Name + "  " + stage.Twist.Desc, 40, 116, 700, 32, 20, Ui.White));

            // 경계 줄다리기
            Ui.Node(screen, "경계칸", 620, 16, 744, 84);   // 길잡이가 비출 자리
            const float cx = 960, y = 44; float half = 230, m = b.Rule("maxEdge"), at = cx + b.Edge / m * half;
            Ui.Ribbon(screen, "서울 쪽", cx - half, y, at - cx + half, 14, 0, new Color32(255, 214, 140, 255), new Color32(255, 240, 205, 255));
            Ui.Ribbon(screen, "그림자 쪽", at, y, cx + half - at, 14, 0, new Color32(96, 78, 190, 255), new Color32(36, 26, 84, 255));
            for (int i = 0; i <= 4; i++) Ui.Box(screen, "눈금", cx - half + i * half / 2 - 1, y - 3, 2, 20, new Color(1, 1, 1, .5f), false);
            Ui.Picture(screen, "bond", at - 26, y - 19, 52, 52).color = Ui.White;
            Ui.Bold(screen, "서울", cx - half - 110, y - 16, 96, 40, 28, Ui.Gold, TextAnchor.UpperRight);
            Ui.Bold(screen, "그림자", cx + half + 16, y - 16, 120, 40, 28, new Color32(176, 158, 255, 255));
            if (b.Edge != 0) Ui.Shade(Ui.Label(screen, "우리가 받는 피해 " + (b.Edge > 0 ? "-" : "+") + Mathf.RoundToInt(Mathf.Abs(b.Edge) * b.Rule("edgeDamage") * 100) + "%", cx - 200, y + 24, 400, 30, 21, b.Edge > 0 ? Ui.Green : Ui.Red, TextAnchor.UpperCenter));

            if (b.Phase == Phase.Promise && b.BrokenWhy != null)   // 왜 못 지켰는지 다음 약속을 고를 때까지 남긴다
            {
                Ui.Ribbon(screen, "지난 약속 띠", 1340, 14, 580, 84, 40, Clear0, new Color32(110, 28, 44, 235));
                Ui.Bold(screen, b.BrokenName + "  실패", 1330, 16, 566, 40, 25, Ui.White, TextAnchor.UpperRight);
                Ui.Shade(Ui.Label(screen, b.BrokenWhy, 1330, 55, 566, 34, 23, Ui.Red, TextAnchor.UpperRight, true));
            }
            if (b.Phase != Phase.Act) return;
            if (b.Promise == null) { Ui.Bold(screen, "이번 라운드는 약속 없음", 1380, 26, 500, 40, 26, Ui.Dim, TextAnchor.UpperRight); return; }
            bool kept = after.Events.Any(x => x.Type == "kept");
            Ui.Ribbon(screen, "약속 띠", 1340, 14, 580, 108, 40, Clear0, kept ? new Color32(122, 90, 30, 235) : new Color32(110, 28, 44, 235));
            Ui.Face(screen, b.Promise.Speaker, 1826, 30, 74);
            Ui.Bold(screen, b.PromiseName(b.Promise), 1330, 16, 476, 40, 27, Ui.White, TextAnchor.UpperRight);
            Ui.Shade(Ui.Label(screen, b.Promise.Id == "damage" ? Sum() : b.Promise.How, 1300, 53, 506, 32, 20, Ui.White, TextAnchor.UpperRight));
            Ui.Shade(Ui.Label(screen, kept ? "지금 끝내면 성공" : "지금 끝내면 실패" + (after.BrokenWhy == null ? "" : ": " + after.BrokenWhy), 1330, 83, 476, 32, 21, kept ? Ui.Gold : Ui.Red, TextAnchor.UpperRight, true));
        }

        /// 피해 합계 약속은 게임이 더해 준다. 기술을 고르면 그 기술까지 쓴 합계도 보여 준다
        string Sum()
        {
            string now = "지금까지 " + b.DamageDealt + " / " + b.Goal(b.Promise);
            if (skill == null || !skill.Target.StartsWith("foe") || !b.CanUse(actor, skill)) return now;
            var each = b.Targets(actor, skill).Select(t => { var c = b.Clone(); c.Act(c.Party[b.Party.IndexOf(actor)], skill, t == null ? null : c.Foes[b.Foes.IndexOf(t)]); return c.DamageDealt; }).ToList();
            int best = each.Max(); return now + "     " + Ui.Hex(best >= b.Goal(b.Promise) ? Ui.Gold : Ui.Blue, "이 기술까지 쓰면 " + (each.Min() < best ? "최대 " : "") + best);
        }

        void Health(Unit u, View v, RectTransform r, float x, float y, float w, float h, int lossTo, Color c)
        {
            Ui.Ribbon(r, "체력 바탕", x - 3, y - 3, w + 6, h + 6, 4, new Color(0, 0, 0, .85f), new Color(0, 0, 0, .85f));
            if (lossTo < u.Hp) Ui.Ribbon(r, "잃을 체력", x, y, w * u.Hp / u.Def.Hp, h, 4, Ui.Red, Ui.Red);
            v.Bar = Ui.Ribbon(r, "체력", x, y, w * Mathf.Min(u.Hp, lossTo) / u.Def.Hp, h, 4, Color.Lerp(c, Color.black, .15f), Color.Lerp(c, Color.black, .4f)); v.Width = w;
            v.Hp = Ui.Bold(r, HpText(u.Hp), x, y, w, h, 20, Ui.White, TextAnchor.MiddleCenter); v.Hp.horizontalOverflow = HorizontalWrapMode.Overflow;
        }
        static string HpText(int hp) { return hp.ToString(); }

        void SetHp(Unit u, int hp)
        {
            var v = views[u];
            v.Bar.rectTransform.sizeDelta = new Vector2(v.Width * hp / u.Def.Hp, v.Bar.rectTransform.sizeDelta.y); v.Hp.text = HpText(hp);
        }

        const float Slot = 238;
        static readonly int[] Line = { 2, 3, 0, 1 };   // 세라핀, 카이엔, 노엘, 이리스가 왼쪽에서 몇 번째에 서는지. 명패도 같은 순서로 바로 아래에 둔다
        static readonly Vector2[] Stand = Line.Select((at, i) => new Vector2(16 + at * Slot + Slot / 2, i % 2 == 0 ? 822 : 878)).ToArray();

        /// 발밑 기준으로 전신을 세운다.
        View Figure(Unit u, RectTransform root, string art, Vector2 feet, float h)
        {
            var shade = Ui.Picture(root, "glow", feet.x - h * .33f, feet.y - 34, h * .66f, 56); shade.color = Color.black; Ui.Picture(shade.transform, "glow", h * .1f, 12, h * .46f, 32).color = Color.black;   // 발이 닿는 곳은 더 진하게
            var a = Ui.Picture(root, art, feet.x - 400, feet.y - h, 800, h, 0, true); var t = a.rectTransform;
            t.anchoredPosition += new Vector2(t.sizeDelta.x / 2, -t.sizeDelta.y); t.pivot = new Vector2(.5f, 0);
            var m = Ui.Picture(root, art, 0, 0, t.sizeDelta.x, t.sizeDelta.y * .4f); m.uvRect = new Rect(0, .4f, 1, -.4f); m.color = new Color(.75f, .8f, 1, .34f); m.gameObject.AddComponent<Reflect>();
            m.rectTransform.pivot = new Vector2(.5f, 1); m.transform.SetSiblingIndex(shade.transform.GetSiblingIndex());
            return views[u] = new View { Mirror = m, Art = a, Base = t.anchoredPosition, Feet = feet, Center = feet + Vector2.down * h * .5f, H = h, Hit = feet, Alive = u.Alive, Root = root, Shade = shade.rectTransform, Id = art };
        }

        void DrawAlly(Unit u, Vector2 feet)
        {
            bool front = actor == u, idle = b.Phase == Phase.Act && (u.Acted || !u.Alive); Color c = Ui.Star(u.Def.Star);
            var root = Ui.Node(field, u.Def.Name, 0, 0, 1920, 1080);
            if (front) { Ui.Picture(root, "glow", feet.x - 230, feet.y - 60, 460, 120).color = c; }
            var v = Figure(u, root, "sd_" + u.Def.Id, feet, 420); v.H = 350; v.Center = feet + Vector2.down * 165;   // 판 높이 420 가운데 몸은 350쯤
            v.Art.color = !u.Alive ? new Color(.2f, .2f, .28f, .85f) : idle ? new Color(.6f, .6f, .68f) : Color.white; if (!u.Alive) v.Tilt = 80;
        }

        void DrawPlate(Unit u, Unit then, int i)
        {
            float x = 16 + Line[i] * Slot; var v = views[u]; Color c = Ui.Star(u.Def.Star);
            bool acting = b.Phase == Phase.Act, target = skill != null && skill.Target == "ally" && b.Targets(actor, skill).Contains(u);
            var r = Ui.Node(screen, "명패", x, 948, Slot, 130);
            Ui.Ribbon(r, "명패 바탕", 8, 18, Slot - 4, 104, 26, Ui.A(Color.Lerp(c, Color.black, .72f), .95f), new Color(.02f, .02f, .07f, .82f));
            Ui.Ribbon(r, "명패 선", 34, 16, Slot - 30, 3, 0, c, Ui.A(c, 0));
            Ui.Picture(r, "mark_" + u.Def.Id, 0, 26, 66, 66);
            Ui.Bold(r, u.Def.Name, 74, 19, 150, 36, 26, Ui.White);
            Health(u, v, r, 72, 58, 156, 25, then.Hp, c);
            int loss = u.Hp - then.Hp;
            if (!u.Alive) Ui.Shade(Ui.Label(r, "쓰러짐", 72, 86, 170, 30, 21, Ui.Red, TextAnchor.UpperLeft, true));
            else if (loss > 0) Ui.Shade(Ui.Label(r, (then.Alive ? "예상 피해 " : "쓰러질 위험 ") + loss, 72, 86, 156, 30, 20, Ui.Red, TextAnchor.UpperRight, true));
            bool kai = u.Def.Id == "kaien";
            if (kai && u.Alive && (b.Oath > 0 || b.Events.Any(e => e.Text == "guard"))) { int goal = b.OathGoal(u), on = Mathf.Min(5, b.Oath * 5 / goal); Ui.Shade(Ui.Label(r, "맹세 " + new string('■', on) + new string('□', 5 - on), 74, -16, 200, 30, 20, Ui.Gold, TextAnchor.UpperLeft, true)); }
            if (u.Alive && u.Watched) Ui.Shade(Ui.Label(r, "◎ 감시 표식", 74, kai ? -46 : -16, 180, 30, 20, Ui.Red, TextAnchor.UpperLeft, true));
            if (u.Alive && u.GuardedBy != null) { Ui.Picture(r, "mark_kaien", 146, 22, 28, 28); Ui.Shade(Ui.Label(r, "보호", 178, 22, 60, 30, 20, Ui.Blue, TextAnchor.UpperLeft, true)); }

            if (target)
            {
                var pick = Ui.Node(screen, "고를 수 있음", 0, 0, 1920, 1080); quiet.Add(pick.gameObject.AddComponent<CanvasGroup>());
                Ui.Ribbon(pick, "선", x + 6, 1072, Slot - 24, 6, 4, Ui.Green, Ui.Green); Ui.Bold(pick, "▼", v.Feet.x - 100, v.Feet.y - v.H - 52, 200, 44, 40, Ui.Green, TextAnchor.UpperCenter);
            }
            System.Action act = () =>
            {
                if (Busy) return;
                if (target) { StartCoroutine(Do(u)); return; }
                if (!acting || !u.Alive || u.Acted) return;
                actor = u; skill = null; Draw();
            };
            bool can = target || (acting && u.Alive && !u.Acted);
            if (can && !target) Ui.Ribbon(r, "선", 8, 120, Slot - 30, 3, 0, actor == u ? Ui.Gold : c, Ui.A(actor == u ? Ui.Gold : c, .1f));   // 바꿔 고를 수 있는 사람만 아래에도 선이 있다
            foreach (var spot in new[] { Ui.Click(Ui.Box(screen, "누르는 곳", v.Feet.x - 90, v.Feet.y - v.H, 180, v.H, Clear0, false), "아군 " + u.Def.Id, act, can), Ui.Click(Ui.Box(screen, "누르는 곳", x, 950, Slot - 4, 120, Clear0, false), "명패 " + u.Def.Id, act, can) }) Halo(spot, v);
        }

        /// 고를 수 있는 사람에게 커서를 올리면 발밑이 밝아진다
        void Halo(Button spot, View v) { var g = Ui.Picture(v.Root, "glow", v.Feet.x - 210, v.Feet.y - 62, 420, 124); g.uvRect = new Rect(0, 0, 1, 1); g.color = Ui.Gold; g.transform.SetAsFirstSibling(); spot.GetComponent<Feel>().Light(g); }

        void DrawFoe(Unit f, BattleEngine after, Vector2 feet)
        {
            int index = b.Foes.IndexOf(f); bool boss = f.Def.Id == "boss";
            float w = boss ? 360 : 256, x = feet.x - w / 2, h = f.Def.Id == "shard" ? 270 : boss ? 520 : 400;
            var root = Ui.Node(field, f.Def.Name, 0, 0, 1920, 1080);
            bool target = skill != null && skill.Target == "foe", hit = target || (skill != null && skill.Target == "foes");
            Ui.Picture(root, "glow", feet.x - w * .55f, feet.y - 42, w * 1.1f, 84).color = hit ? Ui.Gold : Clear0;
            var v = Figure(f, root, f.Def.Id, feet, h);
            if (f.Broken) { v.Art.color = new Color(.62f, .62f, .8f, .85f); v.Tilt = -7; }
            var r = Ui.Node(root, "발밑", x, feet.y - 484, w, 560);
            Ui.Node(r, "약점칸", 12, 466, w - 20, 92);   // 길잡이가 비출 자리
            var pad = Ui.Box(root, "적", x, feet.y - h, w, h + 60, Clear0, false);
            var say = Ui.Node(root, "예고칸", x, feet.y - h - 106, w, 110); quiet.Add(say.gameObject.AddComponent<CanvasGroup>());

            // 예고: 노리는 사람의 얼굴과 피해. 이름은 작게
            if (f.Broken) { for (int i = 0; i < 4; i++) v.Stars.Add(Light("fx_flare", Vector2.zero, 74, 74, Pale, 0, root)); Ui.Bold(say, "그로기 · 공격 못 함", 0, 34, w, 40, 23, Ui.Gold, TextAnchor.UpperCenter); }   // 머리 위를 도는 별
            else
            {
                var hits = after.Events.Where(e => e.Type == "hit" && e.Src == after.Foes[index]).ToList();
                bool all = f.IntentTarget == null; int dmg = hits.Count == 0 ? 0 : hits.Max(e => e.Amount);
                var who = hits.Count > 0 ? hits[0].Dst.Def : all ? null : f.IntentTarget.Def;   // 카이엔이 막아서면 맞는 사람이 바뀐다
                bool heavy = f.Intent.Power >= 1.6f; Color c = heavy ? new Color32(190, 30, 50, 255) : new Color32(70, 22, 48, 255);
                Ui.Ribbon(say, "예고", w / 2 - 85, 12, 190, 58, 22, Ui.A(c, .92f), Ui.A(c, .25f));
                if (all) Ui.Bold(say, "모두", w / 2 - 98, 24, 80, 40, 27, Ui.White, TextAnchor.UpperCenter); else Ui.Face(say, who.Id, w / 2 - 92, 10, 62);
                Ui.Number(say, dmg.ToString(), w / 2 + 38, 41, heavy ? 84 : 72, heavy ? "gold" : "white");
                Ui.Shade(Ui.Label(say, f.Intent.Name, 0, 73, w, 30, 21, heavy ? Ui.Gold : Ui.White, TextAnchor.UpperCenter));
            }

            // 발밑: 약점, 이름, 체력, 강인도
            for (int i = 0; i < f.Def.Weak.Length; i++) Ui.Picture(r, "mark_" + StarOwner[f.Def.Weak[i]], w - 22 - (f.Def.Weak.Length - i) * 40, 471, 40, 40);
            Ui.Bold(r, f.Def.Name, 20, 478, w, 32, 23, Ui.White);
            Health(f, v, r, 20, 512, w - 44, 25, f.Hp, new Color32(224, 60, 84, 255));
            float step = (w - 44) / f.MaxTough;
            for (int i = 0; i < f.MaxTough; i++) Ui.Ribbon(r, "강인도", 20 + i * step, 543, step - 3, 11, 4, i < f.Tough ? Ui.White : new Color(0, 0, 0, .6f), i < f.Tough ? Ui.White : new Color(0, 0, 0, .6f));
            string mark = (f.MarkValue > 1 ? "받는 피해 증가  " : "") + (f.Weaken < 1 ? "공격 약해짐" : "");
            if (f.Def.Armor < 1 && !f.Broken) Ui.Shade(Ui.Label(r, "갑옷 · 받는 피해 절반", 20, 450, w, 28, 19, Ui.Gold, TextAnchor.UpperLeft, true));   // 이름 위. 아래에 두면 약속 창에 가린다
            if (mark != "") Ui.Shade(Ui.Label(r, mark, 20, 556, w, 28, 19, Ui.Green, TextAnchor.UpperLeft, true));

            if (hit)
            {   // 이 기술을 쓰면 얼마나 들어가는지 미리 보여 준다
                var pre = Ui.Node(root, "예상", x, feet.y - h / 2 - 290, w, 560); quiet.Add(pre.gameObject.AddComponent<CanvasGroup>());
                var c = b.Clone();
                c.Act(c.Party[b.Party.IndexOf(actor)], skill, target ? c.Foes[index] : null);
                var g = c.Foes[index];
                Ui.Number(pre, (f.Hp - g.Hp).ToString(), w / 2, 290, 116, "gold");
                if (!g.Alive || (g.Broken && !f.Broken)) Ui.Word(pre, g.Alive ? "broken" : "down", w / 2, 352, 66);
            }
            if (boss)
            {
                Ui.Bold(screen, "남은 거리  " + f.Steps, 40, 122, 200, 40, 25, f.Steps <= 5 ? Ui.Red : Ui.White);
                for (int i = 0; i < 10; i++) Ui.Picture(screen, "gem", 220 + i * 26, 124, 26, 32).color = i < f.Steps ? new Color32(150, 190, 255, 255) : new Color32(120, 24, 44, 255);
            }
            Halo(Ui.Click(pad, "적 " + index, () => { if (!Busy && target) StartCoroutine(Do(f)); }, target), v);
        }

        void Stock()
        {
            int mana = (int)b.Rule("maxMana"), bond = (int)b.Rule("maxBond");
            Ui.Node(screen, "마력칸", 1524, 884, 376, 74);   // 길잡이가 비출 자리
            Ui.Bold(screen, "마력 " + b.Mana + " / " + mana, 1536, 886, 200, 34, 24, Ui.White); Ui.Label(screen, "기술에 사용", 1672, 890, 240, 30, 19, Ui.Dim);
            for (int i = 0; i < mana; i++) Ui.Picture(screen, "gem", 1532 + i * 32, 920, 34, 42).color = i < b.Mana ? new Color32(110, 176, 255, 255) : new Color(.14f, .16f, .3f, 1);
            Ui.Bold(screen, "유대 " + b.Bond + " / " + bond, 1536, 968, 200, 34, 24, Ui.White); Ui.Label(screen, "합동기에 사용", 1672, 972, 240, 30, 19, Ui.Dim);
            for (int i = 0; i < bond; i++) Ui.Picture(screen, "bond", 1530 + i * 42, 1006, 46, 46).color = i < b.Bond ? Ui.Gold : new Color(.14f, .16f, .3f, 1);
        }

        void DrawPromises()
        {
            const float X = 990, W = 914;
            Ui.Ribbon(screen, "약속 바탕", X - 10, 796, 940, 284, 0, new Color(.02f, .025f, .08f, .94f), new Color(.02f, .025f, .08f, .94f));
            Ui.Bold(screen, "지킬 약속을 고르세요", X + 4, 800, 500, 38, 25, Ui.Gold);
            Ui.Shade(Ui.Label(screen, "실패하면 모두 체력 -" + Mathf.RoundToInt(b.Rule("backlash") * 100) + "%", X + W - 420, 805, 412, 32, 20, Ui.Red, TextAnchor.UpperRight, true));
            for (int i = 0; i < b.Offers.Count; i++)
            {
                var p = b.Offers[i]; Color c = Ui.Star(data.Units[p.Speaker].Star);
                var g = Ui.Ribbon(screen, "약속", X, 840 + i * 64, W, 60, 0, Ui.A(Color.Lerp(c, Color.black, .62f), 1), new Color(.06f, .07f, .18f, 1)); var t = g.transform;
                Ui.Raise(t, W, 60, false); Ui.Picture(t, "face_" + p.Speaker, 8, 3, 54, 54);
                Ui.Bold(t, b.PromiseName(p), 74, -4, 300, 34, 24, Ui.White); Ui.Label(t, p.How, 75, 25, 600, 28, 20, Ui.A(Ui.White, .92f));
                Ui.Picture(t, "gem", 690, 15, 24, 30).color = new Color32(110, 176, 255, 255); Ui.Bold(t, "마력 +" + p.Mana, 718, 14, 90, 30, 22, Ui.White);
                Ui.Picture(t, "bond", 802, 15, 30, 30).color = Ui.Gold; Ui.Bold(t, "유대 +1", 833, 14, 80, 30, 22, Ui.White);
                Ui.Click(g, "약속 " + p.Id, () => Choose(p));
            }
            var n = Ui.Ribbon(screen, "약속 안 함", X, 1034, 600, 40, 0, Card0, Card1); Ui.Raise(n.transform, 600, 40, false);
            Ui.Bold(n.transform, "약속하지 않기   <size=18>그림자가 한 칸 다가옵니다</size>", 0, 0, 600, 35, 21, Ui.White, TextAnchor.MiddleCenter);
            Ui.Click(n, "약속 안 함", () => Choose(null));
            Ui.Bold(screen, "지금  마력 " + b.Mana + "   유대 " + b.Bond, X + 620, 1036, W - 628, 38, 22, Ui.White, TextAnchor.MiddleRight);
        }

        void Choose(PromiseDef p) { if (Busy) return; b.ChoosePromise(p); NextActor(); Draw(); }
        void NextActor() { skill = null; actor = b.Party.FirstOrDefault(u => u.Alive && !u.Acted); }

        void DrawSkills()
        {
            Stock();
            Ui.Node(screen, "기술 칸", 996, 900, 504, 160);   // 길잡이가 비출 자리
            var list = actor == null ? new List<SkillDef>() : b.Skills.Values.Where(s => s.Owner == actor.Def.Id).ToList();
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i]; bool can = b.CanUse(actor, s), on = s == skill, joint = s.Bond > 0; float size = on ? 128 : 112, cx = 1062 + i * 122, cy = 956;
                if (on || (joint && can)) Ui.Picture(screen, "glow", cx - 110, cy - 110, 220, 220).color = Ui.A(on ? Ui.Gold : Ui.Star(actor.Def.Star), .9f);
                var g = Ui.Picture(screen, "skill_" + s.Id, cx - size / 2, cy - size / 2, size, size);
                Ui.Bold(screen, s.Name, cx - 70, cy + 66, 140, 34, 19, can ? on ? Ui.Gold : Ui.White : Ui.Dim, TextAnchor.UpperCenter);
                if (joint) for (int k = 0; k < s.Bond; k++) Ui.Picture(screen, "bond", cx - 45 + k * 30, cy + 34, 32, 32).color = k < b.Bond ? Ui.Gold : new Color(.3f, .28f, .3f, 1);
                else for (int k = 0; k < s.Cost; k++) Ui.Picture(screen, "gem", cx - s.Cost * 11 + k * 22, cy + 34, 24, 31).color = k < b.Mana ? new Color32(110, 176, 255, 255) : new Color32(150, 40, 60, 255);
                Ui.Click(g, "기술 " + s.Id, () =>
                {
                    if (Busy) return;
                    if (on && s.Target != "foe" && s.Target != "ally") { StartCoroutine(Do(null)); return; }
                    skill = on ? null : s; Draw();
                }, can);
                Ui.Hover(g, () => Describe(s), () => Describe(skill));
            }
            Describe(skill);
            Ui.TextButton(screen, "차례 끝내기", 1690, 1008, 206, 60, 24, false, () => { if (!Busy) StartCoroutine(End()); }).name = "우리 차례 끝내기";
        }

        /// 기술 설명은 고르거나 마우스를 올렸을 때만 나온다.
        void Describe(SkillDef s)
        {
            if (tip == null) return;
            foreach (Transform t in tip) Destroy(t.gameObject);
            if (s == null)
            {
                Ui.Bold(tip, actor == null ? "모두 움직였습니다" : actor.Def.Name + "의 차례. 기술을 고르세요", 1010, 838, 640, 40, 24, actor == null ? Ui.White : Ui.Star(actor.Def.Star));
                return;
            }
            string need = s.Bond > b.Bond ? "유대가 부족합니다" : s.Cost > b.Mana ? "마력이 부족합니다" : !b.CanUse(actor, s) ? s.Partner == "" ? "쓸 수 있는 대상이 없습니다" : b.Party.First(u => u.Def.Id == s.Partner).Alive ? "함께 쓸 사람이 이미 움직였습니다" : "함께 쓸 사람이 쓰러졌습니다" : s != skill ? "" : s.Target == "foe" ? "공격할 적을 누르세요" : s.Target == "ally" ? "대상이 될 동료를 누르세요" : "한 번 더 누르면 씁니다";
            string with = s.Partner == "" || !b.CanUse(actor, s) ? "" : s.Partner == "kaien" ? "   카이엔이 이번에는 못 막음" : "   " + data.Units[s.Partner].Name + "의 차례도 함께 씀";   // 합동기는 두 사람의 차례를 쓴다
            string cost = s.Bond > 0 ? "유대 " + s.Bond : s.Cost > 0 ? "마력 " + s.Cost : "마력 없이 사용";
            Ui.Ribbon(tip, "설명 띠", 984, 794, 916, 82, 0, new Color(.02f, .025f, .08f, .96f), new Color(.02f, .025f, .08f, .9f));
            Ui.Bold(tip, s.Name + "   <size=20>" + Ui.Hex(Ui.Blue, cost) + Ui.Hex(Ui.Red, with) + "</size>", 1004, 797, 680, 38, 26, Ui.Gold);
            Ui.Label(tip, s.Desc + (s.Break > 0 ? ". 강인도 -" + s.Break : ""), 1004, 836, 880, 34, 21, Ui.White);
            Ui.Bold(tip, need, 1470, 800, 414, 34, 21, b.CanUse(actor, s) ? Ui.Green : Ui.Red, TextAnchor.UpperRight);
        }

        IEnumerator Do(Unit target)
        {
            Busy = true;
            int from = b.Events.Count;
            b.Act(actor, skill, target);
            yield return Play(from);
            NextActor();
            if (b.Phase == Phase.Won) yield return Finish(); else { Draw(); if (b.Party.All(u => !u.Alive || u.Acted)) { yield return Wait(.5f); yield return End(); } }   // 네 사람이 모두 행동했으면 고를 것이 없으니 바로 적의 차례
            Busy = false;
        }

        IEnumerator End()
        {
            Busy = true; actor = null; skill = null; foreach (var u in b.Party) if (u.Alive) views[u].Art.color = Color.white;
            int from = b.Events.Count, edge = b.Edge;
            var force = b.Foes.FirstOrDefault(f => f.Alive && !f.Broken && f.Intent.Id == "b_force");
            bool guarded = force != null && force.IntentTarget.GuardedBy != null;
            b.EndTurn();
            yield return Play(from);
            if (b.Edge != edge)
            {
                for (float t = 0; t < 1; t += Time.deltaTime * 1.6f * speed)
                {
                    edgeShown = Mathf.Lerp(edge, b.Edge, Mathf.SmoothStep(0, 1, t));
                    seoul.sizeDelta = new Vector2(BorderX(edgeShown), 1080); crack.anchoredPosition = new Vector2(BorderX(edgeShown) - 120, 0);
                    yield return null;
                }
                edgeShown = b.Edge;
            }
            if (b.Phase == Phase.Lost) { yield return Finish(); Busy = false; yield break; }
            Draw();
            if (guarded) yield return Tell("guarded", true);
            if (b.Foes.Any(f => f.Alive && f.Intent.Id == "e_heavy")) yield return Tell("heavy", true);
            if (b.Edge == -(int)b.Rule("maxEdge")) yield return Tell("edgeAstera", true);
            if (b.Foes.Any(f => f.Summoned)) yield return Tell("summon", true);
            var boss = b.Foes.FirstOrDefault(f => f.Alive && f.Def.Id == "boss");
            if (boss != null && boss.Steps == 5) yield return Tell("steps5", true);
            if (boss != null && boss.Intent.Id == "b_force") yield return Tell("steps0", true);
            yield return Tell("round" + b.Round, true);
            Busy = false;
        }
    }
}

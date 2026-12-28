using System.Collections;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Astera.Battle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Astera.UI
{
    /// 제목 → 홈(성장, 상점) → 이야기 → 전투 → 이야기 → 다음 날 홈. 규칙은 BattleEngine 에만 있고 여기서는 보여 주기만 한다.
    /// 이 파일은 화면 흐름과 이야기, BattleScreen.cs 는 전투 화면, DayScreens.cs 는 낮 화면이다.
    public partial class GameUI : MonoBehaviour
    {
        [Tooltip("연출 빠르기. 2로 바꾸면 두 배 빠르다.")] public float speed = 1;
        [Tooltip("0이면 매번 다른 전투. 숫자를 넣으면 항상 같은 전투가 나온다.")] public int seed = 0;


        bool fast;   // 전투를 두 배 빠르게. 기기에 남는다
        string FastText { get { return fast ? "빠르기 2배" : "빠르기 1배"; } }
        void Fast() { fast = !fast; speed *= fast ? 2 : .5f; if (!Application.isBatchMode) { PlayerPrefs.SetInt("fast", fast ? 1 : 0); PlayerPrefs.Save(); } screen.Find("빠르기").GetComponentInChildren<Text>().text = FastText; }

        BattleData data;
        BattleEngine b;
        StageDef stage;
        RectTransform root, screen;
        readonly HashSet<string> told = new HashSet<string>();
        Progress p; bool first; string ate = "";   // first: 이 밤에 처음 나왔을 때만 앞뒤 이야기를 한다
        [System.NonSerialized] public bool Keep = true; [System.NonSerialized] public string SaveKey = "progress";   // 자동 점검은 저장하지 않는다

        public bool Busy { get; private set; }
        public string Screen { get; private set; }
        public BattleEngine Battle { get { return b; } }
        public Progress Progress { get { return p; } }

        void Start()
        {
            data = BattleData.Load(n => Resources.Load<TextAsset>("tables/" + n).text);
            var canvas = new GameObject("화면", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var s = canvas.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            new GameObject("입력", typeof(EventSystem), typeof(StandaloneInputModule));
            root = Ui.Node(canvas.transform, "1920x1080", 0, 0, 1920, 1080);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f); root.anchoredPosition = Vector2.zero;
            root.gameObject.AddComponent<RectMask2D>();
            if (PlayerPrefs.GetInt("fast", 0) == 1) { fast = true; speed *= 2; }
            Feel.Locked = () => Busy && Screen == "전투";
            Title();
        }

        void Clear(string name)
        {
            Screen = name; views.Clear(); dust.Clear(); field = seoul = crack = null;
            if (screen != null) { screen.gameObject.SetActive(false); Destroy(screen.gameObject); }
            screen = Ui.Node(root, name, 0, 0, 1920, 1080);
        }

        void Veil(float r, float g, float bl, float a) { Ui.Box(screen, "어둡게", 0, 0, 1920, 1080, new Color(r, g, bl, a), false); }

        // ───────── 제목 ─────────
        void Title(bool sure)
        {
            Clear("제목"); stage = null; who = ""; Sound.Music("home");
            Ui.Picture(screen, "title", 0, 0, 1920, 1080, .15f);
            Veil(.02f, .02f, .08f, .12f); Ui.Shade(screen, 480, 600, new Color(.02f, .02f, .08f, 0), new Color(.02f, .02f, .08f, .95f));
            Ui.Picture(screen, "logo", 54, 640, 900, 360);   // Sim/make_logo.py
            bool saved = Keep && PlayerPrefs.HasKey(SaveKey);
            if (saved) { p = JsonUtility.FromJson<Progress>(PlayerPrefs.GetString(SaveKey)); p.Data = data; }
            if (saved && p.Nights > 0 && !PlayerPrefs.HasKey(GuideKey)) GuideDone();   // 길잡이가 생기기 전부터 하던 기기
            Ui.TextButton(screen, "게임 방법", 1690, 40, 190, 60, 24, false, Help);
            Ui.TextButton(screen, "게임 종료", 1690, 112, 190, 60, 24, false, Application.Quit); Sound.Buttons(screen, 1690, 184, 190, 60, 0, 72);   // 전체 화면이라 닫기 단추가 없다
            float y = 720;
            if (saved) { Ui.TextButton(screen, "이어하기", 1280, y, 460, 100, 40, true, Home); Ui.Label(screen, p.Day + "일째, 이긴 전투 " + p.Cleared.Count + " / " + data.Stages.Count, 1280, y + 108, 460, 34, 22, Ui.Dim, TextAnchor.UpperCenter); y += 170; }
            Ui.TextButton(screen, saved && !sure ? "처음부터" : sure ? "정말 처음부터" : "시작하기", 1280, y, 460, saved ? 76 : 100, saved ? 28 : 40, !saved, () => { if (saved && !sure) { Title(true); return; } p = Progress.New(data); p.Seed = Random.Range(1, 1000000); Home(); });
            if (sure) Ui.Label(screen, "지금까지 한 기록이 모두 지워집니다.", 1280, y + 84, 460, 34, 21, Ui.Red, TextAnchor.UpperCenter);
        }
        public void Title() { Title(false); }
        void Save() { if (Keep) { PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(p)); PlayerPrefs.Save(); } }

        // ───────── 이야기 ─────────
        IEnumerator Tell(string when, bool inBattle)
        {
            var lines = data.Story.Where(l => l.Stage == stage.Id && l.When == when).ToList();
            if (lines.Count == 0 || !first || !told.Add(when)) yield break;
            bool night = stage.Chapter == "3" && when != "after";   // 3장은 잿빛 밤에서 시작해 골목으로 돌아온다
            yield return Talk(lines, inBattle ? null : night ? "astera" : stage.Chapter == "3" ? "seoul2" : "seoul" + stage.Chapter, true, !inBattle && !night, .35f);
        }

        /// art 가 null 이면 지금 화면 위에 어둠만 깐다. figures 는 말하는 사람을 세울지, day 는 평상복인지.
        IEnumerator Talk(List<StoryLine> lines, string art, bool figures, bool day, float dark)
        {
            string back = Screen; Screen = "이야기";
            var layer = Ui.Node(root, "이야기", 0, 0, 1920, 1080);
            if (art != null) Ui.Picture(layer, art, 0, 0, 1920, 1080, .4f);
            var veil = Ui.Box(layer, "다음", 0, 0, 1920, 1080, new Color(.02f, .02f, .07f, art == null ? .55f : dark), false);
            bool next = false, skip = false;
            var all = Ui.Click(veil, "다음", () => next = true); all.transition = Selectable.Transition.None; all.GetComponent<Feel>().grow = 0;
            foreach (var l in lines)
            {
                var page = Ui.Node(layer, "쪽", 0, 0, 1920, 1080);
                bool narr = l.Speaker == "narr";
                if (!narr && figures) Ui.Picture(page, l.Speaker + (day ? "_day" : ""), 610, 130, 700, 950, 0, true);
                Ui.Shade(page, 600, 220, new Color(.015f, .02f, .07f, 0), new Color(.015f, .02f, .07f, .93f)); Ui.Shade(page, 820, 260, new Color(.015f, .02f, .07f, .93f), new Color(.015f, .02f, .07f, .97f));
                if (!narr)
                {
                    Color c = Ui.Star(data.Units[l.Speaker].Star);
                    Ui.Picture(page, "star_" + l.Speaker, 262, 772, 60, 60); Ui.Serif(page, data.Units[l.Speaker].Name, 336, 776, 600, 56, 40, c);
                    Ui.Ribbon(page, "선", 270, 838, 1380, 2, 0, c, Ui.A(c, 0));
                }
                var text = Ui.Label(page, "", 270, narr ? 846 : 860, 1380, 150, 36, narr ? new Color32(206, 212, 232, 255) : Ui.White);
                Ui.Picture(page, "gem", 1640, 980, 24, 32).color = Ui.Gold; Ui.Label(page, "클릭 또는 스페이스", 1130, 982, 500, 32, 21, Ui.Dim, TextAnchor.UpperRight);
                Ui.TextButton(page, "건너뛰기", 1690, 110, 180, 60, 24, false, () => skip = next = true);
                next = false;
                for (float n = 0; n < l.Line.Length && !next; n += Time.deltaTime * 45 * speed) { text.text = l.Line.Substring(0, (int)n); yield return null; }
                text.text = l.Line; next = skip;
                while (!next) yield return null;
                Destroy(page.gameObject);
                if (skip) break;
            }
            Destroy(layer.gameObject);
            Screen = back;
        }

        IEnumerator Begin()
        {
            told.Clear(); actor = null; skill = null; first = !p.Cleared.Contains(stage.Id); Clear("전환"); ate = p.Food;
            b = new BattleEngine(data, stage, (uint)(seed != 0 ? seed : Random.Range(1, 1000000)), p.Depart()); b.StartRecord();   // 간식을 먹은 것은 전투가 끝나야 저장한다. 싸우다 꺼도 잃지 않게
            edgeShown = b.Edge;
            yield return Tell("before", false);
            opening = Busy = true; Draw();
            yield return Card(stage.Id + "  " + stage.Name, "전투 시작", (int)b.Rule("roundLimit") + "라운드 안에 적을 모두 쓰러뜨리면 승리합니다", Ui.Gold);
            opening = Busy = false; hud.alpha = 1; Guide();
        }

        bool opening, pass;   // opening: 전투 시작 장면이 떠 있다. 길잡이는 그 뒤에 나온다
        /// 전투의 시작과 끝을 알리는 장면. 저절로 넘어가고, 클릭이나 스페이스로 바로 넘길 수 있다
        IEnumerator Card(string small, string big, string sub, Color c)
        {
            string back = Screen; Screen = "전환"; hud.alpha = 0; pass = false;
            var veil = Ui.Box(over, "장면 넘기기", 0, 0, 1920, 1080, new Color(.02f, .02f, .07f, .6f), false); var t = veil.transform;
            var all = Ui.Click(veil, "장면 넘기기", () => pass = true); all.transition = Selectable.Transition.None; all.GetComponent<Feel>().grow = 0;
            Ui.Ribbon(t, "띠", 0, 390, 960, 270, 0, Clear0, new Color(.02f, .025f, .08f, .9f)); Ui.Ribbon(t, "띠", 960, 390, 960, 270, 0, new Color(.02f, .025f, .08f, .9f), Clear0);
            foreach (float y in new[] { 390f, 658f }) { Ui.Ribbon(t, "선", 360, y, 600, 2, 0, Ui.A(c, 0), c); Ui.Ribbon(t, "선", 960, y, 600, 2, 0, c, Ui.A(c, 0)); }
            Ui.Label(t, small, 0, 410, 1920, 44, 28, Ui.White, TextAnchor.MiddleCenter);
            Ui.Serif(t, big, 0, 456, 1920, 130, 92, c, TextAnchor.MiddleCenter);
            Ui.Label(t, sub, 0, 596, 1920, 44, 26, Ui.White, TextAnchor.MiddleCenter);
            var group = veil.gameObject.AddComponent<CanvasGroup>(); const float time = 2.2f;
            for (float n = 0; n < time && !pass; n += Time.deltaTime * speed) { group.alpha = Mathf.Clamp01(Mathf.Min(n, time - n) * 4); yield return null; }
            Destroy(veil.gameObject); Screen = back;
        }

        static readonly string session = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        /// 플레이 테스트 기록을 게임 폴더의 "플레이기록"에 남긴다. 자동 점검(창 없는 실행)은 -playlog 를 줄 때만 쓴다
        void WriteLog(string how)
        {
            if (b == null || b.Record == null || (Application.isBatchMode && !System.Environment.GetCommandLineArgs().Contains("-playlog"))) return;
            try
            {
                string dir = Path.Combine(Application.dataPath, "..", "플레이기록"), f = Path.Combine(dir, session + ".tsv"); Directory.CreateDirectory(dir);
                string head = System.DateTime.Now.ToString("HH:mm:ss") + "\t" + p.Day + "\t" + stage.Id + "\t";
                var stars = b.Stars(); var lines = b.Record.Select(x => head + x).ToList();
                lines.Add(head + b.Round + "\t끝\t" + how + "\t" + string.Concat(stars.Select(x => x ? "★" : "☆")) + "\t" + string.Join(" ", p.Members.Select(m => m.Id + m.Level)) + "\t" + (p.Cleared.Contains(stage.Id) ? "다시" : "처음"));
                bool fresh = !File.Exists(f);
                using (var w = new StreamWriter(f, true, new System.Text.UTF8Encoding(true))) { if (fresh) w.WriteLine("시각\t날\t밤\t라운드\t종류\t내용1\t내용2\t내용3\t내용4"); foreach (var l in lines) w.WriteLine(l); }
            }
            catch (System.Exception e) { Debug.LogWarning("플레이 기록을 쓰지 못했습니다: " + e.Message); }   // 기록이 실패해도 게임은 계속한다
            b.Record = null;   // 한 전투는 한 번만 적는다
        }

        IEnumerator Finish()
        {
            bool won = b.Phase == Phase.Won;
            WriteLog(won ? "승리" : "패배");
            int kept = b.Events.Count(e => e.Type == "kept"), gain = p.Return(stage, won, kept, b.Stars()); Save();   // 이야기를 보다 꺼도 이긴 것이 남게 먼저 저장한다
            yield return Card(stage.Id + "  " + stage.Name, "전투 종료", won ? "적을 모두 쓰러뜨렸습니다" : b.Party.Any(u => u.Alive) ? "정해진 라운드가 지났습니다" : "네 사람이 모두 쓰러졌습니다", won ? Ui.Gold : Ui.Red);
            if (won) { yield return Tell("win", true); yield return Tell("after", false); }
            bool end = won && first && stage == data.Stages[data.Stages.Count - 1];
            Clear("결과"); Sound.Music(""); Sound.Play(won ? "win" : "lose", 0);
            Ui.Picture(screen, won ? "seoul" + stage.Chapter : "astera", 0, 0, 1920, 1080, .4f);
            Veil(.02f, .03f, .1f, .62f);
            if (won) { var got = b.Stars(); Ui.Serif(screen, string.Join("  ", got.Select(x => x ? "★" : "☆")), 0, 150, 1920, 80, 60, Ui.Gold, TextAnchor.MiddleCenter); }
            Ui.Serif(screen, end ? "돌아갈 길과 돌아갈 곳" : won ? "승리" : "패배", 0, 230, 1920, 140, end ? 84 : 100, won ? Ui.Gold : Ui.Red, TextAnchor.MiddleCenter);
            string body = end ? p.Nights + "번 싸워 " + p.Day + "일째 아침을 맞았습니다. 지킨 약속은 " + p.Kept + "번, 진 전투는 " + p.Lost + "번입니다." : won ? b.Round + "라운드     지킨 약속 " + kept + "번     남은 사람 " + b.Party.Count(u => u.Alive) + "명" : b.Verdict()[0];
            Ui.Label(screen, body, 0, won ? 390 : 372, 1920, 50, 30, Ui.White, TextAnchor.MiddleCenter);
            if (!won) Ui.Label(screen, b.Verdict()[1], 0, 420, 1920, 40, 25, Ui.Gold, TextAnchor.MiddleCenter);
            Ui.Picture(screen, "aster", 800, 472, 56, 56); Ui.Serif(screen, "아스테르 +" + gain, 876, 474, 400, 56, 38, Ui.Gold);
            Ui.Label(screen, (won ? first ? "첫 승리 보상" : "다시 이긴 보상 (절반)" : "진 전투 보상 (4분의 1)") + (kept > 0 ? ". 지킨 약속마다 +" + data.Rules["keptReward"] : ""), 0, 536, 1920, 36, 22, Ui.Dim, TextAnchor.MiddleCenter);
            var dealt = b.Events.Where(e => e.Type == "hit" && e.Src != null && e.Src.Def.Side == "ally").GroupBy(e => e.Src.Def.Name).Select(x => new { x.Key, Sum = x.Sum(e => e.Amount) }).OrderByDescending(x => x.Sum).FirstOrDefault();
            int blocked = b.Events.Where(e => e.Type == "hit" && e.Text == "guard").Sum(e => e.Amount);
            if (won && dealt != null) Ui.Label(screen, "피해를 가장 많이 준 사람  " + dealt.Key + " " + dealt.Sum + (blocked > 0 ? "      카이엔이 대신 맞은 피해  " + blocked : ""), 0, 584, 1920, 34, 22, Ui.Dim, TextAnchor.MiddleCenter);
            bool more = !won || p.Cleared.Count < data.Stages.Count;   // 홈을 거치지 않고 이어서 싸울 수 있다
            var grow = p.Members.Where(p.CanRaise).OrderBy(m => m.Level).ToList();
            if (grow.Count > 0) Ui.Label(screen, "레벨을 올릴 수 있는 사람   " + string.Join(", ", grow.Select(m => data.Units[m.Id].Name)) + (won || p.Members.Average(m => m.Level) >= stage.Level ? "" : "      이 전투의 권장 레벨 " + stage.Level), 0, won ? 626 : 590, 1920, 36, 24, Ui.Green, TextAnchor.MiddleCenter);
            int count = 1 + (grow.Count > 0 ? 1 : 0) + (more ? 1 : 0); float w = count == 3 ? 400 : 460, x = 960 - (count * w + (count - 1) * 40) / 2;
            if (grow.Count > 0) { Ui.TextButton(screen, "인물 키우기", x, 690, w, 96, 34, !won, () => { stage = null; Sound.Music("home"); Person(grow[0]); }); x += w + 40; }
            Ui.TextButton(screen, "홈으로", x, 690, w, 96, 36, won || grow.Count == 0, () => { stage = null; Home(); }); x += w + 40;
            if (more) Ui.TextButton(screen, won ? "바로 다음 전투" : "바로 다시 도전", x, 690, w, 96, 34, false, () => { if (won) stage = p.Next; StartCoroutine(Begin()); });
        }
    }
}

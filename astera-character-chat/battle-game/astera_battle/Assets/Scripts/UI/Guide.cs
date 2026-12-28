using System.Linq;
using Astera.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace Astera.UI
{
    /// 처음 켠 기기에서만 나오는 길잡이. 문구와 순서는 guide.csv 에 있다. 본 단계는 진행 저장과 따로 기기에 남겨 "처음부터"를 눌러도 다시 나오지 않는다.
    public partial class GameUI
    {
        [System.NonSerialized] public bool Guided = true; [System.NonSerialized] public string GuideKey = "guide";   // 자동 점검은 끄거나 다른 이름으로 쓴다

        bool Met(string when)
        {
            if (when == "첫 낮") return Screen == "낮" && p.Nights == 0;
            if (when == "다음 낮") return Screen == "낮" && p.Nights > 0;
            if (Screen != "전투") return Screen == when;
            if (when == "약속") return b.Phase == Phase.Promise;
            if (when == "라운드 2") return b.Phase == Phase.Promise && b.Round >= 2;
            if (b.Phase != Phase.Act || actor == null) return false;
            if (when == "적 고르기") return skill != null && skill.Target == "foe";
            return when.StartsWith("행동") && skill == null && b.Party.Count(u => u.Acted) >= (when == "행동" ? 0 : int.Parse(when.Substring(3)));
        }

        /// 화면을 다 그린 뒤에 부른다. 지금 알려 줄 것이 있으면 그 자리만 밝게 남긴다.
        void Guide()
        {
            if (!Guided) return;
            var seen = PlayerPrefs.GetString(GuideKey, "").Split(' '); Rect at = new Rect();
            var g = data.Guides.FirstOrDefault(x => !seen.Contains(x.Id) && Met(x.When) && Area(x.Target, out at));
            if (g == null) return;
            if (g.Act) Learned(g.Id);   // 밝은 곳만 눌리므로 화면이 바뀌면 해낸 것이다

            var layer = Ui.Node(screen, "길잡이", 0, 0, 1920, 1080); var dark = new Color(.01f, .015f, .05f, .7f);
            foreach (var r in new[] { new Rect(0, 0, 1920, at.yMin), new Rect(0, at.yMax, 1920, 1080 - at.yMax), new Rect(0, at.yMin, at.xMin, at.height), new Rect(at.xMax, at.yMin, 1920 - at.xMax, at.height) })
                Ui.Box(layer, "어둡게", r.x, r.y, r.width, r.height, dark, false).raycastTarget = true;
            Ui.Frame(Ui.Node(layer, "비춤", at.x, at.y, at.width, at.height), at.width, at.height, Ui.Gold);
            if (!g.Act)
            {
                var all = Ui.Click(Ui.Box(layer, "다음", 0, 0, 1920, 1080, Clear0, false), "길잡이 다음", () => { Learned(g.Id); Drop(layer); Guide(); });
                all.transition = Selectable.Transition.None; all.GetComponent<Feel>().grow = 0;
            }

            const float W = 820; float top = g.Title == "" ? 24 : 70;
            var card = Ui.Box(layer, "설명", 0, 0, W, 100, new Color(.04f, .055f, .14f, .98f), false); var t = card.rectTransform;
            Ui.Picture(t, "face_iris", 22, 22, 92, 92);
            if (g.Title != "") Ui.Serif(t, g.Title, 136, 18, 600, 46, 32, Ui.Gold);
            var text = Ui.Label(t, g.Text, 136, top, W - 164, 40, 26, Ui.White);
            float h = Mathf.Max(136, top + text.preferredHeight + 16) + 56;
            float x = Mathf.Clamp(at.center.x - W / 2, 40, 1880 - W), y = at.yMin - h - 24 >= 20 ? at.yMin - h - 24 : Mathf.Min(at.yMax + 24, 1060 - h);
            t.anchoredPosition = new Vector2(x, -y); t.sizeDelta = new Vector2(W, h); Ui.Frame(t, W, h, Ui.A(Ui.Gold, .6f));
            Ui.Label(t, g.Act ? "밝은 곳을 눌러 보세요" : "화면을 누르면 다음", 136, h - 46, 400, 32, 20, g.Act ? Ui.Gold : Ui.Dim);
            Ui.TextButton(t, "길잡이 끄기", W - 200, h - 58, 180, 46, 20, false, () => { GuideDone(); Drop(layer); });
        }

        static void Drop(RectTransform t) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
        void Learned(string id) { PlayerPrefs.SetString(GuideKey, (PlayerPrefs.GetString(GuideKey, "") + " " + id).Trim()); PlayerPrefs.Save(); }
        void GuideDone() { PlayerPrefs.SetString(GuideKey, string.Join(" ", data.Guides.Select(g => g.Id))); PlayerPrefs.Save(); }

        /// 이름이 맞는 것을 모두 담는 네모. 끝의 * 는 "로 시작하는" 이라는 뜻이다.
        bool Area(string target, out Rect at)
        {
            var c = new Vector3[4];
            var pts = screen.GetComponentsInChildren<RectTransform>().Where(r => target.EndsWith("*") ? r.name.StartsWith(target.TrimEnd('*')) : r.name == target)
                .SelectMany(r => { r.GetWorldCorners(c); return new[] { root.InverseTransformPoint(c[0]), root.InverseTransformPoint(c[2]) }; }).ToList();
            at = new Rect(); if (pts.Count == 0) return false;
            at = Rect.MinMaxRect(Mathf.Max(0, pts.Min(v => v.x) + 950), Mathf.Max(0, 530 - pts.Max(v => v.y)), Mathf.Min(1920, pts.Max(v => v.x) + 970), Mathf.Min(1080, 550 - pts.Min(v => v.y))); return true;   // 사방 10씩 넉넉하게
        }

        /// 게임 방법. 실제 화면 그림에 번호를 붙이고 옆에 설명한다. 문구는 help.csv, 그림은 Sim/make_help.py 가 만든다.
        void Help() { if (!Busy) Help(0); }   // 연출이 끝나면 화면을 새로 그려서 저절로 닫혀 버린다
        void Help(int at)
        {
            var old = screen.Find("도움말"); if (old != null) Drop((RectTransform)old);
            var veil = Ui.Box(screen, "도움말", 0, 0, 1920, 1080, new Color(.03f, .04f, .1f, 1), false); veil.raycastTarget = true; var t = veil.transform; var h = data.Helps[at];
            Ui.Serif(t, "게임 방법", 70, 36, 600, 70, 50, Ui.White);
            for (int i = 0; i < data.Helps.Count; i++)
            {
                int to = i; bool on = i == at; var tab = Ui.Ribbon(t, "칸", 70, 136 + i * 92, 300, 80, 0, on ? On0 : Card0, on ? On1 : Card1); Ui.Frame(tab.transform, 300, 80, on ? Ui.Gold : new Color(.6f, .68f, .9f, .38f), on ? 3 : 2);
                Ui.Label(tab.transform, (i + 1) + "   " + data.Helps[i].Title, 22, 0, 270, 78, 25, on ? Ui.Gold : Ui.White, TextAnchor.MiddleLeft, true); Ui.Click(tab, "방법 " + data.Helps[i].Id, () => Help(to));
            }
            Ui.Picture(t, "help_" + h.Id, 410, 136, 1000, 562); Ui.Frame(Ui.Node(t, "액자", 410, 136, 1000, 562), 1000, 562, new Color(.6f, .68f, .9f, .6f));
            Ui.Label(t, h.Text, 410, 722, 1440, 60, 28, Ui.Gold, TextAnchor.UpperLeft, true);
            float y = 136;
            for (int i = 0; i < h.Points.Length; i++)
            {   // 그림의 번호와 같은 번호
                var dot = Ui.Picture(t, "m_disc", 1440, y, 44, 44); dot.color = Ui.Gold; Ui.Label(dot.transform, (i + 1).ToString(), 0, 0, 44, 42, 26, new Color(.08f, .08f, .16f), TextAnchor.MiddleCenter, true);
                var line = Ui.Label(t, h.Points[i], 1498, y, 372, 60, 28, Ui.White); line.lineSpacing = 1.05f; y += Mathf.Max(60, line.preferredHeight + 30);
            }
            Ui.TextButton(t, "길잡이 다시 켜기", 410, 960, 300, 76, 25, false, () => { PlayerPrefs.SetString(GuideKey, ""); PlayerPrefs.Save(); Drop(veil.rectTransform); if (Screen == "전투") Draw(); else Guide(); });
            if (at + 1 < data.Helps.Count) Ui.TextButton(t, "다음 설명", 1270, 960, 280, 76, 28, true, () => Help(at + 1));
            Ui.TextButton(t, "닫기", 1570, 960, 280, 76, 28, at + 1 == data.Helps.Count, () => Drop(veil.rectTransform));
        }
    }
}

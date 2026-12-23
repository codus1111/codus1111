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

        /// 길잡이에서 배운 것을 한 장에 모아 다시 본다. 제목 화면과 전투의 멈춤 창에서 연다.
        void Help()
        {
            var veil = Ui.Box(screen, "도움말", 0, 0, 1920, 1080, new Color(.02f, .025f, .08f, 1), false); veil.raycastTarget = true; var t = veil.transform; int k = 0;
            Ui.Serif(t, "게임 방법", 70, 40, 800, 70, 52, Ui.White);
            foreach (var g in data.Guides.Where(g => g.Title != ""))
            {
                var c = Ui.Node(t, "방법", 70 + k % 2 * 900, 140 + k++ / 2 * 156, 880, 144); Ui.Ribbon(c, "바탕", 0, 0, 880, 144, 0, Card0, Card1);
                Ui.Serif(c, g.Title, 24, 10, 800, 40, 27, Ui.Gold); Ui.Label(c, g.Text, 24, 52, 832, 90, 21, Ui.White);
            }
            Ui.TextButton(t, "닫기", 1470, 950, 380, 84, 34, true, () => Drop(veil.rectTransform));
            Ui.TextButton(t, "길잡이 다시 켜기", 70, 950, 320, 84, 26, false, () => { PlayerPrefs.SetString(GuideKey, ""); PlayerPrefs.Save(); Drop(veil.rectTransform); });
            Ui.Label(t, "다음 화면부터 길잡이가 다시 나옵니다.", 410, 976, 600, 36, 21, Ui.Dim);
        }
    }
}

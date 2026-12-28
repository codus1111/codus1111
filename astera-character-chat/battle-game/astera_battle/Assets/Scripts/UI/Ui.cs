using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Astera.UI
{
    /// 화면 조각을 만드는 도구. 좌표는 1920x1080 기준이고 왼쪽 위가 (0, 0)이다.
    public static class Ui
    {
        public static readonly Color Panel = new Color32(14, 17, 34, 225), White = new Color32(240, 243, 255, 255), Dim = new Color32(168, 178, 208, 255),
            Gold = new Color32(255, 208, 122, 255), Red = new Color32(255, 118, 118, 255), Green = new Color32(126, 230, 168, 255), Blue = new Color32(122, 178, 255, 255);
        static Font regular, bold, serif, heavy;
        static Sprite round;
        static readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();

        public static Color Star(string s)
        {
            switch (s)
            {
                case "새벽": return new Color32(196, 234, 255, 255);
                case "맹세": return new Color32(110, 156, 255, 255);
                case "등불": return new Color32(204, 154, 255, 255);
                case "저울": return new Color32(96, 224, 164, 255);
                default: return Dim;
            }
        }
        public static string Hex(Color c, string s) { return "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">" + s + "</color>"; }

        public static RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
            return r;
        }

        public static Image Box(Transform parent, string name, float x, float y, float w, float h, Color c, bool rounded = true)
        {
            var i = Node(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            if (rounded) { i.sprite = Round(); i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = Mathf.Max(1, 24 / Mathf.Min(w, h)); }
            i.color = c; i.raycastTarget = false;
            return i;
        }

        public static Text Label(Transform parent, string text, float x, float y, float w, float h, int size, Color c, TextAnchor align = TextAnchor.UpperLeft, bool strong = false)
        {
            if (regular == null) { regular = Resources.Load<Font>("fonts/NotoSansKR-Regular"); bold = Resources.Load<Font>("fonts/NotoSansKR-Bold"); }
            var t = Node(parent, "글자", x, y, w, h).gameObject.AddComponent<Text>();
            t.font = strong ? bold : regular; t.fontSize = size; t.color = c; t.alignment = align; t.text = text; t.raycastTarget = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// 전투 메뉴의 작은 글자는 고딕(Bold). 이야기, 제목, 기술 이름은 명조(Serif).
        public static Text Bold(Transform parent, string text, float x, float y, float w, float h, int size, Color c, TextAnchor align = TextAnchor.UpperLeft) { var t = Label(parent, text, x, y, w, h, size, c, align, true); Shade(t); return t; }
        public static Text Serif(Transform parent, string text, float x, float y, float w, float h, int size, Color c, TextAnchor align = TextAnchor.UpperLeft)
        {
            var t = Label(parent, text, x, y, w, h, size, c, align);
            if (serif == null) serif = Resources.Load<Font>("fonts/NotoSerifKR-SemiBold");
            t.font = serif; var o = t.gameObject.AddComponent<Shadow>(); o.effectColor = new Color(0, 0, .05f, .8f); o.effectDistance = new Vector2(1.5f, -2.5f); return t;   // 명조는 테두리를 두르면 획이 뭉개진다
        }

        /// 기술 이름처럼 힘을 줄 때만 쓰는 굵은 명조
        public static Text Heavy(Transform parent, string text, float x, float y, float w, float h, int size, Color c, TextAnchor align = TextAnchor.UpperLeft) { if (heavy == null) heavy = Resources.Load<Font>("fonts/NotoSerifKR-Black"); var t = Serif(parent, text, x, y, w, h, size, c, align); t.font = heavy; return t; }

        public static Slant Ribbon(Transform parent, string name, float x, float y, float w, float h, float skew, Color left, Color right)
        {
            var s = Node(parent, name, x, y, w, h).gameObject.AddComponent<Slant>();
            s.skew = skew; s.left = left; s.right = right; s.raycastTarget = false; return s;
        }
        public static void Shade(Transform parent, float y, float h, Color top, Color bottom) { Ribbon(parent, "그늘", 0, y, 1920, h, 0, top, bottom).vertical = true; }
        public static Color A(Color c, float a) { c.a = a; return c; }

        /// 그림의 비율을 지키며 칸을 가득 채운다. top 은 세로로 자를 때 위에서부터 보여 줄 위치(0~1). fit 이면 자르지 않고 칸 안에 넣는다.
        /// 그림 숫자. 색은 gold, white, red, green. 가운데 좌표와 판 높이를 준다(글자 높이는 판의 절반쯤).
        public static Graphic Number(Transform parent, string text, float cx, float cy, float h, string color)
        {
            float step = h * .43f, cell = h * 84 / 144f, w = step * text.Length;
            var box = Box(parent, "숫자", cx - w / 2, cy - h / 2, w, h, Color.clear, false); box.raycastTarget = false; box.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            for (int i = 0; i < text.Length; i++) { int k = text[i] == '+' ? 10 : text[i] - '0'; Picture(box.transform, "num_" + color, i * step + (step - cell) / 2, 0, cell, h).uvRect = new Rect(k / 11f, 0, 1 / 11f, 1); }
            Middle(box.rectTransform); return box;
        }
        /// 그로기, 약점 같은 그림 글자. broken, weak, down, stop
        public static Graphic Word(Transform parent, string name, float cx, float cy, float h)
        {
            var i = Picture(parent, "word_" + name, 0, 0, h, h); float w = h * i.texture.width / i.texture.height; i.uvRect = new Rect(0, 0, 1, 1);
            i.rectTransform.sizeDelta = new Vector2(w, h); i.rectTransform.anchoredPosition = new Vector2(cx - w / 2, h / 2 - cy); i.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false; Middle(i.rectTransform); return i;
        }
        static void Middle(RectTransform t) { t.anchoredPosition += new Vector2(t.sizeDelta.x / 2, -t.sizeDelta.y / 2); t.pivot = new Vector2(.5f, .5f); }
        public static bool Has(string name) { return Resources.Load<Texture2D>("art/" + name) != null; }
        public static RawImage Picture(Transform parent, string name, float x, float y, float w, float h, float top = 0, bool fit = false)
        {
            Texture2D t;
            if (!art.TryGetValue(name, out t))
            {
                t = Resources.Load<Texture2D>("art/" + name);
                if (t == null) throw new Exception("그림이 없습니다: art/" + name);
                art[name] = t;
            }
            if (fit) { float s = Mathf.Min(w / t.width, h / t.height); x += (w - t.width * s) / 2; y += h - t.height * s; w = t.width * s; h = t.height * s; }
            var i = Node(parent, name, x, y, w, h).gameObject.AddComponent<RawImage>();
            i.texture = t; i.raycastTarget = false;
            if (!fit)
            {
                float uh = (float)t.width / t.height / (w / h);
                i.uvRect = uh <= 1 ? new Rect(0, (1 - uh) * (1 - top), 1, uh) : new Rect((1 - 1 / uh) / 2, 0, 1 / uh, 1);
            }
            return i;
        }

        public static Button Click(Graphic g, string name, Action act, bool enabled = true)
        {
            g.name = name; g.raycastTarget = true;
            var b = g.gameObject.AddComponent<Button>();
            b.interactable = enabled; b.onClick.AddListener(() => { Sound.Play(name == "다음" ? "page" : name.StartsWith("약속 ") ? "pick" : "click"); act(); });
            var c = b.colors;
            c.normalColor = c.selectedColor = new Color(.85f, .85f, .85f); c.highlightedColor = Color.white; c.pressedColor = new Color(.7f, .7f, .7f); c.disabledColor = new Color(.6f, .6f, .65f, .75f); c.colorMultiplier = 1.18f;
            b.colors = c; b.navigation = new Navigation { mode = Navigation.Mode.None };
            var feel = g.gameObject.AddComponent<Feel>(); var band = g as Slant;
            if (band != null)
            {   // 어두운 띠는 밝기만으로 티가 안 나서 금빛을 얹는다
                feel.grow = .015f; var size = g.rectTransform.sizeDelta;
                var shine = Ribbon(g.transform, "금빛", 0, 0, size.x, size.y, band.skew, A(Gold, .3f), A(Gold, .03f)); shine.transform.SetAsFirstSibling(); feel.Light(shine);
            }
            return b;
        }

        /// 글자 단추. 채운 바탕에 네 변을 모두 둘러 어디까지가 단추인지 보이게 한다. main 은 화면에서 가장 먼저 누를 것 하나에만 쓴다.
        public static Button TextButton(Transform parent, string text, float x, float y, float w, float h, int size, bool main, Action act, bool enabled = true)
        {
            var hit = Ribbon(parent, text, x, y, w, h, 0, !enabled ? A(Panel, .5f) : main ? new Color(.25f, .31f, .62f, 1) : new Color(.17f, .2f, .36f, .97f), !enabled ? A(Panel, .5f) : main ? new Color(.12f, .15f, .36f, 1) : new Color(.07f, .085f, .18f, .97f)); hit.vertical = true; var t = hit.transform;
            var halo = Picture(t, "glow", -w * .1f, -h * .35f, w * 1.2f, h * 1.7f); halo.uvRect = new Rect(0, 0, 1, 1); halo.color = A(main ? Gold : Blue, .55f);
            if (enabled) Raise(t, w, h, main);
            if (main && enabled) { Picture(t, "bond", -15, h / 2 - 15, 30, 30).color = Gold; Picture(t, "bond", w - 15, h / 2 - 15, 30, 30).color = Gold; }
            Serif(t, text, 0, -2, w, h, size, main && enabled ? new Color32(255, 236, 196, 255) : enabled ? White : new Color32(120, 128, 156, 255), TextAnchor.MiddleCenter);
            var b = Click(hit, text, act, enabled); b.GetComponent<Feel>().Light(halo); return b;
        }
        /// 눌리는 것의 표시. 얇은 선에 네 모서리만 밝게 꺾는다. 여기서만 그린다. 정보와 잠긴 칸에는 쓰지 않는다.
        public static void Raise(Transform t, float w, float h, bool gold, float skew = 0)
        {
            Color c = gold ? Gold : new Color(.8f, .84f, .95f, 1);
            if (skew != 0) { Ribbon(t, "선", 0, h - 2, w - skew, 2, 0, A(c, .8f), A(c, .2f)); return; }
            Frame(t, w, h, A(c, gold ? .7f : .34f));
            float n = Mathf.Min(16, h * .24f); c.a = .8f;
            for (int i = 0; i < 4; i++)
            {
                bool right = i % 2 == 1, low = i > 1;
                Box(t, "모서리", right ? w - n : 0, low ? h - 2 : 0, n, 2, c, false); Box(t, "모서리", right ? w - 2 : 0, low ? h - n : 0, 2, n, c, false);
            }
        }
        /// 정보에 쓰는 얼굴. 테 없는 네모로 잘라 동그란 단추와 구별한다.
        public static RawImage Face(Transform parent, string id, float x, float y, float size) { var i = Picture(parent, "face_" + id, x, y, size, size); i.uvRect = new Rect(.16f, .16f, .68f, .68f); return i; }
        /// 테두리
        public static void Frame(Transform parent, float w, float h, Color c, float s = 2) { Box(parent, "선", 0, 0, w, s, c, false); Box(parent, "선", 0, h - s, w, s, c, false); Box(parent, "선", 0, s, s, h - s * 2, c, false); Box(parent, "선", w - s, s, s, h - s * 2, c, false); }

        /// 마우스를 올리거나 뗄 때
        public static void Hover(Component g, Action enter, Action exit)
        {
            var t = g.gameObject.AddComponent<EventTrigger>();
            var a = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter }; a.callback.AddListener(_ => enter()); t.triggers.Add(a);
            var b = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit }; b.callback.AddListener(_ => exit()); t.triggers.Add(b);
        }

        public static void Shade(Text t) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, .05f, .9f); o.effectDistance = new Vector2(2, 2); }

        static Sprite Round()
        {
            if (round != null) return round;
            const int n = 32, r = 12;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x - .5f, x + .5f - (n - r))), dy = Mathf.Max(0, Mathf.Max(r - y - .5f, y + .5f - (n - r)));
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + .5f)));
            }
            t.Apply();
            return round = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }
    }
}

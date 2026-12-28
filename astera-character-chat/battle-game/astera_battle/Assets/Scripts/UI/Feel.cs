using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Astera.UI
{
    /// 누를 수 있는 것의 손맛. 커서를 올리면 손가락 모양이 되고 밝아지며 살짝 커진다. 누르는 동안은 들어간다.
    public class Feel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public static Func<bool> Locked = () => false;   // 연출 중처럼 눌러도 소용없는 때
        public static Feel Hot { get; private set; }     // 지금 손가락 커서를 띄운 단추
        static Texture2D hand;

        public float grow = .03f;
        public readonly List<Graphic> lights = new List<Graphic>();   // 올렸을 때만 나타나는 것
        readonly List<float> full = new List<float>();
        Button button; RectTransform box; Vector2 home; float glow, size = 1; bool over, down;

        public void Light(Graphic g) { lights.Add(g); full.Add(g.color.a); g.color = Ui.A(g.color, 0); }

        void Awake() { button = GetComponent<Button>(); box = (RectTransform)transform; home = box.anchoredPosition; }
        public void OnPointerEnter(PointerEventData e) { over = true; }
        public void OnPointerExit(PointerEventData e) { over = down = false; }
        public void OnPointerDown(PointerEventData e) { down = true; }
        public void OnPointerUp(PointerEventData e) { down = false; }
        void OnDisable() { over = down = false; if (Hot == this) Point(null); }   // 화면이 바뀌며 단추가 사라질 때

        void Update()
        {
            bool on = over && button.interactable && !Locked();
            if (on && Hot != this) Point(this); else if (!on && Hot == this) Point(null);
            float to = on ? down ? 1 - grow : 1 + grow : 1, k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 22);
            float was = glow; glow = Mathf.Lerp(glow, on ? 1 : 0, k); size = Mathf.Lerp(size, to, k);
            box.localScale = new Vector3(size, size, 1); box.anchoredPosition = home + Vector2.Scale(box.pivot - Vector2.one * .5f, box.sizeDelta) * (size - 1);   // 가운데를 기준으로 커지게
            if (Mathf.Abs(glow - was) > .001f) for (int i = 0; i < lights.Count; i++) lights[i].color = Ui.A(lights[i].color, full[i] * glow);
        }

        static void Point(Feel f)
        {
            if (f != null && f.grow > 0) Sound.Play("over");
            Hot = f; if (hand == null) hand = Resources.Load<Texture2D>("cursor/hand");
            Cursor.SetCursor(f != null ? hand : null, f != null ? new Vector2(11, 1) : Vector2.zero, CursorMode.Auto);
        }
    }
}

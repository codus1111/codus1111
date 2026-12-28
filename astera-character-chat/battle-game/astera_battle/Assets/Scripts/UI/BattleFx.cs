using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Astera.Battle;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Astera.UI
{
    /// 전투 연출. 규칙이 남긴 기록(Events)을 순서대로 읽어 장면으로 바꾼다. 결과에는 영향을 주지 않는다.
    public partial class GameUI
    {
        static readonly Color Shadow = new Color32(122, 72, 172, 255), Blood = new Color32(168, 38, 48, 255), Pale = new Color32(218, 188, 128, 255), Leaf = new Color32(120, 184, 150, 255), Murk = new Color32(8, 8, 22, 255);
        /// 사람마다의 별빛을 밤 배경에 맞게 가라앉힌 색
        static Color Dusk(string star) { return Color.Lerp(Ui.Star(star), new Color(.42f, .45f, .62f), .3f); }
        static Material add, burn, sweep;   // add: 빛, burn: 타들어 가는 빛(마법진), sweep: 휘두른 순서대로 그려지는 빛(베기)

        RectTransform field, fx, under, over;      // field: 확대되는 전투 장면, fx: 그 안의 효과, under: 캐릭터 뒤에 깔리는 효과(몸 색을 물들이지 않게), over: 확대되지 않는 컷인과 알림
        CanvasGroup hud;
        readonly List<CanvasGroup> quiet = new List<CanvasGroup>();   // 연출 중에 숨기는 예고
        readonly List<RawImage> dust = new List<RawImage>();
        float zoom = 1, shake;
        Vector2 focus = new Vector2(960, 540);

        // ───────── 늘 움직이는 것: 숨쉬기, 떠다니는 재와 빛, 화면 흔들림 ─────────
        void Update()
        {
            Keys(Input.GetKeyDown(KeyCode.Escape), Input.GetKeyDown(KeyCode.Space), Input.GetKeyDown(KeyCode.Return));
            if (Screen == null || field == null) return;
            float t = Time.time * speed;
            foreach (var v in views.Values)
            {
                if (v.Art == null) continue;
                var a = v.Art.rectTransform; float breath = v.Alive ? Mathf.Sin(t * 2.4f + v.Feet.x * .013f) : 0;
                a.anchoredPosition = v.Base + v.Push; a.localRotation = Quaternion.Euler(0, 0, v.Tilt); a.localScale = new Vector3(1 - .008f * breath, 1 + .016f * breath, 1);
                v.Shade.anchoredPosition = new Vector2(v.Feet.x - v.Shade.sizeDelta.x / 2 + v.Push.x, 28 - v.Feet.y + v.Land);
                for (int i = 0; i < v.Stars.Count; i++) { float w = t * 2.6f + i * Mathf.PI / 2; v.Stars[i].rectTransform.anchoredPosition = v.Base + v.Push + new Vector2(Mathf.Cos(w) * v.H * .22f, v.H + 14 + Mathf.Sin(w) * 14); v.Stars[i].rectTransform.localScale = Vector3.one * (1 - .25f * Mathf.Sin(w)); }
                v.Mirror.rectTransform.anchoredPosition = new Vector2(v.Base.x + v.Push.x, -v.Feet.y + v.Land * 2 - v.Push.y); v.Mirror.texture = v.Art.texture; v.Mirror.enabled = v.Alive;
            }
            shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * speed * (20 + shake * 5));
            field.localScale = Vector3.one * zoom;
            // 대상을 화면 가운데로 데려오되 장면 밖이 보이지 않게 막는다
            field.anchoredPosition = new Vector2(Mathf.Clamp(960 - focus.x * zoom, 1920 * (1 - zoom), 0), -Mathf.Clamp(470 - focus.y * zoom, 1080 * (1 - zoom), 0)) + new Vector2(Mathf.PerlinNoise(t * 28, 0) - .5f, Mathf.PerlinNoise(0, t * 28) - .5f) * shake * 2;
            for (int i = 0; i < dust.Count; i++)
            {
                float k = i * .6180339f % 1, s = (t * (.03f + .05f * k) + k * 7) % 1; bool seoulSide = i % 3 == 0;
                float x = seoulSide ? k * 880 : 980 + k * 940;
                dust[i].rectTransform.anchoredPosition = new Vector2(x + Mathf.Sin(t * .5f + i) * 40, -(720 - s * 660));
                dust[i].color = Ui.A(seoulSide ? new Color(1, .82f, .5f) : new Color(.66f, .5f, 1), Mathf.Sin(s * Mathf.PI) * .55f);
            }
        }

        void Dust() { dust.Clear(); for (int i = 0; i < 42; i++) { float s = 8 + i % 5 * 5; dust.Add(Light("fx_dot", Vector2.zero, s, s, Color.clear)); } }

        // ───────── 부품 ─────────
        /// 뒤 그림에 빛을 더하는 효과 그림. 좌표는 가운데 기준.
        RawImage Light(string name, Vector2 at, float w, float h, Color c, float rot = 0, Transform parent = null)
        {
            if (add == null) { add = new Material(Resources.Load<Shader>("shaders/Add")); burn = new Material(add); burn.SetFloat("_Erode", 1); sweep = new Material(add); sweep.SetFloat("_Sweep", 1); }
            var i = Ui.Picture(parent != null ? parent : fx, name, 0, 0, w, h);
            i.uvRect = new Rect(0, 0, 1, 1); i.material = name == "fx_circle" ? burn : name == "nt_slash" ? sweep : add; i.color = c;
            i.rectTransform.pivot = new Vector2(.5f, .5f); i.rectTransform.anchoredPosition = new Vector2(at.x, -at.y); i.rectTransform.localRotation = Quaternion.Euler(0, 0, rot);
            return i;
        }
        void Tween(Graphic g, float time, Action<float> f) { StartCoroutine(Run(g, time / speed, f)); }
        IEnumerator Run(Graphic g, float time, Action<float> f)
        {
            for (float t = 0; t < time && g != null; t += Time.deltaTime) { f(t / time); yield return null; }
            if (g != null) Destroy(g.gameObject);
        }
        static float Out(float t) { return 1 - (1 - t) * (1 - t) * (1 - t); }
        static Vector2 Around(float r) { return Random.insideUnitCircle * r; }

        /// 빛 한 장이 커지며(또는 오므라들며) 사라진다.
        RawImage Fade(string name, Vector2 at, float w, float h, Color c, float rot, float time, float from, float to, Transform parent = null) { var i = Light(name, at, w, h, c, rot, parent); Tween(i, time, t => { i.rectTransform.localScale = Vector3.one * Mathf.Lerp(from, to, Out(Mathf.Clamp01(t * 2))); i.color = Ui.A(c, c.a * Mathf.Clamp01((1 - t) * 1.6f)); }); return i; }
        /// 먹 번짐. 빛 뒤를 어둡게 눌러 준다.
        void Stain(Vector2 at, float w, float h, float a, float time, Transform on = null) { var i = Light("nt_ink", at, w, h, Ui.A(Murk, a), Random.Range(-20, 20f), on); i.material = null; i.transform.SetAsFirstSibling(); Tween(i, time, t => { i.rectTransform.localScale = Vector3.one * (.8f + .35f * Out(t)); i.color = Ui.A(Murk, a * Mathf.Clamp01(t * 10) * (1 - t)); }); }

        /// 가는 달빛 한 줄과 붓 자국
        void Slash(Vector2 at, float size, float rot, Color c)
        {
            Sound.Play("slash"); var i = Light("nt_slash", at, size, size * .533f, Ui.A(c, 0), rot); float flip = Mathf.Abs(rot) > 60 || Random.value < .5f ? 1 : -1;
            Stain(at, size * .8f, size * .5f, .5f, .6f, under); Tween(i, .5f, t => { float k = 1 + .08f * Out(t); i.rectTransform.localScale = new Vector3(flip * k, k, 1); i.color = Ui.A(c, t); });
        }
        /// 맞은 자리의 허공에 금이 간다
        void Burst(Vector2 at, float size, Color c) { Stain(at, size, size * .8f, .55f, .7f, under); Fade("nt_rift", at, size * .85f, size * .85f, c, Random.Range(0, 360), .5f, .55f, 1).transform.SetAsFirstSibling(); Sparks(at, 8, c, size * .5f); }
        void Ring(Vector2 at, float size, Color c, bool inward = false) { Fade("fx_ring", at, size, size, Ui.A(c, .9f), Random.Range(0, 360), inward ? .8f : .5f, inward ? 1.15f : .3f, inward ? .8f : 1); }
        void Flash(Vector2 at, float size, Color c, float time) { Fade("fx_dot", at, size, size, Ui.A(c, .45f), 0, time, .4f, 1); }
        /// 마법진. flat 이 1보다 작으면 바닥에 눕힌다.
        void Magic(Vector2 at, float size, Color c, float time, float flat = 1)   // 바닥에 눕힌 것은 캐릭터 뒤에
        {
            Sound.Play("magic"); var hold = Ui.Node(flat < 1 ? under : fx, "마법진", at.x, at.y, 0, 0); hold.localScale = new Vector3(1, flat, 1);
            var m = Light("fx_circle", Vector2.zero, size, size, c, 0, hold); Tween(m, time, t => { m.rectTransform.localRotation = Quaternion.Euler(0, 0, t * 70); m.rectTransform.localScale = Vector3.one * (.55f + .45f * Out(Mathf.Clamp01(t * 3))); m.color = Ui.A(c, Mathf.Clamp01(t * 5) * Mathf.Clamp01((1 - t) * 2.5f)); });
        }
        /// 구름 사이로 내려오는 빛. 캐릭터 뒤에 내려온다.
        void Beam(Vector2 foot, float w, float h, Color c, float time) { var i = Light("nt_shaft", foot, w * 1.7f, h * 1.15f, Ui.A(c, 0), 0, under); i.rectTransform.pivot = new Vector2(.5f, .06f); Tween(i, time * 1.4f, t => { i.rectTransform.localScale = new Vector3(.75f + .25f * Out(t), 1, 1); i.color = Ui.A(c, Mathf.Clamp01(t * 6) * Mathf.Clamp01((1 - t) * 2)); }); }
        /// 재와 불씨가 흩어져 내려앉는다
        void Sparks(Vector2 at, int n, Color c, float reach)
        {
            for (int k = 0; k < n * 2; k++)
            {
                bool ash = k % 2 == 0; float z = ash ? Random.Range(10, 26f) : Random.Range(8, 18f), spin = Random.Range(-260, 260f); var d = Around(1).normalized * reach * Random.Range(.35f, 1.1f); var from = new Vector2(at.x, -at.y) + d * .2f; Color own = ash ? Murk : c;
                var s = Light(ash ? "nt_ash" : "fx_dot", at, z, z, own); if (ash) s.material = null;
                Tween(s, Random.Range(.45f, .85f), t => { s.rectTransform.anchoredPosition = from + d * Out(t) + Vector2.down * 90 * t * t; s.rectTransform.localRotation = Quaternion.Euler(0, 0, spin * t); s.color = Ui.A(own, Mathf.Clamp01((1 - t) * 2)); });
            }
        }
        static string Shard { get { return "nt_shard" + Random.Range(1, 4); } }
        /// 유리처럼 깨져 흩어지는 조각
        void Shatter(Vector2 at, int n, Color c)
        {
            for (int k = 0; k < n; k++)
            {
                float z = Random.Range(50, 150f), spin = Random.Range(-500, 500f); var v = Around(1).normalized * Random.Range(160, 520f); var from = new Vector2(at.x, -at.y) + Around(90);
                var s = Light(Shard, at, z, z, c); Tween(s, Random.Range(.7f, 1.1f), t => { s.rectTransform.anchoredPosition = from + v * Out(t) + Vector2.down * 380 * t * t; s.rectTransform.localRotation = Quaternion.Euler(t * spin, t * spin * .6f, t * spin); s.color = Ui.A(c, 1.3f * (1 - t)); });
            }
        }
        /// 천천히 올라가는 빛. 회복과, 약속을 마친 그림자가 떠나는 장면에 쓴다.
        void Motes(Vector2 at, int n, Color c, float spread, float rise)
        {
            for (int k = 0; k < n; k++)
            {
                float z = Random.Range(12, 34f), wave = Random.Range(0, 6f); var from = new Vector2(at.x, -at.y) + new Vector2(Random.Range(-spread, spread), Random.Range(-spread, spread * .8f));
                var s = Light(k % 4 == 0 ? "fx_flare" : "fx_dot", at, z * (k % 4 == 0 ? 2.4f : 1), z * (k % 4 == 0 ? 2.4f : 1), c); Tween(s, Random.Range(.7f, 1.5f), t => { s.rectTransform.anchoredPosition = from + new Vector2(Mathf.Sin(t * 5 + wave) * 22, rise * t); s.color = Ui.A(c, Mathf.Sin(t * Mathf.PI)); });
            }
        }
        void Smoke(Vector2 at, int n, float spread) { for (int k = 0; k < n; k++) Stain(at + Around(spread), 330, 230, .6f, .8f, under); }
        void Puff(Vector2 at, int n, float spread, Color c, float size) { for (int k = 0; k < n; k++) { float z = size * Random.Range(1.4f, 2.2f); Fade("fx_smoke", at + Around(spread), z, z * .6f, Ui.A(c, .28f), Random.Range(-15, 15), .6f, .5f, 1); } }
        IEnumerator Shoot(string art, Vector2 from, Vector2 to, float size, Color c, float time)
        {
            Sound.Play("shoot"); var p = Light(art, from, size, size, c); float rot = Mathf.Atan2(from.y - to.y, to.x - from.x) * Mathf.Rad2Deg; float bend = Random.Range(-130, 130f), next = 0;
            Tween(p, time, t =>
            {
                var q = Vector2.Lerp(from, to, t * t) + Vector2.up * Mathf.Sin(t * Mathf.PI) * bend; p.rectTransform.anchoredPosition = new Vector2(q.x, -q.y); p.rectTransform.localRotation = Quaternion.Euler(0, 0, rot + t * 200);
                if (t < next) return; next = t + .05f;
                var g = Light("fx_dot", q, 60, 60, c); Tween(g, .3f, k => { g.rectTransform.localScale = Vector3.one * (1 - k); g.color = Ui.A(c, .7f * (1 - k)); });
            });
            yield return Wait(time);
        }
        void Whole(string art, Color c, float time) { var i = Light(art, new Vector2(960, 540), 1920, 1080, c, 0, over); Tween(i, time, t => i.color = Ui.A(c, c.a * (1 - t))); }

        void Zoom(Vector2 at, float z, float time) { StartCoroutine(ZoomTo(at, z, time / speed)); }
        IEnumerator ZoomTo(Vector2 at, float z, float time)
        {
            float z0 = zoom; var f0 = z0 < 1.02f ? at : focus; int me = ++zoomId;
            for (float t = 0; t < 1 && me == zoomId; t += Time.deltaTime / time) { zoom = Mathf.Lerp(z0, z, Out(t)); focus = Vector2.Lerp(f0, at, Out(t)); yield return null; }
            if (me == zoomId) { zoom = z; focus = at; }
        }
        int zoomId;

        IEnumerator Push(View v, Vector2 d, float time)
        {
            if (v.Out) yield break;
            for (float t = 0; t < 1 && !v.Out; t += Time.deltaTime * speed / time) { v.Push = d * Mathf.Sin(Out(t) * Mathf.PI); yield return null; }
            if (!v.Out) v.Push = Vector2.zero;
        }

        // ───────── 몸을 쓰는 움직임 ─────────
        static readonly HashSet<string> Melee = new HashSet<string> { "s_basic", "s_cleave", "s_rain", "k_basic", "k_bash", "i_basic", "p_ash", "e_slash", "e_heavy", "e_echo", "b_slash", "b_sweep" };

        /// 달려간다. 지나간 자리에 잔상이 남고 높이 뛸수록 큰 기술이다.
        IEnumerator Dash(View v, Vector2 to, float time, float hop)
        {
            Vector2 from = v.Push; float land = v.Land, ground = to.y, next = 0, lean = to.x > from.x ? -14 : 14;
            for (float t = 0; t < 1; t += Time.deltaTime * speed / time)
            {
                float k = Mathf.SmoothStep(0, 1, t); v.Push = Vector2.Lerp(from, to, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * hop; v.Land = Mathf.Lerp(land, ground, k); v.Tilt = lean * Mathf.Sin(t * Mathf.PI);
                if (t >= next) { next += .14f; Ghost(v); }
                yield return null;
            }
            v.Push = to; v.Land = ground; v.Tilt = 0;
        }
        void Ghost(View v)
        {
            var g = Ui.Picture(fx, v.Id, 0, 0, 10, 10); var a = v.Art.rectTransform; g.uvRect = v.Art.uvRect; g.texture = v.Art.texture; g.rectTransform.pivot = a.pivot; g.rectTransform.sizeDelta = a.sizeDelta; g.rectTransform.anchoredPosition = a.anchoredPosition; g.rectTransform.localRotation = a.localRotation; g.transform.SetAsFirstSibling();
            Tween(g, .3f, t => g.color = new Color(.6f, .72f, 1, .4f * (1 - t)));
        }
        /// 몸을 젖혔다가 크게 휘두른다. 공격 자세 그림(이름_atk)이 있으면 바꿔 낀다.
        IEnumerator Swing(View v, float way)
        {
            for (float t = 0; t < 1; t += Time.deltaTime * speed / .13f) { v.Tilt = way * 16 * Out(t); yield return null; }
            Pose(v, "_atk");
            StartCoroutine(Settle(v, way));
        }
        IEnumerator Settle(View v, float way) { for (float t = 0; t < 1; t += Time.deltaTime * speed / .4f) { v.Tilt = -way * 24 * (1 - Out(t)); yield return null; } v.Tilt = 0; }
        void Pose(View v, string pose) { if (pose != "" && !Ui.Has(v.Id + pose)) return; v.Art.texture = Resources.Load<Texture2D>("art/" + v.Id + pose); }
        IEnumerator Home(List<View> away)
        {
            foreach (var v in away) { v.Out = true; Pose(v, ""); StartCoroutine(Dash(v, Vector2.zero, .26f, 60)); }
            if (away.Count > 0) yield return Wait(.28f);
            foreach (var v in away) v.Out = false; away.Clear();
        }

        // ───────── 컷인 ─────────
        /// 비스듬한 띠를 뚫고 공격 자세의 캐릭터가 튀어나온다. 합동기는 두 사람이 마주 달려든다.
        IEnumerator CutIn(SkillDef s, params UnitDef[] who)
        {
            Sound.Play("cutin", 0); bool joint = who.Length > 1; float h = joint ? 400 : 310, time = joint ? 1.35f : .95f; Color c = Ui.Star(who[0].Star), c2 = joint ? Ui.Star(who[1].Star) : c, night = new Color(.025f, .03f, .1f, 1);
            var dim = Ui.Box(over, "어둡게", 0, 0, 1920, 1080, Clear0, false);
            var root = Ui.Node(over, "컷인", 960, 520, 0, 0); root.localRotation = Quaternion.Euler(0, 0, 3);
            var band = Ui.Node(root, "띠", -1200, -h / 2, 2400, h); band.gameObject.AddComponent<RectMask2D>();
            // 밤하늘 바탕. 캐릭터 쪽에서만 그 사람의 별빛이 번진다
            Ui.Ribbon(band, "바탕", 0, 0, 1200, h, 0, Color.Lerp(c, night, .55f), joint ? night : Color.Lerp(c, night, .9f)); Ui.Ribbon(band, "바탕", 1200, 0, 1200, h, 0, joint ? night : Color.Lerp(c, night, .9f), joint ? Color.Lerp(c2, night, .55f) : night);
            var rings = new List<RawImage>(); for (int i = 0; i < who.Length; i++) rings.Add(Light("fx_circle", new Vector2(1200 + (i == 0 ? -1 : 1) * (joint ? 470 : 400), h / 2), 720, 720, Ui.A(i == 0 ? c : c2, .5f), 0, band));
            var specks = new List<RawImage>(); for (int i = 0; i < 26; i++) { float z = i % 5 == 0 ? 70 : 10 + i % 4 * 5; specks.Add(Light(i % 5 == 0 ? "fx_flare" : "fx_dot", Vector2.zero, z, z, Ui.A(i % 3 == 0 ? Ui.Gold : Color.Lerp(i % 2 == 0 ? c : c2, Color.white, .4f), .8f), 0, band)); }
            Ui.Ribbon(band, "금선", 0, 0, 2400, 4, 0, Ui.Gold, Ui.A(Ui.Gold, .35f)); Ui.Ribbon(band, "금선", 0, 12, 2400, 1.5f, 0, Ui.A(Ui.Gold, .5f), Ui.A(Ui.Gold, .1f));
            var low = Ui.Node(band, "아래 금선", 0, h - 14, 2400, 14); Ui.Ribbon(low, "금선", 0, 10, 2400, 4, 0, Ui.A(Ui.Gold, .35f), Ui.Gold); Ui.Ribbon(low, "금선", 0, 0, 2400, 1.5f, 0, Ui.A(Ui.Gold, .1f), Ui.A(Ui.Gold, .5f));
            var arts = new List<RectTransform>();
            for (int i = 0; i < who.Length; i++)
            {
                float a = joint ? 640 : 700; var p = Ui.Picture(root, "sd_" + who[i].Id + "_atk", 0, 0, a * 460 / 420, a); var t = p.rectTransform;
                t.pivot = new Vector2(.5f, 0); t.localScale = new Vector3(i == 0 ? 1 : -1, 1, 1); arts.Add(t);
            }
            var name = Ui.Node(root, "기술 이름", joint ? -500 : 60, joint ? h / 2 - 150 : -95, joint ? 1000 : 900, 190); var fade = name.gameObject.AddComponent<CanvasGroup>();
            Ui.Serif(name, string.Join("  ·  ", who.Select(w => w.Name)), 6, 0, name.sizeDelta.x, 40, 27, Ui.Gold, joint ? TextAnchor.UpperCenter : TextAnchor.UpperLeft);
            Ui.Heavy(name, s.Name, 0, 36, name.sizeDelta.x, 130, joint ? 84 : 96, Ui.White, joint ? TextAnchor.UpperCenter : TextAnchor.UpperLeft); var at = name.anchoredPosition;
            for (float t = 0; t < 1; t += Time.deltaTime * speed / time)
            {
                if (band == null) yield break;   // 연출 도중 화면이 바뀌면 조용히 끝낸다
                float open = Mathf.Clamp01(Mathf.Min(t * 10, (1 - t) * 9)), rush = 1 - Out(Mathf.Clamp01(t * 5)), leave = Mathf.Clamp01((t - .86f) * 7);
                dim.color = new Color(.05f, .03f, .12f, .6f * open); band.sizeDelta = new Vector2(2400, h * open); band.anchoredPosition = new Vector2(-1200, h * open / 2);
                foreach (var g in rings) { g.rectTransform.localRotation = Quaternion.Euler(0, 0, t * 40); g.rectTransform.localScale = Vector3.one * open; } low.anchoredPosition = new Vector2(0, 14 - h * open);
                for (int i = 0; i < specks.Count; i++) specks[i].rectTransform.anchoredPosition = new Vector2(Mathf.Repeat(i * 353 - t * (160 + i % 4 * 130), 2400), -h * (.1f + .8f * (i * .618f % 1)));
                for (int i = 0; i < arts.Count; i++) { float side = i == 0 ? -1 : 1; arts[i].anchoredPosition = new Vector2(side * ((joint ? 470 : 400) + 1100 * rush - 50 * t) - side * 1500 * leave * (joint ? -1 : 1), -h / 2 - 20); }
                float show = Out(Mathf.Clamp01((t - .1f) * 6)); fade.alpha = show * (1 - leave); name.anchoredPosition = at + new Vector2(joint ? 0 : 90 * (1 - show) - 24 * t, 0);
                yield return null;
            }
            if (root != null) Destroy(root.gameObject); if (dim != null) Destroy(dim.gameObject);
        }

        // ───────── 기록을 장면으로 ─────────
        IEnumerator Play(int from)
        {
            SkillDef s = null; bool acting = false; var away = new List<View>();   // away: 제자리를 떠난 사람
            StartCoroutine(Hide());
            foreach (var v in views.Values) if (v.Alive && v.Id.StartsWith("sd_")) v.Art.color = Color.white;   // 행동을 마쳐 회색이던 사람도 장면에서는 제 색으로
            for (int i = from; i < b.Events.Count; i++)
            {
                var e = b.Events[i]; View v = null; bool ally = e.Src != null && e.Src.Def.Side == "ally";
                if (e.Dst != null) views.TryGetValue(e.Dst, out v);
                if (e.Type == "skill")
                {
                    yield return Home(away);
                    s = b.Skills.Values.First(k => k.Owner == e.Src.Def.Id && k.Name == e.Text); acting = ally;
                    var to = new List<View>();   // 이 기술에 맞거나 도움받는 사람들
                    for (int k = i + 1; k < b.Events.Count && b.Events[k].Type != "skill"; k++) { View w; if ((b.Events[k].Type == "hit" || b.Events[k].Type == "heal" || b.Events[k].Type == "guard") && b.Events[k].Src == e.Src && views.TryGetValue(b.Events[k].Dst, out w) && !to.Contains(w)) to.Add(w); }
                    if (ally && (s.Cost >= 2 || s.Bond > 0)) yield return s.Partner != "" ? CutIn(s, e.Src.Def, data.Units[s.Partner]) : CutIn(s, e.Src.Def);
                    else Banner(e.Src.Def.Name + "   " + e.Text, ally ? Ui.Star(e.Src.Def.Star) : Ui.Red);
                    yield return Cast(s, e.Src, views[e.Src], to, away);
                }
                else if (e.Type == "kept") { yield return Home(away); yield return Kept(e.Amount); }
                else if (e.Type == "backlash") { Banner("약속이 깨졌다    " + b.BrokenWhy, Ui.Red); Sound.Play("broken", 0); Whole("fx_vignette", Ui.A(Blood, .5f), 1); shake = 34; foreach (var u in b.Party) if (u.Alive) { Shatter(views[u].Center, 7, Blood); } yield return Wait(.6f); }
                else if (v == null) continue;
                else if (e.Type == "hit") yield return Impact(e, v, s, acting);
                else if (e.Type == "heal") { SetHp(e.Dst, e.HpAfter); if (e.Amount == 0) continue; Sound.Play("heal"); Motes(v.Center, 16, Leaf, 120, 260); Pop(v, "+" + e.Amount, "green", 130); yield return Wait(.18f); }
                else if (e.Type == "break") yield return Break(v);
                else if (e.Type == "down") yield return Down(e.Dst, v);
                else if (e.Type == "stunned") { Rise(Ui.Word(fx, "stop", v.Center.x, v.Center.y - 60, 60), 0, .9f); yield return Wait(.4f); }
            }
            yield return Wait(.25f);
            Zoom(focus, 1, .25f); yield return Home(away); yield return Wait(.27f);
        }

        /// 연출하는 동안 메뉴와 예고를 숨긴다. 끝나면 Draw 가 다시 그린다.
        IEnumerator Hide()
        {
            var all = quiet.Concat(new[] { hud }).ToList();
            for (float a = 1; a > 0; a -= Time.deltaTime * 6 * speed) { foreach (var g in all) if (g != null) g.alpha = a; yield return null; }
            foreach (var g in all) if (g != null) g.alpha = 0;
        }

        IEnumerator Cast(SkillDef s, Unit u, View me, List<View> to, List<View> away)
        {
            bool ally = u.Def.Side == "ally"; Color c = ally ? Dusk(u.Def.Star) : Shadow;
            Vector2 mid = to.Count == 0 ? new Vector2(960, 400) : to.Aggregate(Vector2.zero, (p, v) => p + v.Center) / to.Count;
            float way = ally ? 1 : -1; me.Root.SetSiblingIndex(fx.GetSiblingIndex() - 1);
            if (Melee.Contains(s.Id) && to.Count > 0)
            {   // 맞을 사람 앞까지 달려가서 때린다
                Zoom(mid, to.Count > 1 ? 1.12f : 1.28f, .3f);
                var go = new List<View> { me }; if (s.Partner != "") go.Add(views[b.Party.First(p => p.Def.Id == s.Partner)]);
                float ground = to.Average(v => v.Feet.y) + 8, near = to.Min(v => way * v.Feet.x) * way;
                for (int k = 0; k < go.Count; k++)
                {
                    var v = go[k]; v.Out = true; away.Add(v); float side = k == 0 ? -way * 210 : way * 210;
                    StartCoroutine(Dash(v, new Vector2(near + side - v.Feet.x, v.Feet.y - ground), .3f, s.Cost >= 2 || s.Power >= 1.6f ? 170 : 50));
                }
                yield return Wait(.32f); Puff(new Vector2(near - way * 230, ground - 10), 2, 26, new Color(.8f, .82f, .95f), 100);
                foreach (var v in go) StartCoroutine(Swing(v, way));
                yield return Wait(.14f);
            }
            else
            {
                Zoom(Vector2.Lerp(me.Center, mid, .6f), 1.1f, .3f); Flash(me.Center, 300, Ui.A(c, .7f), .4f);
                if (!me.Out) { me.Out = true; away.Add(me); }
                yield return Swing(me, way); yield return Wait(ally ? .1f : .2f);
            }
            foreach (var v in to) if (!ally) Smoke(v.Center, 2, 60);
            switch (s.Id)
            {
                case "s_basic": Slash(mid, 700, 32, c); yield return Wait(.12f); break;
                case "s_cleave": Slash(mid, 900, 32, c); yield return Wait(.14f); break;
                case "s_rain":
                    foreach (var v in to) for (int k = 0; k < 3; k++) { var p = v.Center + new Vector2(Random.Range(-130, 130f), Random.Range(-110, 110f)); Slash(p, Random.Range(320, 440f), Random.Range(50, 80f), c); yield return Wait(.06f); }
                    break;
                case "k_basic": Slash(mid + Vector2.up * -40, 760, 78, c); yield return Wait(.13f); Ring(mid + Vector2.up * 120, 460, c); break;
                case "k_bash": Sound.Play("guard"); for (int k = 0; k < 3; k++) { Ring(mid, 340 + k * 170, c); yield return Wait(.05f); } Burst(mid, 700, c); shake = 30; break;
                case "k_guard":
                    Sound.Play("guard"); foreach (var v in to) { Ring(v.Center, 430, c, true); Magic(v.Feet, 420, c, 1, .25f); }
                    yield return Wait(.6f); break;
                case "n_basic": yield return Shoot("fx_flare", me.Center + new Vector2(70, -10), mid, 210, c, .32f); Burst(mid, 420, c); break;
                case "n_heal": foreach (var v in to) { Magic(v.Center + Vector2.up * 150, 560, c, 1.1f, .35f); Beam(v.Feet, 150, 430, Leaf, .7f); } yield return Wait(.35f); break;
                case "n_burst": Magic(mid + Vector2.up * 190, 1150, c, 1.25f, .32f); yield return Wait(.45f); foreach (var v in to) { Beam(v.Feet, 170, 520, c, .6f); Burst(v.Center, 500, c); yield return Wait(.07f); } shake = 26; break;
                case "i_basic": for (int k = 0; k < 3; k++) { Burst(mid + Around(110), 330, c); yield return Wait(.075f); } break;
                case "i_mark": Sound.Play("mark"); Ring(mid, 760, c, true); Magic(mid, 520, c, .9f); yield return Wait(.42f); Flash(mid, 620, c, .4f); break;
                case "i_halt": Sound.Play("chain"); for (int k = 0; k < 4; k++) { var ch = Light("fx_cut", mid + Around(20), 760, 60, c, 28 + k * 43); Tween(ch, .9f, t => { ch.rectTransform.localScale = new Vector3(Out(Mathf.Clamp01(t * 4)), 1, 1); ch.color = Ui.A(c, Mathf.Clamp01((1 - t) * 2)); }); yield return Wait(.07f); } Ring(mid, 640, c, true); yield return Wait(.22f); break;
                case "p_ash":
                    for (int k = 0; k < 4; k++) { Slash(mid + Around(40), 640, k % 2 == 0 ? 35 : -145, k % 2 == 0 ? c : Dusk("맹세")); Burst(mid + Around(60), 330, k % 2 == 0 ? c : Dusk("맹세")); shake = 14; yield return Wait(.13f); }
                    yield return Wait(.12f); Slash(mid, 1200, 24, Dusk("맹세")); Burst(mid, 1000, c); shake = 60; break;
                case "p_rift":
                    Magic(new Vector2(480, 850), 1150, c, 1.5f, .3f); Magic(new Vector2(480, 850), 800, Dusk("저울"), 1.4f, .3f); foreach (var p in b.Party) if (p.Alive) Motes(views[p].Center, 8, Leaf, 100, 240);
                    yield return Wait(.6f); foreach (var v in to.Where(v => v.Center.x > 960)) { Beam(v.Feet, 210, 620, c, .65f); Burst(v.Center, 640, Dusk("저울")); } shake = 36; break;

                case "e_shard": for (int k = 0; k < 4; k++) StartCoroutine(Shoot(Shard, me.Center + Around(70), mid + Around(60), 150, c, .3f + k * .03f)); yield return Wait(.36f); break;
                case "e_shot": yield return Shoot("fx_flare", me.Center + new Vector2(-110, -130), mid, 210, Dusk("저울"), .34f); Burst(mid, 420, c); break;
                case "e_wave": Sound.Play("wave"); Magic(me.Center, 760, c, 1); yield return Wait(.3f); for (int k = 0; k < 3; k++) { Ring(me.Center, 1500 + k * 500, c); yield return Wait(.08f); } break;
                case "b_call": case "b_step": Sound.Play("rumble"); Smoke(me.Center + Vector2.up * 150, 9, 200); Ring(me.Center + Vector2.up * 200, 1500, c); shake = 34; yield return Wait(.45f); break;
                case "b_force": Sound.Play("force", 0); Magic(mid, 900, Blood, 1.3f); yield return Wait(.6f); Beam(to[0].Feet, 280, 760, Shadow, .8f); Burst(mid, 900, Blood); shake = 60; break;
                case "e_heavy": yield return Wait(.12f); Slash(mid, 1050, 70, Blood); shake = 40; yield return Wait(.1f); break;
                case "b_sweep": Slash(mid, 1300, 8, Blood); shake = 30; yield return Wait(.14f); break;
                default: Slash(mid, 760, Random.Range(20, 60f), Blood); yield return Wait(.12f); break;
            }
        }

        /// 당겨진 장면에서 화면 안에 남는 가로 위치
        float Inside(float x, float half) { float left = -field.anchoredPosition.x / zoom; return Mathf.Clamp(x, left + half, left + 1920 / zoom - half); }

        IEnumerator Impact(BattleEvent e, View v, SkillDef s, bool byAlly)
        {
            SetHp(e.Dst, e.HpAfter);
            bool foe = e.Dst.Def.Side == "foe"; float big = Mathf.Clamp01((float)e.Amount / e.Dst.Def.Hp * 2.5f); Color c = e.Src == null ? Blood : foe ? Dusk(e.Src.Def.Star) : Blood;
            Sound.Play(e.Text == "guard" ? "guard" : big > .4f || e.Weak ? "heavy" : "hit");
            // 맞은 순간 적은 하얗게, 아군은 얼굴이 보이도록 옅게 붉어진다
            var a = v.Art; var w = Light(a.name, Vector2.zero, 10, 10, Color.white, 0, a.transform); w.uvRect = a.uvRect; w.rectTransform.anchorMin = Vector2.zero; w.rectTransform.anchorMax = Vector2.one; w.rectTransform.sizeDelta = Vector2.zero; w.rectTransform.anchoredPosition = Vector2.zero;
            Tween(w, .26f, t => w.color = Ui.A(foe ? Color.Lerp(Color.white, c, t) : Blood, .7f * (1 - t)));
            StartCoroutine(Push(v, new Vector2((foe ? 1 : -1) * (26 + 60 * big), 0), .32f));
            Sparks(v.Center, 8 + (int)(16 * big), e.Weak ? Pale : c, 240 + 240 * big); if (e.Weak || big > .4f) Burst(v.Center, 360 + 420 * big, e.Weak ? Pale : c);
            shake = Mathf.Max(shake, 12 + 40 * big); if (!foe) Whole("fx_vignette", Ui.A(Blood, .12f + .3f * big), .55f);
            Pop(v, e.Amount.ToString(), foe ? e.Weak ? "gold" : "white" : "red", 118 + 62 * big, e.Weak);
            float keep = zoom; zoom = keep * (1 + .03f + .05f * big); yield return Wait(.05f + .07f * big); zoom = keep;   // 타격 순간 살짝 멈춘다
            yield return Wait(s != null && (s.Target == "foes" || s.Target == "allies" || s.Bond > 0) ? .09f : .26f);
        }

        IEnumerator Break(View v)
        {
            Sound.Play("break"); Zoom(v.Center, 1.4f, .12f); Shatter(v.Center, 26, new Color(.75f, .88f, 1)); Burst(v.Center, 820, Pale); shake = 44;
            v.Art.color = new Color(.62f, .62f, .8f, .9f); v.Tilt = -7;
            Rise(Ui.Word(fx, "broken", Inside(v.Center.x, 120), v.Center.y + 62, 92), 0, 1.1f);
            yield return Wait(.85f);
        }

        /// 터지지 않고 빛이 되어 올라간다. 죽이는 것이 아니라 약속을 끝내 주는 장면이라서.
        IEnumerator Down(Unit u, View v)
        {
            bool foe = u.Def.Side == "foe"; v.Alive = false; Sound.Play(foe ? "rise" : "fall");
            if (foe) { Motes(v.Center, 46, Pale, 170, 480); Beam(v.Feet, 170, 560, Pale, .9f); }
            for (float t = 0; t < 1; t += Time.deltaTime * speed * 1.5f) { v.Art.color = foe ? Ui.A(v.Art.color, 1 - t) : Color.Lerp(Color.white, new Color(.2f, .2f, .28f, .85f), t); if (!foe) v.Tilt = 80 * t * t; yield return null; }
            if (foe) { v.Art.color = Color.clear; v.Root.gameObject.SetActive(false); }
            yield return Wait(.25f);
        }

        /// 약속을 지키면 서울 쪽에서 금빛이 번진다.
        IEnumerator Kept(int mana)
        {
            Sound.Play("kept", 0); Zoom(new Vector2(960, 480), 1, .2f); Banner("약속을 지켰다    마력 +" + mana + "   유대 +1", Ui.Gold);
foreach (var u in b.Party) if (u.Alive) Motes(views[u].Center, 7, Ui.Gold, 110, 260);
            yield return Wait(1);
        }

        WaitForSeconds Wait(float s) { return new WaitForSeconds(s / speed); }

        void Banner(string text, Color c)
        {
            var old = over.Find("알림"); if (old != null) { old.name = "지난 알림"; Destroy(old.gameObject); }
            var g = Ui.Ribbon(over, "알림", 0, 70, 900, 74, 40, new Color(.02f, .02f, .08f, .95f), Clear0);
            Ui.Ribbon(g.transform, "선", 0, 72, 840, 3, 0, c, Ui.A(c, 0));
            Ui.Heavy(g.transform, text, 60, 10, 800, 60, 34, c);
        }

        void Pop(View at, string text, string color, float h, bool weak = false)
        {
            float x = Inside(at.Center.x + Random.Range(-20, 20f), 150), y = at.Id.StartsWith("sd_") ? at.Feet.y - at.H - 20 : at.Center.y - 40, side = Random.Range(-30, 30f);
            var g = Ui.Number(fx, text, x, y, h, color); float w = g.rectTransform.sizeDelta.x + h; var ink = Ui.Picture(g.transform, "nt_ink", h * -.5f, h * .1f, w, h * .8f); ink.uvRect = new Rect(0, 0, 1, 1); ink.color = Ui.A(Murk, .8f); ink.transform.SetAsFirstSibling();   // 어두운 번짐이 깔려 숫자가 읽힌다
            Rise(g, side, 1);
            if (weak) Rise(Ui.Word(fx, "weak", x, y - h * .44f, 56), side, 1);
        }
        /// 톡 튀어나와 잠깐 머물다 떠오르며 사라진다.
        void Rise(Graphic g, float side, float time)
        {
            var t = g.rectTransform; var p = t.anchoredPosition; var group = g.GetComponent<CanvasGroup>();
            Tween(g, time, k =>
            {
                float pop = Mathf.Clamp01(k * 8); t.localScale = Vector3.one * (pop < 1 ? Mathf.Lerp(.8f, 1.06f, Out(pop)) : 1 + .06f * Mathf.Pow(1 - Mathf.Clamp01((k - .125f) * 7), 2));
                t.anchoredPosition = p + new Vector2(side * k, 70 * k * k); group.alpha = Mathf.Clamp01((1 - k) * 3.5f);
            });
        }
    }
}

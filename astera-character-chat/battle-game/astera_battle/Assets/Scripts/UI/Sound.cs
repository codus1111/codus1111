using System.Collections.Generic;
using UnityEngine;

namespace Astera.UI
{
    /// 소리. 파일은 Sim/make_sound.py 가 만든다. 배경음은 화면이 바뀌면 부드럽게 넘어가고, 같은 곡이면 끊기지 않는다.
    public class Sound : MonoBehaviour
    {
        const float Tune = .75f;   // 배경음은 효과음보다 뒤에 깔린다
        static readonly string[] Steps = { "꺼짐", "작게", "크게" }; static readonly float[] Loud = { 0, .4f, 1 };
        static Sound me; static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); static readonly Dictionary<string, float> last = new Dictionary<string, float>();
        public static readonly HashSet<string> Used = new HashSet<string>();   // 자동 점검이 무엇이 났는지 본다
        readonly AudioSource[] hits = new AudioSource[10]; readonly AudioSource[] songs = new AudioSource[2]; int next, on; string song = ""; readonly int[] level = { 2, 2 };   // 배경음, 효과음

        static Sound Me
        {
            get
            {
                if (me != null) return me;
                me = new GameObject("소리").AddComponent<Sound>();
                for (int i = 0; i < me.hits.Length; i++) me.hits[i] = me.gameObject.AddComponent<AudioSource>();
                for (int i = 0; i < 2; i++) { me.songs[i] = me.gameObject.AddComponent<AudioSource>(); me.songs[i].loop = true; me.songs[i].volume = 0; if (!Application.isBatchMode) me.level[i] = Mathf.Clamp(PlayerPrefs.GetInt("sound" + i, 2), 0, 2); }
                return me;
            }
        }
        static AudioClip Clip(string name)
        {
            AudioClip c; if (clips.TryGetValue(name, out c)) return c;
            c = clips[name] = Resources.Load<AudioClip>("sound/" + name); if (c == null) Debug.LogError("소리가 없습니다: sound/" + name); return c;
        }

        /// 짧은 소리. 파일의 크기는 모두 같게 맞춰 두었고, 커서만 올려도 나는 소리(over)만 작게 낸다. 같은 소리가 겹치면 하나만 내고, 높이를 조금씩 바꿔 기계처럼 들리지 않게 한다.
        public static void Play(string name, float vary = .06f)
        {
            float was; if (last.TryGetValue(name, out was) && Time.unscaledTime - was < .045f) return;
            last[name] = Time.unscaledTime; Used.Add(name); var c = Clip(name); if (c == null || Me.level[1] == 0) return;
            var s = me.hits[me.next++ % me.hits.Length]; s.clip = c; s.pitch = Random.Range(1 - vary, 1 + vary); s.volume = (name == "over" ? .4f : 1) * Loud[me.level[1]]; s.Play();
        }
        /// 배경음. 빈 이름이면 조용해진다.
        public static void Music(string name)
        {
            if (Me.song == name) return; me.song = name; me.on = 1 - me.on; if (name == "") return;
            Used.Add(name); var s = me.songs[me.on]; s.clip = Clip(name); s.Play();
        }
        void OnApplicationFocus(bool front) { AudioListener.pause = !front; }   // 다른 창을 보는 동안은 조용히
        void Update()
        {
            for (int i = 0; i < 2; i++)
            {
                float to = i == on && song != "" ? Tune * Loud[level[0]] : 0; songs[i].volume = Mathf.MoveTowards(songs[i].volume, to, Time.unscaledDeltaTime * Tune / 1.2f);
                if (i != on && songs[i].volume == 0 && songs[i].isPlaying) songs[i].Stop();
            }
        }

        /// 배경음과 효과음 단추. 누를 때마다 크게 → 작게 → 꺼짐
        public static void Buttons(Transform parent, float x, float y, float w, float h, float dx, float dy)
        {
            for (int i = 0; i < 2; i++)
            {
                int k = i; UnityEngine.UI.Button b = null; System.Func<string> text = () => (k == 0 ? "배경음 " : "효과음 ") + Steps[Me.level[k]];
                b = Ui.TextButton(parent, text(), x + dx * i, y + dy * i, w, h, 24, false, () =>
                {
                    me.level[k] = (me.level[k] + 2) % 3; if (!Application.isBatchMode) { PlayerPrefs.SetInt("sound" + k, me.level[k]); PlayerPrefs.Save(); }
                    b.GetComponentInChildren<UnityEngine.UI.Text>().text = text(); if (k == 1) Play("hit");   // 바꾼 크기를 바로 들려준다
                });
                b.name = k == 0 ? "배경음" : "효과음";
            }
        }
    }
}

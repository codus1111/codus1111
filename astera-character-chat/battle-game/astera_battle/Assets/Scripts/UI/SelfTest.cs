using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Astera.Battle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Astera.UI
{
    /// 실행 파일에 "-selftest 폴더 [씨앗]" 을 붙이면, 사람이 누르는 단추를 똑같이 눌러 마지막 밤까지 진행하고 화면을 저장한다.
    /// 씨앗이 홀수면 낮에 키우고 사고 뽑으며, 짝수면 성장 없이, 0이면 아무것도 하지 않고 져 본다. 3은 앞 절반, 5는 뒤 절반을 맡는다. 100보다 크면 실제 빠르기로 2장과 3장의 연출을 연속으로 찍는다.
    public class SelfTest : MonoBehaviour
    {
        string dir; int seed = 3, shots; bool chain; string lastPress = ""; GameUI ui; readonly HashSet<string> seen = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod]
        static void Boot()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-balance");
            if (i >= 0)
            {
                string tables = System.Environment.GetEnvironmentVariable("TABLES");   // 다시 빌드하지 않고 바꾼 표로 잰다
                var d = BattleData.Load(n => tables != null ? File.ReadAllText(tables + "/" + n + ".csv") : Resources.Load<TextAsset>("tables/" + n).text);
                File.WriteAllText(a[i + 1], Campaign.Run(d, int.Parse(a[i + 2]), int.Parse(a[i + 3]), int.Parse(a[i + 4]))); Application.Quit(0); return;
            }
            i = System.Array.IndexOf(a, "-selftest");
            if (i < 0) return;
            var t = new GameObject("자동 점검").AddComponent<SelfTest>(); t.dir = a[i + 1];
            if (a.Length > i + 2) int.TryParse(a[i + 2], out t.seed);
        }

        void Note(string s) { File.AppendAllText(dir + "/result.txt", s + "\n"); }

        IEnumerator Start()
        {
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Exception || t == LogType.Error) { Note("오류: " + m + "\n화면 " + (ui != null ? ui.Screen : "") + ", 직전에 누른 것 " + lastPress + "\n" + s); Application.Quit(1); } };
            ui = FindAnyObjectByType<GameUI>(); ui.Keep = false; ui.Guided = seed == 2008 || seed >= 1000 && seed <= 1005; ui.GuideKey = "testguide" + seed; PlayerPrefs.DeleteKey(ui.GuideKey); ui.speed = 30; ui.seed = seed == 0 ? 1 : seed; ui.Title();   // 이 컴퓨터에 실제 저장이 있어도 없는 것처럼 제목을 다시 그린다
            while (!Application.isBatchMode && !UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
            yield return null; yield return null;
            if (seed == 300) { yield return Touch(); yield break; }
            if (seed == 2008) { yield return Lesson(); yield break; }
            if (seed == 2009) { yield return Corners(); yield break; }
            if (seed == 2000 || seed == 2007) { yield return Look(); yield break; }
            if (seed == 1000) { chain = true; for (seed = 1001; seed <= 1005; seed++) yield return Clicks(); Application.Quit(0); yield break; }   // 창 하나로 다섯 곳을 이어서 약 10분
            if (seed > 1000) { yield return Clicks(); yield break; }
            if (seed > 100) { yield return Film(); yield break; }
            yield return Once("제목"); yield return Press("시작하기");
            int nights = 0, last = seed == 3 ? 10 : 20;
            if (seed == 5) { ui.Progress.Cleared.AddRange("1-1 1-2 1-3 1-4 1-5 2-1 2-2 2-3 2-4 2-5".Split(' ')); foreach (var m in ui.Progress.Members) { m.Level = 6; m.Bond = 1; } }   // 뒤 절반만
            while (ui.Progress.Cleared.Count < last)
            {
                if (++nights > 45) { Debug.LogError("너무 오래 걸립니다."); yield break; }
                yield return Once("낮" + nights); yield return Daytime(seed % 2 == 1, nights);
                if (seed % 2 == 1) { var f = ui.Progress.Bag.FirstOrDefault(o => o.Count > 0 && (o.Id.StartsWith("f_") || o.Id.StartsWith("d_"))); if (f != null) { yield return Press("간식 고르기"); yield return Once("간식"); yield return Press("간식 " + f.Id); } }
                yield return Press("출발");
                string st = ui.Battle.Stage.Id;
                for (int guard = 0; ui.Screen != "결과"; guard++)
                {
                    if (guard > 20000) { Debug.LogError("진행이 멈췄습니다: " + ui.Screen); yield break; }
                    if (ui.Screen == "이야기") { yield return Once("이야기" + st + (ui.Battle.Round > 1 ? "_전투중" : "")); if (Find("다음") != null) yield return Press("다음"); continue; }
                    if (ui.Busy || ui.Screen != "전투") { yield return null; continue; }
                    var b = ui.Battle;
                    if (seed == 0) { yield return Press(b.Phase == Phase.Promise ? "약속 안 함" : "우리 차례 끝내기"); continue; }
                    if (b.Phase == Phase.Promise) { yield return Once("약속" + st + (b.Foes.Count > 1 && st == "3-8" ? "_소환" : "")); yield return Press("약속 " + Pick(b)); }
                    else yield return PlayAct(b, st);
                }
                yield return Once("결과" + st + (ui.Battle.Phase == Phase.Won ? "" : "_패배"));
                Note(st + ": " + ui.Battle.Phase + ", " + ui.Battle.Round + "라운드, 전투력 " + ui.Progress.Power());
                if (seed == 4 && ui.Battle.Phase == Phase.Lost) { if (ui.Progress.Cleared.Count < 8) Debug.LogError("너무 일찍 막혔습니다."); Note("키우지 않으면 막히는 것 확인"); Application.Quit(0); yield break; }
                yield return Press("홈으로");
                if (seed == 0)
                {
                    if (ui.Progress.Lost != 1 || ui.Progress.Light == 0 || ui.Progress.Day != 2) Debug.LogError("진 밤의 처리가 잘못됐습니다.");
                    yield return Press("메뉴 활동"); yield return Press("활동 work"); while (ui.Screen == "이야기") { if (Find("다음") != null) yield return Press("다음"); else yield return null; }
                    if (ui.Progress.Money == 0) Debug.LogError("은화를 받지 못했습니다."); Note("패배한 다음 날 확인"); Application.Quit(0); yield break;
                }
            }
            Note("끝까지 진행 완료, " + nights + "밤, 안 난 소리: " + string.Join(" ", Resources.LoadAll<AudioClip>("sound").Select(c => c.name).Where(c => !Sound.Used.Contains(c))));
            Application.Quit(0);
        }

        IEnumerator Daytime(bool grow, int n)
        {
            if (!grow) yield break; var p = ui.Progress;
            if (!p.Rested)
            {
                var t = p.Today(); yield return Press("메뉴 활동"); if (n < 9) yield return Once("오늘의활동" + n); yield return Press("활동 " + t[n % t.Count].Id);
                while (ui.Screen == "이야기") { yield return Once("활동" + n); if (Find("다음") != null) yield return Press("다음"); else yield return null; }
            }
            var pair = ui.Progress.Data.Pairs.LastOrDefault(p.CanPair); if (pair != null && p.Pair == "") { yield return Press("메뉴 짝"); yield return Press("짝 " + pair.Id); yield return Once("짝"); yield return Press("메뉴 홈"); }
            var mix = p.Bag.Where(o => o.Count > 0 && o.Id.StartsWith("f_")).Take(2).ToList();
            if (mix.Count == 2) { yield return Press("메뉴 부엌"); foreach (var o in mix) yield return Press("재료 " + o.Id); yield return Press("섞기"); yield return Once("부엌"); yield return Press("메뉴 홈"); }
            if (n == 2 || n == 6) { yield return Press("프로필"); yield return Press("대표 noel"); yield return Once("프로필" + n); yield return Press("메뉴 홈"); }
            yield return Press("메뉴 상점"); if (n == 1) yield return Once("상점_첫날");
            while (p.CanDraw) yield return Press("뽑기"); if (n % 5 == 0) yield return Once("상점" + n); yield return Press("메뉴 홈");
            foreach (var m in p.Members.OrderBy(x => x.Level).ToList())
            {
                yield return Press("메뉴 인물"); yield return Press("인물 " + m.Id); if (p.CanRaise(m)) yield return Press("성장");
                if (p.CanTrait(m) && m.Trait == "") yield return Press("특기 " + (m.Id == "serafin" ? "t_finish" : m.Id == "kaien" ? "t_rush" : m.Id == "noel" ? "t_over" : "t_note"));
                var o = p.Bag.FirstOrDefault(x => x.Id == m.Gear); if (o != null && p.CanPlus(o)) yield return Press("강화 " + o.Id);
                if (n % 5 == 0) yield return Once("인물" + n + "_" + m.Id); yield return Press("메뉴 홈");
            }
        }

        /// 씨앗 2008: 처음 켠 사람처럼 길잡이를 끝까지 따라가며 찍는다. 밝은 곳 밖이 눌리거나, 두 번 나오거나, 빠지는 단계가 있으면 오류다.
        IEnumerator Lesson()
        {
            System.Func<string[]> done = () => PlayerPrefs.GetString(ui.GuideKey, "").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            yield return Press("시작하기"); var ids = ui.Progress.Data; int n = 0;
            for (int guard = 0; done().Length < ids.Guides.Count || Find("길잡이 끄기") != null; guard++)
            {
                if (guard > 20000) { Debug.LogError("길잡이가 끝나지 않습니다. 본 것: " + string.Join(" ", done())); yield break; }
                if (ui.Screen == "이야기") { if (Find("건너뛰기") != null) yield return Press("건너뛰기"); else yield return null; continue; }
                if (ui.Screen == "전투" && ui.Busy || ui.Screen == "전환") { yield return null; continue; }
                if (Find("길잡이 끄기") != null)
                {
                    yield return Once("길잡이" + n++); bool read = Find("길잡이 다음") != null;
                    var open = FindObjectsByType<Button>().Where(x => x.isActiveAndEnabled && x.interactable && x.name != "길잡이 끄기" && Top(x)).ToList();
                    Note((read ? "읽기" : "누르기 " + done().Last()) + "\t눌리는 곳: " + string.Join(", ", open.Select(x => x.name)));
                    if (open.Count == 0 || read && open.Count > 1) { Debug.LogError("길잡이가 막는 곳이 잘못됐습니다."); yield break; }
                    yield return Press(open.OrderBy(x => x.name.StartsWith("기술 ") && !x.name.EndsWith("basic") || x.name == "약속 안 함" ? 1 : 0).First().name); continue;
                }
                if (ui.Screen == "결과") yield return Press("홈으로");
                else if (ui.Screen == "인물" || ui.Screen == "밤") yield return Press("메뉴 홈");
                else if (ui.Screen == "낮") yield return Press(ui.Progress.Cleared.Count > 0 && !done().Contains("star") ? "메뉴 밤" : "출발");
                else if (ui.Battle.Phase == Phase.Promise) yield return Press("약속 " + Pick(ui.Battle)); else yield return PlayAct(ui.Battle, "9");
            }
            var got = done(); if (got.Distinct().Count() != got.Length) Debug.LogError("같은 길잡이가 두 번 나왔습니다."); Note("순서 " + string.Join(" ", got));
            ui.Title(); yield return Once("제목"); yield return Press("시작하기"); if (Find("길잡이 끄기") != null) Debug.LogError("처음부터 다시 했더니 길잡이가 또 나옵니다.");
            ui.Title(); yield return Press("게임 방법"); foreach (var h in ui.Progress.Data.Helps) { yield return Press("방법 " + h.Id); yield return Once("방법_" + h.Id); } yield return Press("길잡이 다시 켜기"); yield return Press("시작하기"); if (Find("길잡이 끄기") == null) Debug.LogError("다시 켰는데 길잡이가 안 나옵니다.");
            yield return Press("길잡이 끄기"); yield return Press("게임 방법"); yield return Press("닫기"); yield return Press("메뉴 상점"); if (Find("길잡이 끄기") != null) Debug.LogError("껐는데 길잡이가 또 나옵니다.");
            PlayerPrefs.DeleteKey(ui.GuideKey); PlayerPrefs.Save(); Note("길잡이 확인 완료"); Application.Quit(0);
        }

        /// 씨앗 2009: 예전 저장 이어하기, 싸우다 끄기, 연출 중에 누르기, 키보드처럼 한 번씩은 겪지만 다른 점검이 지나치는 곳
        IEnumerator Corners()
        {
            int bad = 0; System.Action<bool, string> check = (ok, what) => { Note((ok ? "맞음  " : "문제  ") + what); if (!ok) bad++; };
            System.Func<string, string> label = n => Find(n) == null ? "" : Find(n).GetComponentInChildren<Text>().text;
            ui.SaveKey = "test2009"; ui.Keep = true;   // 별 목표가 생기기 전 판의 저장
            PlayerPrefs.SetString(ui.SaveKey, "{\"Day\":7,\"Light\":8,\"Money\":8,\"Nights\":6,\"Lost\":0,\"Kept\":9,\"Seed\":5,\"Dry\":0,\"Rested\":false,\"Food\":\"\",\"Pair\":\"\",\"Title\":\"new\",\"Face\":\"serafin\",\"Cleared\":[\"1-1\",\"1-2\",\"1-3\",\"1-4\",\"1-5\",\"2-1\"],\"Done\":[\"serafin1\"],\"Recipes\":[],\"Members\":[{\"Id\":\"serafin\",\"Trait\":\"t_wide\",\"Gear\":\"g_pin\",\"Level\":6,\"Bond\":1},{\"Id\":\"kaien\",\"Trait\":\"\",\"Gear\":\"\",\"Level\":4,\"Bond\":0},{\"Id\":\"noel\",\"Trait\":\"\",\"Gear\":\"\",\"Level\":3,\"Bond\":0},{\"Id\":\"iris\",\"Trait\":\"\",\"Gear\":\"\",\"Level\":3,\"Bond\":0}],\"Bag\":[{\"Id\":\"g_pin\",\"Count\":1,\"Plus\":1},{\"Id\":\"f_redbean\",\"Count\":1,\"Plus\":0}]}");
            ui.Title(); yield return Press("이어하기"); var p = ui.Progress; check(p.Day == 7 && p.Cleared.Count == 6 && p.Stars.Count == 0 && p.Next.Id == "2-2", "예전 저장을 이어한다");
            foreach (var n in new[] { "메뉴 인물", "메뉴 활동", "메뉴 짝", "메뉴 부엌", "메뉴 상점", "메뉴 밤" }) { yield return Press(n); ui.Keys(true, false, false); yield return null; check(ui.Screen == "낮", n + "에서 Esc 로 홈"); }
            yield return Press("간식 고르기"); yield return Press("간식 f_redbean"); yield return Press("출발");
            for (int k = 0; k < 9999 && ui.Screen != "전투"; k++) { ui.Keys(false, true, false); yield return null; } check(ui.Screen == "전투", "스페이스로 이야기를 넘긴다");
            var saved = JsonUtility.FromJson<Progress>(PlayerPrefs.GetString(ui.SaveKey)); check(saved.Food == "f_redbean" && saved.Has("f_redbean") != null, "싸우다 게임을 꺼도 간식이 남는다");
            foreach (var x in ui.Battle.Foes.Select((f, i) => "적 " + i)) foreach (var y in new[] { "게임 방법", "중단하기" }) check(!Cross(Find(x).transform.parent.Find("예고칸"), Find(y).transform), y + " 단추가 " + x + "의 예고를 가리지 않는다");
            ui.Keys(true, false, false); yield return null; check(Find("계속하기") != null, "Esc 로 멈춘다"); yield return Once("멈춤"); foreach (var n in new[] { "배경음", "효과음" }) { var got = new List<string>(); for (int k = 0; k < 3; k++) { yield return Press(n); got.Add(label(n)); } check(string.Join(",", got) == n + " 작게," + n + " 꺼짐," + n + " 크게", n + " 단추가 작게, 꺼짐, 크게로 돈다"); } yield return Press("게임 방법"); ui.Keys(true, false, false); yield return null; check(Find("닫기") == null && Find("계속하기") != null, "Esc 는 게임 방법만 닫는다"); ui.Keys(true, false, false); yield return null; yield return null; check(Find("계속하기") == null, "Esc 로 계속한다");
            while (!ui.Battle.Offers.Any(o => o.Name.Contains("{0}"))) { ui.seed++; yield return Press("중단하기"); yield return Press("다시 하기"); while (ui.Screen != "전투") { ui.Keys(false, true, false); yield return null; } }
            var protect = ui.Battle.Offers.FirstOrDefault(o => o.Name.Contains("{0}")); yield return Press("약속 " + (protect ?? ui.Battle.Offers[0]).Id);
            check(protect != null && !ui.Battle.Record.Any(r => r.Contains("{0}")), "플레이 기록에 약속의 대상과 숫자가 적힌다");
            foreach (var u in ui.Battle.Party.Where(u => u.Def.Id == "kaien")) u.Hp = 0; ui.Battle.Bond = 3; ui.speed = 3; yield return Press("빠르기"); check(label("빠르기").Contains("2배"), "빠르기 글자가 바뀐다"); yield return Press("빠르기");
            var joint = ui.Battle.Skills.Values.First(s => s.Owner == "serafin" && s.Partner == "kaien"); ExecuteEvents.Execute(Find("기술 " + joint.Id).gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler); yield return null;
            check(FindObjectsByType<Text>().Any(t => t.text == "함께 쓸 사람이 쓰러졌습니다"), "쓰러진 사람과의 합동기는 쓰러졌다고 알린다");
            ui.Keys(false, true, false); yield return null; check(ui.Busy, "스페이스로 차례를 끝낸다"); yield return Press("빠르기"); check(label("빠르기").Contains("2배"), "연출 중에 눌러도 빠르기 글자가 바뀐다");
            if (Find("게임 방법") != null) yield return Press("게임 방법"); check(Find("닫기") == null, "연출 중에는 게임 방법이 열렸다가 저절로 닫히지 않는다");
            ui.speed = 30; while (ui.Busy || ui.Screen == "이야기") { ui.Keys(false, true, false); yield return null; }
            yield return Press("중단하기"); yield return Press("홈으로 나가기"); check(p.Food == "f_redbean", "나가면 간식을 돌려받는다");
            ui.Guided = true; PlayerPrefs.SetString(ui.GuideKey, string.Join(" ", p.Data.Guides.Select(g => g.Id))); yield return Press("게임 방법"); yield return Press("길잡이 다시 켜기"); check(Find("길잡이 끄기") != null, "길잡이를 다시 켜면 바로 나온다"); if (Find("길잡이 끄기") != null) yield return Press("길잡이 끄기"); ui.Guided = false;
            foreach (var s in p.Data.Stages.Take(19)) if (!p.Cleared.Contains(s.Id)) p.Cleared.Add(s.Id); foreach (var id in new[] { "3-1", "3-5" }) {
                yield return Press("메뉴 밤"); yield return Press("3장"); yield return Press("밤 " + id); yield return Press("출발"); while (ui.Screen != "전투") { ui.Keys(false, true, false); yield return null; }
                for (int i = 0; i < ui.Battle.Foes.Count; i++) foreach (var y in new[] { "게임 방법", "중단하기" }) check(!Cross(Find("적 " + i).transform.parent.Find("예고칸"), Find(y).transform), id + " " + y + " 단추가 적 " + i + "의 예고를 가리지 않는다");
                yield return Once("가림" + id); yield return Press("중단하기"); yield return Press("홈으로 나가기"); }
            // 시작과 끝 장면, 약속을 못 지킨 이유, 진 이유와 키우기 안내
            yield return Press("출발"); ui.speed = 1; while (Find("장면 넘기기") == null) { if (Find("건너뛰기") != null) yield return Press("건너뛰기"); else yield return null; }
            check(ui.Busy && Find("길잡이 끄기") == null, "시작 장면이 뜬 동안에는 전투가 눌리지 않는다"); yield return new WaitForSeconds(.8f); yield return Once("시작장면"); ui.Keys(false, true, false); yield return null; yield return null; check(ui.Screen == "전투" && !ui.Busy, "스페이스로 시작 장면을 넘긴다"); ui.speed = 30;
            ui.Battle.Offers = p.Data.Promises; ui.Battle.ProtectTarget = ui.Battle.Party[0]; ui.Battle.ChoosePromise(p.Data.Promises.First(x => x.Id == "break")); ui.Keys(false, true, false); while (ui.Busy || ui.Screen != "전투") { ui.Keys(false, true, false); yield return null; }
            check(ui.Battle.BrokenWhy != null && FindObjectsByType<Text>().Any(t => t.text == ui.Battle.BrokenWhy), "약속을 못 지킨 이유가 남는다: " + ui.Battle.BrokenWhy); yield return Once("못지킨이유");
            yield return Press("약속 " + ui.Battle.Offers[0].Id); ui.Battle.Promise = p.Data.Promises.First(x => x.Id == "damage"); yield return Press("기술 s_basic");
            var sum = FindObjectsByType<Text>().FirstOrDefault(t => t.text.StartsWith("지금까지 0 / ")); string said = sum == null ? "" : sum.text; yield return Once("피해합계_고름"); yield return Press("적 0"); while (ui.Busy) yield return null;
            check(ui.Battle.DamageDealt > 0 && said.Contains("이 기술까지 쓰면 " + ui.Battle.DamageDealt + "<"), "미리 말한 피해 합계가 실제와 같다: " + ui.Battle.DamageDealt); yield return Once("피해합계_쓴뒤"); p.Light = 60; foreach (var u in ui.Battle.Party) u.Hp = 1; foreach (var f in ui.Battle.Foes) { f.Intent = p.Data.Skills["b_sweep"]; f.IntentTarget = null; }
            ui.Keys(false, true, false); while (Find("장면 넘기기") == null) yield return null; ui.speed = 1; yield return new WaitForSeconds(.8f); yield return Once("끝장면"); ui.speed = 30; while (ui.Screen != "결과") yield return null;
            Note(string.Join(" / ", ui.Battle.Verdict())); yield return Once("진결과"); yield return Press("인물 키우기"); check(ui.Screen == "인물", "결과에서 바로 인물 키우기로 간다"); yield return Press("메뉴 홈");
            yield return Press("출발"); while (ui.Screen != "전투") { ui.Keys(false, true, false); yield return null; }
            yield return Press("약속 안 함"); ui.Battle.Foes[0].Hp = 1; yield return Press("기술 s_basic"); yield return Press("적 0"); while (ui.Screen != "이야기" && ui.Screen != "결과") yield return null;
            check(ui.Screen == "이야기" && JsonUtility.FromJson<Progress>(PlayerPrefs.GetString(ui.SaveKey)).Cleared.Contains("3-8"), "이긴 뒤 이야기를 보다 꺼도 승리가 남는다");
            PlayerPrefs.DeleteKey(ui.SaveKey); PlayerPrefs.DeleteKey(ui.GuideKey); PlayerPrefs.Save(); if (bad > 0) Debug.LogError(bad + "곳이 잘못됐습니다."); else { Note("구석 확인 완료"); Application.Quit(0); }
        }
        static bool Cross(Transform a, Transform b)
        {
            var p = new Vector3[4]; var q = new Vector3[4]; ((RectTransform)a).GetWorldCorners(p); ((RectTransform)b).GetWorldCorners(q);
            return p[0].x < q[2].x && q[0].x < p[2].x && p[0].y < q[2].y && q[0].y < p[2].y;
        }

        /// 게임 창을 띄우지 않고 주요 화면만 찍는다: Astera.exe -batchmode -selftest 폴더 2000
        IEnumerator Look()
        {
            if (seed == 2007)   // 2-7: 파수가 붙인 감시 표식과 다음 라운드 기사의 예고를 찍는다
            {
                yield return Press("시작하기"); foreach (var x in ui.Progress.Data.Stages.Take(11)) ui.Progress.Cleared.Add(x.Id); foreach (var m in ui.Progress.Members) m.Level = 6;
                yield return Press("출발");
                while (ui.Screen == "이야기") { if (Find("건너뛰기") != null) yield return Press("건너뛰기"); else yield return null; }
                while (ui.Busy) yield return null; yield return Press("약속 " + ui.Battle.Offers[0].Id); yield return Press("우리 차례 끝내기");
                while (ui.Battle.Round < 2 || ui.Busy || ui.Screen == "이야기") { if (Find("건너뛰기") != null) yield return Press("건너뛰기"); else yield return null; }
                Note("기록 " + ui.Battle.Record.Count + "줄, 의도 " + ui.Battle.Record.Count(x => x.Contains("\t의도\t")) + ", 약속 " + ui.Battle.Record.Count(x => x.Contains("\t약속\t")) + ", 판정 " + ui.Battle.Record.Count(x => x.Contains("\t판정\t")));
                Note("밤 " + ui.Battle.Stage.Id + " 표식 " + string.Join(",", ui.Battle.Party.Where(u => u.Watched).Select(u => u.Def.Name)) + " 기사 " + ui.Battle.Foes.First(f => f.Def.Id == "knight").Intent.Name);
                yield return Once("표식"); Application.Quit(0); yield break;
            }
            yield return Press("시작하기"); ui.Progress.Light = 128; ui.Progress.Money = 24; yield return Press("프로필"); yield return Press("메뉴 홈"); yield return Once("낮"); foreach (var f in new[] { "all", "kaien", "noel", "iris", "serafin" }) { yield return Press("프로필"); yield return Press("대표 " + f); yield return Once("대표_" + f); yield return Press("메뉴 홈"); yield return Once("홈_" + f); }
            yield return Press("메뉴 활동"); yield return Once("활동"); yield return Press("메뉴 홈"); yield return Press("메뉴 상점"); yield return Press("상품 g_pin"); yield return Press("메뉴 인물"); yield return Press("인물 serafin"); if (ui.Progress.Members[0].Gear != "g_pin") yield return Press("물건 g_pin"); yield return Once("인물"); yield return Press("메뉴 홈");
            yield return Press("메뉴 상점"); yield return Once("상점"); yield return Press("메뉴 홈"); ui.Progress.Cleared.Add("1-1"); yield return Press("메뉴 인물"); yield return Press("메뉴 밤"); yield return Once("밤"); ui.Progress.Cleared.Clear(); yield return Press("메뉴 홈"); yield return Press("출발");
            while (ui.Screen == "이야기") { if (Find("건너뛰기") != null) yield return Press("건너뛰기"); else yield return null; }
            while (ui.Busy) yield return null; yield return Once("약속"); yield return Press("약속 " + ui.Battle.Offers[0].Id); yield return Once("차례"); yield return Press("기술 s_cleave"); yield return Once("고른기술");
            Application.Quit(0);
        }
        /// 카메라로 화면을 한 장 그려 읽는다. 창이 없으면 화면 저장이 안 되기 때문이다
        static Texture2D Quiet()
        {
            var c = FindAnyObjectByType<Canvas>().rootCanvas; var rt = new RenderTexture(1920, 1080, 24); var cam = new GameObject("촬영").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.targetTexture = rt;
            c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 10; Canvas.ForceUpdateCanvases(); cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t.Apply(); RenderTexture.active = null; c.renderMode = RenderMode.ScreenSpaceOverlay; Destroy(cam.gameObject); return t;
        }

        /// 보이는 단추를 덜 눌러 본 것부터 누르며 돌아다닌다. 씨앗 1001은 처음부터, 1002는 2장 앞, 1003은 3장 앞, 1004는 보스 앞, 1005는 모두 깬 뒤.
        IEnumerator Clicks()
        {
            ui.SaveKey = "test" + seed; PlayerPrefs.DeleteKey(ui.SaveKey); ui.Keep = true; ui.speed = 12; if (chain) { for (float w = Time.realtimeSinceStartup + 30; ui.Busy && Time.realtimeSinceStartup < w;) yield return null; ui.Title(); } Note("== 시작 " + seed);   // 이어 돌릴 때는 앞 구간의 연출이 끝나길 기다렸다가 제목으로
            var rnd = new System.Random(seed); var hit = new Dictionary<string, int>(); var all = new HashSet<string>(); int ready = new[] { 0, 5, 12, 19, 20 }[seed - 1001], steps = 0, fights = 0, resets = 0, asks = 0;
            yield return Press("시작하기"); foreach (var s in ui.Progress.Data.Stages.Take(ready)) ui.Progress.Cleared.Add(s.Id);
            foreach (var m in ui.Progress.Members) { m.Level = System.Math.Min(10, 1 + ready / 2); m.Bond = ready / 7; } ui.Progress.Light = ui.Progress.Money = ready == 0 ? 40 : 600; if (ready == 20) { ui.Progress.Lost = 3; ui.Progress.Kept = 50; }
            float end = Time.realtimeSinceStartup + 118, moved = Time.realtimeSinceStartup; string kind = "", was = "";
            while (Time.realtimeSinceStartup < end)
            {
                yield return null; var p = ui.Progress; if (ui.Screen != was) { was = ui.Screen; yield return Once("본화면_" + was); }
                if (p.Money < 0 || p.Light < 0 || p.Bag.Any(o => o.Count < 0 || o.Plus > 3) || p.Members.Any(m => m.Level > 10 || m.Gear != "" && p.Has(m.Gear) == null) || p.Food != "" && p.Has(p.Food) == null) { Debug.LogError("기록이 잘못됐습니다: " + JsonUtility.ToJson(p)); yield break; }
                if (JsonUtility.ToJson(JsonUtility.FromJson<Progress>(JsonUtility.ToJson(p))) != JsonUtility.ToJson(p)) { Debug.LogError("저장했다 열면 달라집니다."); yield break; }
                var shown = FindObjectsByType<Button>().Where(x => x.isActiveAndEnabled).ToList();
                foreach (var x in shown) { all.Add(x.name); if (x.interactable && Locked(x.name, p)) { Debug.LogError("잠겨야 할 곳이 열려 있습니다: " + x.name); yield break; } }
                var can = shown.Where(x => x.interactable && Top(x)).ToList();
                if (can.Count == 0) { if (Time.realtimeSinceStartup - moved > 20) { Debug.LogError("20초 동안 누를 것이 없습니다: " + ui.Screen + ", 마지막 " + kind); yield break; } continue; }
                if (ui.Screen == "전투" && ui.Busy) { if (Time.realtimeSinceStartup - moved > 30) { Debug.LogError("전투가 멈췄습니다. 마지막 " + kind); yield break; } if (rnd.Next(12) > 0) continue; }
                moved = Time.realtimeSinceStartup; steps++;
                if (ui.Screen == "전투" && !ui.Busy && Find("계속하기") == null && Find("닫기") == null && Find("길잡이 끄기") == null && rnd.Next(5) > 0)
                {   // 전투는 대체로 제대로 싸워야 뒤의 화면까지 간다
                    var b = ui.Battle; if (b.Phase == Phase.Promise) yield return Press("약속 " + Pick(b)); else if (b.Phase == Phase.Act) yield return PlayAct(b, "9"); fights++; continue;
                }
                var pool = can.Where(x => x.name != "게임 종료" && !(x.name == "길잡이 끄기" && rnd.Next(30) > 0) && !(x.name == "정말 처음부터" && resets >= (ready == 0 ? 1 : 0)) && !((x.name == "처음부터" || x.name == "처음 화면") && asks >= 6) && !((x.name == "홈으로 나가기" || x.name == "다시 하기") && Count(hit, x.name) >= 3)).ToList(); if (pool.Count == 0) pool = can;
                var pick = rnd.Next(4) == 0 ? pool[rnd.Next(pool.Count)] : pool.OrderBy(x => Count(hit, x.name)).ThenBy(x => rnd.Next()).First();
                kind = pick.name; lastPress = kind + " (" + ui.Screen + (ui.Busy ? ", 연출 중" : "") + ")"; hit[kind] = Count(hit, kind) + 1; if (kind == "정말 처음부터") resets++; if (kind == "처음부터" || kind == "처음 화면") asks++;
                var at = new PointerEventData(EventSystem.current); ExecuteEvents.Execute(pick.gameObject, at, ExecuteEvents.pointerEnterHandler); ExecuteEvents.Execute(pick.gameObject, at, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(pick.gameObject, at, ExecuteEvents.pointerUpHandler); ExecuteEvents.Execute(pick.gameObject, at, ExecuteEvents.pointerClickHandler);
                if (rnd.Next(5) == 0) { yield return null; if (pick != null && pick.isActiveAndEnabled && pick.interactable && Top(pick)) ExecuteEvents.Execute(pick.gameObject, at, ExecuteEvents.pointerClickHandler); }   // 급하게 두 번 누르는 사람
            }
            Note("길잡이 " + PlayerPrefs.GetString(ui.GuideKey, "")); PlayerPrefs.DeleteKey(ui.GuideKey); PlayerPrefs.DeleteKey(ui.SaveKey); PlayerPrefs.Save();
            Note("누른 횟수 " + steps + " (전투 조작 " + fights + "), 지킨 밤 " + ui.Progress.Cleared.Count + ", 단추 종류 " + hit.Count + " / " + all.Count);
            Note("못 누른 것\t" + string.Join("\t", all.Where(x => !hit.ContainsKey(x)).OrderBy(x => x).ToArray())); Note("누른 것\t" + string.Join("\t", hit.Keys.ToArray())); if (!chain) Application.Quit(0);
        }
        static int Count(Dictionary<string, int> d, string k) { int v; return d.TryGetValue(k, out v) ? v : 0; }
        static bool Locked(string n, Progress p)
        {
            if (n == "메뉴 밤") return p.Cleared.Count == 0; if (n.StartsWith("밤 ")) return !p.Open(p.Data.Stages.First(s => s.Id == n.Substring(2)));
            if (n == "2장") return !p.Cleared.Contains("1-5"); return n == "3장" && !p.Cleared.Contains("2-7");
        }
        static bool Top(Button b)
        {
            var hits = new List<RaycastResult>(); var c = new Vector3[4]; ((RectTransform)b.transform).GetWorldCorners(c);
            if (Application.isBatchMode)   // 창이 없으면 그려지지 않아 클릭 판정이 비어 있다. 나중에 그리는 것이 위에 있다
            {
                Vector2 at = (c[0] + c[2]) / 2; var over = FindAnyObjectByType<Canvas>().rootCanvas.GetComponentsInChildren<Graphic>().LastOrDefault(g => g.raycastTarget && RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform, at, null));
                return over != null && over.gameObject == b.gameObject;
            }
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = (c[0] + c[2]) / 2 }, hits); return hits.Count > 0 && hits[0].gameObject == b.gameObject;
        }

        /// 커서를 올리고 누르고 떼는 반응을 확인한다. 누를 수 없는 것에는 손가락이 뜨면 안 된다.
        IEnumerator Touch()
        {
            ui.speed = 1; var module = FindAnyObjectByType<StandaloneInputModule>(); module.inputOverride = module.gameObject.AddComponent<NoMouse>();   // 진짜 마우스가 끼어들지 않게
            yield return Point("시작하기", true, false); yield return Press("시작하기"); if (Feel.Hot != null) Debug.LogError("화면이 바뀌었는데 손가락 커서가 남았습니다: " + Feel.Hot.name);
            yield return Point("메뉴 인물", true); yield return Press("메뉴 활동"); yield return Point("활동 work", false); yield return Press("메뉴 홈"); yield return Point("메뉴 밤", false); yield return Point("출발", true); ui.speed = 30; yield return Press("출발"); yield return Point("다음", true);
            while (ui.Screen == "이야기") { if (Find("다음") != null) yield return Press("다음"); else yield return null; }
            var b = ui.Battle; yield return Point("약속 " + b.Offers[0].Id, true); yield return Point("적 0", false);
            yield return Press("약속 " + b.Offers[0].Id); yield return Press("아군 serafin"); yield return Press("기술 s_basic"); yield return Point("기술 s_basic", true); yield return Point("적 0", true);
            ui.speed = 1; yield return Press("적 0"); yield return Point("우리 차례 끝내기", false);
            while (ui.Busy) yield return null; yield return Point("우리 차례 끝내기", true); yield return Point("아군 serafin", false);
            yield return Press("중단하기"); yield return Once("중단"); yield return Press("계속하기"); int round = ui.Battle.Round;
            ui.speed = 30; yield return Press("중단하기"); yield return Press("다시 하기"); while (ui.Screen != "전투") { if (Find("다음") != null) yield return Press("다음"); else yield return null; }
            if (ui.Battle.Round != 1 || ui.Battle.Phase != Phase.Promise) Debug.LogError("다시하기가 처음부터 시작하지 않습니다."); yield return Press("중단하기"); yield return Press("홈으로 나가기");
            if (ui.Screen != "낮" || ui.Progress.Nights != 0) Debug.LogError("종료하기가 밤을 세었습니다."); Note("중단하기 확인");
            Note("커서 확인 완료"); Application.Quit(0);
        }
        class NoMouse : BaseInput { public override bool mousePresent { get { return false; } } public override bool touchSupported { get { return false; } } }
        IEnumerator Point(string name, bool hand, bool leave = true)
        {
            var g = Find(name).gameObject; var e = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(g, e, ExecuteEvents.pointerEnterHandler); yield return new WaitForSeconds(.3f);
            if ((Feel.Hot != null && Feel.Hot.gameObject == g) != hand) Debug.LogError("손가락 커서가 " + (hand ? "안 떴습니다: " : "잘못 떴습니다: ") + name);
            yield return Once("올림_" + name + (hand ? "" : "_안됨"));
            if (g == null) yield break;
            ExecuteEvents.Execute(g, e, ExecuteEvents.pointerDownHandler); yield return new WaitForSeconds(.15f); if (hand && name != "다음" && g.transform.localScale.x > .999f) Debug.LogError("눌리는 느낌이 없습니다: " + name);
            ExecuteEvents.Execute(g, e, ExecuteEvents.pointerUpHandler); if (!leave) yield break; ExecuteEvents.Execute(g, e, ExecuteEvents.pointerExitHandler); yield return new WaitForSeconds(.1f);
        }

        IEnumerator Film()
        {
            ui.speed = 30; yield return Press("시작하기"); foreach (var id in "1-1 1-2 1-3 1-4 1-5 2-1 2-2 2-3 2-4 2-5 2-6 2-7 3-1 3-2 3-3 3-4 3-5 3-6 3-7".Split(' ')) if (seed % 2 == 1 || id[0] == '1' || id[0] == '2' && id != "2-7") ui.Progress.Cleared.Add(id);
            foreach (var m in ui.Progress.Members) m.Level = seed % 2 == 0 ? 6 : 9; yield return Press("출발");
            float end = Time.time + 45; int n = 0;
            while (Time.time < end && ui.Screen != "결과")
            {
                if (ui.Screen == "이야기") { ui.speed = 30; if (Find("다음") != null) yield return Press("다음"); continue; }
                if (ui.Busy)
                {
                    var last = ui.Battle.Events.LastOrDefault(x => x.Type == "skill"); bool joint = last != null && (last.Text == "새벽의 맹세" || last.Text == "두 개의 답안" || last.Text == "등불 비추기");
                    if (seed > 200 && !joint) { ui.speed = 30; yield return null; continue; }   // 200보다 크면 합동기와 회복만 찍는다
                    ui.speed = 1; yield return new WaitForEndOfFrame();
                    var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(dir + "/f" + (n++).ToString("000") + ".jpg", t.EncodeToJPG(80)); Destroy(t); yield return new WaitForSeconds(.1f); continue;
                }
                if (ui.Screen != "전투") { yield return null; continue; }
                var b = ui.Battle;
                if (b.Phase == Phase.Promise) yield return Press("약속 " + Pick(b)); else yield return PlayAct(b, "9");
            }
            Note("연출 " + n + "장"); Application.Quit(0);
        }

        static string Pick(BattleEngine b)
        {
            foreach (var o in b.Offers)
            {
                var c = b.Clone(); c.ChoosePromise(o);
                var p = new AutoPlayer(1); while (p.Step(c)) { }
                if (c.Phase == Phase.Act) c.EndTurn();
                if (c.Phase == Phase.Won || c.Events.Any(e => e.Type == "kept")) return o.Id;
            }
            return "안 함";
        }

        IEnumerator PlayAct(BattleEngine b, string st)
        {
            SkillDef used = null; var c = b.Clone();
            new AutoPlayer(1) { OnAct = s => used = s }.Step(c);
            if (used == null) { yield return Once("행동끝"); yield return Press("우리 차례 끝내기"); yield break; }
            var dst = c.Events[0].Dst;
            var held = ui.Held; if (held != null && (held.Target == "foe" || held.Target == "ally")) yield return Press("기술 " + held.Id);   // 고른 채 동료를 누르면 그 동료에게 쓰인다
            yield return Press("아군 " + used.Owner);
            if (ui.Held == null || ui.Held.Id != used.Id) yield return Press("기술 " + used.Id);   // 이미 고른 기술을 또 누르면 취소되거나 바로 쓰인다
            yield return Once("기술_" + used.Id);
            if (used.Target == "foe") yield return Press("적 " + c.Foes.IndexOf(dst));
            else if (used.Target == "ally") yield return Press("아군 " + dst.Def.Id);
            else yield return Press("기술 " + used.Id);
        }

        static Button Find(string name) { return FindObjectsByType<Button>().FirstOrDefault(x => x.name == name && x.isActiveAndEnabled); }

        IEnumerator Press(string name)
        {
            yield return null;
            var btn = Find(name);
            if (btn == null || !btn.interactable) { Debug.LogError("누를 수 없는 단추: " + name + " (" + ui.Screen + ", 고른 기술 " + (ui.Held == null ? "없음" : ui.Held.Id) + ", " + ui.Busy + ")"); yield break; }
            if (Application.isBatchMode) { ExecuteEvents.Execute(btn.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler); yield return null; yield break; }
            var hits = new List<RaycastResult>(); var corners = new Vector3[4]; ((RectTransform)btn.transform).GetWorldCorners(corners);
            var at = new PointerEventData(EventSystem.current) { position = (corners[0] + corners[2]) / 2 };   // 띠나 원의 가운데를 누른다
            EventSystem.current.RaycastAll(at, hits);
            if (hits.Count == 0 || hits[0].gameObject != btn.gameObject) { Debug.LogError("다른 것에 가려진 단추: " + name); yield break; }
            ExecuteEvents.Execute(btn.gameObject, at, ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        IEnumerator Once(string name)
        {
            if (!seen.Add(name)) yield break;
            if (name.StartsWith("이야기")) yield return new WaitForSeconds(.15f);
            Texture2D t;
            if (Application.isBatchMode) { yield return null; t = Quiet(); } else { yield return new WaitForEndOfFrame(); t = ScreenCapture.CaptureScreenshotAsTexture(); }
            File.WriteAllBytes(dir + "/" + (shots++).ToString("00") + "_" + name + ".png", t.EncodeToPNG()); Destroy(t);
        }
    }
}

using System;
using System.Linq;
using Astera.Battle;
using UnityEditor;
using UnityEngine;
using Progress = Astera.Battle.Progress;

/// 메뉴 Astera > 밸런스 점검. 규칙과 성장이 표와 맞게 움직이는지 확인하고, 자동 플레이 결과를 콘솔에 보여 준다.
public static class BalanceCheck
{
    static void Check(bool ok, string what) { if (!ok) throw new Exception("규칙 점검 실패: " + what); }
    static BattleData Load() { AssetDatabase.Refresh(); return BattleData.Load(n => Resources.Load<TextAsset>("tables/" + n).text); }
    static BattleEngine New(BattleData d, string stage) { return new BattleEngine(d, d.Stages.First(s => s.Id == stage), 7); }

    static void RuleChecks(BattleData d)
    {
        var b = New(d, "3-8"); var boss = b.Foes[0]; var ser = b.Party.First(u => u.Def.Id == "serafin"); var kai = b.Party.First(u => u.Def.Id == "kaien");
        b.ChoosePromise(null);
        boss.Intent = d.Skills["b_force"]; boss.IntentTarget = ser;
        var c = b.Clone(); c.EnemyPhase();
        Check(!c.Party[0].Alive && ser.Alive, "강제 계약은 막지 않으면 세라핀을 쓰러뜨리고, 복제본은 원본을 바꾸지 않는다");
        b.Act(kai, d.Skills["k_guard"], ser); b.EnemyPhase();
        Check(ser.Hp == ser.Def.Hp && kai.Hp < kai.Def.Hp, "카이엔이 대신 맞으면 세라핀은 다치지 않는다");

        b = New(d, "3-8"); boss = b.Foes[0]; b.ChoosePromise(null); boss.Tough = 1; boss.Steps = 5;
        b.Act(b.Party[0], d.Skills["s_basic"], boss); int hp = b.Party.Sum(u => u.Hp); b.EnemyPhase();
        Check(b.Party.Sum(u => u.Hp) == hp && boss.Steps == 10 && !boss.Broken && boss.Tough == boss.Def.Tough + boss.Def.ToughGrow, "그로기는 행동과 걸음을 끊고, 회복하면 강인도가 늘어난다");

        b = New(d, "1-1"); b.Offers = d.Promises; int mana = b.Mana; b.ChoosePromise(d.Promises.First(p => p.Id == "calm")); b.EnemyPhase();
        Check(b.Mana == mana + 2 && b.Bond == 1 && b.Edge == 2, "지킨 약속은 마력과 유대를 준다");
        Func<BattleEngine, BattleEngine> fail = x =>
        {
            x.Offers = d.Promises; x.Party[0].Hp = 1; foreach (var f in x.Foes) f.IntentTarget = x.Party[1];
            x.ChoosePromise(d.Promises.First(p => p.Id == "break")); x.EnemyPhase(); return x;
        };
        b = fail(New(d, "1-1"));
        Check(b.Bond == 0 && b.Edge == 0 && b.Party[0].Hp == 1 && b.Party[2].Hp < b.Party[2].Def.Hp, "깨진 약속은 역류하지만 역류로 쓰러지지는 않는다");

        // 못 지킨 이유는 판정과 같은 숫자를 말하고, 진 이유는 처음 쓰러진 순간을 말한다
        Check(b.BrokenWhy == "흰 칸이 " + b.Foes.Min(f => f.Tough) + "칸 남음", "못 지킨 이유: " + b.BrokenWhy);
        foreach (var x in d.Promises)
        {
            b = New(d, "1-1"); b.Offers = d.Promises; b.ProtectTarget = b.Party[0]; foreach (var f in b.Foes) { f.Intent = d.Skills["b_sweep"]; f.IntentTarget = null; }
            b.ChoosePromise(x); if (x.Id == "calm") b.Act(b.Party[0], d.Skills["s_cleave"], b.Foes[0]); bool kept = b.PromiseKept(); b.EnemyPhase(); Check(!kept && x.Id != "protect" && x.Id != "safe" ? !string.IsNullOrEmpty(b.BrokenWhy) : b.PromiseKept() == (b.BrokenWhy == null), "못 지킨 이유가 있다: " + x.Id);
        }
        b = New(d, "1-1"); foreach (var u in b.Party) u.Hp = 1; foreach (var f in b.Foes) { f.Intent = d.Skills["b_sweep"]; f.IntentTarget = null; } b.ChoosePromise(null); b.EnemyPhase();
        Check(b.Phase == Phase.Lost && b.Verdict()[0].StartsWith("1라운드에 ") && b.Verdict()[1].Contains(d.Skills["k_guard"].Name), "진 이유: " + string.Join(" ", b.Verdict()));

        // 성장
        var g = Progress.New(d); var s = g.Of("serafin"); int before = g.Power();
        Check(!g.CanRaise(s) && g.Open(d.Stages[0]) && !g.Open(d.Stages[1]), "처음에는 첫 밤만 열려 있다");
        int first = g.Return(d.Stages[0], true, 1), again = g.Return(d.Stages[0], true, 0), lost = g.Return(d.Stages[1], false, 0);
        Check(first == d.Stages[0].Reward + 2 && again == d.Stages[0].Reward / 2 && lost == d.Stages[1].Reward / 4 && g.Open(d.Stages[1]) && !g.Open(d.Stages[2]) && g.Lost == 1, "다시 나간 밤은 절반, 진 밤은 4분의 1을 얻는다");
        g.Light = 100; g.Raise(s); g.Raise(s); Check(g.Light == 75 && s.Level == 3 && g.Power() > before, "아스테르로 레벨을 올린다");
        g.Choose(s, d.Traits["t_finish"]); Check(g.Loadout().Skills["s_cleave"].Value > d.Skills["s_cleave"].Value && d.Skills["s_cleave"].Value < 1.5f, "특기는 내 기술만 바꾸고 표를 바꾸지 않는다");
        g.Spend(d.Days.First(x => x.Id == "noel1")); Check(g.Rested && g.Of("noel").Gear == "g_sticker" && g.Of("noel").Bond == 1 && !g.Today().Any(x => x.Id == "noel1"), "하루에 한 번 활동하고 물건을 얻는다");
        g.Money = 100; g.Buy(d.Items["f_cocoa"]); g.Pack(d.Items["f_cocoa"]); Check(g.Loadout().Mana == 1 && g.Depart().Mana == 1 && g.Food == "" && g.Has("f_cocoa") == null, "간식은 들고 나간 밤에 없어진다");
        float held = g.Loadout().GearAtk["noel"]; g.Strengthen(g.Has("g_sticker")); Check(g.Loadout().GearAtk["noel"] > held, "다듬은 물건은 강해진다");
        g.Money = 5000; int dry = 0, food = 0, n = 0; string how;
        while (g.CanDraw && n < 600) { n++; if (g.Draw(out how).Kind == "food") { food++; Check(++dry <= 3, "세 번 안 나오면 네 번째는 소지품이다"); } else dry = 0; }
        Check(food > n * .45f && food < n * .65f && g.Bag.All(o => o.Plus <= 3), "뽑기 확률과 강화 한도");
        g = Progress.New(d); g.Money = 1000; while (g.Has("g_lamp") == null || g.Has("g_stamp") == null) g.Draw(out how);
        g.Of("noel").Gear = "g_lamp"; g.Of("iris").Gear = "g_stamp";
        b = fail(new BattleEngine(d, d.Stages[0], 7, g.Loadout())); Check(b.Party[2].Def.Hp - b.Party[2].Hp <= b.Party[2].Def.Hp * .051f, "감찰 도장은 역류를 절반으로 줄인다");
        g = Progress.New(d); Check(!g.CanPair(d.Pairs[0]), "낮을 보내기 전에는 짝을 지을 수 없다"); foreach (var m in g.Members) m.Bond = 1;
        // 표식 연계: 파수가 표식을 붙이면 다음 라운드에 기사가 그 사람을 노리고, 파수가 쓰러지면 표식이 꺼진다
        var w = New(d, "2-7"); var ward = w.Foes.First(f => f.Def.Id == "ward"); var knight = w.Foes.First(f => f.Def.Id == "knight");
        Check(ward.Intent.Id == "e_watch", "기사가 있으면 파수가 먼저 표식을 노린다");
        foreach (var u in w.Party) u.Hp = 99999;   // 맞아서 쓰러지는 것과 상관없이 표식 규칙만 본다
        var marked = ward.IntentTarget; w.ChoosePromise(null); w.EndTurn();
        Check(marked.Watched && knight.Intent.Id == "e_order" && knight.IntentTarget == marked && ward.Intent.Id != "e_watch", "다음 라운드에 기사가 표식 붙은 사람을 노린다");
        var cut = w.Clone(); cut.Foes.First(f => f.Def.Id == "ward").Hp = 0; cut.ChoosePromise(null); cut.EndTurn();
        Check(cut.Party.All(u => !u.Watched) && cut.Foes.First(f => f.Def.Id == "knight").Intent.Id != "e_order", "파수가 쓰러지면 표식이 꺼진다");
        w.ChoosePromise(null); w.EndTurn(); Check(!marked.Watched || !marked.Alive, "명령받은 일격 뒤에는 표식이 지워진다");
        // 맹세: 카이엔이 대신 맞은 피해가 최대 체력의 절반만큼 쌓이면 유대 1
        var o = New(d, "2-7"); var ok = o.Party.First(u => u.Def.Id == "kaien"); var ally = o.Party.First(u => u.Def.Id == "noel");
        foreach (var u in o.Party) u.Hp = 99999; foreach (var f in o.Foes) { f.Intent = d.Skills["e_heavy"]; f.IntentTarget = ally; }
        o.ChoosePromise(null); int bond0 = o.Bond; o.Act(ok, d.Skills["k_guard"], ally); o.EnemyPhase();
        int took = 99999 - ok.Hp; Check(ally.Hp == 99999 && o.Bond == Math.Min(3, bond0 + took / o.OathGoal(ok)) && (o.Bond == 3 || o.Oath == took % o.OathGoal(ok)), "대신 맞은 피해가 맹세로 쌓여 유대가 된다");
        // 피해 합계 약속은 우리 공격력을 따라가고, 갑옷만 있으면 절반이다
        var dmg = d.Promises.First(x => x.Id == "damage"); Check(New(d, "1-1").Goal(dmg) == New(d, "3-1").Goal(dmg) && New(d, "2-5").Goal(dmg) == New(d, "1-1").Goal(dmg) / 20 * 10, "피해 합계의 목표는 적의 세기와 상관없다");
        var pg = Progress.New(d); foreach (var m in pg.Members) m.Bond = 1; pg.Join(d.Pairs.First(x => x.Id == "dawn")); Check(pg.Loadout().Perks["kaien:oath"] == 1, "새벽 세 시는 맹세를 두 배로 채운다");
        // 별 목표: 약속을 하지 않은 라운드가 있으면 둘째 별은 없다. 별은 처음 한 번만 적히고 아스테르는 늘지 않는다
        var sb = New(d, "1-1"); sb.ChoosePromise(null); sb.EndTurn(); Check(sb.Missed == 1 && !sb.Stars()[1], "약속을 안 하면 둘째 별이 없다");
        var sg = Progress.New(d); int light0 = sg.Light; sg.Return(d.Stages[0], true, 0, new[] { true, true, true }); int light1 = sg.Light; sg.Return(d.Stages[0], true, 0, new[] { true, true, true });
        Check(sg.StarCount(d.Stages[0]) == 3 && sg.Stars.Count == 2 && light1 - light0 == d.Stages[0].Reward, "별은 한 번만 적히고 보상은 칭호뿐이다");
        Check(d.Stages.All(x => x.Par > 0), "모든 밤에 목표 라운드가 있다");
        foreach (var x in d.Pairs) { g.Pair = ""; g.Join(x); var l = g.Loadout(); Check(l.Mana + l.Bond + l.Perks.Count > 0, "짝 효과: " + x.Id); new BattleEngine(d, d.Stages[0], 1, l); }
        g.Money = 100; foreach (var f in new[] { "f_redbean", "f_cream", "f_shake", "f_pudding" }) g.Buy(d.Items[f]);
        Check(g.Cook("f_cream", "f_redbean").Id == "d_half" && g.Has("f_cream") == null && g.Recipes.Count == 1 && g.Cook("f_shake", "f_pudding").Id == "d_odd" && g.Recipes.Count == 1, "간식 조합");
        Check(d.Titles.Count(g.Earned) == 1, "처음 칭호는 하나뿐이다");
        b = New(d, "1-3"); b.ChoosePromise(null); foreach (var f in b.Foes) f.Hp = 1; b.Act(b.Party[0], d.Skills["s_basic"], b.Foes[0]); b.Act(b.Party[2], d.Skills["n_basic"], b.Foes[1]);
        Check(b.Phase == Phase.Act && !b.CanUse(b.Party[3], d.Skills["i_basic"]), "앞 무리를 쓰러뜨려도 뒤 무리가 남아 있다"); b.EndTurn();
        Check(b.Wave == 1 && b.Phase == Phase.Promise && b.Foes.Count == 2 && b.Foes.All(f => f.Alive), "다음 라운드에 뒤 무리가 온다");
        Check(New(d, "2-3").Offers.Count == 2 && New(d, "2-6").Rule("roundLimit") == 8, "그날만의 규칙");
        Debug.Log("[점검] 규칙 점검 통과");
    }

    [MenuItem("Astera/밸런스 점검")]
    public static void Run()
    {
        var d = Load(); RuleChecks(d);
        if (Application.isBatchMode) { EditorApplication.Exit(0); return; }
        for (int k = 0; k < Campaign.Styles.Length; k++) Debug.Log("[점검] " + Campaign.Run(d, k, 1, 5));   // 여러 판은 Sim/balance.py 가 실행 파일을 동시에 띄워 잰다
    }
}

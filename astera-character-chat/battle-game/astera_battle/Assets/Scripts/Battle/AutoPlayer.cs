using System;
using System.Linq;

namespace Astera.Battle
{
    /// 자동 전투. 행동마다 "이대로 턴을 끝내면 어떻게 되나"를 계산해 가장 나은 것을 고른다.
    public class AutoPlayer
    {
        public bool UsePromise = true;
        public bool Plan;                    // 행동마다 남은 동료의 행동까지 이어 보고 고른다. 감찰 기록처럼 동료와 묶어야 쓸모 있는 기술을 재기 위해
        public double Mistake;               // 이 확률로 아무 행동이나 한다 (초보 흉내)
        public Action<SkillDef> OnAct;
        readonly Random rnd;
        public AutoPlayer(int seed) { rnd = new Random(seed); }

        public void PlayRound(BattleEngine b)
        {
            b.ChoosePromise(UsePromise ? PickPromise(b) : null);
            while (Step(b)) { }
            if (b.Phase == Phase.Act) b.EndTurn();
        }

        PromiseDef PickPromise(BattleEngine b)
        {
            if (b.Offers.Count > 0 && rnd.NextDouble() < Mistake) return b.Offers[rnd.Next(b.Offers.Count)];
            PromiseDef best = null; double top = double.MinValue;
            foreach (var p in new PromiseDef[] { null }.Concat(b.Offers))
            {
                var c = b.Clone(); c.ChoosePromise(p);
                while (Best(c, true)) { }
                double v = After(c);
                if (v > top) { top = v; best = p; }
            }
            return best;
        }

        public bool Step(BattleEngine b) { return Best(b, false); }

        bool Best(BattleEngine b, bool planning)
        {
            if (b.Phase != Phase.Act) return false;
            var moves = (from ui in Enumerable.Range(0, b.Party.Count)
                         let u = b.Party[ui]
                         from s in b.Skills.Values
                         where b.CanUse(u, s)
                         from t in b.Targets(u, s)
                         select new { ui, s, side = t == null ? null : (b.Foes.Contains(t) ? "f" : "a"), ti = t == null ? -1 : (b.Foes.Contains(t) ? b.Foes.IndexOf(t) : b.Party.IndexOf(t)) }).ToList();
            if (moves.Count == 0) return false;
            var pick = moves[0]; double top = double.MinValue;
            if (!planning && rnd.NextDouble() < Mistake) pick = moves[rnd.Next(moves.Count)];
            else foreach (var m in moves)
            {
                var c = b.Clone();
                c.Act(c.Party[m.ui], m.s, m.ti < 0 ? null : (m.side == "f" ? c.Foes : c.Party)[m.ti]);
                if (Plan && !planning) { var rest = new AutoPlayer(0); while (rest.Best(c, true)) { } }
                double v = After(c);
                if (v > top) { top = v; pick = m; }
            }
            if (!planning && OnAct != null) OnAct(pick.s);
            b.Act(b.Party[pick.ui], pick.s, pick.ti < 0 ? null : (pick.side == "f" ? b.Foes : b.Party)[pick.ti]);
            return true;
        }

        static double After(BattleEngine b)
        {
            if (b.Phase == Phase.Act) { b = b.Clone(); b.EnemyPhase(); }
            if (b.Phase == Phase.Won) return 1e6;
            if (b.Phase == Phase.Lost) return -1e6;
            double v = b.Mana * 12 + b.Bond * 45;
            foreach (var u in b.Party) if (u.Alive) v += 300 + 300.0 * u.Hp / u.Def.Hp;
            foreach (var f in b.Foes) if (f.Alive) v -= 100 + f.Hp * 0.5 + 25.0 * f.Tough + (f.Steps <= 0 ? 150 : 0);
            return Math.Round(v, 6);   // 같은 점수가 계산 순서 때문에 갈리지 않게
        }
    }
}

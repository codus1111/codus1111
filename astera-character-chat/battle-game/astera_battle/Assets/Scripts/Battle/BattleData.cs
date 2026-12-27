using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Astera.Battle
{
    public class UnitDef { public string Id, Name, Side, Star; public string[] Weak; public int Hp, Atk, Tough, ToughGrow; public float Armor;
        public UnitDef Scaled(float hp, float atk) { var u = (UnitDef)MemberwiseClone(); u.Hp = (int)Math.Round(Hp * hp); u.Atk = (int)Math.Round(Atk * atk); return u; } }
    public class SkillDef { public string Id, Owner, Name, Target, Effect, Partner, Desc; public int Cost, Bond, Break; public float Power, Value;
        public SkillDef With(TraitDef t)
        {
            var s = (SkillDef)MemberwiseClone(); s.Desc = t.Desc;
            switch (t.Field) { case "value": s.Value = t.Value; break; case "power": s.Power = t.Value; break; case "break": s.Break = (int)t.Value; break; case "cost": s.Cost = (int)t.Value; break; default: throw new FormatException("traits.csv 의 field를 알 수 없습니다: " + t.Field); }
            return s;
        } }
    public class AiRule { public string Foe, Cond, Skill, Target; public int Priority; public float Value; }
    /// 장 하나는 여러 밤으로 나뉜다. Power 는 적의 체력과 공격에 곱하고, Level 은 권장 레벨이다.
    public class ChapterDef { public string Id, Name, Teach; }
    /// Waves 는 차례로 나오는 무리. Twist 는 그날만의 규칙으로, rules 표의 값 하나를 바꾼다.
    public class TwistDef { public string Id, Name, Rule, Desc; public float Value; }
    public class StageDef { public string Id, Chapter, Name; public string[][] Waves; public TwistDef Twist; public int Edge, Level, Reward, Par; public float Power; }
    public class TraitDef { public string Id, Owner, Name, Skill, Field, Desc; public float Value; }
    /// 낮 활동. Step 이 0이면 몇 번이든 할 수 있다. Cg 면 그림에 인물이 이미 있다.
    public class DayDef { public string Id, Owner, Name, Art, Gear, Food, Desc; public int Step, Money, Count; public bool Cg; }
    public class PromiseDef { public string Id, Speaker, Name, How, Line; public int Mana, Value; }   // How: 무엇을 하면 지킨 것인지

    /// 오늘 밤의 짝. 두 사람 모두와 낮을 보내면 열린다.
    public class PairDef { public string Id, A, B, Name, Effect, Desc; public float Value; }
    public class RecipeDef { public string Result, A, B; }
    public class TitleDef { public string Id, Name, Kind, Desc; public int Value; }
    /// 처음 켠 기기에서 나오는 길잡이 한 단계. Act 면 밝은 곳을 직접 눌러야 넘어간다.
    public class GuideStep { public string Id, When, Target, Title, Text; public bool Act; }
    /// 게임 방법 한 쪽. Points 는 그림(art/help_id)에 붙인 번호 순서의 설명이다.
    public class HelpPage { public string Id, Title, Text; public string[] Points; }
    public class StoryLine { public string Stage, When, Speaker, Line; }
    /// gear 는 주인만 하나, food 는 파티가 하나. 간식은 모두에게 듣고 owner 에게 fav 효과가 더해진다. hate 는 먹지 않는다.
    public class ItemDef { public string Id, Kind, Name, Owner, Effect, FavEffect, Hate, GrowEffect, Desc; public float Value, FavValue, GrowValue; public int Price; }

    /// 수치는 모두 Resources/tables 의 CSV에서 읽는다. 칸 안에는 쉼표를 쓰지 않는다.
    public class BattleData
    {
        public Dictionary<string, UnitDef> Units = new Dictionary<string, UnitDef>();
        public Dictionary<string, SkillDef> Skills = new Dictionary<string, SkillDef>();
        public List<AiRule> Ai = new List<AiRule>();
        public List<ChapterDef> Chapters = new List<ChapterDef>();
        public List<StageDef> Stages = new List<StageDef>();
        public List<KeyValuePair<string, int>> Capsules = new List<KeyValuePair<string, int>>();   // 뽑기에서 나오는 것과 비중
        public Dictionary<string, TraitDef> Traits = new Dictionary<string, TraitDef>();
        public List<PairDef> Pairs = new List<PairDef>();
        public List<RecipeDef> Recipes = new List<RecipeDef>();   // 마지막 줄은 어디에도 없는 조합의 결과
        public List<TitleDef> Titles = new List<TitleDef>();
        public List<DayDef> Days = new List<DayDef>();
        public List<PromiseDef> Promises = new List<PromiseDef>();
        public Dictionary<string, ItemDef> Items = new Dictionary<string, ItemDef>();
        public List<StoryLine> Story = new List<StoryLine>();
        public List<HelpPage> Helps = new List<HelpPage>();
        public List<GuideStep> Guides = new List<GuideStep>();
        public Dictionary<string, float> Rules = new Dictionary<string, float>();

        public static BattleData Load(Func<string, string> readTable)
        {
            var d = new BattleData();
            foreach (var r in Rows(readTable("units")))
                d.Units.Add(r["id"], new UnitDef { Id = r["id"], Name = r["name"], Side = r["side"], Star = r["star"], Weak = List(r["weak"]), Hp = Int(r["hp"]), Atk = Int(r["atk"]), Tough = Int(r["tough"]), ToughGrow = Int(r["toughGrow"]), Armor = Num(r["armor"]) });
            foreach (var r in Rows(readTable("skills")))
                d.Skills.Add(r["id"], new SkillDef { Id = r["id"], Owner = r["owner"], Name = r["name"], Cost = Int(r["cost"]), Bond = Int(r["bond"]), Target = r["target"], Power = Num(r["power"]), Break = Int(r["break"]), Effect = r["effect"], Value = Num(r["value"]), Partner = r["partner"], Desc = r["desc"] });
            foreach (var r in Rows(readTable("ai")))
                d.Ai.Add(new AiRule { Foe = r["foe"], Priority = Int(r["priority"]), Cond = r["cond"], Value = Num(r["value"]), Skill = r["skill"], Target = r["target"] });
            var twists = Rows(readTable("twists")).ToDictionary(r => r["id"], r => new TwistDef { Id = r["id"], Name = r["name"], Rule = r["rule"], Value = Num(r["value"]), Desc = r["desc"] });
            foreach (var r in Rows(readTable("stages")))
                d.Stages.Add(new StageDef { Id = r["id"], Name = r["name"], Chapter = r["chapter"], Waves = r["foes"].Split('/').Select(List).ToArray(), Twist = r["twist"] == "" ? null : twists[r["twist"]], Edge = Int(r["edge"]), Power = Num(r["power"]), Level = Int(r["level"]), Reward = Int(r["reward"]), Par = Int(r["par"]) });
            foreach (var r in Rows(readTable("chapters"))) d.Chapters.Add(new ChapterDef { Id = r["id"], Name = r["name"], Teach = r["teach"] });
            foreach (var r in Rows(readTable("traits")))
                d.Traits.Add(r["id"], new TraitDef { Id = r["id"], Owner = r["owner"], Name = r["name"], Skill = r["skill"], Field = r["field"], Value = Num(r["value"]), Desc = r["desc"] });
            foreach (var r in Rows(readTable("days")))
                d.Days.Add(new DayDef { Id = r["id"], Owner = r["owner"], Step = Int(r["step"]), Name = r["name"], Art = r["art"], Cg = r["cg"] == "1", Money = Int(r["money"]), Gear = r["gear"], Food = r["food"], Count = Int(r["count"]), Desc = r["desc"] });
            foreach (var r in Rows(readTable("promises")))
                d.Promises.Add(new PromiseDef { Id = r["id"], Speaker = r["speaker"], Name = r["name"], How = r["how"], Mana = Int(r["mana"]), Value = Int(r["value"]), Line = r["line"] });
            foreach (var r in Rows(readTable("items")))
                d.Items.Add(r["id"], new ItemDef { Id = r["id"], Kind = r["kind"], Name = r["name"], Owner = r["owner"], Effect = r["effect"], Value = Num(r["value"]), FavEffect = r["favEffect"], FavValue = Num(r["favValue"]), Hate = r["hate"], GrowEffect = r["growEffect"], GrowValue = Num(r["growValue"]), Price = Int(r["price"]), Desc = r["desc"] });
            foreach (var r in Rows(readTable("pairs"))) { Need(d.Units.ContainsKey(r["a"]) && d.Units.ContainsKey(r["b"]), "pairs.csv", r["id"], r["a"] + r["b"]); d.Pairs.Add(new PairDef { Id = r["id"], A = r["a"], B = r["b"], Name = r["name"], Effect = r["effect"], Value = Num(r["value"]), Desc = r["desc"] }); }
            foreach (var r in Rows(readTable("recipes"))) { Need(d.Items.ContainsKey(r["result"]), "recipes.csv", r["result"], r["result"]); d.Recipes.Add(new RecipeDef { Result = r["result"], A = r["a"], B = r["b"] }); }
            foreach (var r in Rows(readTable("titles"))) d.Titles.Add(new TitleDef { Id = r["id"], Name = r["name"], Kind = r["kind"], Value = Int(r["value"]), Desc = r["desc"] });
            foreach (var r in Rows(readTable("capsules"))) { Need(d.Items.ContainsKey(r["item"]), "capsules.csv", r["item"], r["item"]); d.Capsules.Add(new KeyValuePair<string, int>(r["item"], Int(r["weight"]))); }
            foreach (var r in Rows(readTable("rules"))) d.Rules.Add(r["id"], Num(r["value"]));

            d.Ai.Sort((a, b) => a.Priority.CompareTo(b.Priority));
            foreach (var s in d.Skills.Values) Need(d.Units.ContainsKey(s.Owner), "skills.csv", s.Id, s.Owner);
            foreach (var a in d.Ai) Need(d.Units.ContainsKey(a.Foe) && d.Skills.ContainsKey(a.Skill), "ai.csv", a.Foe, a.Skill);
            foreach (var s in d.Skills.Values) if (s.Partner != "") Need(d.Units.ContainsKey(s.Partner), "skills.csv", s.Id, s.Partner);
            foreach (var r in Rows(readTable("story")))
                d.Story.Add(new StoryLine { Stage = r["stage"], When = r["when"], Speaker = r["speaker"], Line = r["line"] });
            foreach (var r in Rows(readTable("guide"))) d.Guides.Add(new GuideStep { Id = r["id"], When = r["when"], Target = r["target"], Act = r["act"] == "1", Title = r["title"], Text = r["text"] });
            foreach (var r in Rows(readTable("help"))) d.Helps.Add(new HelpPage { Id = r["id"], Title = r["title"], Text = r["text"], Points = List(r["points"]) });
            foreach (var l in d.Story) Need((l.Stage == "home" || d.Stages.Exists(x => x.Id == l.Stage) || d.Days.Exists(x => x.Id == l.Stage)) && (l.Speaker == "narr" || d.Units.ContainsKey(l.Speaker)), "story.csv", l.Line, l.Speaker);
            foreach (var i in d.Items.Values) Need(d.Units.ContainsKey(i.Owner), "items.csv", i.Id, i.Owner);
            foreach (var t in d.Traits.Values) Need(d.Skills.ContainsKey(t.Skill) && d.Skills[t.Skill].Owner == t.Owner, "traits.csv", t.Id, t.Skill);
            foreach (var x in d.Days) Need(d.Units.ContainsKey(x.Owner) && (x.Gear == "" || d.Items.ContainsKey(x.Gear)) && (x.Food == "" || d.Items.ContainsKey(x.Food)), "days.csv", x.Id, x.Gear + x.Food);
            foreach (var t in twists.Values) Need(d.Rules.ContainsKey(t.Rule), "twists.csv", t.Id, t.Rule);
            foreach (var s in d.Stages) Need(d.Chapters.Exists(c => c.Id == s.Chapter), "stages.csv", s.Id, s.Chapter);
            foreach (var s in d.Stages) foreach (var f in s.Waves.SelectMany(x => x)) Need(d.Units.ContainsKey(f), "stages.csv", s.Id, f);
            return d;
        }

        static void Need(bool ok, string table, string row, string value)
        {
            if (!ok) throw new FormatException(table + " 의 " + row + " 줄: '" + value + "' 을(를) 찾을 수 없습니다.");
        }
        static int Int(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }
        static float Num(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }
        static string[] List(string s) { return s.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries); }

        static List<Dictionary<string, string>> Rows(string csv)
        {
            var lines = csv.TrimStart('\uFEFF').Replace("\r", "").Split('\n');
            var head = lines[0].Split(',');
            var rows = new List<Dictionary<string, string>>();
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                var c = lines[i].Split(',');
                if (c.Length != head.Length) throw new FormatException((i + 1) + "번째 줄의 칸 수가 다릅니다: " + lines[i]);
                var row = new Dictionary<string, string>();
                for (int j = 0; j < head.Length; j++) row[head[j].Trim()] = c[j].Trim();
                rows.Add(row);
            }
            return rows;
        }
    }
}

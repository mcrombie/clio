using System;
using System.Globalization;
using System.Reflection;
using Clio.Desktop;
using Clio.Simulation;

// A small policy-only executable. It creates no windows, renders or player saves.
internal static class AdviserExpressionChecks
{
    private static int assertions;
    private static int Main()
    {
        try
        {
            string[] order = { "Welcoming", "Serious", "Concerned", "Alarmed", "Pleased", "Curious", "Skeptical", "Resolute", "Grieving" };
            Check(Enum.GetValues(typeof(AdviserExpression)).Length == 9, "Every atlas has nine expressions.");
            for (int i = 0; i < order.Length; i++) Check(((AdviserExpression)i).ToString() == order[i], "Atlas cell " + i + " stays " + order[i] + ".");
            Game game = NewGame();
            Check(AdviserExpressionPolicy.ForGuided(game, GuidedReportIntent.Situation) == AdviserExpression.Welcoming, "First welcome is warm.");
            game.Turn = 2;
            Check(AdviserExpressionPolicy.ForGuided(game, GuidedReportIntent.Situation) == AdviserExpression.Serious, "Influence lesson is serious.");
            game.Turn = 3;
            Expect(game, GuidedReportIntent.Situation, AdviserExpression.Serious);
            Expect(game, GuidedReportIntent.Gathering, AdviserExpression.Pleased);
            Expect(game, GuidedReportIntent.Opportunity, AdviserExpression.Curious);
            Expect(game, GuidedReportIntent.Arrival, AdviserExpression.Curious);
            Expect(game, GuidedReportIntent.Wildlife, AdviserExpression.Curious);
            Expect(game, GuidedReportIntent.LandMemory, AdviserExpression.Pleased);
            Expect(game, GuidedReportIntent.Cooperation, AdviserExpression.Welcoming);
            Expect(game, GuidedReportIntent.Disagreement, AdviserExpression.Skeptical);
            Expect(game, GuidedReportIntent.Recovery, AdviserExpression.Pleased);
            Expect(game, GuidedReportIntent.PopulationLoss, AdviserExpression.Grieving);
            Expect(game, GuidedReportIntent.DecisionOutcome, AdviserExpression.Resolute);
            Expect(game, GuidedReportIntent.Danger, AdviserExpression.Alarmed);
            string[] ids = { "leadership", "contact", "second-adviser", "surplus:7", "households:14", "hunt:3", "unknown" };
            AdviserExpression[] decisions = { AdviserExpression.Serious, AdviserExpression.Curious, AdviserExpression.Welcoming,
                AdviserExpression.Pleased, AdviserExpression.Concerned, AdviserExpression.Resolute, AdviserExpression.Serious };
            for (int i = 0; i < ids.Length; i++) Check(AdviserExpressionPolicy.ForDecision(game, ids[i]) == decisions[i], ids[i] + " uses its event identity.");
            Check(AdviserExpressionPolicy.ForDecision(game, "a surplus of alarming wolves") == AdviserExpression.Serious, "Narrative words never masquerade as event IDs.");
            string[] roles = { "stores", "paths", "peace" };
            AdviserExpression[] neutral = { AdviserExpression.Serious, AdviserExpression.Curious, AdviserExpression.Welcoming };
            for (int i = 0; i < roles.Length; i++)
            {
                Check(AdviserExpressionPolicy.ForSecondAdviser(game, roles[i], 0) == neutral[i], roles[i] + " has an individual normal demeanor.");
                Check(AdviserExpressionPolicy.ForSecondAdviser(game, roles[i], -3) == AdviserExpression.Skeptical, roles[i] + " shows disagreement.");
                Check(AdviserExpressionPolicy.ForSecondAdviser(game, roles[i], 3) == AdviserExpression.Pleased, roles[i] + " shows earned confidence.");
            }
            game.Player.Food = game.Upkeep(game.Player) * 1.5;
            Expect(game, GuidedReportIntent.Gathering, AdviserExpression.Concerned);
            game.Player.Food = 0;
            Expect(game, GuidedReportIntent.Opportunity, AdviserExpression.Alarmed);
            Check(AdviserExpressionPolicy.ForDecision(game, "surplus:1") == AdviserExpression.Alarmed, "A stale windfall cannot look reassuring during hunger.");
            foreach (string role in roles) Check(AdviserExpressionPolicy.ForSecondAdviser(game, role, 10) == AdviserExpression.Alarmed, "Hunger overrides " + role + " approval.");
            game.Player.Food = 1000;
            game.Player.Salt = 0;
            Expect(game, GuidedReportIntent.Gathering, AdviserExpression.Pleased);
            game.Player.Wood = 0;
            Expect(game, GuidedReportIntent.Gathering, AdviserExpression.Concerned);
            game.Player.Wood = 100;
            // Visibility is a hard boundary even when a hostile animal is near.
            int near = game.World.Cells[game.Player.CellId].Neighbors[0];
            game.Beasts.Add(new Beast { Id = 5000, Kind = BeastKind.Dragon, CellId = near, Count = 1 });
            game.Explored.Remove(near);
            Expect(game, GuidedReportIntent.Wildlife, AdviserExpression.Curious);
            game.Explored.Add(near);
            Expect(game, GuidedReportIntent.Wildlife, AdviserExpression.Concerned);
            game.Beasts.Clear();
            Advisory threat = Report(game, AdviserRole.Military, AdvisorySeverity.Warning, AdviserAction.InspectThreat);
            Check(AdviserExpressionPolicy.ForCouncil(game, threat, CounsellorId.Watch) == AdviserExpression.Resolute, "Military response to a nearby threat is determined.");
            Check(AdviserExpressionPolicy.ForCouncil(game, threat, CounsellorId.Stores) == AdviserExpression.Concerned, "Economic response emphasizes concern.");
            Advisory critical = Report(game, AdviserRole.Economic, AdvisorySeverity.Critical, AdviserAction.GatherFood);
            Check(AdviserExpressionPolicy.ForAdvisory(game, critical) == AdviserExpression.Alarmed, "Critical factual advisory has an urgent expression.");
            Advisory diplomacy = Report(game, AdviserRole.Guidance, AdvisorySeverity.Watch, AdviserAction.ReviewDiplomacy);
            Check(AdviserExpressionPolicy.ForCouncil(game, diplomacy, CounsellorId.Bonds) == AdviserExpression.Welcoming, "Social adviser welcomes dialogue.");
            Check(AdviserExpressionPolicy.ForCouncil(game, diplomacy, CounsellorId.Watch) == AdviserExpression.Skeptical, "Military adviser remains wary of dialogue.");
            string before = Snapshot(game);
            for (int i = 0; i < 50; i++)
            {
                AdviserExpressionPolicy.ForGuided(game, GuidedReportIntent.Opportunity);
                AdviserExpressionPolicy.ForDecision(game, "contact");
                AdviserExpressionPolicy.ForSecondAdviser(game, "paths", 3);
                AdviserExpressionPolicy.ForAdvisory(game, critical);
            }
            Check(before == Snapshot(game), "Portrait reads never change the campaign.");
            foreach (Band band in game.Bands) band.Population = 0;
            Expect(game, GuidedReportIntent.Recovery, AdviserExpression.Grieving);
            Check(AdviserExpressionPolicy.ForDecision(game, "second-adviser") == AdviserExpression.Grieving, "Ended campaign cannot welcome a new adviser.");
            Check(AdviserExpressionPolicy.ForSecondAdviser(game, "peace", 10) == AdviserExpression.Grieving, "Loss overrides affinity.");
            Check(AdviserExpressionPolicy.ForAdvisory(game, critical) == AdviserExpression.Grieving, "Loss overrides older warnings.");
            Check(AdviserExpressionPolicy.ForGuided(null, GuidedReportIntent.Situation) == AdviserExpression.Serious, "Absent campaign has a calm fallback.");
            Console.WriteLine("PASS adviser expressions: " + assertions + " policy checks; no renders or campaign playthroughs.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static Game NewGame()
    {
        Game game = new Game(new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
            FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
            CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, GuidedOpening = true });
        game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy();
        game.Player.Food = 1000; game.Player.Salt = 100; game.Player.Wood = 100; game.Beasts.Clear();
        return game;
    }
    private static Advisory Report(Game game, AdviserRole role, AdvisorySeverity severity, AdviserAction action)
    {
        ConstructorInfo constructor = typeof(Advisory).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
            null, new[] { typeof(string), typeof(AdviserRole), typeof(AdvisorySeverity), typeof(Band), typeof(int), typeof(int),
                typeof(string), typeof(string), typeof(AdviserAction), typeof(string), typeof(string) }, null);
        return (Advisory)constructor.Invoke(new object[] { "fixture", role, severity, game.Player, -1, game.Player.CellId,
            "Arbitrary title", "Arbitrary explanation", action, "Arbitrary summary", game.Player.Name });
    }
    private static void Expect(Game game, GuidedReportIntent intent, AdviserExpression expression)
    { Check(AdviserExpressionPolicy.ForGuided(game, intent) == expression, intent + " should be " + expression + "."); }
    private static string Snapshot(Game game)
    { return String.Join("/", new[] { game.Turn.ToString(), game.Influence.ToString(), game.Player.Population.ToString(),
        game.Player.Food.ToString(CultureInfo.InvariantCulture), game.Player.Salt.ToString(CultureInfo.InvariantCulture),
        game.Player.Wood.ToString(CultureInfo.InvariantCulture), game.Chronicle.Count.ToString(), game.Explored.Count.ToString(),
        game.GuidedSecondAdviserAffinity.ToString(), game.Beasts.Count.ToString() }); }
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); assertions++; }
}

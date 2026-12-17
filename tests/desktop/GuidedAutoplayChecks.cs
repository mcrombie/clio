using System;
using System.Globalization;
using System.Linq;
using Clio.Desktop;
using Clio.Simulation;

// Focused policy checks for the guided autoplay styles: read-only choice,
// legal recorded orders, bounded action budgets and hex-per-turn travel.
internal static class GuidedAutoplayChecks
{
    private static int checks;
    private static void Check(bool condition, string label)
    { checks++; if (!condition) throw new Exception(label); }
    private static Game Create(bool guided)
    {
        Game game = new Game(new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
            FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
            CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, GuidedOpening = guided });
        if (guided) { game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage(); game.EnableGuidedCloseContact(); game.EnableMovementPoints(); }
        return game;
    }
    private static string Next(Game game, GuidedPlaystyle style, int actions = 0, bool moved = false, int lastMove = -100, int previous = -1)
    { return GuidedAutoplayPolicy.NextCommand(game, style, actions, moved, lastMove, previous); }
    private static void Execute(Game game, string command)
    {
        if (command == "end") game.EndTurn();
        else if (command == "guided-gather") game.GuidedGather();
        else if (command.StartsWith("guided-move:")) game.GuidedMove(Int32.Parse(command.Substring(12), CultureInfo.InvariantCulture));
        else if (command.StartsWith("guided-neighbor:")) game.GuidedNeighborAction(command.Substring(16));
        else if (command.StartsWith("guided-choice:"))
        { string body = command.Substring(14); int split = body.LastIndexOf(':'); game.ResolveGuidedDecision(body.Substring(0, split), body.Substring(split + 1)); }
        else throw new Exception("Unexpected autonomous command: " + command);
    }
    private static void PolicySafety()
    {
        Game legacy = Create(false);
        Check(Next(legacy, GuidedPlaystyle.Balanced) == "", "Legacy band mode is untouched");
        Game game = Create(true);
        Check(Next(game, GuidedPlaystyle.Balanced) == "end", "The first evening is rested through");
        game.EndTurn(); Check(Next(game, GuidedPlaystyle.Diplomatic) == "guided-gather", "The influence lesson gathers once");
        Check(Next(game, GuidedPlaystyle.Diplomatic, 1) == "end", "The lesson turn ends after its one order");
        game.EndTurn(); game.Player.Food = 10;
        foreach (GuidedPlaystyle style in GuidedAutoplayPolicy.Styles)
            Check(Next(game, style) == "guided-gather", "All styles respond to imminent hunger");
        double food = game.Player.Food, wood = game.Player.Wood;
        int cell = game.Player.CellId, influence = game.Influence, known = game.Explored.Count;
        string first = Next(game, GuidedPlaystyle.Exploratory);
        for (int i = 0; i < 12; i++) Check(Next(game, GuidedPlaystyle.Exploratory) == first, "Repeated evaluation is deterministic");
        Check(game.Player.Food == food && game.Player.Wood == wood && game.Player.CellId == cell && game.Influence == influence && game.Explored.Count == known,
            "Choosing an order never mutates resources, influence, the band or fog");
        Check(Next(game, GuidedPlaystyle.Defensive, 6) == "end", "Banked influence cannot produce an unbounded action loop");
        var cap = game.GuidedStorageCapacity(game.Player.Id);
        game.Player.Food = cap.Food; game.Player.Wood = cap.Wood; game.Player.Salt = cap.Salt;
        Check(Next(game, GuidedPlaystyle.Defensive, 0, true, game.Turn) == "end", "Full stores are not gathered into repeatedly");
        string move = Next(game, GuidedPlaystyle.Exploratory);
        Check(move.StartsWith("guided-move:"), "A supplied explorer travels");
        Check(game.GuidedDestinations().Any(r => r.CellId == Int32.Parse(move.Substring(12))), "Travel chooses a real neighboring entrance");
        Check(!Next(game, GuidedPlaystyle.Exploratory, 1, true, game.Turn).StartsWith("guided-move:"), "At most one regional move per turn");
        Check(GuidedAutoplayPolicy.Styles.Length == 5 && GuidedAutoplayPolicy.Styles.Select(GuidedAutoplayPolicy.Name).Distinct().Count() == 5 &&
            GuidedAutoplayPolicy.Styles.All(s => GuidedAutoplayPolicy.Description(s).Length > 40), "Every style has a distinct name and a description");

        // Hex-per-turn travel: a walk under way never receives a second travel order.
        game.GuidedMove(Int32.Parse(move.Substring(12), CultureInfo.InvariantCulture));
        if (game.GuidedTravelPlan != null)
        {
            foreach (GuidedPlaystyle style in GuidedAutoplayPolicy.Styles)
            {
                string next = Next(game, style, 1, false, -100, -1);
                Check(!next.StartsWith("guided-move:") && !next.StartsWith("guided-journey:"), "No style redirects a walk in progress: " + style + " " + next);
            }
        }
        else Check(!Next(game, GuidedPlaystyle.Exploratory, 1).StartsWith("guided-move:"), "A band that has stepped this turn is not ordered to step again");
    }
    private static void SimulatedAutoplay()
    {
        foreach (GuidedPlaystyle style in GuidedAutoplayPolicy.Styles)
        {
            Game game = Create(true); game.EndTurn(); game.EndTurn();
            int turn = game.Turn, actions = 0, lastMove = -100, previousRegion = -1, commands = 0, walks = 0, mornings = 0;
            bool moved = false, answeredAdviser = false, answeredLeadership = false;
            while (game.Turn < 16 && !game.IsOver && commands < 160)
            {
                if (turn != game.Turn) { turn = game.Turn; actions = 0; moved = false; }
                var decision = game.PendingGuidedDecision;
                string command = Next(game, style, actions, moved, lastMove, previousRegion);
                Check(command.Length > 0, "Live autoplay has an available command");
                if (decision != null)
                {
                    var choice = GuidedAutoplayPolicy.ChooseDecision(game, style, decision);
                    Check(choice != null && choice.Enabled && command == "guided-choice:" + decision.Id + ":" + choice.Id, "Only enabled event options are chosen");
                    if (decision.Id == "leadership") { answeredLeadership = true; Check(choice.Id != "ancestral", "Mobile styles choose applicable authority"); }
                    if (decision.Id == "second-adviser")
                    {
                        answeredAdviser = true;
                        string expected = style == GuidedPlaystyle.Exploratory || style == GuidedPlaystyle.Aggressive ? "paths" : style == GuidedPlaystyle.Diplomatic ? "peace" : "stores";
                        Check(choice.Id == expected, "Each style selects its distinct adviser preference");
                    }
                }
                int beforeTurn = game.Turn, beforeInfluence = game.Influence, region = game.World.Cells[game.Player.CellId].RegionId, beforeCell = game.Player.CellId;
                bool walking = game.GuidedTravelPlan != null;
                Execute(game, command); commands++; actions++;
                Check(game.Turn <= beforeTurn + 1, "One policy command never skips multiple turns");
                if (command == "guided-gather" || command.StartsWith("guided-move:"))
                    Check(game.Influence == beforeInfluence - 1, "Autonomous orders pay ordinary influence");
                if (command.StartsWith("guided-move:"))
                {
                    moved = true; lastMove = game.Turn; previousRegion = region; walks++;
                    Check(game.World.Cells[beforeCell].Neighbors.Contains(game.Player.CellId), "A travel order walks exactly one hex on its own turn");
                }
                if (command == "end" && walking && game.GuidedTravelPlan != null) mornings++;
                var cap = game.GuidedStorageCapacity(game.Player.Id);
                Check(game.Player.Food >= 0 && game.Player.Food <= cap.Food + .001 && game.Player.Wood <= cap.Wood + .001 && game.Player.Salt <= cap.Salt + .001,
                    "Autoplay respects resource limits");
            }
            Check(game.Turn >= 16 && !game.IsOver, "This opening reaches turn sixteen under " + style);
            Check(answeredLeadership && answeredAdviser, "Autoplay handles the opening event arc under " + style);
            if (style == GuidedPlaystyle.Exploratory) Check(walks > 0, "The explorer actually sets out during the opening");
            Console.WriteLine(style + ": turn " + game.Turn + ", " + commands + " commands, " + walks + " walks, " + mornings + " mornings still walking, " + game.Player.Population + " people.");
        }
    }
    public static int Main()
    {
        try { PolicySafety(); SimulatedAutoplay(); Console.WriteLine("Guided autoplay policy: " + checks + " focused checks passed."); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}

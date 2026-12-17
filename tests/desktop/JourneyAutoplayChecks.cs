using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Explicit offscreen policy fixtures, not replay claims. Each issued order goes
// through the normal desktop dispatcher; resource and movement effects are real,
// including the hex-per-turn walk a journey order now begins.
internal static class JourneyAutoplayChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;
    private static string preferences;
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            string output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
            preferences = Path.Combine(output, "autoplay-advisers.txt"); File.WriteAllText(preferences, "High");
            File.WriteAllText(Path.Combine(output, "voice-muted.txt"), "true");
            PublicTravelAndBudget(); SafeDeliveries(); AcceptedDeadlines(); WoodlandRestraint();
            Console.WriteLine("PASS journey autoplay: " + checks + " checks; reserves, accepted deadlines, woodland restraint, public destinations and hex-by-hex movement accounting.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static GameForm Form(int turn)
    {
        var constructor = typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null);
        GameForm form = (GameForm)constructor.Invoke(new object[] { preferences });
        Call(form, "ResetGuidedPresentation"); Game game = GameOf(form);
        Check(game.GuidedJourneysEnabled && game.FantasyCommitmentsEnabled && game.MovementPointsEnabled, "The fixture uses the current opt-in rules.");
        game.Turn = turn; game.Player.Food = 400; game.Player.Wood = 100; game.Player.Salt = 30;
        Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "stores");
        Set(game, "guidedContactChosen", true); Set(game, "guidedHouseholdOfferTurn", 100); Set(game, "guidedNextHuntOfferTurn", 100);
        Set(game, "fantasyStoryLastTurn", turn); Call(game, "SetGuidedInfluence", 8);
        // The later cultivation discussion is not this fixture's subject.
        typeof(Game).GetProperty("GuidedAgricultureIntroduced", Members).SetValue(game, true, null);
        Set(form, "guidedReport", false); Set(form, "guidedDecisionOpen", false);
        Check(game.PendingGuidedDecision == null, "Unrelated opening decisions are resolved explicitly in this fixture" +
            (game.PendingGuidedDecision == null ? "." : ": " + game.PendingGuidedDecision.Id));
        return form;
    }
    private static void Meet(Game game, int id)
    {
        object state = ((IDictionary)Get(game, "guidedFantasy"))[id]; Set(state, "Met", true); Set(state, "Chosen", true);
        if (id == game.GuidedNeighborBandId) typeof(Game).GetProperty("GuidedContactMade", Members).SetValue(game, true, null);
        game.Bands[id].CellId = game.World.Cells[game.Player.CellId].Neighbors.First(n => game.World.Cells[n].IsLand && game.World.Cells[n].Terrain != Terrain.Ice);
        game.Explored.Add(game.Bands[id].CellId);
        Call(game, "SetFantasyPeace", game.Player.Id, id, "Autoplay fixture peaceful contact.");
        game.Bands[id].Food = game.Bands[id].Wood = game.Bands[id].Salt = 0;
    }
    private static string Next(Game game, GuidedPlaystyle style, int actions = 0, bool moved = false, int lastMove = -100)
    { return GuidedAutoplayPolicy.NextCommand(game, style, actions, moved, lastMove, -1); }
    private static FantasyCommitmentInfo Promise(Game game, string id) { return game.FantasyCommitments.Single(p => p.Id == id); }
    private static void Order(GameForm form, string command)
    {
        int before = Commands(form).Count;
        Call(form, "RunGuidedCommand", command);
        Check(Commands(form).Count == before + 1 && Commands(form).Last() == command, "The advertised command uses the recorded desktop dispatcher.");
    }

    private static void PublicTravelAndBudget()
    {
        using (GameForm form = Form(4))
        {
            Game game = GameOf(form); string first = Next(game, GuidedPlaystyle.Exploratory);
            Check(first == "guided-journey:rumor-dwarf", "A provisioned explorer follows the public dwarven report.");
            Check(Next(game, GuidedPlaystyle.Diplomatic) == first, "A diplomat can also follow an available public report.");
            Check(!Next(game, GuidedPlaystyle.Defensive).StartsWith("guided-journey:"), "The defensive style keeps its more cautious ordinary travel policy.");
            Check(Next(game, GuidedPlaystyle.Exploratory, 6) == "end", "The action budget closes the turn before optional travel.");
            Check(!Next(game, GuidedPlaystyle.Exploratory, 0, true).StartsWith("guided-journey:"), "Autoplay does not walk a second journey in one turn.");
            Check(!Next(game, GuidedPlaystyle.Exploratory, 0, false, game.Turn).StartsWith("guided-journey:"), "Public exploration respects the style's travel interval.");
            Call(game, "SetGuidedInfluence", 0);
            Check(Next(game, GuidedPlaystyle.Exploratory) == "end", "No influence yields an end order, not repeated ineffective travel.");
            Call(game, "SetGuidedInfluence", 8); game.Player.Food = game.Upkeep(game.Player);
            Check(Next(game, GuidedPlaystyle.Exploratory) == "guided-gather", "Immediate food security takes precedence over a public report.");
            game.Player.Food = 400;
            VisibleLocal(game, game.GuidedGoblinBandId);
            Check(Next(game, GuidedPlaystyle.Exploratory) != "guided-journey:visit:" + game.GuidedGoblinBandId, "A hostile visible goblin band is not an exploration destination.");
            VisibleLocal(game, game.GuidedDwarfBandId);
            Check(Next(game, GuidedPlaystyle.Exploratory) == "guided-journey:visit:" + game.GuidedDwarfBandId, "A visible uncontacted peaceful band is preferred over a coarse report.");
            typeof(Game).GetProperty("GuidedJourneysEnabled", Members).SetValue(game, false, null);
            Check(!Next(game, GuidedPlaystyle.Exploratory).StartsWith("guided-journey:"), "V20 stories retain their original regional command vocabulary.");
        }
    }

    private static void SafeDeliveries()
    {
        using (GameForm form = Form(12))
        {
            Game game = GameOf(form); int id = game.GuidedDwarfBandId; Meet(game, id);
            string key = "supply:" + id;
            string offeredOrder = Next(game, GuidedPlaystyle.Defensive);
            Check(!offeredOrder.Contains(":accept") && Promise(game, key).Status == "Offered", "Autoplay never accepts an optional promise by itself.");
            Check(Promise(game, key).Actions.Single(a => a.Id == "accept").Enabled, "The supply fixture is within real meeting distance and can make its promise.");
            game.FantasyCommitmentAction(key, "accept"); game.Player.CellId = Promise(game, key).DestinationCellId;
            double upkeep = game.Upkeep(game.Player); game.Player.Food = 2 * upkeep + 34;
            Check(Next(game, GuidedPlaystyle.Diplomatic) == "guided-gather", "A delivery that would leave less than two turns of food triggers replenishment first.");
            Band recipient = game.Bands[id]; GuidedStorageLimit limit = game.GuidedStorageCapacity(id);
            recipient.Food = limit.Food - 5; recipient.Wood = limit.Wood - 3;
            game.Player.Food = 2 * upkeep + 5;
            Check(Promise(game, key).DeliveryFood == 5, "Policy can read the actual storage-capped delivery rather than the original recipe.");
            string command = Next(game, GuidedPlaystyle.Defensive);
            Check(command == "fantasy-commitment:" + key + ":fulfil", "A safe partial delivery is honored immediately.");
            Order(form, command);
            Check(Math.Abs(game.Player.Food - 2 * upkeep) < .00001 && Promise(game, key).Status == "Active", "Partial delivery preserves two turns of food and leaves only the real debt active.");
            Check(Next(game, GuidedPlaystyle.Defensive) != command, "Full recipient stores cannot create repeated ineffective deliveries.");
            recipient.Food = recipient.Wood = 0; game.Player.Food = 2 * upkeep + 30; Call(game, "SetGuidedInfluence", 0);
            Check(Next(game, GuidedPlaystyle.Defensive) == command, "A free, safe final delivery may finish even with no influence.");
            Order(form, command);
            Check(Promise(game, key).Status == "Completed" && game.Influence == 0 && Math.Abs(game.Player.Food - 2 * upkeep) < .00001,
                "Final fulfillment has the advertised completion and reserve effect.");
            Check(Next(game, GuidedPlaystyle.Defensive) == "end", "Completed promises do not loop when influence is exhausted.");
        }
    }

    private static void AcceptedDeadlines()
    {
        using (GameForm form = Form(12))
        {
            Game game = GameOf(form); Meet(game, game.GuidedDwarfBandId); Meet(game, game.GuidedGoblinBandId);
            Call(game, "SetFantasyTruce", game.Player.Id, game.GuidedGoblinBandId, 8, "Autoplay fixture truce.");
            string supply = "supply:" + game.GuidedDwarfBandId, tribute = "tribute:" + game.GuidedGoblinBandId;
            game.FantasyCommitmentAction(supply, "accept"); game.FantasyCommitmentAction(tribute, "accept");
            var homes = new HashSet<int>(game.FantasyCommitments.Where(p => p.Status != "Offered").Select(p => p.RegionId));
            game.Player.CellId = game.GuidedDestinations().First(r => !homes.Contains(r.RegionId)).CellId;
            JourneyDestination route = game.GuidedJourneys().Single(r => r.Id == "commitment:" + tribute);
            Check(route.CanTravel, "The agreed goblin delivery has a reachable regional leg in this fixture.");
            string command = Next(game, GuidedPlaystyle.Exploratory, 0, false, game.Turn);
            Check(command == "guided-journey:commitment:" + tribute, "The earlier accepted deadline overrides leisure preferences and the leisure interval.");
            int turn = game.Turn, influence = game.Influence, start = game.Player.CellId; Order(form, command);
            GuidedTravelPlan plan = game.GuidedTravelPlan;
            Check(game.Turn == turn && game.Influence == influence - 1 && (game.Player.CellId == route.CellId ||
                plan != null && plan.DestinationCellId == route.CellId && plan.JourneyId == route.Id && game.World.Cells[start].Neighbors.Contains(game.Player.CellId)),
                "An accepted promise journey spends one influence and begins its actual next leg one hex at a time.");
            Check((bool)Get(form, "guidedAutoplayMoved") && (int)Get(form, "guidedAutoplayLastMove") == game.Turn && (int)Get(form, "guidedAutoplayActions") == 1,
                "Journey commands count as movement and as one autoplay action, whoever issued them.");
            string after = Next(game, GuidedPlaystyle.Exploratory, 1, true, game.Turn);
            Check(!after.StartsWith("guided-journey:") && !after.StartsWith("guided-move:"), "Movement accounting prevents an immediate second leg.");
            if (plan != null)
            {
                string walking = Next(game, GuidedPlaystyle.Exploratory, 0, false, -100);
                Check(!walking.StartsWith("guided-journey:") && !walking.StartsWith("guided-move:"), "A walk in progress is never redirected by the policy.");
            }
            Check(Next(game, GuidedPlaystyle.Exploratory, 6) == "end", "Accepted obligations still respect the action budget.");
        }
    }

    private static void WoodlandRestraint()
    {
        using (GameForm form = Form(12))
        {
            Game game = GameOf(form); Meet(game, game.GuidedElfBandId); string key = "stewardship:" + game.GuidedElfBandId;
            game.FantasyCommitmentAction(key, "accept"); game.Player.CellId = Promise(game, key).DestinationCellId;
            game.Player.Food = game.Upkeep(game.Player) * 2.5;
            Check(Next(game, GuidedPlaystyle.Defensive).StartsWith("guided-move:"), "A defensive band leaves the resting woodland to replenish instead of breaking the promise.");
            Check(Next(game, GuidedPlaystyle.Defensive, 1, true) == "end", "Without another move, adequate reserves allow the woodland to stay quiet.");
            game.Player.Food = game.Upkeep(game.Player) * .5;
            Check(Next(game, GuidedPlaystyle.Defensive).StartsWith("guided-move:"), "A reachable alternative is preferred even during imminent hunger.");
            Check(Next(game, GuidedPlaystyle.Defensive, 1, true) == "guided-gather", "Immediate hunger permits the documented last-resort gathering when no move remains.");
            game.Player.Food = game.Upkeep(game.Player) * 2.5; game.Turn += 4; Set(game, "fantasyStoryLastTurn", game.Turn); Call(game, "SetGuidedInfluence", 0);
            string command = Next(game, GuidedPlaystyle.Defensive);
            Check(command == "fantasy-commitment:" + key + ":fulfil", "Four quiet turns make the accepted woodland promise the next autoplay order.");
            Order(form, command);
            Check(Promise(game, key).Status == "Completed" && game.Influence == 2, "Honoring the woodland produces its actual influence reward.");
        }
    }

    private static void VisibleLocal(Game game, int id)
    {
        int region = game.World.Cells[game.Player.CellId].RegionId;
        foreach (Cell cell in game.World.Cells.Where(c => c.IsLand && c.Terrain != Terrain.Ice && c.RegionId == region))
        {
            game.Bands[id].CellId = cell.Id; game.Explored.Add(cell.Id);
            if (game.GuidedJourneys().Any(r => r.Id == "visit:" + id && r.CanTravel)) return;
        }
        throw new Exception("No local visible visit fixture was available.");
    }
    private static Game GameOf(GameForm form) { return (Game)Get(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Get(form, "commands"); }
    private static object Get(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Members).SetValue(target, value); }
    private static object Call(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static void Check(bool condition, string message) { checks++; if (!condition) throw new Exception(message); }
}

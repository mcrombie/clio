using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Real desktop command routing and replay, using only artifact-local preferences
// and saves. The zero-influence cancellation/fulfilment fixtures are labelled
// separately and are not presented as command-replay verification.
internal static class GuidedJourneyReplayChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static string directory, preferences;
    private static int checks;
    private static bool smoke = true;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            directory = Path.GetFullPath(args[0]); Directory.CreateDirectory(directory);
            preferences = Path.Combine(directory, "journey-advisers.txt");
            File.WriteAllText(preferences, "None"); File.WriteAllText(Path.Combine(directory, "voice-muted.txt"), "true");
            using (GameForm form = NewForm())
            {
                Game game = GameOf(form);
                Check(game.GuidedJourneysEnabled && game.FantasyCommitmentsEnabled && game.FantasyRelationsEnabled,
                    "The default desktop records all V21 journey, promise and relationship opt-ins.");
                string opening = Path.Combine(directory, "opening-v21.clio"); Call(form, "WriteStory", opening);
                CheckLegacy(opening); RoundTrip(form, "new-opening-v21.clio");
                bool savedJourney = false, savedAccept = false, savedPartial = false, savedComplete = false;
                string supply = null;
                for (int guard = 0; guard < 180 && game.Turn < 22 && !savedComplete && !game.IsOver; guard++)
                {
                    Quiesce(form);
                    if (game.Turn == 1) { Run(form, "end"); continue; }
                    bool canDeliverFirstPartial = supply != null && !savedPartial &&
                        (game.Player.Food < 35 || game.Player.Wood < 12) && game.FantasyCommitments.Any(p => p.Id == supply && p.Actions.Any(a => a.Id == "fulfil" && a.Enabled));
                    if (!canDeliverFirstPartial && game.Influence > 0 && game.Player.Food < game.Upkeep(game.Player) * 1.4)
                    { Run(form, "guided-gather"); Quiesce(form); }
                    if (game.Turn >= 8 && supply == null)
                    {
                        FantasyCommitmentInfo offer = game.FantasyCommitments.FirstOrDefault(p => p.PartnerBandId == game.GuidedDwarfBandId &&
                            p.Status == "Offered" && p.Actions.Any(a => a.Id == "accept" && a.Enabled));
                        if (offer != null)
                        {
                            supply = offer.Id; Run(form, "fantasy-commitment:" + supply + ":accept");
                            Check(Commands(form).Last() == "fantasy-commitment:" + supply + ":accept", "A colon-bearing supply ID passes through the desktop dispatcher intact.");
                            RoundTrip(form, "accepted-promise-v21.clio"); savedAccept = true;
                        }
                    }
                    if (supply != null)
                    {
                        FantasyCommitmentInfo promise = game.FantasyCommitments.Single(p => p.Id == supply);
                        JourneyDestination travel = game.GuidedJourneys().FirstOrDefault(d => d.Id == "commitment:" + supply && d.CanTravel);
                        if (travel != null && game.GuidedTravelPlan == null && game.MovesLeft(game.Player.Id) > 0) { Run(form, "guided-journey:" + travel.Id); Quiesce(form); }
                        promise = game.FantasyCommitments.Single(p => p.Id == supply);
                        bool partialOpportunity = game.Player.Wood < 12 || game.Player.Food < 35 || savedPartial || game.Turn >= 14;
                        if (partialOpportunity && promise.Actions.Any(a => a.Id == "fulfil" && a.Enabled))
                        {
                            double food = game.Player.Food, wood = game.Player.Wood;
                            Run(form, "fantasy-commitment:" + supply + ":fulfil");
                            promise = game.FantasyCommitments.Single(p => p.Id == supply);
                            Check(game.Player.Food <= food && game.Player.Wood <= wood, "Delivery spends existing player supplies.");
                            if (promise.Status == "Completed") { RoundTrip(form, "completed-promise-v21.clio"); savedComplete = true; }
                            else
                            {
                                RoundTrip(form, "partial-delivery-v21.clio"); savedPartial = true; smoke = false;
                                if (game.Influence > 0) { Run(form, "guided-gather"); Quiesce(form); }
                            }
                        }
                    }
                    // Stay beside the dwarven hosts until the offer is made;
                    // accepting a promise is now a local conversation.
                    // Bands enter one hex per turn: at most one journey order a
                    // turn, and none while an earlier walk is still under way.
                    for (int trip = 0; trip < 1 && supply == null && game.Influence > 0 && game.PendingGuidedDecision == null && !game.BattleLocked &&
                        game.GuidedTravelPlan == null && game.MovesLeft(game.Player.Id) > 0; trip++)
                    {
                        JourneyDestination[] destinations = game.GuidedJourneys();
                        JourneyDestination next = destinations.FirstOrDefault(d => d.CanTravel && d.Id == "visit:" + game.GuidedDwarfBandId);
                        if (next == null) next = destinations.FirstOrDefault(d => d.CanTravel && d.Id == "rumor-dwarf");
                        if (next == null) break;
                        int before = game.Player.CellId; Run(form, "guided-journey:" + next.Id); Quiesce(form);
                        Check(before != game.Player.CellId, "A recorded report or visit command moves along its displayed regional approach.");
                        if (!savedJourney) { RoundTrip(form, "regional-journey-v21.clio"); savedJourney = true; }
                    }
                    if (!savedComplete) { Quiesce(form); Run(form, "end"); }
                }
                Check(savedJourney && savedAccept && savedComplete, "Recorded play travels, accepts a promise and completes its deliveries.");
                Check(savedPartial, "Recorded play includes a saved partial delivery before completion.");
                Check(game.FantasyCommitmentNews.Any(n => n.Contains("Delivered")) && game.FantasyCommitmentNews.Any(n => n.Contains("supplied")),
                    "Partial progress and completion appear in the promise news archive.");
                RoundTrip(form, "continued-journeys-v21.clio");
                Check(!form.Visible, "The harness opens no player window.");
                Console.WriteLine("Recorded play reached turn " + game.Turn + ", " + Commands(form).Count + " commands; partial and completed " + supply + ".");
            }
            CheckZeroInfluenceFixture();
            Console.WriteLine("PASS guided journey desktop replay: " + checks + " checks; V21 journeys and promises, partial/completed saves, V20 isolation, zero-influence actions.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static void CheckZeroInfluenceFixture()
    {
        using (GameForm form = NewForm())
        {
            Call(form, "ReadStory", Path.Combine(directory, "accepted-promise-v21.clio"));
            Game game = GameOf(form); Quiesce(form);
            FantasyCommitmentInfo promise = game.FantasyCommitments.First(p => p.Id.StartsWith("supply:") && (p.Status == "Active" || p.Status == "Ready"));
            // UI command admission fixture only. Its altered resources/location
            // are deliberately not written as a replayable story.
            game.Player.CellId = promise.DestinationCellId; game.Player.Food = 200; game.Player.Wood = 30;
            game.Bands[promise.PartnerBandId].Food = 0; game.Bands[promise.PartnerBandId].Wood = 0;
            Call(game, "SetGuidedInfluence", 0); int count = Commands(form).Count;
            Run(form, "fantasy-commitment:" + promise.Id + ":fulfil");
            Check(Commands(form).Count == count + 1 && game.FantasyCommitments.Single(p => p.Id == promise.Id).Status == "Completed" && game.Influence == 0,
                "RunGuidedCommand admits a free fulfilment at zero influence and executes it.");
        }
        using (GameForm form = NewForm())
        {
            Call(form, "ReadStory", Path.Combine(directory, "accepted-promise-v21.clio")); Quiesce(form);
            Game game = GameOf(form); FantasyCommitmentInfo promise = game.FantasyCommitments.First(p => p.Id.StartsWith("supply:") && (p.Status == "Active" || p.Status == "Ready"));
            Call(game, "SetGuidedInfluence", 0); int count = Commands(form).Count;
            Run(form, "fantasy-commitment:" + promise.Id + ":abandon");
            Check(Commands(form).Count == count + 1 && game.FantasyCommitments.Single(p => p.Id == promise.Id).Status == "Cancelled" && game.Influence == 0,
                "RunGuidedCommand admits releasing a promise at zero influence.");
            int current = Commands(form).Count; Call(form, "RunGuidedCommand", "guided-gather");
            Check(Commands(form).Count == current, "The free-promise exception does not accidentally permit paid gathering at zero influence.");
        }
    }

    private static void CheckLegacy(string opening)
    {
        // The header advances with later releases; the boundary under test is V20/V21.
        string current = (string)typeof(GameForm).Assembly.GetType("Clio.Desktop.StoryHeader").GetField("CurrentVersion", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null);
        string[] rows = File.ReadAllLines(opening); Check(rows[0] == current, "New desktop saves use the current header.");
        rows[0] = "CLIO-STORY-20";
        string path = Path.Combine(directory, "legacy-v20.clio");
        File.WriteAllLines(path, rows.Where(r => r != "enable-guided-journeys" && r != "enable-fantasy-commitments"));
        using (GameForm legacy = NewForm())
        {
            Call(legacy, "ReadStory", path); Call(legacy, "ResetGuidedPresentation"); Game game = GameOf(legacy);
            Check(game.FantasyRelationsEnabled && !game.GuidedJourneysEnabled && !game.FantasyCommitmentsEnabled,
                "Loading a turn-one V20 story retains its relationship rules without injecting journeys or promises.");
            Check(!Commands(legacy).Contains("enable-guided-journeys") && !Commands(legacy).Contains("enable-fantasy-commitments"), "Legacy loading records no new opt-ins.");
            Run(legacy, "end"); Run(legacy, "guided-gather"); Quiesce(legacy); Run(legacy, "end");
            RoundTrip(legacy, "continued-legacy-v21.clio");
        }
    }
    private static void RoundTrip(GameForm form, string name)
    {
        string before = Snapshot(GameOf(form)), archive = ArchiveSnapshot(form), path = Path.Combine(directory, name);
        Call(form, "WriteStory", path);
        using (GameForm restored = NewForm())
        {
            Call(restored, "ReadStory", path);
            Check(before == Snapshot(GameOf(restored)), "Exact journey, promise, resource, relationship and news replay: " + name);
            Check(archive == ArchiveSnapshot(restored), "Exact report archive replay: " + name);
            Check(Commands(form).SequenceEqual(Commands(restored)), "Exact colon-bearing command log replay: " + name);
        }
    }
    private static string Snapshot(Game game)
    {
        string baseline = (string)typeof(FantasyStoryReplayChecks).GetMethod("Snapshot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { game });
        StringBuilder text = new StringBuilder(baseline); text.Append('|').Append(game.GuidedJourneysEnabled).Append('|').Append(game.FantasyCommitmentsEnabled);
        foreach (JourneyDestination d in game.GuidedJourneys()) text.Append('|').Append(d.Id).Append(':').Append(d.CellId).Append(':').Append(d.RegionId).Append(':').Append(d.Known).Append(':').Append(d.RouteKnown).Append(':').Append(d.PartnerBandId).Append(':').Append(d.CanTravel).Append(':').Append(d.Reason);
        foreach (FantasyCommitmentInfo p in game.FantasyCommitments)
        {
            text.Append('|').Append(p.Id).Append(':').Append(p.Status).Append(':').Append(p.Progress).Append(':').Append(p.DestinationCellId).Append(':').Append(p.RegionId).Append(':').Append(p.DeadlineTurn);
            foreach (GuidedDecisionOption a in p.Actions) text.Append(':').Append(a.Id).Append(':').Append(a.Enabled).Append(':').Append(a.Effect);
        }
        return text.Append('|').Append(String.Join("~", game.FantasyCommitmentNews)).ToString();
    }
    private static string ArchiveSnapshot(GameForm form)
    {
        object archive = Field(form, "guidedReportArchive"); if (archive == null) return "";
        StringBuilder text = new StringBuilder();
        foreach (string name in new[] { "Reports", "Turns" })
            foreach (object item in (IEnumerable)archive.GetType().GetProperty(name, Members).GetValue(archive, null))
                text.Append(name).Append(':').Append(Field(item, "Id")).Append(':').Append(Field(item, "Turn")).Append(':')
                    .Append(Field(item, "Title")).Append(':').Append(Field(item, "Category")).Append(':').Append(Field(item, "Text")).Append('|');
        return text.ToString();
    }
    private static void Quiesce(GameForm form)
    {
        Game game = GameOf(form);
        for (int guard = 0; guard < 25; guard++)
        {
            if (game.BattleLocked) { Call(form, "RunBattleCommand", game.Battle.Phase == BattlePhase.Finished ? "battle-close" : "battle-auto", false); continue; }
            GuidedDecision d = game.PendingGuidedDecision; if (d == null) return;
            string[] preferences = smoke && d.Id.StartsWith("surplus:") ? new[] { "smoke", "fresh" } :
                new[] { "council", "routes", "fresh", "peace", "stores", "together", "leave", "trade", "neutral" };
            GuidedDecisionOption option = preferences.Select(id => d.Options.FirstOrDefault(o => o.Id == id && o.Enabled)).FirstOrDefault(o => o != null) ?? d.Options.First(o => o.Enabled);
            Run(form, "guided-choice:" + d.Id + ":" + option.Id);
        }
        throw new Exception("The current decisions did not settle within the bounded fixture loop.");
    }
    private static GameForm NewForm()
    { GameForm form = (GameForm)typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences }); Call(form, "ResetGuidedPresentation"); return form; }
    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Field(form, "commands"); }
    private static object Field(object obj, string name) { return obj.GetType().GetField(name, Members).GetValue(obj); }
    private static object Call(object obj, string name, params object[] args)
    {
        MethodInfo method = obj.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(obj, args); } catch (TargetInvocationException e) { throw new Exception(name + ": " + e.InnerException.Message, e.InnerException); }
    }
    private static void Run(GameForm form, string command)
    { int before = Commands(form).Count; Call(form, "RunGuidedCommand", command); Check(Commands(form).Count == before + 1, "Desktop command was recorded: " + command); }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
}

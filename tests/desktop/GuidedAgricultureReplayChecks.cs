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

// Version-boundary and continuation checks through the actual desktop command
// dispatcher. All gameplay is recorded; no resource/location fixtures are used.
// Preferences, muted voice setting, and saves remain in the artifact directory.
internal static class GuidedAgricultureReplayChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static string directory, preferences;
    private static int checks;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            directory = Path.GetFullPath(args[0]); Directory.CreateDirectory(directory);
            preferences = Path.Combine(directory, "agriculture-advisers.txt");
            File.WriteAllText(preferences, "None"); File.WriteAllText(Path.Combine(directory, "voice-muted.txt"), "true");
            using (GameForm form = NewForm())
            {
                Game game = GameOf(form);
                Check(game.GuidedAgricultureEnabled && game.GuidedJourneysEnabled && game.FantasyCommitmentsEnabled,
                    "A new default desktop story records the V22 agriculture and earlier opt-ins.");
                string opening = Save(form, "opening-v22.clio");
                Check(File.ReadAllLines(opening)[0] == CurrentHeader(), "The new story uses the current save header.");
                Check(Commands(form).Count(c => c == "enable-guided-agriculture") == 1, "The agriculture opt-in is recorded exactly once.");
                CheckLegacyBoundary(opening); RoundTrip(form, "roundtrip-opening-v22.clio");

                for (int guard = 0; guard < 24 && !game.GuidedAgricultureIntroduced && !game.IsOver; guard++)
                { Quiesce(form); if (game.GuidedAgricultureIntroduced) break; SupplyWhenNeeded(form); Quiesce(form); Run(form, "end"); }
                Quiesce(form);
                Check(game.GuidedAgricultureIntroduced && game.GuidedAgricultureSites.Length == 0,
                    "Legitimate opening play reaches the optional agriculture discussion and retains mobility after deferring.");
                GuidedDecisionOption setup = game.GuidedAgricultureOptions.First(o => o.Id == "start:mixed");
                if (!setup.Enabled) { Run(form, "guided-gather"); Quiesce(form); }
                setup = game.GuidedAgricultureOptions.First(o => o.Id == "start:mixed");
                Check(setup.Enabled, "Recorded gathering supplies the mixed-plot setup without a fixture.");
                double food = game.Player.Food, wood = game.Player.Wood; int influence = game.Influence;
                Run(form, "guided-agriculture:start:mixed");
                AgricultureSiteInfo site = game.GuidedAgricultureSites.Single(); int siteId = site.Id;
                Check(Commands(form).Last() == "guided-agriculture:start:mixed" && site.Practice == "mixed" && site.Growing,
                    "The colon-bearing cultivation command reaches the desktop dispatcher intact.");
                Check(game.Player.Food < food && game.Player.Wood < wood && game.Influence == influence - 1,
                    "Recorded startup spends real food, wood and influence.");
                RoundTrip(form, "established-v22.clio");

                bool automatic = false, replanted = false;
                for (int guard = 0; guard < 22 && (!automatic || !replanted) && !game.IsOver; guard++)
                {
                    Quiesce(form); SupplyWhenNeeded(form); Quiesce(form); Run(form, "end");
                    site = game.GuidedAgricultureSites.Single(s => s.Id == siteId);
                    automatic = game.GuidedAgricultureNews.Count(n => n.Contains("Households draw")) >= 2;
                    replanted = site.CompletedHarvests > 0 && site.Growing;
                }
                Quiesce(form); site = game.GuidedAgricultureSites.Single(s => s.Id == siteId);
                Check(automatic && replanted, "Recorded turns include repeated automatic local provisions and a funded second crop cycle.");
                Check(!Commands(form).Any(c => c.StartsWith("guided-agriculture:collect:")), "The first automatic provision and resow cycle needs no manual collection command.");
                RoundTrip(form, "standing-cycle-v22.clio");

                SupplyWhenNeeded(form); Quiesce(form);
                GuidedRegionDestination away = game.GuidedDestinations().First();
                double localFood = site.FoodStored, localWood = site.WoodStored;
                Run(form, "guided-move:" + away.CellId);
                site = game.GuidedAgricultureSites.Single(s => s.Id == siteId);
                Check(Close(site.FoodStored, localFood) && Close(site.WoodStored, localWood), "Setting out leaves the plot's physical stock in place.");
                Quiesce(form); Walk(form);
                Check(game.World.Cells[game.Player.CellId].RegionId != site.RegionId, "A recorded ordinary move, walked one hex per turn, leaves the cultivated region.");
                site = game.GuidedAgricultureSites.Single(s => s.Id == siteId);
                Run(form, "end"); Quiesce(form); SupplyWhenNeeded(form); Quiesce(form);
                JourneyDestination returning = game.GuidedJourneys().First(d => d.Id == "agriculture:" + siteId);
                Check(returning.CanTravel, "The recorded agricultural site exposes a legal regional return journey.");
                Run(form, "guided-journey:" + returning.Id); Quiesce(form); Walk(form);
                Check(game.World.Cells[game.Player.CellId].RegionId == site.RegionId, "The agricultural journey, walked one hex per turn, returns to the actual site region.");
                RoundTrip(form, "returned-v22.clio");

                bool collected = false;
                for (int guard = 0; guard < 10 && !collected && !game.IsOver; guard++)
                {
                    Quiesce(form);
                    GuidedDecisionOption collect = game.GuidedAgricultureOptions.First(o => o.Id == "collect:" + siteId);
                    if (collect.Enabled)
                    {
                        influence = game.Influence; food = game.Player.Food; wood = game.Player.Wood;
                        Run(form, "guided-agriculture:" + collect.Id);
                        Check(game.Influence == influence && (game.Player.Food > food || game.Player.Wood > wood),
                            "Explicit collection is free and retrieves actual local resources after returning.");
                        collected = true;
                    }
                    else { SupplyWhenNeeded(form); Quiesce(form); Run(form, "end"); }
                }
                Check(collected, "Recorded play includes an explicit collection with a colon-bearing site ID.");
                RoundTrip(form, "collected-v22.clio");
                CheckContinuation(form);
                Check(!form.Visible, "The replay checks open no player window.");
                Console.WriteLine("Recorded agriculture path reached turn " + game.Turn + " with " + Commands(form).Count + " commands.");
            }
            Console.WriteLine("PASS guided agriculture desktop replay: " + checks + " checks; V22 saves, V21 opt-out, automatic provisions/resow, travel, collection and continuation.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static void CheckLegacyBoundary(string opening)
    {
        string[] rows = File.ReadAllLines(opening).Where(r => r != "enable-guided-agriculture").ToArray();
        rows[0] = "CLIO-STORY-21"; string legacyPath = Path.Combine(directory, "legacy-v21.clio"); File.WriteAllLines(legacyPath, rows);
        rows[0] = CurrentHeader(); string retainedPath = Path.Combine(directory, "v22-with-retained-v21-rules.clio"); File.WriteAllLines(retainedPath, rows);
        using (GameForm legacy = NewForm())
        using (GameForm retained = NewForm())
        {
            Call(legacy, "ReadStory", legacyPath); Call(retained, "ReadStory", retainedPath);
            Game game = GameOf(legacy);
            Check(!game.GuidedAgricultureEnabled && game.GuidedJourneysEnabled && game.FantasyCommitmentsEnabled,
                "A V21 save retains journeys and promises without agriculture being injected on load.");
            Check(!Commands(legacy).Contains("enable-guided-agriculture"), "Legacy loading records no agriculture opt-in.");
            Check(Snapshot(game) == Snapshot(GameOf(retained)), "Header V21 versus V22 does not change the same recorded old rules.");
            for (int guard = 0; guard < 20 && game.Turn < 14 && !game.IsOver; guard++)
            {
                int before = Commands(legacy).Count;
                Quiesce(legacy); SupplyWhenNeeded(legacy); Quiesce(legacy); Run(legacy, "end");
                foreach (string command in Commands(legacy).Skip(before).ToArray()) ReplayCommand(retained, command);
                Check(Snapshot(game) == Snapshot(GameOf(retained)), "Old gathering, choice, battle and end-turn commands replay unchanged across the header boundary.");
            }
            Check(game.Turn >= 14 && !game.GuidedAgricultureIntroduced && game.GuidedAgricultureSites.Length == 0,
                "An old story passes the introduction turn without gaining agricultural prompts or sites.");
            RoundTrip(legacy, "continued-legacy-as-v22.clio");
            string[] continued = File.ReadAllLines(Path.Combine(directory, "continued-legacy-as-v22.clio"));
            Check(continued[0] == CurrentHeader() && !continued.Contains("enable-guided-agriculture"),
                "Resaving an old story uses the current header while retaining its old feature flags.");
        }
    }

    // The header version advances with later releases; the boundary under test
    // is the V21/V22 agriculture opt-in, not a particular current number.
    private static string CurrentHeader()
    {
        Type header = typeof(GameForm).Assembly.GetType("Clio.Desktop.StoryHeader");
        return (string)header.GetField("CurrentVersion", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null);
    }

    private static void CheckContinuation(GameForm form)
    {
        string path = Save(form, "continuation-checkpoint-v22.clio");
        using (GameForm restored = NewForm())
        {
            Call(restored, "ReadStory", path);
            Check(Snapshot(GameOf(form)) == Snapshot(GameOf(restored)), "The continuation checkpoint reconstructs the exact simulation and private agricultural counters.");
            for (int step = 0; step < 6 && !GameOf(form).IsOver; step++)
            {
                int before = Commands(form).Count;
                Quiesce(form); SupplyWhenNeeded(form); Quiesce(form); Run(form, "end");
                foreach (string command in Commands(form).Skip(before).ToArray()) ReplayCommand(restored, command);
                Check(Snapshot(GameOf(form)) == Snapshot(GameOf(restored)), "A loaded crop story follows the same next commands and settles identically: continuation " + step + ".");
                Check(ArchiveSnapshot(form) == ArchiveSnapshot(restored), "Post-load reports and agricultural receipts continue identically: " + step + ".");
            }
            Check(Commands(form).SequenceEqual(Commands(restored)), "The original and restored continuation command logs remain identical.");
        }
        RoundTrip(form, "continued-harvest-v22.clio");
    }

    private static void SupplyWhenNeeded(GameForm form)
    {
        Game game = GameOf(form); if (game.Turn == 1 || game.Influence < 1 || game.PendingGuidedDecision != null || game.BattleLocked) return;
        double need = game.Upkeep(game.Player);
        AgricultureSiteInfo local = game.GuidedAgricultureSites.FirstOrDefault(s => s.IsHere);
        double food = game.Player.Food + (local == null ? 0 : local.FoodStored);
        double wood = game.Player.Wood + (local == null ? 0 : local.WoodStored);
        if (food < need * 1.4 || wood < WoodEconomy.FuelNeed(game.Player) * 1.2) Run(form, "guided-gather");
    }

    // Ordinary recorded turns until a walk that began with a travel order ends.
    private static void Walk(GameForm form)
    {
        Game game = GameOf(form);
        for (int guard = 0; guard < 12 && game.GuidedTravelPlan != null && !game.IsOver; guard++)
        { Quiesce(form); SupplyWhenNeeded(form); Quiesce(form); Run(form, "end"); }
        Quiesce(form);
        Check(game.GuidedTravelPlan == null, "A recorded walk of a few hexes finishes within the bounded turns.");
    }

    private static void Quiesce(GameForm form)
    {
        Game game = GameOf(form);
        for (int guard = 0; guard < 30; guard++)
        {
            if (game.BattleLocked) { ReplayCommand(form, game.Battle.Phase == BattlePhase.Finished ? "battle-close" : "battle-auto"); continue; }
            GuidedDecision decision = game.PendingGuidedDecision; if (decision == null) return;
            string[] preference = decision.Id == "agriculture-intro" ? new[] { "defer" } :
                new[] { "council", "routes", "fresh", "peace", "stores", "together", "leave", "trade", "neutral" };
            GuidedDecisionOption option = preference.Select(id => decision.Options.FirstOrDefault(o => o.Id == id && o.Enabled)).FirstOrDefault(o => o != null) ?? decision.Options.First(o => o.Enabled);
            Run(form, "guided-choice:" + decision.Id + ":" + option.Id);
        }
        throw new Exception("The bounded decision loop did not settle.");
    }

    private static string Save(GameForm form, string name)
    { string path = Path.Combine(directory, name); Call(form, "WriteStory", path); return path; }
    private static void RoundTrip(GameForm form, string name)
    {
        string before = Snapshot(GameOf(form)), archive = ArchiveSnapshot(form), path = Save(form, name);
        using (GameForm restored = NewForm())
        {
            Call(restored, "ReadStory", path);
            Check(before == Snapshot(GameOf(restored)), "Exact simulation/site/stock/knowledge/receipt replay: " + name);
            Check(archive == ArchiveSnapshot(restored), "Exact report archive replay: " + name);
            Check(Commands(form).SequenceEqual(Commands(restored)), "Exact command log replay: " + name);
        }
    }

    private static string Snapshot(Game game)
    {
        string baseline = (string)typeof(FantasyStoryReplayChecks).GetMethod("Snapshot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { game });
        StringBuilder text = new StringBuilder(baseline);
        text.Append('|').Append(game.GuidedJourneysEnabled).Append('|').Append(game.FantasyCommitmentsEnabled).Append('|')
            .Append(game.GuidedAgricultureEnabled).Append('|').Append(game.GuidedAgricultureIntroduced);
        foreach (string name in new[] { "actionRandom", "ecologyRandom", "agricultureLastTurn", "agricultureLastProvisionTurn", "agricultureLastDecisionTurn", "agricultureHarvestKnowledge", "agricultureNextId" })
            text.Append('|').Append(name).Append('=').Append(Field(game, name));
        foreach (object state in (IEnumerable)Field(game, "agricultureSites"))
            foreach (FieldInfo field in state.GetType().GetFields(Members).OrderBy(f => f.Name))
            {
                object value = field.GetValue(state); text.Append('|').Append(field.Name).Append('=');
                text.Append(value is double ? ((double)value).ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(value, CultureInfo.InvariantCulture));
            }
        foreach (AgricultureSiteInfo site in game.GuidedAgricultureSites)
            text.Append('|').Append(site.Id).Append(':').Append(site.RegionName).Append(':').Append(site.Status).Append(':').Append(site.Description);
        foreach (JourneyDestination journey in game.GuidedJourneys().Where(d => d.Id.StartsWith("agriculture:")))
            text.Append('|').Append(journey.Id).Append(':').Append(journey.CellId).Append(':').Append(journey.RegionId).Append(':').Append(journey.RouteKnown).Append(':').Append(journey.CanTravel);
        foreach (FantasyCommitmentInfo promise in game.FantasyCommitments)
            text.Append('|').Append(promise.Id).Append(':').Append(promise.Status).Append(':').Append(promise.Progress);
        return text.Append('|').Append(String.Join("~", game.GuidedAgricultureNews)).Append('|').Append(String.Join("~", game.FantasyCommitmentNews)).ToString();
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
    private static GameForm NewForm()
    { GameForm form = (GameForm)typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences }); Call(form, "ResetGuidedPresentation"); return form; }
    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Field(form, "commands"); }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static object Call(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); } catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static void ReplayCommand(GameForm form, string command)
    {
        if (command.StartsWith("battle-", StringComparison.Ordinal))
        { int before = Commands(form).Count; Call(form, "RunBattleCommand", command, false); Check(Commands(form).Count == before + 1, "Battle continuation command recorded: " + command); }
        else Run(form, command);
    }
    private static void Run(GameForm form, string command)
    { int before = Commands(form).Count; Call(form, "RunGuidedCommand", command); Check(Commands(form).Count == before + 1, "Desktop command recorded: " + command); }
    private static bool Close(double a, double b) { return Math.Abs(a - b) < .000001; }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
}

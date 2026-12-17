using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Explicit state fixtures for desktop layout and action dispatch. These checks
// make no natural-play or replay claim. No visible window or narration starts.
internal static class GuidedAgricultureUiChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static string output, preferences;
    private static int checks;
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
            preferences = Path.Combine(output, "advisers-fixture.txt");
            File.WriteAllText(preferences, "High"); File.WriteAllText(Path.Combine(output, "voice-muted.txt"), "true");
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (GameForm form = NewForm())
            {
                Game game = GameOf(form); string before = Snapshot(game); int commands = Commands(form).Count;
                Call(form, "OpenGuidedAgriculture", -1); Render(form, "01-farming-choices.png");
                Check(before == Snapshot(game) && Commands(form).Count == commands, "Opening Farming is read only.");
                Check((int)Field(form, "guidedPeoplePage") == 5, "Farming occupies the shared People & land sheet.");
                object[] setup = Buttons(form).Where(b => Bounds(b).X == 883 && Bounds(b).Width == 639 && Bounds(b).Height == 109).ToArray();
                Check(setup.Length == 3 && setup.All(b => Tip(b).Contains("1 influence")), "Three direct setup choices explain their actual costs.");
                int influence = game.Influence; double food = game.Player.Food, wood = game.Player.Wood;
                Click(setup[1]);
                Check(Commands(form).Last() == "guided-agriculture:start:mixed" && game.GuidedAgricultureSites.Length == 1,
                    "Clicking mixed plots directly dispatches its command without confirmation.");
                Check(game.Influence == influence - 1 && game.Player.Food < food && game.Player.Wood == wood - 9,
                    "The planting choice pays influence, actual food and setup wood.");
                Check((bool)Field(form, "guidedPeople") && (int)Field(form, "guidedPeoplePage") == 5, "Planting keeps its new site record open.");
                AgricultureSiteInfo first = game.GuidedAgricultureSites.Single();
                Render(form, "02-growing-mixed-plots.png");
                Check(Buttons(form).Any(b => Tip(b).Contains("Dry stalks and prunings")), "Wood stored locally has its own explanation.");
                Click(Buttons(form).Single(b => Tip(b).Contains("Existing crops continue growing; no automatic replanting.")));
                Check(!game.GuidedAgricultureSites.Single().Running && game.GuidedAgricultureSites.Single().Growing,
                    "Pause stops replanting without cancelling the growing crop.");
                Render(form, "03-paused-growing.png");

                game.Turn = first.ReadyTurn; Call(game, "AdvanceGuidedAgriculture");
                first = game.GuidedAgricultureSites.Single();
                Check(first.FoodStored > 0 && first.WoodStored > 0 && !first.Growing, "The controlled crop matures into real local food and fuel.");
                Call(form, "OpenGuidedAgriculture", first.Id); Render(form, "04-local-harvest.png");
                Check(Buttons(form).Any(b => Tip(b).StartsWith("Food produced by the last harvest")), "A harvested site shows last yield, not a stale next-harvest forecast.");
                GuidedStorageLimit limit = game.GuidedStorageCapacity(game.Player.Id);
                game.Player.Food = limit.Food; game.Player.Wood = limit.Wood;
                Render(form, "05-full-carrying-stores.png");
                object collect = Buttons(form).Single(b => Tip(b).Contains("Collect food and dry fuel into available carrying room"));
                Check(Tip(collect).Contains("no carrying room"), "A full household store explains why collection is unavailable.");
                before = Snapshot(game); commands = Commands(form).Count; Click(collect);
                Check(before == Snapshot(game) && Commands(form).Count == commands, "Disabled collection cannot mutate or record a command.");
                game.Player.Food -= 7; game.Player.Wood -= 2;
                Render(form, null); first = game.GuidedAgricultureSites.Single();
                food = game.Player.Food + first.FoodStored; wood = game.Player.Wood + first.WoodStored; influence = game.Influence;
                Click(Buttons(form).Single(b => Tip(b).Contains("Collect food and dry fuel into available carrying room")));
                first = game.GuidedAgricultureSites.Single();
                Check(Math.Abs(game.Player.Food + first.FoodStored - food) < .001 && Math.Abs(game.Player.Wood + first.WoodStored - wood) < .001,
                    "Partial collection conserves actual household plus local food and wood.");
                Check(game.Influence == influence && first.FoodStored > 0, "Collection is free and leaves excess harvest on the land.");

                int secondCell = game.GuidedDestinations().First().CellId;
                game.Player.CellId = secondCell; Call(form, "OpenGuidedAgriculture", first.Id); Render(form, "06-remote-site.png");
                before = Snapshot(game); commands = Commands(form).Count;
                Click(Buttons(form).Single(b => Tip(b).StartsWith("Preview this site's location")));
                Check((bool)Field(form, "guidedTravel") && (string)Field(form, "guidedPreviewJourney") == "agriculture:" + first.Id,
                    "Show route opens the exact planted-place preview.");
                Check(before == Snapshot(game) && Commands(form).Count == commands, "A route preview spends nothing and does not travel or reveal new land.");
                Render(form, "07-site-route.png"); Call(form, "OpenGuidedAgriculture", first.Id); Render(form, null);
                Check(!(bool)Field(form, "guidedTravel"), "Returning to Farming closes the journey preview.");
                collect = Buttons(form).Single(b => Tip(b).Contains("Collect food and dry fuel into available carrying room"));
                Check(Tip(collect).Contains("Return to this region first"), "Remote collection explains why supplies cannot teleport.");
                before = Snapshot(game); commands = Commands(form).Count; Click(collect);
                Check(before == Snapshot(game) && Commands(form).Count == commands, "The remote collection control has no game effect.");

                game.Player.Food = 300; game.Player.Wood = 45;
                Call(form, "OpenGuidedAgriculture", -1); Render(form, null);
                Click(Buttons(form).Single(b => Bounds(b).X == 883 && Bounds(b).Y == 678 && Bounds(b).Height == 109));
                AgricultureSiteInfo second = game.GuidedAgricultureSites.Single(s => s.Id != first.Id);
                game.Player.CellId = game.GuidedDestinations().First(c => c.RegionId != first.RegionId && c.RegionId != second.RegionId).CellId;
                Call(form, "OpenGuidedAgriculture", -1); Render(form, null);
                Click(Buttons(form).Single(b => Bounds(b).X == 883 && Bounds(b).Y == 442 && Bounds(b).Height == 109));
                Check(game.GuidedAgricultureSites.Length == 3, "All three current prototypes can own separate local plots.");
                Render(form, "08-three-places.png");
                Click(Buttons(form).Single(b => Tip(b) == "More cultivated places.")); Render(form, "09-third-place-tab.png");
                Check(Buttons(form).Count(b => Bounds(b).Y == 238 && Tip(b).Contains("Read this site's record")) == 1,
                    "The third place uses a second page without overlapping the route arrows.");
                int removed = game.GuidedAgricultureSites.Single(s => s.IsHere).Id;
                int memories = (int)Field(game, "agricultureHarvestKnowledge");
                Click(Buttons(form).Single(b => Tip(b).Contains("Fields and local food are left behind")));
                Check(!game.GuidedAgricultureSites.Any(s => s.Id == removed) && (int)Field(game, "agricultureHarvestKnowledge") == memories,
                    "Abandon directly removes that site while retaining learned harvest knowledge.");
                Render(form, "10-after-leaving-site.png");
            }
            Console.WriteLine("PASS " + checks + " focused Farming UI checks; 10 offscreen renders. " + output); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static GameForm NewForm()
    {
        GameForm form = (GameForm)typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences });
        form.ClientSize = new Size(1600, 960); Call(form, "ResetGuidedPresentation"); Set(Field(form, "map"), "AnimateUnits", false);
        Game game = GameOf(form); Check(game.GuidedAgricultureEnabled && game.GuidedJourneysEnabled, "The new desktop enables agriculture and journey previews.");
        game.Turn = 12; Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "peace");
        Set(game, "guidedHouseholdOfferTurn", 100); Set(game, "guidedNextHuntOfferTurn", 100); Set(game, "guidedContactChosen", true);
        IDictionary states = (IDictionary)Field(game, "guidedFantasy");
        foreach (int partner in game.GuidedFantasyBandIds) { Set(states[partner], "Met", true); Set(states[partner], "Chosen", true); }
        typeof(Game).GetProperty("GuidedContactMade", Members).SetValue(game, true, null);
        var chosen = (IDictionary)Field(game, "fantasyStoryChoices");
        foreach (object story in (Array)Call(game, "FantasyStoryCatalog", game.GuidedDwarfBandId, game.GuidedElfBandId, game.GuidedGoblinBandId))
            chosen[(string)Field(story, "Key")] = "fixture";
        Call(game, "ResolveGuidedAgricultureDecision", "defer"); Call(game, "SetGuidedInfluence", 12);
        game.Player.Food = 300; game.Player.Wood = 45;
        Set(form, "guidedReport", false); Set(form, "guidedDecisionOpen", false); Set(form, "hoverPoint", new PointF(-1, -1));
        return form;
    }
    private static void Render(GameForm form, string file)
    {
        string before = Snapshot(GameOf(form));
        using (Bitmap image = new Bitmap(1600, 960)) using (Graphics g = Graphics.FromImage(image))
        { Call(form, "Draw", g); if (file != null) image.Save(Path.Combine(output, file)); }
        Check(before == Snapshot(GameOf(form)), "Painting Farming preserves simulation state.");
        Check(Buttons(form).All(b => new RectangleF(0, 0, 1600, 960).Contains(Bounds(b))), "Every visible click target stays within the viewport.");
        if ((bool)Field(form, "guidedPeople"))
            Check(Buttons(form).Where(b => Bounds(b).X >= 881 && Bounds(b).Y >= 238 && Bounds(b).Y < 840).All(b => new RectangleF(850, 99, 726, 741).Contains(Bounds(b))),
                "All Farming controls fit inside the shared sheet.");
    }
    private static string Snapshot(Game game)
    {
        return game.Turn + "/" + game.Influence + "/" + game.Player.CellId + "/" + game.Player.Food.ToString("R", CultureInfo.InvariantCulture) + "/" +
            game.Player.Wood.ToString("R", CultureInfo.InvariantCulture) + "/" + game.Player.Salt.ToString("R", CultureInfo.InvariantCulture) + "/" +
            game.Explored.Count + "/" + game.GuidedTrust + "/" + String.Join("|", game.GuidedAgricultureSites.Select(s =>
            s.Id + ":" + s.Status + ":" + s.Running + ":" + s.FoodStored + ":" + s.WoodStored + ":" + s.ExpectedHarvest)) + "/" +
            String.Join("|", game.GuidedAgricultureNews);
    }
    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Field(form, "commands"); }
    private static IEnumerable<object> Buttons(GameForm form) { return ((IEnumerable)Field(form, "buttons")).Cast<object>(); }
    private static RectangleF Bounds(object button) { return (RectangleF)Field(button, "Bounds"); }
    private static string Tip(object button) { return (string)Field(button, "Tip") ?? ""; }
    private static void Click(object button) { ((Action)Field(button, "Click"))(); }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Members).SetValue(target, value); }
    private static object Call(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static void Check(bool condition, string message) { checks++; if (!condition) throw new Exception(message); }
}

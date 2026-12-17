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

// Offscreen fixtures explicitly arrange observed/remote bands. They verify UI
// routes and actual command effects, without claiming these setups are replays.
internal static class GuidedJourneysDesktopChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static string output, preferences;
    private static int checks;
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length != 1) throw new ArgumentException("Supply an artifact directory.");
            output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
            preferences = Path.Combine(output, "advisers-fixture.txt"); File.WriteAllText(preferences, "High");
            File.WriteAllText(Path.Combine(output, "voice-muted.txt"), "true");
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            RumorPreviewAndKey(); VisibleVisitClick(); DistantAndStale(); NoInfluencePlanning(); PageAndNumpad();
            Console.WriteLine("PASS guided journeys desktop: " + checks + " checks; map preview, camera restoration, report/visit commands, disabled routes and keyboard pages.");
            Console.WriteLine("Artifacts: " + output); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static GameForm NewForm(int turn)
    {
        var constructor = typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null);
        GameForm form = (GameForm)constructor.Invoke(new object[] { preferences });
        form.ClientSize = new Size(1600, 960); Call(form, "ResetGuidedPresentation");
        Set(Field(form, "map"), "AnimateUnits", false);
        Game game = GameOf(form); Check(game.GuidedJourneysEnabled, "New guided stories enable the journey interface.");
        game.Turn = turn; Call(game, "SetGuidedInfluence", 8); game.Player.Food = 400;
        // These fixtures verify the route interface and each journey's arrival,
        // not the hex-per-turn walk (covered by the movement-point suites), so
        // the band is given enough movement points to finish a leg at once.
        game.Player.MovementPoints = 40;
        Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "stores"); Set(game, "guidedContactChosen", true);
        Set(form, "guidedReport", false); Set(form, "guidedDecisionOpen", false);
        return form;
    }

    private static void RumorPreviewAndKey()
    {
        using (GameForm form = NewForm(4))
        {
            Game game = GameOf(form); object map = Field(form, "map");
            JourneyDestination rumor = game.GuidedJourneys().Single(r => r.Id == "rumor-dwarf");
            Check(rumor.CanTravel && rumor.PartnerBandId == -1, "The first regional report offers an approach without naming a hidden band's position.");
            double longitude = (double)Field(map, "Longitude"), latitude = (double)Field(map, "Latitude"), zoom = (double)Field(map, "Zoom");
            string before = Snapshot(game); int commands = Commands(form).Count;
            Call(form, "OpenGuidedJourneyPreview", rumor.Id); Render(form, "01-regional-report.png");
            Check(Snapshot(game) == before && Commands(form).Count == commands, "Opening and painting a report preview costs nothing and reveals no land or contact.");
            Check((bool)Field(form, "guidedJourneyTab") && (string)Field(form, "guidedPreviewJourney") == rumor.Id, "A report pin can open its exact journey directly.");
            string tips = String.Join("\n", Buttons(form).Select(Tip));
            Check(!tips.Contains(game.Bands[game.GuidedDwarfBandId].Name) && !tips.Contains(game.Bands[game.GuidedElfBandId].Name), "Rumor controls do not reveal unknown people's proper names.");
            var knownPath = ((IEnumerable)Field(map, "guidedKnownPath")).Cast<int>();
            Check(knownPath.All(game.Explored.Contains), "The solid route preview reads only known land.");
            object row = Buttons(form).Single(b => Bounds(b).Y == 328 && Bounds(b).Width == 307);
            Check((bool)Call(form, "UpdateGuidedTravelHover", Center(Bounds(row))) && Snapshot(game) == before, "Hovering selects a route without spending or exploring.");
            Press(form, Keys.Tab); Check(!(bool)Field(form, "guidedJourneyTab"), "Tab returns to the preserved Regions list.");
            Press(form, Keys.Tab); Check((bool)Field(form, "guidedJourneyTab"), "Tab returns to People & reports.");
            Press(form, Keys.Escape);
            Check(!(bool)Field(form, "guidedTravel") && (double)Field(map, "Longitude") == longitude && (double)Field(map, "Latitude") == latitude && (double)Field(map, "Zoom") == zoom,
                "Cancel restores the camera that preceded both preview tabs.");
            Call(form, "OpenGuidedJourneyPreview", rumor.Id); int influence = game.Influence, turn = game.Turn;
            Press(form, Keys.D1);
            Check(Commands(form).Last() == "guided-journey:rumor-dwarf" && game.Player.CellId == rumor.CellId && game.Influence == influence - 1 && game.Turn == turn,
                "The number-row key executes the displayed report leg for one influence without ending a turn.");
            Check(!game.GuidedHasMetPeople(game.GuidedDwarfBandId) || game.GuidedBandsWithinMeetingDistance(game.Player.Id, game.GuidedDwarfBandId), "Following a report does not fabricate distant first contact.");
            Check(!(bool)Field(form, "guidedTravelCameraSaved"), "Successful report travel leaves no stale saved preview camera.");
        }
    }

    private static int PutVisibleLocal(Game game, int id)
    {
        int region = game.World.Cells[game.Player.CellId].RegionId;
        foreach (Cell candidate in game.World.Cells.Where(c => c.IsLand && c.Terrain != Terrain.Ice && c.RegionId == region)
            .OrderBy(c => Vec3.Dot(c.Center, game.World.Cells[game.Player.CellId].Center)))
        {
            game.Bands[id].CellId = candidate.Id; game.Explored.Add(candidate.Id);
            JourneyDestination route = game.GuidedJourneys().FirstOrDefault(r => r.Id == "visit:" + id);
            if (route != null && route.CanTravel && !game.GuidedBandsWithinMeetingDistance(game.Player.Id, id)) return candidate.Id;
        }
        throw new Exception("Fixture could not find a separated, reachable local visitor.");
    }

    private static void VisibleVisitClick()
    {
        using (GameForm form = NewForm(4))
        {
            Game game = GameOf(form); int dwarf = game.GuidedDwarfBandId; PutVisibleLocal(game, dwarf);
            JourneyDestination route = game.GuidedJourneys().Single(r => r.Id == "visit:" + dwarf);
            Check(route.CanTravel && !game.GuidedHasMetPeople(dwarf), "A visible distant local band can be approached before first contact.");
            Call(form, "OpenGuidedJourneyPreview", route.Id); Render(form, "02-visible-visit.png");
            object target = ((IEnumerable)Property(Field(form, "map"), "GuidedJourneyTargets")).Cast<object>().Single(t => (string)Property(t, "Item2") == route.Id);
            RectangleF hit = (RectangleF)Property(target, "Item1"); PointF point = Center(hit);
            Check(!((IEnumerable)Field(form, "guidedPanels")).Cast<RectangleF>().Any(p => p.Contains(point)), "The selected visit pin remains reachable outside the drawer and captions.");
            int influence = game.Influence, turn = game.Turn;
            Check((bool)Call(form, "TryGuidedTravelMapClick", point), "The actual map pin accepts a direct journey click.");
            Check(Commands(form).Last() == "guided-journey:visit:" + dwarf && game.Player.CellId == route.CellId && game.Influence == influence - 1 && game.Turn == turn,
                "The pin executes the exact observed arrival with one influence.");
            Check(game.GuidedBandsWithinMeetingDistance(game.Player.Id, dwarf) && game.GuidedHasMetPeople(dwarf), "The walk reaches real meeting distance and creates actual contact.");
        }
    }

    private static void DistantAndStale()
    {
        using (GameForm form = NewForm(4))
        {
            Game game = GameOf(form); int dwarf = game.GuidedDwarfBandId;
            PutVisibleLocal(game, dwarf); Call(form, "OpenGuidedJourneyPreview", "visit:" + dwarf); Render(form, null);
            HashSet<int> near = new HashSet<int>(game.GuidedDestinations().Select(r => r.RegionId)); near.Add(game.World.Cells[game.Player.CellId].RegionId);
            Cell far = game.World.Cells.First(c => c.IsLand && c.Terrain != Terrain.Ice && !near.Contains(c.RegionId));
            game.Bands[dwarf].CellId = far.Id; game.Explored.Add(far.Id);
            string before = Snapshot(game); int count = Commands(form).Count;
            Press(form, Keys.Enter);
            Check(Commands(form).Count == count && Snapshot(game) == before, "A once-valid preview is revalidated when a band moves away.");
            Call(form, "SetGuidedJourneyTab", true); Render(form, "03-distant-unavailable.png");
            JourneyDestination route = game.GuidedJourneys().Single(r => r.Id == "visit:" + dwarf);
            Check(!route.CanTravel && route.CellId < 0 && route.Reason.Length > 0, "A distant observed band explains why it cannot be visited directly.");
            Check(!((IEnumerable)Property(Field(form, "map"), "GuidedJourneyTargets")).Cast<object>().Any(t => (string)Property(t, "Item2") == route.Id), "An unavailable distant visit creates no false arrival pin.");
            object row = Buttons(form).First(b => Bounds(b).Y == 328 && Bounds(b).Width == 307);
            Check(Tip(row).Contains(route.Reason), "The unavailable row exposes the actual reason."); Click(row);
            Check(Commands(form).Count == count && Snapshot(game) == before, "Clicking that row cannot teleport, spend or advance the world.");
        }
    }

    private static void NoInfluencePlanning()
    {
        using (GameForm form = NewForm(4))
        {
            Game game = GameOf(form); Call(game, "SetGuidedInfluence", 0);
            JourneyDestination route = game.GuidedJourneys().Single(r => r.Id == "rumor-dwarf");
            Check(!route.CanTravel && route.CellId >= 0 && route.Reason.Length > 0, "A zero-influence report preserves its geometry and explains its price.");
            string before = Snapshot(game); int count = Commands(form).Count;
            Call(form, "OpenGuidedJourneyPreview", route.Id); Render(form, "05-plan-without-influence.png");
            Check((bool)Field(form, "guidedTravel") && (bool)Field(form, "guidedJourneyTab"), "A player can still inspect a journey before earning its influence.");
            object row = Buttons(form).Single(b => Bounds(b).Y == 328 && Bounds(b).Width == 307);
            Check(Tip(row).Contains(route.Reason), "The disabled report explains why its travel action is unavailable.");
            Click(row); Press(form, Keys.D1); Press(form, Keys.Enter);
            Check(Commands(form).Count == count && Snapshot(game) == before, "Click, number and Enter cannot spend or travel with no influence.");
            Press(form, Keys.Tab); Render(form, null);
            object region = Buttons(form).First(b => Bounds(b).Y == 328 && Bounds(b).Width == 307);
            Check(Tip(region).Contains("need 1 influence"), "The Regions tab explains the same unavailable influence cost.");
            Click(region); Press(form, Keys.D1); Press(form, Keys.Enter);
            Check(Commands(form).Count == count && Snapshot(game) == before, "Ordinary region rows and hotkeys also remain inert while planning without influence.");
        }
    }

    private static void PageAndNumpad()
    {
        using (GameForm form = NewForm(6))
        {
            Game game = GameOf(form);
            foreach (int id in game.GuidedFantasyBandIds) PutVisibleLocal(game, id);
            JourneyDestination[] destinations = game.GuidedJourneys(); Check(destinations.Length >= 5, "The bounded fixture offers a second page of people and reports.");
            Call(form, "OpenGuidedJourneyPreview", destinations[0].Id); Press(form, Keys.PageDown); Render(form, "04-journeys-page-two.png");
            Check((int)Field(form, "guidedJourneyPage") == 1 && (string)Field(form, "guidedPreviewJourney") == destinations[4].Id, "Page Down selects the first item on the next bounded page.");
            JourneyDestination selected = game.GuidedJourneys().First(r => r.Id == destinations[4].Id); int influence = game.Influence;
            Press(form, Keys.NumPad1);
            Check(Commands(form).Last() == "guided-journey:" + selected.Id && game.Player.CellId == selected.CellId && game.Influence == influence - 1,
                "Numpad 1 chooses item 1 on the displayed page, not a hidden first-page route.");
            Check(!form.Visible && (bool)Property(Field(form, "firstAdviserVoice"), "Muted"), "The fixture stays offscreen with narration muted.");
        }
    }

    private static string Snapshot(Game game)
    {
        return game.Turn + ":" + game.Influence + ":" + game.Player.CellId + ":" + game.Player.Population + ":" +
            game.Player.Food.ToString("R", CultureInfo.InvariantCulture) + ":" + game.Chronicle.Count + ":" +
            String.Join(",", game.Explored.OrderBy(id => id)) + ":" + String.Join("|", game.GuidedFantasyBandIds.Select(id => id + "/" + game.Bands[id].CellId + "/" + game.GuidedHasMetPeople(id)));
    }
    private static void Render(GameForm form, string name)
    {
        string before = Snapshot(GameOf(form));
        using (Bitmap bitmap = new Bitmap(1600, 960)) using (Graphics graphics = Graphics.FromImage(bitmap))
        { Call(form, "Draw", graphics); if (name != null) bitmap.Save(Path.Combine(output, name)); }
        Check(before == Snapshot(GameOf(form)), "Journey drawing leaves locations, resources and knowledge unchanged.");
        Check(Buttons(form).All(b => new RectangleF(0, 0, 1600, 960).Contains(Bounds(b))), "Every journey control fits the viewport.");
    }
    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Field(form, "commands"); }
    private static IEnumerable<object> Buttons(GameForm form) { return ((IEnumerable)Field(form, "buttons")).Cast<object>(); }
    private static RectangleF Bounds(object button) { return (RectangleF)Field(button, "Bounds"); }
    private static string Tip(object button) { return (string)Field(button, "Tip") ?? ""; }
    private static PointF Center(RectangleF box) { return new PointF(box.X + box.Width / 2, box.Y + box.Height / 2); }
    private static void Click(object button) { ((Action)Field(button, "Click"))(); }
    private static void Press(GameForm form, Keys key) { Call(form, "OnKey", form, new KeyEventArgs(key)); ((ISet<Keys>)Field(form, "guidedChoiceKeysHeld")).Clear(); }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static object Property(object target, string name) { return target.GetType().GetProperty(name, Members).GetValue(target, null); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Members).SetValue(target, value); }
    private static object Call(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static void Check(bool condition, string message) { checks++; if (!condition) throw new Exception(message); }
}

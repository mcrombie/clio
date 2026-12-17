using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using Clio.Desktop;
using Clio.Simulation;

// Deliberately tiny graph fixtures, not recorded campaigns. They isolate the
// known-detour/hidden-shortcut case that ordinary seed play need not encounter.
internal static class GuidedJourneyPathChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;
    [STAThread]
    private static int Main()
    {
        try
        {
            CheckHiddenShortcut(); CheckBorderApproach();
            Console.WriteLine("PASS guided journey path: " + checks + " focused checks."); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static Game Fixture()
    {
        Game game = new Game(new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
            FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
            CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
            BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
        game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage(); game.EnableGuidedCloseContact();
        game.EnableForestDensity(); game.EnableGuidedFantasyPeoples(); game.EnableFantasyRelations(); game.EnableGuidedJourneys();
        game.Turn = 3; Call(game, "SetGuidedInfluence", 5);
        int[][] neighbors = { new[] { 1, 2 }, new[] { 0, 5 }, new[] { 0, 3 }, new[] { 2, 4 },
            new[] { 3, 5 }, new[] { 1, 4, 6 }, new[] { 5 } };
        int region = game.World.Cells[game.Player.CellId].RegionId;
        for (int i = 0; i < 7; i++)
        { game.World.Cells[i].Neighbors = neighbors[i]; game.World.Cells[i].Terrain = Terrain.Grassland; game.World.Cells[i].RegionId = region; }
        game.Player.CellId = 0; game.Bands[game.GuidedDwarfBandId].CellId = 6;
        game.Explored.Clear(); foreach (int id in new[] { 0, 2, 3, 4, 5, 6 }) game.Explored.Add(id);
        return game;
    }

    private static void CheckHiddenShortcut()
    {
        Game game = Fixture(); string id = "visit:" + game.GuidedDwarfBandId;
        JourneyDestination route = game.GuidedJourneys().Single(r => r.Id == id);
        Check(route.CanTravel && route.CellId == 5 && route.Known && !route.RouteKnown,
            "A known endpoint beyond an unseen shortcut is explicitly not an entirely known route.");
        Check(game.GuidedJourneyKnownRoute(id).SequenceEqual(new[] { 0 }),
            "Only the actual path's known prefix is exposed, not the alternate longer known detour.");
        Check(game.GuidedJourneyKnownRoute("visit:missing").Length == 0, "Invalid journey IDs expose no route.");
        string before = String.Join(",", game.Explored.OrderBy(c => c)); int influence = game.Influence;
        object map = Activator.CreateInstance(typeof(GameForm).Assembly.GetType("Clio.Desktop.MapRenderer"), true);
        try
        {
            using (Bitmap image = new Bitmap(1600, 960))
            using (Graphics graphics = Graphics.FromImage(image))
            {
                Call(map, "DrawGuidedJourneysPreview", graphics, game, new[] { route }, id);
                Check(((IEnumerable)Field(map, "guidedKnownPath")).Cast<int>().SequenceEqual(new[] { 0 }),
                    "The rendered solid segment is the exact shared prefix; the longer detour is never drawn as the route.");
                Check(before == String.Join(",", game.Explored.OrderBy(c => c)) && game.Influence == influence,
                    "Inspecting and rendering the route reveals nothing and spends nothing.");
                game.Explored.Add(1); route = game.GuidedJourneys().Single(r => r.Id == id);
                Call(map, "DrawGuidedJourneysPreview", graphics, game, new[] { route }, id);
                Check(route.RouteKnown && ((IEnumerable)Field(map, "guidedKnownPath")).Cast<int>().SequenceEqual(new[] { 0, 1, 5 }),
                    "Once the shortcut is known, the renderer refreshes to the complete actual path.");
            }
        }
        finally { ((IDisposable)map).Dispose(); }
        game.Explored.Remove(1);
        game.GuidedJourney(id);
        Check(game.Player.CellId == 5 && game.Influence == influence - 1 && game.Explored.Contains(1),
            "Execution traverses the shared shortcut, reveals it on arrival and spends exactly one influence.");
    }

    private static void CheckBorderApproach()
    {
        Game game = Fixture(); int originRegion = game.World.Cells[0].RegionId, otherRegion = originRegion + 10000;
        game.World.Cells[0].Neighbors = new[] { 1 };
        game.World.Cells[1].Neighbors = new[] { 0, 5 }; game.World.Cells[1].RegionId = otherRegion;
        game.World.Cells[5].Neighbors = new[] { 1, 6 };
        game.World.Cells[6].RegionId = otherRegion;
        game.Explored.Add(1);
        string id = "visit:" + game.GuidedDwarfBandId;
        JourneyDestination route = game.GuidedJourneys().Single(r => r.Id == id);
        Check(route.CanTravel && route.CellId == 5 && route.RegionId == originRegion,
            "A border-side approach can end back in the starting region after crossing the neighbor's land.");
        Check(game.GuidedJourneyKnownRoute(id).SequenceEqual(new[] { 0, 1, 5 }),
            "Planning preserves the actual target band's allowed region even when the arrival is on our side of the border.");
        int influence = game.Influence; game.GuidedJourney(id);
        Check(game.Player.CellId == 5 && game.Influence == influence - 1 && game.GuidedHasMetPeople(game.GuidedDwarfBandId),
            "A previewed border-side approach is executable and creates contact only after real adjacency.");
    }

    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static object Call(object target, string name, params object[] args)
    { return target.GetType().GetMethod(name, Members).Invoke(target, args); }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
}

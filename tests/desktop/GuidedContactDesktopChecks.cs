using System;
using System.Collections;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

internal static class GuidedContactDesktopChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;
    [STAThread]
    private static int Main()
    {
        try
        {
            using (GameForm form = new GameForm())
            {
                form.ClientSize = new Size(1600, 960); Invoke(form, "ResetGuidedPresentation");
                Game game = (Game)Field(form, "game"); game.EnableGuidedCloseContact();
                game.EndTurn(); game.GuidedGather(); game.EndTurn();
                Band other = game.Bands[game.GuidedNeighborBandId]; other.CellId = game.Player.CellId;
                object map = Field(form, "map"); Set(map, "AnimateUnits", false); Set(map, "Zoom", 14d);
                Invoke(map, "Focus", game.World.Cells[game.Player.CellId]); Set(form, "guidedReport", false);
                Draw(form);
                int[] bands = ((IEnumerable)Field(map, "bandTargets")).Cast<object>().Select(o => (int)o.GetType().GetProperty("Item2").GetValue(o, null)).Distinct().ToArray();
                Check(bands.Contains(game.Player.Id) && bands.Contains(other.Id), "Two peoples on the same hex both have visible selectable counters.");
                PointF target = ((IEnumerable)Field(map, "bandTargets")).Cast<object>().Where(o => (int)o.GetType().GetProperty("Item2").GetValue(o, null) == other.Id)
                    .Select(o => (RectangleF)o.GetType().GetProperty("Item1").GetValue(o, null)).Select(r => new PointF(r.X + r.Width / 2, r.Y + r.Height / 2)).First();
                Check((bool)Invoke(form, "TryGuidedBandClick", target), "The foreign counter opens its own details.");
                Check((int)Field(form, "guidedInspectedNeighbor") == other.Id, "The clicked band remains the inspected identity.");
                int influence = game.Influence, cell = game.Player.CellId, known = game.Explored.Count;
                Invoke(form, "ShowGuidedNeighbor"); Draw(form);
                Check(game.Influence == influence && game.Player.CellId == cell && game.Explored.Count == known, "Showing a visible neighbor spends nothing and reveals no new land.");
                int unseen = game.World.Cells.First(c => c.IsLand && !game.Explored.Contains(c.Id)).Id;
                other.CellId = unseen; Draw(form);
                bands = ((IEnumerable)Field(map, "bandTargets")).Cast<object>().Select(o => (int)o.GetType().GetProperty("Item2").GetValue(o, null)).Distinct().ToArray();
                Check(!bands.Contains(other.Id), "An unmapped foreign band is not drawn.");
                double longitude = (double)Field(map, "Longitude"), latitude = (double)Field(map, "Latitude");
                Invoke(form, "ShowGuidedNeighbor");
                Check((double)Field(map, "Longitude") == longitude && (double)Field(map, "Latitude") == latitude && game.Explored.Count == known,
                    "Show neighbor cannot expose an unseen location through camera movement.");
            }
            Console.WriteLine("PASS guided contact desktop: " + checks + " checks; distinct colocated peoples, selectable foreign counters, safe focus and fog."); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Members).SetValue(target, value); }
    private static object Invoke(object target, string name, params object[] args)
    { return target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args); }
    private static void Draw(GameForm form)
    { using (Bitmap image = new Bitmap(1600, 960)) using (Graphics g = Graphics.FromImage(image)) Invoke(form, "Draw", g); }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
}

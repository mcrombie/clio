using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Six deliberately composed offscreen review images, not a live playthrough.
internal static class CounselLayoutReview
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static string output;
    private static string renderOnly;
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
            renderOnly = args.Length > 1 ? args[1] : "";
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (GameForm form = new GameForm())
            {
                form.ClientSize = new Size(1600, 960); Invoke(form, "ResetGuidedPresentation");
                object map = Field(form, "map"); Set(map, "AnimateUnits", false);
                Invoke(form, "RunGuidedCommand", "end"); Invoke(form, "RunGuidedCommand", "guided-gather"); Invoke(form, "RunGuidedCommand", "end");
                Game game = (Game)Field(form, "game");
                GuidedOpportunity opportunity = game.GuidedOpportunities.First(o => o.Id == game.GuidedOpportunityReportId);
                Set(form, "guidedReport", true); Set(form, "guidedBriefTitle", opportunity.Title);
                Set(form, "guidedBriefText", game.GuidedOpportunityReport + "\n\nOur households can follow this reported abundance. Let us compare its position with the paths we already know before setting out.");
                Set(form, "guidedPointedOpportunity", opportunity.Id); Set(form, "guidedPointedRoute", false);
                Set(form, "guidedReportIntent", GuidedReportIntent.Opportunity); Set(form, "guidedKeyReport", true);
                Set(map, "Zoom", 18.0); Invoke(map, "Focus", game.World.Cells[game.Player.CellId]);
                Render(form, "01-event-edge", false);
                string before = game.Player.CellId + "/" + game.Influence + "/" + game.Explored.Count;
                Invoke(form, "ShowGuidedPointedOpportunity");
                if (before != game.Player.CellId + "/" + game.Influence + "/" + game.Explored.Count) throw new Exception("Show-on-map changed simulation state.");
                Render(form, "02-event-route", false);

                Set(form, "guidedReport", false); Set(form, "guidedSupplies", true);
                GuidedStorageLimit capacity = game.GuidedStorageCapacity(game.Player.Id);
                game.Player.Food = capacity.Food - 1; game.Player.Salt = capacity.Salt - 1; game.Player.Wood = capacity.Wood - 1;
                Render(form, "03-supplies-near-full", false);

                Set(form, "guidedSupplies", false); game.Turn = 4;
                Band neighbor = game.Bands[game.GuidedNeighborBandId]; neighbor.CellId = game.Player.CellId;
                typeof(Game).GetProperty("GuidedContactMade").SetValue(game, true, null);
                Set(game, "guidedContactChosen", true);
                Set(form, "guidedDecisionOpen", false); Set(form, "guidedInspectedNeighbor", neighbor.Id);
                Invoke(map, "Focus", game.World.Cells[game.Player.CellId]); Set(map, "Zoom", 14.0);
                Invoke(map, "InvalidateTerrain");
                Render(form, "04-foreign-band-same-hex", false);

                Set(form, "guidedInspectedNeighbor", -1); game.Turn = 5;
                Invoke(form, "OpenGuidedDecision"); Set(form, "hoverPoint", new PointF(403, 565));
                Render(form, "05-leadership-hover", false);
                form.ClientSize = new Size(1050, 700);
                Set(form, "hoverPoint", new PointF(403, 565));
                Render(form, "06-leadership-hover-minimum", true);
            }
            Console.WriteLine("Rendered " + (renderOnly.Length == 0 ? "six counsel layout cases" : renderOnly) + " into " + output + ". No player window or speech was started.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static void Render(GameForm form, string label, bool minimum)
    {
        if (renderOnly.Length > 0 && !renderOnly.Split(',').Contains(label)) return;
        int width = minimum ? form.ClientSize.Width : 1600, height = minimum ? form.ClientSize.Height : 960;
        using (Bitmap image = new Bitmap(width, height))
        using (Graphics g = Graphics.FromImage(image))
        {
            if (minimum) Invoke(form, "OnPaint", new PaintEventArgs(g, form.ClientRectangle)); else Invoke(form, "Draw", g);
            image.Save(Path.Combine(output, label + ".png"));
        }
        if (minimum)
        {
            RectangleF viewport = (RectangleF)form.GetType().GetProperty("GameViewport", Fields).GetValue(form, null);
            float scale = viewport.Width / 1600;
            foreach (object button in (IEnumerable)Field(form, "buttons"))
            {
                RectangleF bounds = (RectangleF)Field(button, "Bounds");
                RectangleF pixels = new RectangleF(viewport.X + bounds.X * scale, viewport.Y + bounds.Y * scale, bounds.Width * scale, bounds.Height * scale);
                if (!((RectangleF)form.ClientRectangle).Contains(pixels)) throw new Exception("Minimum-size control is outside viewport: " + pixels);
            }
        }
        Console.WriteLine(label + ": " + width + "x" + height);
    }
    private static object Field(object item, string name) { return item.GetType().GetField(name, Fields).GetValue(item); }
    private static void Set(object item, string name, object value) { item.GetType().GetField(name, Fields).SetValue(item, value); }
    private static object Invoke(object item, string name, params object[] args)
    {
        try { return item.GetType().GetMethods(Fields).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(item, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
}

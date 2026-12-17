using System;
using System.Collections;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

internal static class GuidedPointerChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;
    [STAThread]
    private static int Main()
    {
        try
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (GameForm form = new GameForm())
            {
                form.ClientSize = new Size(1600, 960); Invoke(form, "ResetGuidedPresentation");
                Game game = (Game)Field(form, "game");
                Invoke(form, "RunGuidedCommand", "end"); Invoke(form, "RunGuidedCommand", "guided-gather");
                Invoke(form, "RunGuidedCommand", "end");
                GuidedOpportunity first = (GuidedOpportunity)Property(form, "GuidedPointedOpportunity");
                Check(first != null && first.Id == game.GuidedOpportunityReportId, "The opening report targets its exact announced opportunity.");
                Check(game.GuidedOpportunityReport.IndexOf(first.Title, StringComparison.OrdinalIgnoreCase) >= 0, "The pointed mark is discussed in the current report.");
                string before = Snapshot(form);
                Draw(form); Invoke(form, "ShowGuidedPointedOpportunity"); Draw(form);
                Check(before == Snapshot(form), "Showing and drawing the destination spends no influence, changes no units, and uncovers no land.");
                Check((bool)Field(form, "guidedReport") && !(bool)Field(form, "guidedTravel"), "Showing the place keeps the adviser visible without opening a movement chooser.");
                object map = Field(form, "map"); RectangleF free = (RectangleF)Invoke(form, "GuidedPointerMapArea");
                object[] projection = { game, first.CellId, free, new PointF() };
                Check((bool)InvokeArgs(map, "GuidedOpportunityScreenPoint", projection), "Framing places the reported mark on screen beside the adviser.");
                PointF framed = (PointF)projection[3]; Check(free.Contains(framed), "The arrival mark fits the usable map area.");
                map.GetType().GetField("Longitude").SetValue(map, (double)Field(map, "Longitude") + Math.PI);
                projection = new object[] { game, first.CellId, free, new PointF() };
                Check(!(bool)InvokeArgs(map, "GuidedOpportunityScreenPoint", projection), "Panning away requests an off-map arrow rather than a false visible ring.");
                Draw(form); Invoke(form, "ShowGuidedPointedOpportunity"); Draw(form);
                Check(before == Snapshot(form), "Offscreen pointing and refocusing remain presentation-only.");
                Set(form, "guidedReport", false);
                Check(Property(form, "GuidedPointedOpportunity") == null, "Dismissing the adviser hides the pointer.");
                Set(form, "guidedReport", true);
                Set(form, "guidedBriefText", "Food reserves are low. Gather before travelling.");
                Invoke(form, "UpdateGuidedPointer", game.GuidedOpportunityReport, false);
                Check(Property(form, "GuidedPointedOpportunity") == null, "An unrelated warning does not retain a stale target.");
                int guard = 0;
                while (game.Turn < 15 && !game.IsOver && guard++ < 120)
                {
                    GuidedDecision decision = game.PendingGuidedDecision;
                    if (decision != null)
                    {
                        GuidedDecisionOption option = decision.Options.FirstOrDefault(o => o.Enabled && (o.Id == "council" || o.Id == "stores" || o.Id == "leave")) ?? decision.Options.First(o => o.Enabled);
                        Invoke(form, "RunGuidedCommand", "guided-choice:" + decision.Id + ":" + option.Id);
                    }
                    else if (game.Influence > 0 && game.Player.Food < game.Player.Population * 5) Invoke(form, "RunGuidedCommand", "guided-gather");
                    else Invoke(form, "RunGuidedCommand", "end");
                }
                Check(game.Turn == 15, "Fixture reaches a later ecological report.");
                GuidedOpportunity later = (GuidedOpportunity)Property(form, "GuidedPointedOpportunity");
                Check(later != null && later.Id == game.GuidedOpportunityReportId && later.Id != first.Id,
                    "A later report points to its own event identity, never the opening event or first arbitrary mark.");
                before = Snapshot(form); Draw(form); Invoke(form, "ShowGuidedPointedOpportunity"); Draw(form);
                Check(before == Snapshot(form), "The successive report preview leaves simulation state unchanged.");
            }
            Console.WriteLine("PASS guided pointers: " + checks + " checks; exact report targets, map framing, offscreen arrows, dismissals and unchanged simulation state.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Members).SetValue(target, value); }
    private static object Property(object target, string name) { return target.GetType().GetProperty(name, Members).GetValue(target, null); }
    private static object Invoke(object target, string name, params object[] args) { return InvokeArgs(target, name, args); }
    private static object InvokeArgs(object target, string name, object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    private static void Draw(GameForm form)
    { using (Bitmap image = new Bitmap(1600, 960)) using (Graphics g = Graphics.FromImage(image)) Invoke(form, "Draw", g); }
    private static string Snapshot(GameForm form)
    {
        Game game = (Game)Field(form, "game"); StringBuilder result = new StringBuilder();
        result.Append(game.Turn).Append('|').Append(game.Influence).Append('|').Append(Field(game, "actionRandom"));
        foreach (int cell in game.Explored.OrderBy(i => i)) result.Append('|').Append(cell);
        foreach (object item in game.Bands.Cast<object>().Concat(game.Beasts.Cast<object>()))
            foreach (FieldInfo field in item.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name))
                result.Append('|').Append(field.Name).Append('=').Append(Convert.ToString(field.GetValue(item), CultureInfo.InvariantCulture));
        foreach (double depletion in game.Depletion) result.Append('|').Append(depletion.ToString("R", CultureInfo.InvariantCulture));
        result.Append('|').Append(((ICollection)Field(form, "commands")).Count);
        return result.ToString();
    }
}

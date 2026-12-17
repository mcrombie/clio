using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

internal static class GuidedReportStackChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static int checks;
    private static object Field(object target, string name) { return target.GetType().GetField(name, Flags).GetValue(target); }
    private static object Call(object target, string name, params object[] args)
    { return target.GetType().GetMethods(Flags).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args); }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    private static object[] Cards(GameForm form)
    { return ((IEnumerable)Field(form, "buttons")).Cast<object>().Where(b => Field(b, "DoubleClick") != null).ToArray(); }
    private static Point At(object button)
    { RectangleF bounds = (RectangleF)Field(button, "Bounds"); return new Point((int)bounds.X + 110, (int)bounds.Y + 36); }
    private static void Click(GameForm form, Point point, int count)
    { Call(form, "GuidedPointerDown", new MouseEventArgs(MouseButtons.Left, count, point.X, point.Y, 0)); }
    private static void Draw(GameForm form, string path = null)
    {
        using (Bitmap canvas = new Bitmap(1600, 960)) using (Graphics graphics = Graphics.FromImage(canvas))
        { Call(form, "Draw", graphics); if (path != null) canvas.Save(path); }
    }
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            string output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (GameForm form = new GameForm())
            {
                form.ClientSize = new Size(1600, 960); Call(form, "ResetGuidedPresentation");
                Call(form, "RunGuidedCommand", "end"); Call(form, "RunGuidedCommand", "guided-gather"); Call(form, "RunGuidedCommand", "end");
                Game game = (Game)Field(form, "game");
                Call(form, "RunGuidedCommand", "guided-move:" + game.GuidedDestinations()[0].CellId);
                form.GetType().GetField("guidedReport", Flags).SetValue(form, false);
                int commands = ((IList)Field(form, "commands")).Count;
                Draw(form); object[] cards = Cards(form);
                Check(cards.Length == 4, "Four recent report cards are visible.");
                Point first = At(cards[0]); Click(form, first, 1);
                Check(!(bool)Field(form, "guidedArchiveOpen") && (int)Field(form, "guidedExpandedReport") >= 0, "A single click expands inline without opening the archive.");
                // No intervening paint: the click target must survive cleared buttons.
                Click(form, first, 2);
                Check((bool)Field(form, "guidedArchiveOpen"), "Double-click opens the report even before repaint.");
                Call(form, "CloseGuidedReportArchive"); Draw(form);
                cards = Cards(form); Point lower = At(cards[2]);
                Click(form, lower, 1); int selected = (int)Field(form, "guidedExpandedReport");
                Draw(form); cards = Cards(form);
                Check(cards.Count(b => ((RectangleF)Field(b, "Bounds")).Height > 100) == 1, "Expanding another report collapses the previous summary.");
                Check(At(cards[2]).Y < lower.Y, "The lower card reflows upward when the earlier summary closes.");
                Click(form, lower, 2);
                Check((bool)Field(form, "guidedArchiveOpen") && (int)Field(Field(form, "guidedArchiveSelected"), "Id") == selected, "Double-click after reflow opens the originally clicked report.");
                Call(form, "CloseGuidedReportArchive"); Draw(form);
                cards = Cards(form); Point expanded = At(cards[2]); Click(form, expanded, 1);
                Check((int)Field(form, "guidedExpandedReport") == -1 && !(bool)Field(form, "guidedArchiveOpen"), "Another single click collapses the summary.");
                Draw(form); cards = Cards(form); Click(form, At(cards[1]), 1); Draw(form, Path.Combine(output, "expanded-report.png"));
                Check(Cards(form).All(b => ((RectangleF)Field(b, "Bounds")).Bottom < 840), "Expanded stack stays clear of the bottom action controls.");
                Check(((IList)Field(form, "commands")).Count == commands && game.Turn == 3, "Reading reports consumes no commands or turns.");
            }
            Console.WriteLine("PASS report expansion: " + checks + " focused checks."); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

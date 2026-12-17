using System;
using System.Collections;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

internal static class GuidedReportArchiveChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;
    [STAThread]
    private static int Main(string[] args)
    {
        string directory = args.Length == 0 ? Path.Combine(Path.GetTempPath(), "clio-report-archive") : Path.GetFullPath(args[0]);
        Directory.CreateDirectory(directory);
        try
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (GameForm form = new GameForm())
            {
                form.ClientSize = new Size(1600, 960); Invoke(form, "ResetGuidedPresentation");
                Check(Items(Field(form, "guidedReportArchive"), "Turns").Length == 1, "Opening turn has its own archived report.");
                Invoke(form, "RunGuidedCommand", "end");
                object[] turns = Items(Field(form, "guidedReportArchive"), "Turns");
                Check(turns.Length == 2 && (int)Field(turns[1], "Turn") == 2, "Ending a turn adds exactly one next-morning summary.");
                string fixedReport = ReportText(turns[1]);
                Invoke(form, "RunGuidedCommand", "guided-gather");
                Check(ReportText(turns[1]) == fixedReport, "Gathering does not rewrite the completed morning report.");
                Check(Items(Field(form, "guidedReportArchive"), "Reports").Length == 2, "Gathering is an individual archived receipt.");
                Invoke(form, "RunGuidedCommand", "end");
                turns = Items(Field(form, "guidedReportArchive"), "Turns");
                Check((string)Field(turns[2], "Text") != null && ((string)Field(turns[2], "Text")).Contains("The gathering returns"), "The next completed summary includes that turn's work.");
                Game game = (Game)Field(form, "game");
                int guard = 0;
                while (game.Turn < 12 && !game.IsOver && guard++ < 100)
                {
                    GuidedDecision decision = game.PendingGuidedDecision;
                    if (decision != null)
                    {
                        GuidedDecisionOption option = decision.Options.FirstOrDefault(o => o.Enabled && (o.Id == "council" || o.Id == "stores" || o.Id == "leave")) ?? decision.Options.First(o => o.Enabled);
                        Invoke(form, "RunGuidedCommand", "guided-choice:" + decision.Id + ":" + option.Id);
                    }
                    else if (game.Influence > 0 && game.Player.Food < game.Player.Population * 6) Invoke(form, "RunGuidedCommand", "guided-gather");
                    else Invoke(form, "RunGuidedCommand", "end");
                }
                Check(game.Turn == 12, "Fixture reaches a multi-page turn archive.");
                turns = Items(Field(form, "guidedReportArchive"), "Turns");
                Check(turns.Length == game.Turn && turns.Select(t => (int)Field(t, "Turn")).Distinct().Count() == turns.Length, "Every completed turn is present exactly once.");
                string before = Snapshot(form), archive = ArchiveSnapshot(form);
                Invoke(form, "OpenGuidedReportArchive"); Draw(form, Path.Combine(directory, "latest-turn.png"));
                Check((bool)Field(form, "guidedArchiveOpen"), "Reports entry opens the archive.");
                Check((int)Field(Field(form, "guidedArchiveSelected"), "Turn") == game.Turn, "Archive opens the latest completed turn.");
                Invoke(form, "HandleGuidedArchiveKey", Keys.PageDown); Draw(form, Path.Combine(directory, "older-turns.png"));
                Check((int)Field(form, "guidedArchivePage") == 1, "Page Down exposes older turn summaries.");
                Invoke(form, "SetGuidedArchiveList", true); Draw(form, Path.Combine(directory, "all-reports.png"));
                Check((bool)Field(form, "guidedArchiveAllReports"), "Individual receipts remain available in All reports.");
                Check(before == Snapshot(form), "Opening, paging and reading reports never change the simulation.");
                Invoke(form, "HandleGuidedArchiveKey", Keys.Escape);
                Check(!(bool)Field(form, "guidedArchiveOpen"), "Escape closes the report page.");
                Set(form, "guidedReport", false); Set(form, "guidedPeople", false); Set(form, "guidedSupplies", false);
                Invoke(form, "InspectGuidedDecisionMap");
                Draw(form, Path.Combine(directory, "report-stack.png"));
                Check(before == Snapshot(form), "The compact stack is presentation only.");
                string path = Path.Combine(directory, "archive-story.clio"); Invoke(form, "WriteStory", path);
                Invoke(form, "ReadStory", path);
                if (archive != ArchiveSnapshot(form))
                {
                    File.WriteAllText(Path.Combine(directory, "archive-before.txt"), archive);
                    File.WriteAllText(Path.Combine(directory, "archive-after.txt"), ArchiveSnapshot(form));
                }
                Check(archive == ArchiveSnapshot(form), "Normal save replay restores every report and turn summary exactly.");
                Check(before == Snapshot(form), "Restoring the archive preserves the saved simulation state.");
                Invoke(form, "OpenGuidedReportArchive"); Draw(form, Path.Combine(directory, "restored-archive.png"));
                using (Bitmap canvas = new Bitmap(1000, 600)) using (Graphics g = Graphics.FromImage(canvas))
                {
                    string text = String.Join(" ", Enumerable.Range(0, 600).Select(i => "word" + i).ToArray());
                    string[] pages = (string[])InvokeStatic(form.GetType(), "PaginateGuidedReport", g, text, 450f, 100f);
                    Check(pages.Length > 1, "Long reports gain additional text pages.");
                    Check(String.Concat(pages).Replace(" ", "") == text.Replace(" ", ""), "Pagination retains every word, including the final page.");
                }
            }
            Console.WriteLine("PASS report archive: " + checks + " checks; detached summaries, receipts, paging, stack, save replay and unchanged simulation.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Members).SetValue(target, value); }
    private static object[] Items(object target, string property) { return ((IEnumerable)target.GetType().GetProperty(property, Members).GetValue(target, null)).Cast<object>().ToArray(); }
    private static object Invoke(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static object InvokeStatic(Type type, string name, params object[] args) { return type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args); }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    private static void Draw(GameForm form, string path)
    { using (Bitmap image = new Bitmap(1600, 960)) using (Graphics g = Graphics.FromImage(image)) { Invoke(form, "Draw", g); image.Save(path); } }
    private static string ReportText(object report)
    {
        StringBuilder text = new StringBuilder();
        foreach (string field in new[] { "Id", "Turn", "Title", "Text", "Category", "TurnSummary" }) text.Append(Field(report, field)).Append('|');
        foreach (string side in new[] { "Before", "After" })
            foreach (string field in new[] { "Turn", "People", "Influence", "Cell", "Food", "Salt", "Wood", "KnownPlaces", "Place" })
                text.Append(Convert.ToString(Field(Field(report, side), field), CultureInfo.InvariantCulture)).Append('|');
        return text.ToString();
    }
    private static string ArchiveSnapshot(GameForm form)
    {
        object ledger = Field(form, "guidedReportArchive");
        return String.Join("\n", Items(ledger, "Turns").Concat(Items(ledger, "Reports")).Select(ReportText).ToArray());
    }
    private static string Snapshot(GameForm form)
    {
        Game game = (Game)Field(form, "game");
        return game.Turn + "|" + game.Influence + "|" + game.Player.Population + "|" + game.Player.CellId + "|" +
            game.Player.Food.ToString("R", CultureInfo.InvariantCulture) + "|" + game.Player.Salt.ToString("R", CultureInfo.InvariantCulture) + "|" +
            game.Player.Wood.ToString("R", CultureInfo.InvariantCulture) + "|" + Field(game, "actionRandom") + "|" + game.Explored.Count;
    }
}

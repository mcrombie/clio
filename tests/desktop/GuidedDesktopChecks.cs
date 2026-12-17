using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Isolated, offscreen fixtures: no player windows, preferences, or saves are used.
internal static class GuidedDesktopChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int assertions;
    private static string output;
    private static readonly HashSet<string> renderedDecisions = new HashSet<string>();
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Stopwatch timer = Stopwatch.StartNew();
            if (args.Length > 1 && args[1] == "--legacy-visual")
                typeof(GameForm).Assembly.GetType("Clio.Desktop.VisualChecks").GetMethod("Run", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            CheckLegacyGuidedUpgrade();
            using (GameForm form = NewForm())
            {
                Game game = GameOf(form);
                Check(game.Turn == 1 && game.Influence == 0 && game.Bands.Count == 2, "New opening has two founding bands and no first-night orders.");
                Render(form, "01-evening");
                Run(form, "guided-gather"); Check(game.Turn == 1 && game.Influence == 0, "Evening cannot gather.");
                Run(form, "end"); Check(game.Turn == 2 && game.Influence == 1, "Morning grants the first influence.");
                Render(form, "02-influence"); Run(form, "guided-gather");
                Advance(form, 5);
                Check(game.PendingGuidedDecision != null && game.PendingGuidedDecision.Id == "leadership", "Leadership appears on turn five.");
                Render(form, "05-leadership");
                CheckModal(form);
                string before = Snapshot(game);
                Invoke(form, "InspectGuidedDecisionMap"); Render(form, "05-inspect");
                Check(!(bool)Property(form, "GuidedArcModal"), "Inspect map dismisses the sheet without answering.");
                Run(form, "end"); Check(before == Snapshot(game), "Pending decision blocks advancing the world.");
                Check((bool)Property(form, "GuidedArcModal"), "Blocked end-turn reopens the decision.");
                RoundTrip(form, "pending-leadership");
                form.ClientSize = new Size(1050, 700); RenderMinimum(form, "05-leadership-minimum");
                ClickChoice(form, "council"); form.ClientSize = new Size(1600, 960);
                Check(!game.GuidedLeadershipSummary.Contains("Not yet"), "Choice commits with one click.");
                Check(game.PendingGuidedDecision == null || game.PendingGuidedDecision.Id != "leadership", "No confirm step follows the choice at the minimum viewport.");
                Advance(form, 10);
                Check(game.PendingGuidedDecision != null && game.PendingGuidedDecision.Id == "second-adviser", "Adviser selection appears at turn ten.");
                Render(form, "10-advisers"); CheckModal(form); ClickChoice(form, "paths");
                Check(game.GuidedSecondAdviserTitle == "Pathfinder", "Selected adviser persists immediately.");
                Advance(form, 22);
                RoundTrip(form, "established-story");
                // Continue original and reconstructed stories with identical real commands.
                string save = Path.Combine(output, "continued.clio"); Invoke(form, "WriteStory", save);
                using (GameForm restored = NewForm())
                {
                    Invoke(restored, "ReadStory", save);
                    for (int i = 0; i < 40 && !game.IsOver; i++)
                    {
                        string command = NextCommand(game); Run(form, command); Run(restored, command);
                        Check(Snapshot(game) == Snapshot(GameOf(restored)), "Replay continues identically after command " + command + ".");
                    }
                }
                Invoke(form, "OpenGuidedPeople", 0); Render(form, "land-records");
                Invoke(form, "OpenGuidedPeople", 1); Render(form, "people-records");
                Invoke(form, "OpenGuidedPeople", 2); Render(form, "relations");
                Invoke(form, "OpenGuidedPeople", 3); Render(form, "counsel");
                InvalidLoad(form);
            }
            Console.WriteLine("PASS guided desktop: " + assertions + " assertions in " + timer.Elapsed.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture) + "s; offscreen opening/event/detail renders, one-click choices, pending-event blocking, V18 save/replay and continuation, invalid-load isolation.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static GameForm NewForm()
    {
        GameForm form = new GameForm(); form.ClientSize = new Size(1600, 960);
        Invoke(form, "ResetGuidedPresentation");
        object map = Field(form, "map"); map.GetType().GetField("AnimateUnits").SetValue(map, false);
        return form;
    }
    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static object Field(object target, string name)
    { return target.GetType().GetField(name, Private | BindingFlags.Public).GetValue(target); }
    private static object Property(object target, string name)
    { return target.GetType().GetProperty(name, Private | BindingFlags.Public).GetValue(target, null); }
    private static object Invoke(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Private | BindingFlags.Public).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static void Run(GameForm form, string command) { Invoke(form, "RunGuidedCommand", command); }
    private static void Check(bool value, string message)
    { if (!value) throw new Exception(message); assertions++; }
    private static IEnumerable<object> Buttons(GameForm form) { return ((IEnumerable)Field(form, "buttons")).Cast<object>(); }
    private static void CheckModal(GameForm form)
    {
        Check((bool)Property(form, "GuidedArcModal"), "Decision sheet is open.");
        int choices = Buttons(form).Count(b => ((string)Field(b, "Tip") ?? "").Contains("Click this card"));
        Check(choices == GameOf(form).PendingGuidedDecision.Options.Count(o => o.Enabled), "Each enabled option has its own immediate-click target.");
        Check(!Buttons(form).Any(b => ((string)Field(b, "Tip") ?? "").Contains("Rest until morning")), "Underlying end-turn target is absent.");
    }
    private static void ClickChoice(GameForm form, string optionId)
    {
        GuidedDecision decision = GameOf(form).PendingGuidedDecision;
        GuidedDecisionOption option = decision.Options.Single(o => o.Id == optionId);
        Render(form, null);
        object button = Buttons(form).Single(b => ((string)Field(b, "Tip") ?? "").StartsWith(option.Effect + " ", StringComparison.Ordinal) &&
            ((string)Field(b, "Tip") ?? "").Contains("Click this card to choose immediately"));
        RectangleF bounds = (RectangleF)Field(button, "Bounds");
        RectangleF viewport = (RectangleF)Property(form, "GameViewport"); float scale = viewport.Width / 1600f;
        Invoke(form, "GuidedPointerDown", new MouseEventArgs(MouseButtons.Left, 1,
            (int)(viewport.X + (bounds.X + bounds.Width / 2) * scale), (int)(viewport.Y + (bounds.Y + bounds.Height / 2) * scale), 0));
    }
    private static string Choose(Game game)
    {
        GuidedDecision decision = game.PendingGuidedDecision;
        string preferred = decision.Id == "leadership" ? "council" : decision.Id == "second-adviser" ? "paths" :
            decision.Id.StartsWith("surplus:") ? "cure" : decision.Id.StartsWith("households:") ? "split" :
            decision.Id.StartsWith("hunt:") ? "leave" : "share";
        GuidedDecisionOption option = decision.Options.FirstOrDefault(o => o.Enabled && o.Id == preferred) ?? decision.Options.First(o => o.Enabled);
        return "guided-choice:" + decision.Id + ":" + option.Id;
    }
    private static string NextCommand(Game game)
    {
        if (game.PendingGuidedDecision != null) return Choose(game);
        if (game.Turn > 1 && game.Influence > 0)
        {
            GuidedRegionDestination target = game.GuidedDestinations().FirstOrDefault(d => d.RegionId == game.GuidedOpeningOpportunityRegionId);
            if (game.Turn >= 4 && game.Turn <= 7 && game.Player.Food > game.Player.Population * 2 && target != null)
                return "guided-move:" + target.CellId;
            if (game.Player.Food < game.Player.Population * 6) return "guided-gather";
        }
        return "end";
    }
    private static void Advance(GameForm form, int turn)
    {
        Game game = GameOf(form); int commands = 0;
        while (game.Turn < turn && !game.IsOver && commands++ < 200)
        {
            if (game.PendingGuidedDecision != null)
            {
                string kind = game.PendingGuidedDecision.Id.Split(':')[0];
                if (renderedDecisions.Add(kind)) { Render(form, "event-" + kind); CheckModal(form); }
            }
            Run(form, NextCommand(game));
        }
        Check(game.Turn == turn && !game.IsOver, "Campaign reaches turn " + turn + " without blockers.");
    }
    private static void RoundTrip(GameForm form, string label)
    {
        Game game = GameOf(form); string before = Snapshot(game);
        string path = Path.Combine(output, label + ".clio"); Invoke(form, "WriteStory", path);
        Check(File.ReadLines(path).First() == "CLIO-STORY-18", "Save uses V18.");
        using (GameForm restored = NewForm())
        {
            Invoke(restored, "ReadStory", path);
            Check(before == Snapshot(GameOf(restored)), "Save/load preserves " + label + ".");
            if (game.PendingGuidedDecision != null) Check((bool)Property(restored, "GuidedArcModal"), "Loaded decision is immediately visible.");
            Invoke(restored, "WriteStory", path);
            Check(before == Snapshot(GameOf(restored)), "Atomic save replacement preserves state.");
        }
    }
    private static void InvalidLoad(GameForm form)
    {
        string before = Snapshot(GameOf(form)); string path = Path.Combine(output, "invalid.clio");
        File.WriteAllText(path, "CLIO-STORY-999"); bool rejected = false;
        try { Invoke(form, "ReadStory", path); } catch (Exception) { rejected = true; }
        Check(rejected && before == Snapshot(GameOf(form)), "Invalid load leaves the active game intact.");
    }
    private static void CheckLegacyGuidedUpgrade()
    {
        // Deliberately omit ResetGuidedPresentation: this fixture follows pre-upgrade guided rules.
        using (GameForm old = new GameForm())
        {
            Game original = GameOf(old);
            Check(!original.GuidedForagerEconomy, "Legacy fixture has not opted into the foraging upgrade.");
            for (int turn = 1; turn < 7; turn++)
            {
                if (original.Influence > 0) Run(old, "guided-gather");
                Run(old, "end");
            }
            string path = Path.Combine(output, "legacy-v16.clio"); Invoke(old, "WriteStory", path);
            string[] lines = File.ReadAllLines(path); lines[0] = "CLIO-STORY-16"; File.WriteAllLines(path, lines);
            using (GameForm restored = NewForm())
            {
                Invoke(restored, "ReadStory", path); Game current = GameOf(restored);
                Check(current.Turn == original.Turn && current.Player.Population == original.Player.Population &&
                    current.Player.Food == original.Player.Food && current.Player.Wood == original.Player.Wood &&
                    current.Player.Salt == original.Player.Salt && current.Influence == original.Influence,
                    "V16 replays old outcomes before upgrading, preserving people, resources, turn and influence.");
                Check(current.GuidedForagerEconomy && current.Bands.Count == original.Bands.Count + 1,
                    "Loaded legacy opening gains the new economy and one neighbor.");
                List<string> commands = (List<string>)Field(restored, "commands");
                Check(commands.Count(c => c == "enable-guided-foragers") == 1, "Upgrade is recorded exactly once.");
                Check(current.PendingGuidedDecision != null && current.PendingGuidedDecision.Id == "leadership",
                    "A midgame upgrade offers the first missed leadership choice.");
                RoundTrip(restored, "upgraded-v16");
            }
        }
    }
    private static void Render(GameForm form, string label)
    {
        string before = Snapshot(GameOf(form)); Stopwatch timer = Stopwatch.StartNew();
        using (Bitmap image = new Bitmap(1600, 960)) using (Graphics graphics = Graphics.FromImage(image))
        {
            Invoke(form, "Draw", graphics);
            if (label != null) image.Save(Path.Combine(output, label + ".png"));
        }
        Check(before == Snapshot(GameOf(form)), "Drawing " + label + " leaves game state untouched.");
        if (label != null) Console.WriteLine("Render " + label + ": " + timer.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + "ms");
    }
    private static void RenderMinimum(GameForm form, string label)
    {
        using (Bitmap image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height)) using (Graphics graphics = Graphics.FromImage(image))
        {
            Invoke(form, "OnPaint", new PaintEventArgs(graphics, form.ClientRectangle));
            image.Save(Path.Combine(output, label + ".png"));
        }
        RectangleF viewport = (RectangleF)Property(form, "GameViewport"); float scale = viewport.Width / 1600f;
        foreach (object button in Buttons(form))
        {
            RectangleF bounds = (RectangleF)Field(button, "Bounds");
            RectangleF pixels = new RectangleF(viewport.X + bounds.X * scale, viewport.Y + bounds.Y * scale, bounds.Width * scale, bounds.Height * scale);
            Check(((RectangleF)form.ClientRectangle).Contains(pixels), "Minimum-size decision controls stay inside the client area.");
        }
    }
    private static string Snapshot(Game game)
    {
        StringBuilder text = new StringBuilder();
        text.Append(game.Turn).Append('|').Append(game.Influence).Append('|').Append(game.Player.Id).Append('|');
        foreach (Band band in game.Bands) Fields(text, band);
        foreach (Beast beast in game.Beasts) Fields(text, beast);
        foreach (double depletion in game.Depletion) text.Append(depletion.ToString("R", CultureInfo.InvariantCulture)).Append(',');
        foreach (int cell in game.Explored.OrderBy(i => i)) text.Append(cell).Append(',');
        foreach (var memory in game.GuidedKnownLandMemories) Fields(text, memory);
        foreach (var opportunity in game.GuidedOpportunities) Fields(text, opportunity);
        foreach (var household in game.GuidedHouseholds) Fields(text, household);
        text.Append(game.GuidedPreservedFood.ToString("R", CultureInfo.InvariantCulture)).Append(game.GuidedLeadershipSummary)
            .Append(game.GuidedSecondAdviserTitle).Append(game.GuidedSecondAdviserAffinity).Append(game.GuidedSecondAdviserCounsel)
            .Append(game.GuidedSocietySummary).Append(game.GuidedIdeologySummary).Append(game.GuidedRelationshipSummary)
            .Append(game.GuidedLandSummary).Append(game.GuidedOpportunityReport).Append(game.GuidedTrust);
        foreach (string memory in game.GuidedRelationMemories) text.Append(memory);
        Fields(text, game.GuidedGatherForecast());
        var pending = game.PendingGuidedDecision;
        if (pending != null) { Fields(text, pending); foreach (var option in pending.Options) Fields(text, option); }
        text.Append(Field(game, "actionRandom"));
        return text.ToString();
    }
    private static void Fields(StringBuilder text, object item)
    {
        foreach (FieldInfo field in item.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name))
        {
            object value = field.GetValue(item); text.Append(field.Name).Append('=');
            if (value is double) text.Append(((double)value).ToString("R", CultureInfo.InvariantCulture));
            else if (value is double[]) foreach (double n in (double[])value) text.Append(n.ToString("R", CultureInfo.InvariantCulture)).Append(',');
            else if (value is string || value == null || value.GetType().IsValueType) text.Append(value);
            text.Append('|');
        }
    }
}

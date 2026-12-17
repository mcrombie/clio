using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Offscreen checks of the Autoplay toggle, the playstyle list, the decision
// preview, waiting while the watcher inspects, and hex-per-turn travel through
// the real desktop dispatcher. No live window, waits or narration.
internal static class GuidedAutoplayUiChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;
    private static string output, preferences;
    private static void Check(bool value, string label) { checks++; if (!value) throw new Exception(label); }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Flags).GetValue(target); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Flags).SetValue(target, value); }
    private static object Property(object target, string name) { return target.GetType().GetProperty(name, Flags).GetValue(target, null); }
    private static object Call(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Flags).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static IList Commands(GameForm form) { return (IList)Field(form, "commands"); }
    private static IEnumerable<object> Buttons(GameForm form) { return ((IEnumerable)Field(form, "buttons")).Cast<object>(); }
    private static string Tip(object button) { return (string)Field(button, "Tip") ?? ""; }
    private static void ReleaseKeys(GameForm form) { ((HashSet<Keys>)Field(form, "guidedChoiceKeysHeld")).Clear(); }
    private static void Press(GameForm form, Keys key) { Call(form, "GuidedKey", new KeyEventArgs(key)); ReleaseKeys(form); }
    private static void Tick(GameForm form) { Set(form, "guidedAutoplayNext", DateTime.MinValue); Call(form, "TickGuidedAutoplay"); }
    private static void Click(GameForm form, object button)
    {
        RectangleF bounds = (RectangleF)Field(button, "Bounds");
        Call(form, "GuidedPointerDown", new MouseEventArgs(MouseButtons.Left, 1, (int)(bounds.X + bounds.Width / 2), (int)(bounds.Y + bounds.Height / 2), 0));
    }
    private static void Render(GameForm form, string name, bool minimum)
    {
        form.ClientSize = minimum ? new Size(1050, 700) : new Size(1600, 960);
        using (Bitmap image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
        using (Graphics g = Graphics.FromImage(image))
        {
            if (minimum) Call(form, "OnPaint", new PaintEventArgs(g, form.ClientRectangle)); else Call(form, "Draw", g);
            if (name != null) image.Save(Path.Combine(output, name));
        }
        foreach (object button in Buttons(form))
            Check(new RectangleF(0, 0, 1600, 960).Contains((RectangleF)Field(button, "Bounds")), "Controls stay inside the virtual viewport");
        form.ClientSize = new Size(1600, 960);
    }
    private static GameForm NewForm()
    {
        GameForm form = (GameForm)typeof(GameForm).GetConstructor(Flags, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences });
        form.ClientSize = new Size(1600, 960); Call(form, "ResetGuidedPresentation");
        Set(Field(form, "map"), "AnimateUnits", false);
        return form;
    }
    private static void Settle(GameForm form)
    {
        Game game = GameOf(form);
        for (int guard = 0; guard < 20 && game.PendingGuidedDecision != null; guard++)
        {
            GuidedDecision decision = game.PendingGuidedDecision;
            Call(form, "RunGuidedCommand", "guided-choice:" + decision.Id + ":" + decision.Options.First(o => o.Enabled).Id);
        }
    }

    private static void CheckRejectedLoad(GameForm form, string path)
    {
        Game current = GameOf(form);
        object journal = Field(form, "journal"), archive = Field(form, "guidedReportArchive"), plan = Field(form, "guidedAutoplayPlan");
        string[] commands = Commands(form).Cast<string>().ToArray();
        int turn = current.Turn;
        double food = current.Player.Food;
        // Match the load dialog: suspend its timer, then resume if loading fails.
        bool resume = (bool)Call(form, "SuspendGuidedAutoplay");
        Exception failure = null;
        try { Call(form, "ReadStory", path); }
        catch (Exception error) { failure = error.InnerException ?? error; }
        finally { Call(form, "ResumeGuidedAutoplay", resume); }
        Check(failure is IOException || failure is InvalidDataException, "An unreadable or invalid story is rejected: " + Path.GetFileName(path));
        Check(ReferenceEquals(current, GameOf(form)) && ReferenceEquals(journal, Field(form, "journal")) &&
            ReferenceEquals(archive, Field(form, "guidedReportArchive")) && commands.SequenceEqual(Commands(form).Cast<string>()) &&
            current.Turn == turn && current.Player.Food == food, "A rejected load preserves the game, journal, reports and commands.");
        Check((bool)Field(form, "guidedAutoplay") && ((Timer)Field(form, "guidedAutoplayTimer")).Enabled &&
            ReferenceEquals(plan, Field(form, "guidedAutoplayPlan")), "A rejected load resumes the existing autoplay and decision preview.");
    }

    private static void RejectedLoads(GameForm form, string validSave)
    {
        string path = Path.Combine(output, "rejected-load.clio");
        File.WriteAllText(path, "CLIO-STORY-999\n");
        CheckRejectedLoad(form, path);
        string[] lines = File.ReadAllLines(validSave);
        File.WriteAllLines(path, lines.Select(line => line.StartsWith("decisions=", StringComparison.Ordinal) ? "decisions=invalid" : line));
        CheckRejectedLoad(form, path);
        // Replay makes progress in its staged game before the unknown command.
        File.WriteAllLines(path, lines.Concat(new[] { "end", "unknown-story-command" }));
        CheckRejectedLoad(form, path);
        File.WriteAllText(path, new string('x', 2000001));
        CheckRejectedLoad(form, path);
        int headerEnd = Array.IndexOf(lines, "");
        File.WriteAllLines(path, lines.Take(headerEnd + 1).Concat(Enumerable.Repeat("end", 20001)));
        CheckRejectedLoad(form, path);
        CheckRejectedLoad(form, Path.Combine(output, Guid.NewGuid().ToString("N") + ".clio"));
    }
    private static int Distance(Game game, int from, int to, int[] regions)
    {
        Dictionary<int, int> distance = new Dictionary<int, int> { { from, 0 } }; Queue<int> pending = new Queue<int>(); pending.Enqueue(from);
        while (pending.Count > 0)
        {
            int here = pending.Dequeue(); if (here == to) return distance[here];
            foreach (int next in game.World.Cells[here].Neighbors.OrderBy(n => n))
            {
                Cell cell = game.World.Cells[next];
                if (distance.ContainsKey(next) || !cell.IsLand || cell.Terrain == Terrain.Ice || !regions.Contains(cell.RegionId)) continue;
                distance[next] = distance[here] + 1; pending.Enqueue(next);
            }
        }
        return -1;
    }

    private static void ToggleAndStyles()
    {
        using (GameForm form = NewForm())
        {
            Game game = GameOf(form);
            Check(game.MovementPointsEnabled && Commands(form).Contains("enable-movement-points"), "A new guided story records hex-per-turn travel as an ordinary opt-in.");
            Render(form, "autoplay-first-evening.png", false);
            Check(Buttons(form).Any(b => Tip(b).StartsWith("Let the computer play")), "Autoplay is offered on the first evening.");
            int opening = Commands(form).Count;
            Press(form, Keys.P);
            Check((bool)Field(form, "guidedAutoplay") && game.Turn == 1, "P turns autoplay on during the first evening.");
            for (int guard = 0; guard < 12 && game.Turn < 3; guard++)
            {
                // Skip the watcher's three-second preview of any decision.
                object preview = Field(form, "guidedAutoplayPlan");
                if (preview != null) Set(preview, "Deadline", Stopwatch.GetTimestamp() - 1);
                Tick(form);
            }
            string[] early = Commands(form).Cast<string>().Skip(opening).ToArray();
            Check(game.Turn == 3 && (bool)Field(form, "guidedAutoplay") && early.First() == "end" && early.Last() == "end" &&
                early.Count(c => c == "guided-gather") == 1 && early.Skip(1).Take(early.Length - 2).All(c => c == "guided-gather" || c.StartsWith("guided-choice:")),
                "With no interaction, autoplay rests, takes the influence lesson's one order, answers any decision and reaches turn three: " + String.Join(", ", early));
            Press(form, Keys.P);
            int turn = game.Turn, influence = game.Influence;
            Call(form, "GuidedKey", new KeyEventArgs(Keys.P));
            Check((bool)Field(form, "guidedAutoplay") && (GuidedPlaystyle)Field(form, "guidedPlaystyle") == GuidedPlaystyle.Balanced,
                "P starts autoplay in the Balanced style.");
            Check(game.Turn == turn && game.Influence == influence, "Starting autoplay schedules rather than immediately issuing an order.");
            Call(form, "GuidedKey", new KeyEventArgs(Keys.P));
            Check((bool)Field(form, "guidedAutoplay"), "A held P neither stops autoplay nor toggles it twice.");
            ReleaseKeys(form); Press(form, Keys.P);
            Check(!(bool)Field(form, "guidedAutoplay") && ((string)Field(form, "guidedResult")).Contains("Autoplay is off"), "P stops autoplay and says so.");

            Call(form, "ToggleGuidedPlaystyleMenu");
            Check((bool)Field(form, "guidedAutoplayStyleOpen"), "The style control opens the playstyle list.");
            Render(form, "autoplay-styles.png", false);
            foreach (GuidedPlaystyle style in GuidedAutoplayPolicy.Styles)
                Check(Buttons(form).Any(b => Tip(b) == GuidedAutoplayPolicy.Description(style)), "The list offers " + style + " with its description.");
            Check((bool)Property(form, "GuidedAutoplayWaiting"), "An open list makes autoplay wait.");
            object exploratory = Buttons(form).Single(b => Tip(b) == GuidedAutoplayPolicy.Description(GuidedPlaystyle.Exploratory));
            Click(form, exploratory);
            Check(!(bool)Field(form, "guidedAutoplayStyleOpen") && (GuidedPlaystyle)Field(form, "guidedPlaystyle") == GuidedPlaystyle.Exploratory,
                "Clicking a row selects the style and folds the list.");
            Call(form, "ToggleGuidedPlaystyleMenu"); Press(form, Keys.Escape);
            Check(!(bool)Field(form, "guidedAutoplayStyleOpen"), "Escape folds the list.");
            Call(form, "ToggleGuidedPlaystyleMenu"); Render(form, null, false);
            int commands = Commands(form).Count;
            Call(form, "GuidedPointerDown", new MouseEventArgs(MouseButtons.Left, 1, 800, 500, 0));
            Check(!(bool)Field(form, "guidedAutoplayStyleOpen") && Commands(form).Count == commands, "A click elsewhere folds the list without issuing an order.");

            Render(form, null, false);
            object toggle = Buttons(form).Single(b => Tip(b).StartsWith("Let the computer play"));
            Click(form, toggle);
            Check((bool)Field(form, "guidedAutoplay") && Commands(form).Count == commands, "Clicking Autoplay turns it on without an immediate order.");
            // Resizing back from the minimum window clears the hit list, so the
            // full-size render comes last, just before its controls are inspected.
            Render(form, "autoplay-on-minimum.png", true); Render(form, "autoplay-on.png", false);
            Check(Buttons(form).Any(b => Tip(b).StartsWith("Autoplay is on")), "The toggle explains how to take control while running.");
            Tick(form);
            Check(Commands(form).Count == commands + 1 && (bool)Field(form, "guidedAutoplay"), "A due tick records exactly one ordinary command and stays on.");
            Set(form, "guidedSupplies", true); commands = Commands(form).Count; Tick(form);
            Check(Commands(form).Count == commands && (bool)Field(form, "guidedAutoplay"), "Autoplay waits while Supplies is open.");
            Set(form, "guidedSupplies", false);
            Set(form, "dragging", true); Tick(form);
            Check(Commands(form).Count == commands, "Autoplay waits while the map is being dragged.");
            Set(form, "dragging", false);
            commands = Commands(form).Count; Settle(form);
            Call(form, "RunGuidedCommand", game.Influence > 0 ? "guided-gather" : "end");
            Check((bool)Field(form, "guidedAutoplay") && Commands(form).Count == commands + 1, "A manual order runs and autoplay continues.");
            Check(DateTime.UtcNow < (DateTime)Field(form, "guidedAutoplayNext"), "A manual order restarts the computer's pause.");

            for (int guard = 0; guard < 80 && game.PendingGuidedDecision == null && (bool)Field(form, "guidedAutoplay"); guard++) Tick(form);
            Check(game.PendingGuidedDecision != null && (bool)Field(form, "guidedAutoplay"), "Autoplay reaches the opening's first decision without stopping.");
            object plan = Field(form, "guidedAutoplayPlan"); GuidedDecision decision = game.PendingGuidedDecision;
            Check(plan != null && (string)Field(plan, "DecisionId") == decision.Id && (bool)Field(form, "guidedDecisionOpen"), "A pending decision is opened with a planned choice.");
            long now = Stopwatch.GetTimestamp(), deadline = (long)Field(plan, "Deadline");
            Check((int)Call(plan, "SecondsRemaining", now) >= 1 && (int)Call(plan, "SecondsRemaining", now) <= 3 && !(bool)Call(plan, "IsDue", now) &&
                (bool)Call(plan, "IsDue", deadline), "The preview lasts three seconds and becomes due exactly at its deadline.");
            Render(form, "autoplay-decision.png", false);
            Check(Buttons(form).Any(b => Tip(b).StartsWith("Turn autoplay off")), "Stop autoplay stays on the decision sheet.");
            commands = Commands(form).Count; Tick(form);
            Check(Commands(form).Count == commands, "An undue preview issues nothing.");
            Call(form, "InspectGuidedDecisionMap");
            Check((bool)Field(form, "guidedInspectingDecision") && !(bool)Field(form, "guidedDecisionOpen"), "Inspect map records that the watcher is looking around.");
            Set(plan, "Deadline", Stopwatch.GetTimestamp() - 1); Tick(form);
            Check(Commands(form).Count == commands && game.PendingGuidedDecision != null && (bool)Field(form, "guidedAutoplay"), "Inspecting the map holds the planned choice.");
            // Failed loads must also retain an actual pending decision preview.
            string pendingSave = Path.Combine(output, "pending-autoplay.clio");
            Call(form, "WriteStory", pendingSave);
            File.AppendAllText(pendingSave, "unknown-story-command\n");
            CheckRejectedLoad(form, pendingSave);
            Call(form, "OpenGuidedDecision"); Tick(form);
            Check(Commands(form).Count == commands + 1 && ((string)Commands(form)[commands]).StartsWith("guided-choice:" + decision.Id + ":") &&
                game.PendingGuidedDecision == null && (bool)Field(form, "guidedAutoplay"), "Returning to the decision lets the planned choice run and autoplay continue.");

            string save = Path.Combine(output, "autoplay-on.clio");
            Call(form, "WriteStory", save);
            Check((bool)Field(form, "guidedAutoplay"), "Saving keeps autoplay on.");
            RejectedLoads(form, save);
            Call(form, "ReadStory", save);
            Check(!(bool)Field(form, "guidedAutoplay") && !(bool)Field(form, "guidedAutoplayStyleOpen"), "A loaded story starts under manual control.");
        }
    }

    private static void HexTravel()
    {
        using (GameForm form = NewForm())
        {
            Game game = GameOf(form);
            Call(form, "RunGuidedCommand", "end"); Call(form, "RunGuidedCommand", "end"); Settle(form);
            int here = game.World.Cells[game.Player.CellId].RegionId;
            GuidedRegionDestination far = game.GuidedDestinations().Select(d => new { Route = d, Steps = Distance(game, game.Player.CellId, d.CellId, new[] { here, d.RegionId }) })
                .Where(d => d.Steps > 1).OrderByDescending(d => d.Steps).Select(d => d.Route).FirstOrDefault();
            Check(far != null, "The default story offers a neighboring region more than one hex away.");
            int start = game.Player.CellId, influence = game.Influence;
            Call(form, "RunGuidedCommand", "guided-move:" + far.CellId.ToString(CultureInfo.InvariantCulture));
            GuidedTravelPlan plan = game.GuidedTravelPlan;
            Check(plan != null && plan.DestinationCellId == far.CellId && game.World.Cells[start].Neighbors.Contains(game.Player.CellId) && game.Influence == influence - 1,
                "A recorded Move walks one hex and keeps the rest of the route as a plan.");
            Check(((string)Field(form, "guidedBriefTitle")) == "Setting out", "The adviser reports the walk that has begun.");
            Render(form, "autoplay-travel.png", false);
            Check(Buttons(form).Any(b => Tip(b).Contains("walk one hex per movement point")), "The map note explains the walk and how to redirect it.");
            Check(((string)Field(form, "guidedResult")).Contains("already travelled") == false, "The result text describes the walk, not a refusal.");
            int second = game.GuidedDestinations().Where(d => d.RegionId != far.RegionId).Select(d => d.CellId).DefaultIfEmpty(-1).First();
            int remaining = plan.StepsRemaining, cellBefore = game.Player.CellId;
            Settle(form); Call(form, "RunGuidedCommand", "end");
            Check(game.World.Cells[cellBefore].Neighbors.Contains(game.Player.CellId) &&
                (game.GuidedTravelPlan == null ? remaining == 1 : game.GuidedTravelPlan.StepsRemaining == remaining - 1), "The next morning walks one more hex.");
            int guard = 0;
            while (game.GuidedTravelPlan != null && guard++ < 12) { Settle(form); Call(form, "RunGuidedCommand", "end"); }
            Check(game.GuidedTravelPlan == null && game.World.Cells[game.Player.CellId].RegionId == far.RegionId, "Ordinary end-turn commands carry the tribe into the chosen region.");
            if (second >= 0 && game.Influence > 0)
            {
                Settle(form);
                GuidedRegionDestination back = game.GuidedDestinations().FirstOrDefault(d => d.RegionId == here);
                if (back != null)
                {
                    Call(form, "RunGuidedCommand", "guided-move:" + back.CellId.ToString(CultureInfo.InvariantCulture));
                    if (game.GuidedTravelPlan == null)
                    {
                        int count = Commands(form).Count; GuidedRegionDestination again = game.GuidedDestinations().FirstOrDefault();
                        if (again != null)
                        {
                            Call(form, "RunGuidedCommand", "guided-move:" + again.CellId.ToString(CultureInfo.InvariantCulture));
                            Check(Commands(form).Count == count && ((string)Field(form, "guidedResult")).Contains("already travelled"),
                                "A second step in one turn is refused with an explanation, not silently.");
                        }
                    }
                }
            }
            Render(form, "autoplay-arrived.png", false);
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
            preferences = Path.Combine(output, "autoplay-advisers.txt"); File.WriteAllText(preferences, "High");
            File.WriteAllText(Path.Combine(output, "voice-muted.txt"), "true");
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            ToggleAndStyles(); HexTravel();
            Console.WriteLine("Guided autoplay UI: " + checks + " focused checks passed; offscreen renders of the style list, the running toggle, the decision preview and hex travel. No live window or narration.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}

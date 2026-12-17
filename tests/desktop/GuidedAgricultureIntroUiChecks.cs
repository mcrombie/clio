using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Reaches the real introduction and first harvest by ordinary recorded commands.
// Offscreen OnPaint exercises the same scaling as a visible game window.
internal static class GuidedAgricultureIntroUiChecks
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
            string pending = Path.Combine(output, "natural-cultivation-intro.clio");
            string savedSnapshot = "";
            using (GameForm form = NewForm())
            {
                ReachIntroduction(form); Game game = GameOf(form); GuidedDecision decision = game.PendingGuidedDecision;
                Check(decision != null && decision.Id == "agriculture-intro" && decision.Options.Length == 4,
                    "Ordinary opening commands reach the actual four-option cultivation decision.");
                savedSnapshot = Snapshot(game); Call(form, "WriteStory", pending);
                Set(form, "hoverPoint", new PointF(490, 710));
                string before = Snapshot(game); int count = Commands(form).Count;
                Render(form, new Size(1440, 864), "01-intro-normal.png");
                Check(before == Snapshot(game) && count == Commands(form).Count, "Hover and paint only preview ideology; they spend nothing.");
                Check(Cards(form).Count() == 4 && Cards(form).Zip(decision.Options, (b, o) => !o.Enabled || Tip(b).Contains("choose immediately")).All(v => v), "All four cards choose directly when enabled, without a confirm control.");
                GuidedIdeologyPreview preview = game.PreviewGuidedIdeology(decision.Id, "fields");
                Check(preview.Available && preview.Summary.Length > 0, "The field choice supplies an ideology preview.");
                File.WriteAllLines(Path.Combine(output, "text-fit.txt"), MeasureText(decision));
                form.Size = form.MinimumSize;
                Render(form, form.ClientSize, "02-intro-minimum.png");
                Check(Cards(form).Count() == 4, "The minimum window retains all four clickable cards.");
                Render(form, new Size(1440, 864), "07-intro-ideology-preview.png");
                Type styleType = typeof(GameForm).Assembly.GetType("Clio.Desktop.GuidedPlaystyle");
                Call(form, "StartGuidedAutoplay", Enum.Parse(styleType, "Defensive"));
                object plan = Field(form, "guidedAutoplayPlan");
                Check(plan != null && (string)Field(plan, "DecisionId") == "agriculture-intro", "Autoplay publishes a plan for this exact decision.");
                int option = (int)Field(plan, "OptionNumber");
                Check(option >= 1 && option <= 4 && decision.Options[option - 1].Enabled, "The indicated autoplay option is actually enabled and visible.");
                Check((int)Call(plan, "SecondsRemaining", Stopwatch.GetTimestamp()) >= 2 && !(bool)Call(plan, "IsDue", Stopwatch.GetTimestamp()),
                    "A new autoplay plan allows a three-second preview before automatic choice.");
                Check((bool)Call(plan, "IsDue", (long)Field(plan, "Deadline")), "The deadline makes the already advertised choice due, without sleeping.");
                Render(form, new Size(1440, 864), "03-intro-autoplay.png");
                Check(Buttons(form).Any(b => Tip(b).StartsWith("Turn autoplay off")), "Stop autoplay remains readily available on the decision screen.");
                double food = game.Player.Food, wood = game.Player.Wood; int influence = game.Influence;
                Check((bool)Call(form, "TryGuidedChoiceKey", new KeyEventArgs(Keys.D4)), "Number four is handled as the fourth option.");
                Check(Commands(form).Last() == "guided-choice:agriculture-intro:defer" && game.GuidedAgricultureIntroduced && !game.GuidedAgricultureSites.Any(),
                    "Pressing four overrides autoplay's plan and defers cultivation immediately.");
                Check(food == game.Player.Food && wood == game.Player.Wood && influence == game.Influence && (bool)Field(form, "guidedAutoplay") && Field(form, "guidedAutoplayPlan") == null,
                    "Deferral spends no resources; a manual override clears the plan and leaves autoplay on.");
                Call(form, "StopGuidedAutoplay", new object[] { null });
                File.WriteAllLines(Path.Combine(output, "opening-commands.txt"), Commands(form));
            }
            using (GameForm form = NewForm())
            {
                Call(form, "ReadStory", pending); Game game = GameOf(form);
                Check(savedSnapshot == Snapshot(game), "The pending natural introduction restores the exact saved turn, resources and ideology.");
                Check(game.PendingGuidedDecision.Id == "agriculture-intro", "The saved normal opening restores the pending cultivation introduction.");
                Call(form, "OpenGuidedDecision"); Render(form, new Size(1440, 864), null);
                Click(Cards(form).ElementAt(1));
                Check(Commands(form).Last() == "guided-choice:agriculture-intro:mixed" && game.GuidedAgricultureSites.Single().Growing,
                    "Clicking option two directly starts the mixed prototype in the actual event.");
                for (int guard = 0; guard < 12 && !game.GuidedAgricultureSites.Any(s => s.CompletedHarvests > 0); guard++)
                { SettleOtherDecisions(form); Supply(form); SettleOtherDecisions(form); Run(form, "end"); }
                Check(game.GuidedAgricultureSites.Any(s => s.CompletedHarvests > 0), "Normal turns produce the first harvest.");
                Check((bool)Field(form, "guidedReportFarming") && (string)Field(form, "guidedBriefTitle") == "The first harvest is ready",
                    "The first harvest creates a specific adviser report.");
                if (game.PendingGuidedDecision != null)
                {
                    File.WriteAllText(Path.Combine(output, "concurrent-decision.txt"), game.PendingGuidedDecision.Id + " has priority; the first-harvest report must reopen afterward without a fixture.");
                    SettleOtherDecisions(form);
                    Check((bool)Field(form, "guidedReport") && (bool)Field(form, "guidedReportFarming") && (string)Field(form, "guidedBriefTitle") == "The first harvest is ready",
                        "The first harvest announcement survives a simultaneous decision and reopens after normal resolution.");
                }
                Render(form, new Size(1440, 864), "04-first-harvest-report.png");
                object map = Field(form, "map");
                var targets = ((IEnumerable)Field(map, "agricultureTargets")).Cast<object>().ToArray();
                Check(targets.Length > 0, "The known first plot receives a visible map marker.");
                object target = targets[0]; RectangleF marker = (RectangleF)Property(target, "Item1"); int siteId = (int)Property(target, "Item2");
                Check((int)Call(map, "PickAgriculture", new PointF(marker.X + marker.Width / 2, marker.Y + marker.Height / 2)) == siteId,
                    "The drawn crop marker picks the real site id.");
                string before = Snapshot(game); int count = Commands(form).Count;
                object direct = Buttons(form).FirstOrDefault(b => Tip(b).StartsWith("Locate this growing place"));
                Check(direct != null, "The first harvest report provides a direct map preview.");
                if (direct != null)
                {
                    Click(direct);
                    Check((bool)Field(form, "guidedTravel") && (string)Field(form, "guidedPreviewJourney") == "agriculture:" + siteId,
                        "The harvest report's direct map control opens the exact planted place.");
                    Check(before == Snapshot(game) && count == Commands(form).Count, "The direct map control has no simulation effect.");
                    Call(form, "EndGuidedTravelPreview", false); Set(form, "guidedReport", true); Call(form, "PinGuidedReport");
                    Render(form, new Size(1440, 864), null);
                }
                object link = Buttons(form).FirstOrDefault(b => Tip(b).StartsWith("Read harvest dates, local stores"));
                if (link != null)
                {
                    Click(link); Render(form, new Size(1440, 864), "05-harvest-growing-grounds.png");
                    Check((bool)Field(form, "guidedPeople") && (int)Field(form, "guidedPeoplePage") == 5, "The harvest report opens Farming without changing its crop.");
                    Check(before == Snapshot(game) && count == Commands(form).Count, "Reading the first harvest changes no game state.");
                    if (game.PendingGuidedDecision != null)
                    {
                        SettleOtherDecisions(form); Call(form, "OpenGuidedAgriculture", siteId); Render(form, new Size(1440, 864), null);
                        before = Snapshot(game); count = Commands(form).Count;
                    }
                    Click(Buttons(form).Single(b => Tip(b).StartsWith("Preview this site's location")));
                }
                else
                {
                    link = Buttons(form).FirstOrDefault(b => Tip(b).StartsWith("Show the next leg on the map without travelling"));
                    Check(link != null, "The harvest report offers a route or growing-ground link."); Click(link);
                }
                Check((bool)Field(form, "guidedTravel") && (string)Field(form, "guidedPreviewJourney") == "agriculture:" + siteId,
                    "The harvest inspection leads to the exact site's route preview.");
                Check(before == Snapshot(game) && count == Commands(form).Count, "Harvest inspection and route preview consume nothing and do not reveal land.");
                Render(form, new Size(1440, 864), "06-harvest-route.png");
                File.WriteAllLines(Path.Combine(output, "harvest-commands.txt"), Commands(form));
                CheckGovernorHarvestGuards(form, siteId);
            }
            Console.WriteLine("PASS " + checks + " focused cultivation intro/harvest UI checks. " + output); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static void ReachIntroduction(GameForm form)
    {
        Game game = GameOf(form);
        for (int guard = 0; guard < 40 && !game.IsOver; guard++)
        {
            if (game.PendingGuidedDecision != null && game.PendingGuidedDecision.Id == "agriculture-intro") return;
            SettleOtherDecisions(form); Supply(form); SettleOtherDecisions(form);
            if (game.Turn >= 2)
                for (int gather = 0; gather < 3 && game.Influence > 0 && (game.Player.Wood < 25 || game.Player.Food < game.Upkeep(game.Player) * 4); gather++)
                { Run(form, "guided-gather"); SettleOtherDecisions(form); }
            Run(form, "end");
        }
        throw new Exception("The natural opening did not reach cultivation.");
    }
    private static void Supply(GameForm form)
    {
        Game game = GameOf(form); if (game.Turn == 1 || game.Influence < 1 || game.PendingGuidedDecision != null || game.BattleLocked) return;
        AgricultureSiteInfo local = game.GuidedAgricultureSites.FirstOrDefault(s => s.IsHere);
        double food = game.Player.Food + (local == null ? 0 : local.FoodStored), wood = game.Player.Wood + (local == null ? 0 : local.WoodStored);
        if (food < game.Upkeep(game.Player) * 1.4 || wood < WoodEconomy.FuelNeed(game.Player) * 1.2) Run(form, "guided-gather");
    }
    private static void SettleOtherDecisions(GameForm form)
    {
        Game game = GameOf(form);
        for (int guard = 0; guard < 30; guard++)
        {
            if (game.BattleLocked) { Call(form, "RunBattleCommand", game.Battle.Phase == BattlePhase.Finished ? "battle-close" : "battle-auto", false); continue; }
            GuidedDecision decision = game.PendingGuidedDecision;
            if (decision == null || decision.Id == "agriculture-intro") return;
            string[] preferences = { "council", "routes", "fresh", "peace", "stores", "together", "leave", "trade", "neutral" };
            var option = preferences.Select(id => decision.Options.FirstOrDefault(o => o.Id == id && o.Enabled)).FirstOrDefault(o => o != null) ?? decision.Options.First(o => o.Enabled);
            Run(form, "guided-choice:" + decision.Id + ":" + option.Id);
        }
        throw new Exception("The bounded decision loop did not settle.");
    }
    private static void CheckGovernorHarvestGuards(GameForm form, int siteId)
    {
        // Isolated policy edge case, after the natural opening/harvest checks.
        Game game = GameOf(form); SettleOtherDecisions(form);
        AgricultureSiteInfo site = game.GuidedAgricultureSites.Single(s => s.Id == siteId);
        object state = ((IEnumerable)Field(game, "agricultureSites")).Cast<object>().Single(s => (int)Field(s, "Id") == siteId);
        Set(state, "ReturnUntil", game.Turn + 1); Set(state, "Food", game.Upkeep(game.Player) * 2);
        GuidedStorageLimit capacity = game.GuidedStorageCapacity(game.Player.Id);
        game.Player.Food = capacity.Food; game.Player.Wood = capacity.Wood;
        int oldCell = game.Player.CellId;
        game.Player.CellId = game.GuidedDestinations().First(d => d.RegionId != site.RegionId).CellId;
        Type policy = typeof(GameForm).Assembly.GetType("Clio.Desktop.GuidedAutoplayPolicy");
        Type styles = typeof(GameForm).Assembly.GetType("Clio.Desktop.GuidedPlaystyle");
        object defensive = Enum.Parse(styles, "Defensive");
        string before = Snapshot(game);
        string next = (string)policy.GetMethod("NextCommand", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null,
            new[] { (object)game, defensive, 0, false, game.Turn, -1 });
        Check(next != "guided-journey:agriculture:" + siteId, "A full food load does not provoke a trip to a nearly expiring remote harvest.");
        Check(before == Snapshot(game), "The remote-harvest policy query is read only.");
        game.Player.CellId = oldCell; game.Player.Food = capacity.Food - 5;
        Check(game.Player.Food > game.Upkeep(game.Player) * 4.5, "The local preservation fixture already exceeds the defensive style's ordinary food target.");
        before = Snapshot(game);
        next = (string)policy.GetMethod("NextCommand", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null,
            new[] { (object)game, defensive, 0, false, game.Turn, -1 });
        Check(next == "guided-agriculture:collect:" + siteId, "Autoplay chooses free local collection before a nearly expiring harvest spoils, even above its usual reserve target.");
        Check(before == Snapshot(game), "The local-harvest policy query is read only.");
    }
    private static string[] MeasureText(GuidedDecision decision)
    {
        List<string> result = new List<string>(); Type typography = typeof(GameForm).Assembly.GetType("Clio.Desktop.Typography");
        object body = Enum.Parse(typeof(GameForm).Assembly.GetType("Clio.Desktop.TypeRole"), "Body");
        using (Bitmap image = new Bitmap(1600, 960)) using (Graphics g = Graphics.FromImage(image))
            foreach (var option in decision.Options)
            {
                Font description = (Font)typography.GetMethod("Font").Invoke(null, new[] { body, (object)15f, false });
                Font effect = (Font)typography.GetMethod("Font").Invoke(null, new[] { body, (object)14f, false });
                result.Add(option.Id + ": description minimum height " + g.MeasureString(option.Description, description, 522).Height + "/42; effect " +
                    g.MeasureString(option.Effect, effect, 522).Height + "/44.");
            }
        return result.ToArray();
    }
    private static GameForm NewForm()
    {
        GameForm form = (GameForm)typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences });
        Call(form, "ResetGuidedPresentation"); Set(Field(form, "map"), "AnimateUnits", false); Set(form, "hoverPoint", new PointF(-1, -1)); return form;
    }
    private static void Render(GameForm form, Size client, string file)
    {
        form.ClientSize = client;
        Set(form, "hoverPoint", file == "07-intro-ideology-preview.png" ? new PointF(490, 710) : new PointF(-1, -1));
        string before = Snapshot(GameOf(form)); int commands = Commands(form).Count;
        using (Bitmap image = new Bitmap(client.Width, client.Height)) using (Graphics g = Graphics.FromImage(image))
        { Call(form, "OnPaint", new PaintEventArgs(g, new Rectangle(Point.Empty, client))); if (file != null) image.Save(Path.Combine(output, file)); }
        Check(before == Snapshot(GameOf(form)) && commands == Commands(form).Count, "Scaled OnPaint remains read only.");
        RectangleF viewport = (RectangleF)Property(form, "GameViewport"); float scale = viewport.Width / 1600f;
        Check(Buttons(form).All(b => new RectangleF(0, 0, client.Width, client.Height).Contains(new RectangleF(viewport.X + Bounds(b).X * scale,
            viewport.Y + Bounds(b).Y * scale, Bounds(b).Width * scale, Bounds(b).Height * scale))), "All scaled click targets fit the actual window.");
    }
    private static string Snapshot(Game game) { return game.Turn + "/" + game.Influence + "/" + game.Player.CellId + "/" + game.Player.Food + "/" + game.Player.Wood + "/" + game.Player.Salt + "/" + game.Explored.Count + "/" + game.GuidedIdeologyState.ValueAt(0) + "/" + game.GuidedIdeologyState.ValueAt(1) + "/" + game.GuidedIdeologyState.ValueAt(2) + "/" + String.Join("|", game.GuidedAgricultureSites.Select(s => s.Id + ":" + s.FoodStored + ":" + s.WoodStored)); }
    private static IEnumerable<object> Cards(GameForm form) { return Buttons(form).Where(b => Bounds(b).Width == 562 && Bounds(b).Height >= 146 && Bounds(b).Height <= 158).OrderBy(b => Bounds(b).Y).ThenBy(b => Bounds(b).X); }
    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Field(form, "commands"); }
    private static IEnumerable<object> Buttons(GameForm form) { return ((IEnumerable)Field(form, "buttons")).Cast<object>(); }
    private static RectangleF Bounds(object b) { return (RectangleF)Field(b, "Bounds"); }
    private static string Tip(object b) { return (string)Field(b, "Tip") ?? ""; }
    private static void Click(object b) { ((Action)Field(b, "Click"))(); }
    private static object Field(object o, string n) { return o.GetType().GetField(n, Members).GetValue(o); }
    private static object Property(object o, string n) { return o.GetType().GetProperty(n, Members).GetValue(o, null); }
    private static void Set(object o, string n, object value) { o.GetType().GetField(n, Members).SetValue(o, value); }
    private static object Call(object o, string n, params object[] args)
    { try { return o.GetType().GetMethods(Members).Single(m => m.Name == n && m.GetParameters().Length == args.Length).Invoke(o, args); }
      catch (TargetInvocationException e) { throw new Exception(n + ": " + e.InnerException.Message, e.InnerException); } }
    private static void Run(GameForm form, string command) { int before = Commands(form).Count; Call(form, "RunGuidedCommand", command); Check(Commands(form).Count == before + 1, "Recorded command: " + command); }
    private static void Check(bool value, string message) { checks++; if (!value) throw new Exception(message); }
}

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

// Focused V23 UI boundaries. An ordinary recorded opening supplies the observed
// harvest. Only the explicitly marked disabled-cost fixture changes stocks.
internal static class GuidedHarvestLegacyUiChecks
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
            string saved = Path.Combine(output, "observed-harvest.clio");
            string pendingSave = Path.Combine(output, "quoted-harvest.clio");
            string quoted = "", pendingSnapshot = "";
            int anchor;
            using (GameForm form = NewForm())
            {
                Game game = GameOf(form);
                Check(game.GuidedHarvestLegacyEnabled, "New V23 stories enable the optional harvest discussion.");
                Run(form, "end"); Call(form, "OpenGuidedAgriculture", -1);
                Render(form, new Size(1440, 864), null);
                Check(!Entries(form).Any() && !game.GuidedHarvestLegacyAvailable, "Farming shows no harvest entry before an observed harvest.");
                ReachObservedHarvest(form);
                anchor = game.GuidedAgricultureSites.First(s => s.CompletedHarvests > 0).Id;
                Check(game.GuidedHarvestLegacyAvailable && !game.GuidedHarvestLegacyOpen && game.PendingGuidedDecision == null,
                    "An observed harvest makes an optional entry without creating a blocking decision.");
                Call(form, "OpenGuidedAgriculture", anchor);
                Render(form, new Size(1440, 864), "01-optional-entry.png");
                Check(Entries(form).Count() == 1, "Exactly one optional discussion entry appears in Farming.");
                Check(Buttons(form).Any(b => Tip(b).Contains("automatically while here")), "The local food tooltip still explains automatic household provision.");
                string before = Snapshot(game); Click(Entries(form).Single());
                Check(Commands(form).Last() == "guided-harvest-open" && game.GuidedHarvestLegacyOpen,
                    "Clicking the optional entry explicitly records opening the discussion.");
                Check(before == Snapshot(game), "Opening the discussion spends no resources or influence.");
                GuidedDecision decision = game.PendingGuidedDecision;
                Check(decision != null && decision.Id.StartsWith("harvest-legacy:") && decision.Options.Length == 3,
                    "The existing event screen receives the three real harvest options.");
                quoted = Quote(decision); pendingSnapshot = Snapshot(game);
                Call(form, "WriteStory", pendingSave);
                Render(form, new Size(1440, 864), "02-three-choices.png");
                Check(Cards(form).Count() == 3, "All three options have distinct direct-choice click targets.");
                Check(Cards(form).All(b => !(bool)Field(b, "HideTip")), "Full quoted effects and disabled reasons are accessible through each card's tooltip.");
                Check(decision.Options.Where(o => o.Enabled).All(o => o.Effect.Contains("1 influence")), "Every offered card states its influence cost explicitly.");
                Check(game.PreviewGuidedIdeology(decision.Id, "teach").Available && game.PreviewGuidedIdeology(decision.Id, "store").Available,
                    "Teaching and storage expose their ideological effects before selection.");
                File.WriteAllLines(Path.Combine(output, "text-fit.txt"), MeasureText(decision));
                form.Size = form.MinimumSize; Render(form, form.ClientSize, "03-minimum-window.png");
                Check(quoted == Quote(game.PendingGuidedDecision), "Drawing and repeated reads preserve the exact original quote.");
                Click(Buttons(form).Single(b => Tip(b).StartsWith("Return to the map without choosing.")));
                Check(Commands(form).Last() == "guided-harvest-postpone" && !game.GuidedHarvestLegacyOpen && game.PendingGuidedDecision == null,
                    "Consider later clears the pending optional decision.");
                Check(before == Snapshot(game) && !game.GuidedHarvestLegacyResolved, "Postponing neither pays nor consumes the one-time opportunity.");
                int turn = game.Turn; Run(form, "end");
                Check(game.Turn == turn + 1 && !game.GuidedHarvestLegacyOpen, "Ending a turn remains possible after postponing.");
                Settle(form); Supply(form); Settle(form);
                Call(form, "WriteStory", saved);
                // Reading away from all plots must retain access to this portable decision.
                int cell = game.Player.CellId;
                game.Player.CellId = game.GuidedDestinations().First(d => !game.GuidedAgricultureSites.Any(s => s.RegionId == d.RegionId)).CellId;
                Call(form, "OpenGuidedAgriculture", -1); Render(form, new Size(1440, 864), "04-away-entry.png");
                Check(Entries(form).Count() == 1, "The optional entry also appears when viewing a region without a plot.");
                game.Player.CellId = cell;
                File.WriteAllLines(Path.Combine(output, "opening-commands.txt"), Commands(form));
            }
            using (GameForm form = NewForm())
            {
                Call(form, "ReadStory", pendingSave); Game game = GameOf(form);
                Check(game.GuidedHarvestLegacyOpen && quoted == Quote(game.PendingGuidedDecision) && pendingSnapshot == Snapshot(game),
                    "Saving and loading the open discussion retains its exact quote and resources.");
                Check(game.PendingGuidedDecision.Options.First(o => o.Id == "teach").Enabled, "The naturally obtained teaching option is affordable.");
                double food = TotalFood(game); int influence = game.Influence;
                Call(form, "OpenGuidedDecision"); Render(form, new Size(1440, 864), null);
                Check((bool)Call(form, "TryGuidedChoiceKey", new KeyEventArgs(Keys.D1)), "Number one chooses teaching immediately.");
                Check(Commands(form).Last().EndsWith(":teach") && game.GuidedHarvestLegacyResolved && !game.GuidedHarvestLegacyOpen,
                    "The teaching key commits once without a confirm control.");
                Check(game.Influence == influence - 1 && TotalFood(game) < food && game.GuidedHarvestGrowingLessons.Length == 1,
                    "The actual teaching payment accompanies a recorded habitat lesson.");
                Call(form, "OpenGuidedAgriculture", anchor); Render(form, new Size(1440, 864), "05-growing-lesson.png");
                Check(!Entries(form).Any() && Buttons(form).Any(b => Tip(b) == game.GuidedHarvestLegacySummary),
                    "The optional action is replaced by a readable one-off outcome annotation.");
            }
            using (GameForm form = NewForm())
            {
                Call(form, "ReadStory", saved); Game game = GameOf(form); Call(form, "OpenGuidedAgriculture", anchor);
                Render(form, new Size(1440, 864), null); Click(Entries(form).Single());
                Check(game.PendingGuidedDecision.Options.First(o => o.Id == "store").Enabled, "The natural local store improvement is affordable.");
                double food = TotalFood(game), wood = TotalWood(game), capacity = game.GuidedAgricultureSites.First(s => s.Id == anchor).FoodCapacity;
                Call(form, "OpenGuidedDecision"); Render(form, new Size(1440, 864), null); Click(Cards(form).ElementAt(1));
                Check(game.GuidedHarvestLegacyStoreImproved(anchor) && game.GuidedAgricultureSites.First(s => s.Id == anchor).FoodCapacity > capacity,
                    "The second direct card expands the anchored site's real capacity.");
                Check(Math.Abs(TotalWood(game) - wood + 12) < .000001 && TotalFood(game) == food,
                    "The local store costs exactly twelve wood and creates no food.");
                Call(form, "OpenGuidedAgriculture", anchor); Render(form, new Size(1440, 864), "06-improved-store.png");
                Check(Buttons(form).Any(b => Tip(b).Contains("Your harvest decision enlarged this local store")),
                    "The storage metric explains the site's lasting improvement.");
            }
            using (GameForm form = NewForm())
            {
                Call(form, "ReadStory", pendingSave); Game game = GameOf(form);
                // Controlled invalid-cost UI boundary: the already quoted offer
                // must become disabled, never silently requote or take payment.
                game.Player.Food = game.Player.Wood = 0;
                foreach (object site in ((IEnumerable)Field(game, "agricultureSites"))) { Set(site, "Food", 0.0); Set(site, "Wood", 0.0); }
                Call(form, "OpenGuidedDecision"); Render(form, new Size(1440, 864), "07-cost-no-longer-available.png");
                GuidedDecision decision = game.PendingGuidedDecision;
                Check(!decision.Options[0].Enabled && !decision.Options[1].Enabled, "Changed supplies disable the original teaching and store offers.");
                Check(Cards(form).All(b => !(bool)Field(b, "HideTip") && Tip(b).Contains("not currently available")),
                    "All unavailable offer explanations remain accessible.");
                string before = Snapshot(game); int commands = Commands(form).Count;
                Click(Cards(form).First());
                Check(before == Snapshot(game) && commands == Commands(form).Count && game.GuidedHarvestLegacyOpen,
                    "Clicking an unaffordable quoted card has no effect.");
                Click(Buttons(form).Single(b => Tip(b).StartsWith("Return to the map without choosing.")));
                Check(!game.GuidedHarvestLegacyOpen && !game.GuidedHarvestLegacyResolved, "An unaffordable discussion can always be postponed.");
            }
            using (GameForm form = NewForm())
            {
                Call(form, "ReadStory", pendingSave); Game game = GameOf(form); Run(form, "guided-harvest-postpone");
                // Controlled contact fixture, not a claim about campaign travel:
                // provide a real living nearby recipient and a real skill gap.
                int partner = game.GuidedDwarfBandId;
                game.Bands[partner].CellId = game.Player.CellId;
                game.Bands[partner].Population = Math.Max(20, game.Bands[partner].Population);
                game.Bands[partner].Food = 0;
                object person = ((IDictionary)Field(game, "guidedFantasy"))[partner];
                Set(person, "Met", true); Set(person, "Chosen", true);
                Call(game, "SetFantasyPeace", game.Player.Id, partner, "Controlled nearby-recipient UI fixture.");
                string habitat = (string)Field(game, "harvestLegacyHabitat");
                Call(game, "SetHarvestLegacyPlantSkill", partner, habitat, 0);
                Settle(form); Supply(form); Settle(form);
                Call(form, "OpenGuidedAgriculture", anchor); Render(form, new Size(1440, 864), null); Click(Entries(form).Single());
                GuidedDecision decision = game.PendingGuidedDecision;
                Check(decision != null && decision.Id.StartsWith("harvest-legacy:") && decision.Options[2].Enabled,
                    "An actual nearby peaceful recipient enables the third harvest choice.");
                Check(decision.Options[2].Description.Contains(game.Bands[partner].Name) && decision.Options[2].Effect.Contains("food"),
                    "The sharing card names its recipient and quotes a concrete food payment.");
                double gift = (double)Field(Field(game, "harvestLegacyQuote"), "GiftFood");
                double food = TotalFood(game), recipientFood = game.Bands[partner].Food;
                int influence = game.Influence;
                Render(form, new Size(1440, 864), "08-nearby-sharing.png");
                File.WriteAllLines(Path.Combine(output, "sharing-text-fit.txt"), MeasureText(decision));
                Click(Cards(form).ElementAt(2));
                Check(game.GuidedHarvestLegacyResolved && game.Influence == influence - 1 &&
                    Math.Abs(food - TotalFood(game) - gift) < .000001 && Math.Abs(game.Bands[partner].Food - recipientFood - gift) < .000001,
                    "The sharing card transfers precisely its quoted food to the real recipient with one influence spent.");
            }
            Console.WriteLine("PASS " + checks + " focused harvest legacy UI checks. " + output); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static void ReachObservedHarvest(GameForm form)
    {
        Game game = GameOf(form);
        for (int guard = 0; guard < 38 && !game.IsOver; guard++)
        {
            Settle(form);
            if (game.PendingGuidedDecision != null && game.PendingGuidedDecision.Id == "agriculture-intro")
                Run(form, "guided-choice:agriculture-intro:mixed");
            Settle(form); Supply(form); Settle(form);
            if (game.GuidedHarvestLegacyAvailable && game.PendingGuidedDecision == null) return;
            Run(form, "end");
        }
        throw new Exception("The ordinary opening did not produce an available observed harvest.");
    }
    private static void Supply(GameForm form)
    {
        Game game = GameOf(form);
        if (game.Turn < 2 || game.Influence < 1 || game.PendingGuidedDecision != null || game.BattleLocked) return;
        for (int i = 0; i < 3 && game.Influence > 0 && (TotalFood(game) < game.Upkeep(game.Player) * 4 || TotalWood(game) < 25); i++)
        { Run(form, "guided-gather"); Settle(form); if (game.PendingGuidedDecision != null) break; }
    }
    private static void Settle(GameForm form)
    {
        Game game = GameOf(form);
        for (int guard = 0; guard < 30; guard++)
        {
            if (game.BattleLocked) { Call(form, "RunBattleCommand", game.Battle.Phase == BattlePhase.Finished ? "battle-close" : "battle-auto", false); continue; }
            GuidedDecision decision = game.PendingGuidedDecision;
            if (decision == null || decision.Id == "agriculture-intro" || decision.Id.StartsWith("harvest-legacy:")) return;
            string[] preferred = { "council", "routes", "fresh", "peace", "stores", "together", "leave", "trade", "neutral" };
            GuidedDecisionOption option = preferred.Select(id => decision.Options.FirstOrDefault(o => o.Id == id && o.Enabled)).FirstOrDefault(o => o != null) ?? decision.Options.First(o => o.Enabled);
            Run(form, "guided-choice:" + decision.Id + ":" + option.Id);
        }
        throw new Exception("The bounded decision loop did not settle.");
    }
    private static string[] MeasureText(GuidedDecision decision)
    {
        List<string> result = new List<string>(); Type typography = typeof(GameForm).Assembly.GetType("Clio.Desktop.Typography");
        object body = Enum.Parse(typeof(GameForm).Assembly.GetType("Clio.Desktop.TypeRole"), "Body");
        using (Bitmap image = new Bitmap(1600, 960)) using (Graphics g = Graphics.FromImage(image))
            foreach (GuidedDecisionOption option in decision.Options)
            {
                Font desc = (Font)typography.GetMethod("Font").Invoke(null, new[] { body, (object)15f, false });
                Font effect = (Font)typography.GetMethod("Font").Invoke(null, new[] { body, (object)14f, false });
                result.Add(option.Id + ": description " + g.MeasureString(option.Description, desc, 329).Height + "/78; effect " + g.MeasureString(option.Effect, effect, 329).Height + "/79.");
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
        form.ClientSize = client; Set(form, "hoverPoint", new PointF(-1, -1));
        string before = Snapshot(GameOf(form)); int count = Commands(form).Count;
        using (Bitmap image = new Bitmap(client.Width, client.Height)) using (Graphics g = Graphics.FromImage(image))
        { Call(form, "OnPaint", new PaintEventArgs(g, new Rectangle(Point.Empty, client))); if (file != null) image.Save(Path.Combine(output, file)); }
        Check(before == Snapshot(GameOf(form)) && count == Commands(form).Count, "Rendering spends nothing and does not add a command.");
        RectangleF viewport = (RectangleF)Property(form, "GameViewport"); float scale = viewport.Width / 1600f;
        Check(Buttons(form).All(b => new RectangleF(0, 0, client.Width, client.Height).Contains(new RectangleF(viewport.X + Bounds(b).X * scale,
            viewport.Y + Bounds(b).Y * scale, Bounds(b).Width * scale, Bounds(b).Height * scale))), "Every click target fits the actual window.");
    }
    private static double TotalFood(Game game) { return game.Player.Food + game.GuidedAgricultureSites.Where(s => s.IsHere).Sum(s => s.FoodStored); }
    private static double TotalWood(Game game) { return game.Player.Wood + game.GuidedAgricultureSites.Where(s => s.IsHere).Sum(s => s.WoodStored); }
    private static string Snapshot(Game game) { return game.Turn + "/" + game.Influence + "/" + game.Player.CellId + "/" + game.Player.Food.ToString("R", CultureInfo.InvariantCulture) + "/" + game.Player.Wood.ToString("R", CultureInfo.InvariantCulture) + "/" + game.Player.Salt + "/" + game.Explored.Count + "/" + game.GuidedIdeologyState.ValueAt(0) + "/" + game.GuidedIdeologyState.ValueAt(1) + "/" + game.GuidedIdeologyState.ValueAt(2) + "/" + String.Join("|", game.GuidedAgricultureSites.Select(s => s.Id + ":" + s.FoodStored + ":" + s.WoodStored + ":" + s.FoodCapacity)); }
    private static string Quote(GuidedDecision decision) { return decision.Id + "/" + String.Join("|", decision.Options.Select(o => o.Id + ":" + o.Description + ":" + o.Effect + ":" + o.Enabled)); }
    private static IEnumerable<object> Entries(GameForm form) { return Buttons(form).Where(b => Tip(b).StartsWith("Optional harvest discussion.")); }
    private static IEnumerable<object> Cards(GameForm form) { return Buttons(form).Where(b => Bounds(b).Width > 365 && Bounds(b).Width < 371 && Bounds(b).Height == 292).OrderBy(b => Bounds(b).X); }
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

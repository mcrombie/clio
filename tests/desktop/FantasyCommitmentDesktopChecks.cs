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

// Promise states use explicit fixtures, not natural-play or replay claims.
// The separate turn-four report check uses ordinary commands from a new game.
// All preferences stay beside the artifacts, with voice muted.
internal static class FantasyCommitmentDesktopChecks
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
            using (GameForm form = NewForm())
            {
                Game game = GameOf(form); int dwarf = game.GuidedDwarfBandId, elf = game.GuidedElfBandId, goblin = game.GuidedGoblinBandId;
                string before = Snapshot(game); int commands = Commands(form).Count;
                Call(form, "OpenGuidedCommitments", dwarf); Render(form, "01-dwarf-offered.png");
                Check(before == Snapshot(game) && Commands(form).Count == commands, "Opening a promise records no command and spends nothing.");
                Check((int)Field(form, "guidedPeoplePage") == 4 && Buttons(form).Count(b => Bounds(b).Y == 237) == 3, "The ledger occupies the shared panel with three met-partner tabs.");
                Check(!Buttons(form).Any(b => Tip(b).StartsWith("Preview the agreed destination")), "An unaccepted offer exposes no route control.");
                object accept = Buttons(form).Single(b => Tip(b).StartsWith("Accept this optional commitment."));
                RectangleF hit = Bounds(accept); Check(hit.Contains(hit.X + hit.Width / 2, hit.Y + hit.Height / 2), "The visible accept card has its own click target.");
                int influence = game.Influence; Click(accept);
                Check(Commands(form).Last() == "fantasy-commitment:supply:" + dwarf + ":accept" && game.Influence == influence - 1,
                    "Accept dispatches the exact multi-colon command and spends one influence.");
                Check((bool)Field(form, "guidedPeople") && (int)Field(form, "guidedPeoplePage") == 4, "Acceptance keeps the promise ledger open to show its deadline.");
                game.Player.CellId = game.GuidedPeopleHomeCell(dwarf);
                GuidedStorageLimit capacity = game.GuidedStorageCapacity(dwarf);
                game.Bands[dwarf].Food = capacity.Food - 5; game.Bands[dwarf].Wood = capacity.Wood - 3;
                Call(form, "OpenGuidedCommitments", dwarf); Render(form, null);
                object delivery = Buttons(form).Single(b => Tip(b).StartsWith("Deliver now:"));
                Check(Tip(delivery).Contains("5 food") && Tip(delivery).Contains("3 wood"), "The delivery tooltip shows the capped quantities actually transferable.");
                Click(delivery);
                Call(form, "OpenGuidedCommitments", dwarf); Render(form, "10-dwarf-blocked-stores.png");
                Check(game.FantasyCommitments.Single(p => p.PartnerBandId == dwarf).Progress.Contains("released without reward or penalty"),
                    "The blocked partial-delivery sheet explains its fair deadline release.");
                game.Bands[dwarf].Food = game.Bands[dwarf].Wood = 0;
                Check((bool)Field(form, "guidedPeople"), "A partial delivery keeps its progress visible in the ledger.");
                Call(form, "OpenGuidedCommitments", dwarf); Render(form, "02-dwarf-partial-ready.png");
                FantasyCommitmentInfo partial = game.FantasyCommitments.Single(p => p.PartnerBandId == dwarf);
                Check(partial.Status == "Ready" && partial.Progress.Contains("30 food") && partial.Progress.Contains("9 wood"), "The panel reads the exact unpaid remainder after a partial delivery.");
                object route = Buttons(form).Single(b => Tip(b).StartsWith("Preview the agreed destination"));
                before = Snapshot(game); commands = Commands(form).Count; Click(route);
                Check((bool)Field(form, "guidedTravel") && (string)Field(form, "guidedPreviewJourney") == "commitment:supply:" + dwarf,
                    "Show route opens the matching accepted commitment preview.");
                Check(before == Snapshot(game) && Commands(form).Count == commands, "Opening the route never moves the player or spends influence.");
                Render(form, "03-promise-route.png");
                Call(form, "OpenGuidedCommitments", dwarf); Render(form, null);
                Check(!(bool)Field(form, "guidedTravel"), "Returning to the ledger closes its route preview.");
                Click(Buttons(form).Single(b => Tip(b).StartsWith("Deliver now:")));
                Check(game.FantasyCommitments.Single(p => p.PartnerBandId == dwarf).Status == "Completed", "The final delivery completes the real promise.");

                game.Bands[elf].CellId = game.Player.CellId; // Explicit nearby negotiation fixture.
                Call(form, "OpenGuidedCommitments", elf); Render(form, null);
                Click(Buttons(form).Single(b => Tip(b).StartsWith("Accept this optional commitment.")));
                Call(form, "OpenGuidedCommitments", elf); Render(form, "04-elf-active.png");
                before = Snapshot(game); commands = Commands(form).Count;
                object unready = Buttons(form).Single(b => Tip(b).StartsWith("Complete the woodland promise."));
                Check(Tip(unready).Contains("four full turns") || Tip(unready).Contains("Travel to the agreed region"), "The unavailable completion explains what remains to be done.");
                Click(unready);
                Check(before == Snapshot(game) && Commands(form).Count == commands, "An unavailable completion button cannot spend or record a command.");
                int previousCell = game.Player.CellId;
                game.Player.CellId = game.GuidedPeopleHomeCell(elf);
                Check(((string)Call(form, "GuidedGatherTip")).Contains("breaks your woodland promise"),
                    "Gathering in an agreed woodland clearly warns about breaking the active promise.");
                game.Player.CellId = previousCell;

                game.Bands[goblin].CellId = game.Player.CellId; // Explicit nearby negotiation fixture.
                Call(form, "OpenGuidedCommitments", goblin); Render(form, null);
                Click(Buttons(form).Single(b => Tip(b).StartsWith("Accept this optional commitment.")));
                game.Player.CellId = game.GuidedPeopleHomeCell(goblin);
                Call(form, "OpenGuidedCommitments", goblin); Render(form, "05-goblin-ready.png");
                Check(Buttons(form).Count(b => Bounds(b).Y == 673) == 3, "The goblin ledger shows delivery, lasting peace and release side by side.");
                Check(Buttons(form).Any(b => Tip(b).Contains("one additional influence") || Tip(b).Contains("1 additional influence")),
                    "The peace alternative states its additional influence cost.");
                game.Player.Food = 10;
                Click(Buttons(form).First(b => Tip(b).StartsWith("Provide now:")));
                game.Player.Food = 200; // Separate display fixture: enough to preview the unpaid balance.
                Call(form, "OpenGuidedCommitments", goblin); Render(form, "07-goblin-partial-meals.png");
                FantasyCommitmentInfo meal = game.FantasyCommitments.Single(p => p.PartnerBandId == goblin);
                Check(meal.ProvisionFoodUsed == 10 && meal.Progress.Contains("Meals used 10 food"),
                    "The partial tribute panel includes consumed provisions alongside what is still owed.");
                Set(form, "guidedPeople", false); Set(form, "guidedReport", false); Render(form, "06-active-map-row.png");
                object row = Buttons(form).Single(b => Bounds(b) == new RectangleF(24, 184, 440, 58));
                before = Snapshot(game); commands = Commands(form).Count; Click(row);
                Check((bool)Field(form, "guidedPeople") && (int)Field(form, "guidedPeoplePage") == 4, "The compact active promise row opens its ledger.");
                Check(before == Snapshot(game) && Commands(form).Count == commands, "The active map row remains a read-only navigation control.");
                Check(!form.Visible && (bool)Property(Field(form, "firstAdviserVoice"), "Muted"), "The render never opens a game window or narration.");
            }
            CheckReportNavigation();
            Console.WriteLine("PASS promise desktop: " + checks + " checks; ten offscreen frames, exact controls, read-only adviser links and muted narration.");
            Console.WriteLine("Artifacts: " + output); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static void CheckReportNavigation()
    {
        using (GameForm form = NewRawForm())
        {
            Game game = GameOf(form);
            Call(form, "RunGuidedCommand", "end");
            Call(form, "RunGuidedCommand", "guided-gather");
            Call(form, "RunGuidedCommand", "end");
            Call(form, "RunGuidedCommand", "end");
            Check(game.Turn == 4 && !game.GuidedHasMetPeople(game.GuidedDwarfBandId),
                "Normal opening commands reach the first dwarven rumor on turn four.");
            Render(form, "08-turn-four-route-report.png");
            Check((string)Field(form, "guidedReportJourneyId") == "rumor-dwarf", "The adviser stores the actual reported journey target.");
            object preview = Buttons(form).Single(b => Tip(b).StartsWith("Show the next leg on the map without travelling"));
            string before = Snapshot(game); int commands = Commands(form).Count;
            Click(preview);
            Check((bool)Field(form, "guidedTravel") && (string)Field(form, "guidedPreviewJourney") == "rumor-dwarf",
                "The turn-four report directly opens its dwarven route preview.");
            Check(before == Snapshot(game) && Commands(form).Count == commands,
                "The adviser route link does not move, reveal, consume resources or record a game command.");
        }
        using (GameForm form = NewForm())
        {
            Game game = GameOf(form);
            Set(form, "guidedAnimalLesson", true); // The opening lesson precedes this offer fixture.
            game.Turn = 7; object beforeReport = Call(form, "CaptureGuidedObservation");
            game.Turn = 8; Call(form, "UpdateGuidedReport", beforeReport, "end");
            Render(form, "09-optional-promise-report.png");
            Check((bool)Field(form, "guidedReport") && (int)Field(form, "guidedReportPromisePartner") == game.GuidedDwarfBandId,
                "The first optional offer is identified by its actual partner in the adviser report.");
            Check((string)Field(form, "guidedBriefTitle") == "A chance to earn their trust", "The optional offer has its own informative adviser headline.");
            object read = Buttons(form).Single(b => Tip(b).StartsWith("Read the destination, cost and reward."));
            string before = Snapshot(game); int commands = Commands(form).Count;
            Click(read);
            Check((bool)Field(form, "guidedPeople") && (int)Field(form, "guidedPeoplePage") == 4 &&
                (int)Field(form, "guidedCommitmentPartner") == game.GuidedDwarfBandId,
                "Read optional promise opens the matching partner's ledger.");
            Check(before == Snapshot(game) && Commands(form).Count == commands && game.FantasyCommitments.All(p => p.Status == "Offered"),
                "Reading an offered promise never accepts it, starts its deadline, spends influence or reveals a destination.");
        }
    }
    private static GameForm NewRawForm()
    {
        GameForm form = (GameForm)typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences });
        form.ClientSize = new Size(1600, 960); Call(form, "ResetGuidedPresentation"); Set(Field(form, "map"), "AnimateUnits", false);
        Set(form, "hoverPoint", new PointF(-1, -1));
        return form;
    }
    private static GameForm NewForm()
    {
        GameForm form = NewRawForm();
        Game game = GameOf(form); Check(game.FantasyCommitmentsEnabled && game.GuidedJourneysEnabled, "The new desktop enables commitments and journey previews.");
        game.Turn = 12; Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "peace");
        Set(game, "guidedHouseholdOfferTurn", 100); Set(game, "guidedNextHuntOfferTurn", 100); Set(game, "guidedContactChosen", true);
        IDictionary states = (IDictionary)Field(game, "guidedFantasy");
        foreach (int partner in game.GuidedFantasyBandIds)
        {
            Set(states[partner], "Met", true); Set(states[partner], "Chosen", true); game.Explored.Add(game.Bands[partner].CellId);
            Call(game, "SetFantasyPeace", game.Player.Id, partner, "fixture peace");
            game.Bands[partner].CellId = game.Player.CellId;
            game.Bands[partner].Food = game.Bands[partner].Wood = game.Bands[partner].Salt = 0;
        }
        typeof(Game).GetProperty("GuidedContactMade", Members).SetValue(game, true, null);
        var chosen = (IDictionary)Field(game, "fantasyStoryChoices");
        foreach (object story in (Array)Call(game, "FantasyStoryCatalog", game.GuidedDwarfBandId, game.GuidedElfBandId, game.GuidedGoblinBandId))
            chosen[(string)Field(story, "Key")] = "fixture";
        Call(game, "SetFantasyTruce", game.Player.Id, game.GuidedGoblinBandId, 5, "fixture truce");
        Call(game, "SetGuidedInfluence", 12); game.Player.Food = 300; game.Player.Wood = 45; game.Player.Salt = 35;
        Set(form, "guidedReport", false); Set(form, "guidedDecisionOpen", false); Set(form, "hoverPoint", new PointF(-1, -1));
        return form;
    }
    private static void Render(GameForm form, string file)
    {
        string before = Snapshot(GameOf(form));
        using (Bitmap image = new Bitmap(1600, 960)) using (Graphics g = Graphics.FromImage(image))
        { Call(form, "Draw", g); if (file != null) image.Save(Path.Combine(output, file)); }
        Check(before == Snapshot(GameOf(form)), "Painting a promise preserves simulation state.");
        Check(Buttons(form).All(b => new RectangleF(0, 0, 1600, 960).Contains(Bounds(b))), "Every visible click target stays within the viewport.");
        RectangleF panel = new RectangleF(850, 99, 726, 741);
        if ((bool)Field(form, "guidedPeople"))
            Check(Buttons(form).Where(b => Bounds(b).Y == 673 || Bounds(b).Y == 746).All(b => panel.Contains(Bounds(b))), "Promise actions and route controls fit inside their sheet.");
    }
    private static string Snapshot(Game game)
    {
        return game.Turn + "/" + game.Influence + "/" + game.Player.CellId + "/" + game.Player.Food.ToString("R", CultureInfo.InvariantCulture) + "/" +
            game.Player.Wood.ToString("R", CultureInfo.InvariantCulture) + "/" + game.Player.Salt.ToString("R", CultureInfo.InvariantCulture) + "/" +
            game.Explored.Count + "/" + game.GuidedTrust + "/" + String.Join("|", game.FantasyCommitments.Select(p => p.Id + ":" + p.Status + ":" + p.Progress)) + "/" +
            String.Join("|", game.FantasyCommitmentNews);
    }
    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Field(form, "commands"); }
    private static IEnumerable<object> Buttons(GameForm form) { return ((IEnumerable)Field(form, "buttons")).Cast<object>(); }
    private static RectangleF Bounds(object button) { return (RectangleF)Field(button, "Bounds"); }
    private static string Tip(object button) { return (string)Field(button, "Tip") ?? ""; }
    private static void Click(object button) { ((Action)Field(button, "Click"))(); }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static object Property(object target, string name) { return target.GetType().GetProperty(name, Members).GetValue(target, null); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Members).SetValue(target, value); }
    private static object Call(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static void Check(bool condition, string message) { checks++; if (!condition) throw new Exception(message); }
}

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

// Explicit offscreen UI fixtures, not save/replay scenarios. Private setup
// establishes selected diplomatic situations without advancing a live story.
internal static class FantasyDiplomacyDesktopChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static string output, preferences;
    private static int checks;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length != 1) throw new ArgumentException("Supply an artifact directory.");
            output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
            preferences = Path.Combine(output, "advisers-fixture.txt");
            File.WriteAllText(preferences, "High"); File.WriteAllText(Path.Combine(output, "voice-muted.txt"), "true");
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            RelationsAndProposals();
            StoryAndAutoplay();
            Console.WriteLine("PASS fantasy diplomacy desktop: " + checks + " checks; met-only records, real proposals, enabled controls and a stable autoplay preview.");
            Console.WriteLine("Artifacts: " + output); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static GameForm NewForm()
    {
        var constructor = typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null);
        GameForm form = (GameForm)constructor.Invoke(new object[] { preferences });
        form.ClientSize = new Size(1600, 960); Call(form, "ResetGuidedPresentation");
        Set(Field(form, "map"), "AnimateUnits", false);
        Game game = GameOf(form);
        Check(game.FantasyRelationsEnabled, "New-story presentation enables the richer relationship rules.");
        game.Turn = 4; Call(game, "SetGuidedInfluence", 12);
        game.Player.Food = 400; game.Player.Wood = 50;
        Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "stores"); Set(game, "guidedContactChosen", true);
        Set(form, "guidedReport", false); Set(form, "guidedDecisionOpen", false);
        return form;
    }

    private static void Met(Game game, int id)
    {
        object state = ((IDictionary)Field(game, "guidedFantasy"))[id]; Set(state, "Met", true); Set(state, "Chosen", true);
        if (id == game.GuidedNeighborBandId) typeof(Game).GetProperty("GuidedContactMade", Members).SetValue(game, true, null);
        game.Bands[id].CellId = game.World.Cells[game.Player.CellId].Neighbors.First(n => game.World.Cells[n].IsLand && game.World.Cells[n].Terrain != Terrain.Ice);
        game.Explored.Add(game.Bands[id].CellId);
    }

    private static void RelationsAndProposals()
    {
        using (GameForm form = NewForm())
        {
            Game game = GameOf(form); int dwarf = game.GuidedDwarfBandId, elf = game.GuidedElfBandId, goblin = game.GuidedGoblinBandId;
            Met(game, dwarf); Call(form, "OpenGuidedFantasyRelations", dwarf); Render(form, "01-only-met-dwarves.png");
            Check(Buttons(form).Count(b => Bounds(b).Y == 237) == 1, "Only one met people appears as a relationship tab.");
            string tips = String.Join("\n", Buttons(form).Select(Tip));
            Check(!tips.Contains(game.Bands[elf].Name) && !tips.Contains(game.Bands[goblin].Name), "Unknown names are absent from relationship and story hover text.");
            int beforeTabs = Commands(form).Count;
            Call(form, "OpenGuidedFantasyRelations", elf);
            Check((int)Field(form, "guidedFantasyRelationBand") == dwarf && Commands(form).Count == beforeTabs, "An unknown people cannot be selected programmatically through the UI.");
            Met(game, elf); Met(game, goblin);
            Call(form, "OpenGuidedFantasyRelations", goblin); Render(form, "02-goblin-hostility.png");
            Check(Buttons(form).Count(b => Bounds(b).Y == 237) == 3, "All three established contacts receive compact tabs.");
            Check(Commands(form).Count == beforeTabs, "Inspecting V20 relationship tabs records no partner-changing simulation command.");
            GuidedDecisionOption[] options = game.FantasyDiplomacyOptions(goblin);
            Check(options.Length > 4, "The fixture includes more proposals than one page.");
            foreach (GuidedDecisionOption option in options.Take(4))
                Check(Buttons(form).Any(b => Tip(b).Contains(option.Description) && Tip(b).Contains(option.Effect)), "Each first-page proposal exposes its actual cost and effect.");
            Click(Buttons(form).Single(b => Tip(b).StartsWith("More diplomatic proposals", StringComparison.Ordinal)));
            Render(form, "03-more-proposals.png");
            Check((int)Field(form, "guidedFantasyDiplomacyPage") == 1, "Next makes the remaining proposals reachable.");
            foreach (GuidedDecisionOption option in options.Skip(4))
                Check(Buttons(form).Any(b => Tip(b).Contains(option.Description)), "Every remaining proposal has a real control.");
            Call(game, "SetGuidedInfluence", 0); Render(form, null);
            int count = Commands(form).Count; string state = Snapshot(game);
            object disabled = Buttons(form).First(b => Bounds(b).Y == 649 && Bounds(b).Width == 321);
            Check(Tip(disabled).Length > 0, "An unavailable proposal still explains its price or reason."); Click(disabled);
            Check(Commands(form).Count == count && Snapshot(game) == state, "Clicking a disabled proposal cannot record or spend anything.");

            Call(game, "SetGuidedInfluence", 12); Set(form, "guidedFantasyDiplomacyPage", 0);
            GuidedDecisionOption truce = game.FantasyDiplomacyOptions(goblin).Single(o => o.Id == "truce");
            Check(truce.Enabled, "A nearby hostile goblin band can receive the funded truce proposal.");
            Render(form, null);
            object truceButton = Buttons(form).Single(b => Tip(b).Contains(truce.Description));
            RectangleF truceBox = Bounds(truceButton); Set(form, "hoverPoint", new PointF(truceBox.X + 20, truceBox.Y + 15));
            Render(form, "04-truce-price.png"); Click(truceButton);
            Check(Commands(form).Last() == "fantasy-diplomacy:" + goblin + ":truce", "A proposal uses the replayable diplomacy dispatcher.");
            var relation = game.FantasyRelationship(game.Player.Id, goblin);
            Check(!relation.AtWar && relation.TruceUntil >= game.Turn, "The actual truce action changes diplomatic state.");
            object[] tooltip = { game.Bands[goblin], null, null }; Call(form, "GuidedBandTooltip", tooltip);
            Check(((string)tooltip[2]).IndexOf("truce", StringComparison.OrdinalIgnoreCase) >= 0 && !((string)tooltip[2]).Contains("do not offer peaceful exchanges"), "The goblin map description updates after a truce.");
            Call(form, "OpenGuidedFantasyRelations", goblin); Set(form, "hoverPoint", new PointF(-1, -1)); Render(form, "05-goblin-truce.png");
            Call(form, "ShowGuidedFantasyPeople", goblin); Render(form, "06-goblin-truce-card.png");
            Check(!form.Visible && (bool)Property(Field(form, "firstAdviserVoice"), "Muted"), "Fixtures keep the form offscreen and narration muted.");
        }
    }

    private static void StoryAndAutoplay()
    {
        using (GameForm form = NewForm())
        {
            Game game = GameOf(form); Met(game, game.GuidedDwarfBandId); game.Turn = 11; game.Player.Salt = 20;
            ((IDictionary)Field(game, "fantasyStoryChoices"))["dwarf-fire"] = "aid";
            ((IDictionary)Field(game, "fantasyStoryTurns"))["dwarf-fire"] = 8;
            GuidedDecision decision = game.PendingGuidedDecision;
            Check(decision != null && decision.Id == "fantasy:dwarf-craft" && decision.Options.Length == 3, "The fixture exposes a real three-choice fantasy chapter.");
            Check(GuidedAutoplayPolicy.ChooseDecision(game, GuidedPlaystyle.Defensive, decision).Id == "craft" &&
                GuidedAutoplayPolicy.ChooseDecision(game, GuidedPlaystyle.Exploratory, decision).Id == "teach", "Defensive and Exploratory styles prefer their distinct material and exploration outcomes.");
            Call(form, "StartGuidedAutoplay", GuidedPlaystyle.Defensive);
            object plan = Field(form, "guidedAutoplayPlan");
            Check(plan != null && (string)Field(plan, "OptionId") == "craft" && (int)Field(plan, "OptionNumber") == 1 &&
                (string)Field(plan, "Command") == "guided-choice:fantasy:dwarf-craft:craft", "The advertised plan records the actual option number and full multi-colon story command.");
            long deadline = (long)Field(plan, "Deadline");
            Check((int)Call(plan, "SecondsRemaining", deadline - 3 * Stopwatch.Frequency) == 3 &&
                (int)Call(plan, "SecondsRemaining", deadline - 1) == 1 && (int)Call(plan, "SecondsRemaining", deadline) == 0,
                "Fantasy decisions retain the visible three-second preview.");
            Check(!(bool)Call(plan, "IsDue", deadline - 1) && (bool)Call(plan, "IsDue", deadline), "The command becomes due exactly at its advertised deadline.");
            Render(form, "07-fantasy-story-countdown.png"); Render(form, null);
            Check(Object.ReferenceEquals(plan, Field(form, "guidedAutoplayPlan")) && (long)Field(plan, "Deadline") == deadline, "Painting the chapter preserves both the proposed choice and countdown.");
            GuidedDecisionOption craft = decision.Options.Single(o => o.Id == "craft");
            GuidedIdeologyPreview ideology = game.PreviewGuidedIdeology(decision.Id, craft.Id);
            Check(ideology.Available && ideology.ChangesCulture && Buttons(form).Any(b => Tip(b).Contains(craft.Effect) && Tip(b).Contains(ideology.Summary)),
                "The real choice card includes the resource effect and matching ideology preview.");
            object[] pending = { null }; int before = Commands(form).Count;
            Check(!(bool)Call(form, "TryGetGuidedAutoplayDecisionCommand", pending) && pending[0].Equals("") && Commands(form).Count == before, "The fantasy command cannot execute early.");

            // Removing salt makes the displayed craft unaffordable. Replanning
            // must show a fresh preview, not silently execute another choice.
            game.Player.Salt = 0; Set(plan, "Deadline", Stopwatch.GetTimestamp() - 1); pending[0] = null;
            long earliest = Stopwatch.GetTimestamp() + 3 * Stopwatch.Frequency;
            Check(!(bool)Call(form, "TryGetGuidedAutoplayDecisionCommand", pending), "An unavailable expired plan does not execute.");
            object replacement = Field(form, "guidedAutoplayPlan");
            Check(!Object.ReferenceEquals(plan, replacement) && (string)Field(replacement, "OptionId") == "teach" && (long)Field(replacement, "Deadline") >= earliest,
                "The replacement chooses an enabled option and starts another three seconds.");
            Render(form, "08-unavailable-craft.png");
            object craftButton = Buttons(form).Single(b => Tip(b).Contains("Learn food-keeping capacity"));
            Click(craftButton);
            Check(Commands(form).Count == before, "A disabled story card remains inert.");
            game.Player.Salt = 20;
            Check(GuidedAutoplayPolicy.ChooseDecision(game, GuidedPlaystyle.Defensive, game.PendingGuidedDecision).Id == "craft", "Restored supplies change the policy's current preference.");
            Set(replacement, "Deadline", Stopwatch.GetTimestamp() - 1); pending[0] = null;
            Check((bool)Call(form, "TryGetGuidedAutoplayDecisionCommand", pending) && pending[0].Equals("guided-choice:fantasy:dwarf-craft:teach"),
                "The due command still matches the displayed valid option, rather than switching back silently.");
            string command = (string)pending[0]; Set(form, "guidedAutoplayExecuting", true);
            try { Call(form, "RunGuidedCommand", command); }
            finally { Set(form, "guidedAutoplayExecuting", false); }
            Check(Commands(form).Count == before + 1 && Commands(form).Last() == command &&
                ((IDictionary)Field(game, "fantasyStoryChoices"))["dwarf-craft"].Equals("teach"), "The displayed choice is the exact recorded and applied story outcome.");
            Check(Field(form, "guidedAutoplayPlan") == null && game.PendingGuidedDecision == null && (bool)Field(form, "guidedAutoplay"), "Finishing the chapter clears its obsolete plan and keeps autoplay on.");
            Call(form, "StopGuidedAutoplay", new object[] { null });
            Check(!form.Visible && (bool)Property(Field(form, "firstAdviserVoice"), "Muted"), "The story fixture stays offscreen with narration muted.");
        }
    }

    private static string Snapshot(Game game)
    {
        return game.Turn + ":" + game.Influence + ":" + game.Player.Population + ":" + game.Player.Food.ToString("R", CultureInfo.InvariantCulture) + ":" +
            game.Player.Wood.ToString("R", CultureInfo.InvariantCulture) + ":" + game.Chronicle.Count + ":" + String.Join("|", game.FantasyRelationships.Select(r =>
                r.FirstBandId + "," + r.SecondBandId + "," + r.Score + "," + r.AtWar + "," + r.TruceUntil + "," + String.Join("~", r.Memories))) + ":" +
            String.Join("|", game.FantasyWorldNews) + ":" + String.Join(",", game.GuidedFantasyBandIds.Select(id => id + "=" + game.GuidedHasMetPeople(id)));
    }
    private static void Render(GameForm form, string name)
    {
        string before = Snapshot(GameOf(form));
        using (Bitmap bitmap = new Bitmap(1600, 960)) using (Graphics graphics = Graphics.FromImage(bitmap))
        { Call(form, "Draw", graphics); if (name != null) bitmap.Save(Path.Combine(output, name)); }
        Check(before == Snapshot(GameOf(form)), "Painting the review fixture preserves diplomatic and resource state.");
        Check(Buttons(form).All(b => new RectangleF(0, 0, 1600, 960).Contains(Bounds(b))), "All visible controls fit the desktop viewport.");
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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Real recorded commands and isolated files; no player window or save is used.
internal static class FantasyStoryReplayChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static int checks, fantasyChoices;
    private static string directory, preferences;
    private static readonly HashSet<string> seen = new HashSet<string>();

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            directory = Path.GetFullPath(args[0]); Directory.CreateDirectory(directory);
            preferences = Path.Combine(directory, "replay-advisers.txt");
            File.WriteAllText(preferences, "none"); File.WriteAllText(Path.Combine(directory, "voice-muted.txt"), "true");
            using (GameForm form = NewForm())
            {
                Game game = GameOf(form);
                Check(game.FantasyRelationsEnabled && game.FantasyRelationships.Length == 6, "The new default has all six pair relationships.");
                string opening = Path.Combine(directory, "opening-v20.clio"); Call(form, "WriteStory", opening);
                CheckLegacy(opening);
                bool savedBattle = false, savedDecision = false;
                int actions = 0, lastTurn = game.Turn, previousRegion = -1, lastMove = -10;
                bool moved = false;
                for (int guard = 0; guard < 450 && !game.IsOver && game.Turn < 36; guard++)
                {
                    if (game.Turn != lastTurn) { lastTurn = game.Turn; actions = 0; moved = false; }
                    if (game.BattleLocked)
                    {
                        if (!savedBattle) { RoundTrip(form, "battle-v20.clio"); savedBattle = true; }
                        Call(form, "RunBattleCommand", game.Battle.Phase == BattlePhase.Finished ? "battle-close" : "battle-auto", false);
                        continue;
                    }
                    GuidedDecision decision = game.PendingGuidedDecision;
                    if (decision != null && decision.Id.StartsWith("fantasy:", StringComparison.Ordinal))
                    {
                        if (!savedDecision) { RoundTrip(form, "pending-story-v20.clio"); savedDecision = true; }
                        seen.Add(decision.Id); fantasyChoices++;
                    }
                    string command = game.Turn == 1 ? "end" : game.Turn == 2 ? game.Influence > 0 ? "guided-gather" : "end" :
                        GuidedAutoplayPolicy.NextCommand(game, GuidedPlaystyle.Diplomatic, actions, moved, lastMove, previousRegion);
                    if (String.IsNullOrEmpty(command)) command = "end";
                    int before = Commands(form).Count, region = game.World.Cells[game.Player.CellId].RegionId;
                    Call(form, "RunGuidedCommand", command);
                    Check(Commands(form).Count == before + 1, "A live autoplay command is accepted: " + command);
                    if (command.StartsWith("guided-move:", StringComparison.Ordinal) || command.StartsWith("guided-journey:", StringComparison.Ordinal))
                    { moved = true; lastMove = game.Turn; previousRegion = region; }
                    if (command != "end" && !command.StartsWith("guided-choice:", StringComparison.Ordinal)) actions++;
                    foreach (Band band in game.Bands)
                        Check(band.Population >= 0 && band.Food >= 0 && band.Salt >= 0 && band.Wood >= 0, "Live narrative play keeps population and stocks nonnegative.");
                }
                Check(game.Turn >= 30 && !game.IsOver, "The event-driven opening remains playable into its thirties.");
                Check(fantasyChoices > 0 && savedDecision, "Ordinary play reaches a fantasy story event with a saveable pending choice.");
                RoundTrip(form, "ongoing-story-v20.clio");
                Check(!form.Visible, "No player window is opened.");
                Console.WriteLine("Story choices: " + String.Join(", ", seen.OrderBy(s => s)));
                Console.WriteLine("Reached turn " + game.Turn + "; " + game.Player.Population + " people; " + fantasyChoices + " fantasy decisions.");
            }
            Console.WriteLine("PASS fantasy story replay: " + checks + " checks; V20 state, pending decisions, continued play and V19 isolation.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static GameForm NewForm()
    {
        GameForm form = (GameForm)typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences });
        Call(form, "ResetGuidedPresentation"); return form;
    }

    private static void CheckLegacy(string source)
    {
        // The header advances with later releases; the boundary under test is V19/V20.
        string current = (string)typeof(GameForm).Assembly.GetType("Clio.Desktop.StoryHeader").GetField("CurrentVersion", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null);
        string[] rows = File.ReadAllLines(source); Check(rows[0] == current, "Current saves use the current header.");
        rows[0] = "CLIO-STORY-19";
        string path = Path.Combine(directory, "legacy-v19.clio");
        File.WriteAllLines(path, rows.Where(row => row != "enable-fantasy-relations"));
        using (GameForm legacy = NewForm())
        {
            Call(legacy, "ReadStory", path); Call(legacy, "ResetGuidedPresentation");
            Check(!GameOf(legacy).FantasyRelationsEnabled && GameOf(legacy).FantasyPeoplesEnabled, "V19 keeps its original three peoples without injecting story rules.");
            Check(!Commands(legacy).Contains("enable-fantasy-relations"), "Loading legacy rules adds no new opt-in command.");
            Call(legacy, "RunGuidedCommand", "end"); Call(legacy, "RunGuidedCommand", "guided-gather");
            RoundTrip(legacy, "continued-legacy-v20.clio");
        }
    }

    private static void RoundTrip(GameForm form, string filename)
    {
        string state = Snapshot(GameOf(form)), path = Path.Combine(directory, filename);
        Call(form, "WriteStory", path);
        using (GameForm restored = NewForm())
        {
            Call(restored, "ReadStory", path);
            Check(state == Snapshot(GameOf(restored)), "Exact relationship, story, resource and battle state replay: " + filename);
            Check(Commands(form).SequenceEqual(Commands(restored)), "The command log is unchanged: " + filename);
        }
    }

    private static string Snapshot(Game game)
    {
        // Reuse the opening harness's complete band/beast/battle snapshot.
        string baseline = (string)typeof(FantasyOpeningDesktopChecks).GetMethod("Snapshot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { game });
        StringBuilder text = new StringBuilder(baseline);
        text.Append(game.FantasyRelationsEnabled).Append('|').Append(game.PendingGuidedDecision == null ? "" : game.PendingGuidedDecision.Id);
        foreach (var relation in game.FantasyRelationships)
            text.Append('|').Append(relation.FirstBandId).Append(':').Append(relation.SecondBandId).Append(':').Append(relation.Score)
                .Append(':').Append(relation.Status).Append(':').Append(relation.AtWar).Append(':').Append(relation.TruceUntil)
                .Append(':').Append(String.Join("~", relation.Memories));
        foreach (int id in game.GuidedFantasyBandIds) text.Append('|').Append(game.FantasyStorySummary(id));
        text.Append('|').Append(String.Join("~", game.FantasyWorldNews)).Append('|').Append(game.GuidedIdeologySummary);
        return text.ToString();
    }

    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Field(form, "commands"); }
    private static object Field(object obj, string name) { return obj.GetType().GetField(name, Members).GetValue(obj); }
    private static object Call(object obj, string name, params object[] args)
    {
        MethodInfo method = obj.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(obj, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Practical play audit. Default seed, no world-state fixtures or resource
// overrides. Every order comes from the autoplay policy for the chosen style,
// including battles and event responses; the one scripted player intervention
// accepts an offered promise. Travel walks one hex per turn as in real play.
internal static class AutoplayCampaignAudit
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static string directory, preferences;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            directory = Path.GetFullPath(args[0]); Directory.CreateDirectory(directory);
            preferences = Path.Combine(directory, "campaign-advisers.txt"); File.WriteAllText(preferences, "none");
            File.WriteAllText(Path.Combine(directory, "voice-muted.txt"), "true");
            var summary = new StringBuilder("# Recorded autoplay campaign audit\n\nDefault seed 73421. Each campaign completes turns 1–30, or stops on defeat or a stalled order. All orders use the ordinary desktop command handlers. No simulation state is overridden. Events, battles and travel use the actual autoplay policy for the named style; waiting for the presentation preview is omitted. Travel walks one hex per movement point each turn. After turn 8, the scenario player accepts at most one enabled peaceful promise, prioritizing supply for Defensive and Balanced, stewardship for Exploratory, and tribute for Diplomatic and Aggressive. Autoplay then handles it.\n\nTurn timing combines observed order selection and command execution during this run, not a benchmark.\n\n");
            GuidedPlaystyle[] styles = args.Length > 1 ? args[1].Split(',').Select(s => (GuidedPlaystyle)Enum.Parse(typeof(GuidedPlaystyle), s, true)).ToArray() : GuidedAutoplayPolicy.Styles;
            foreach (GuidedPlaystyle style in styles) summary.Append(Run(style));
            File.WriteAllText(Path.Combine(directory, "summary.md"), summary.ToString(), Encoding.UTF8);
            Console.WriteLine("Audit artifacts: " + directory); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static string Run(GuidedPlaystyle style)
    {
        using (GameForm form = (GameForm)typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences }))
        {
            Call(form, "ResetGuidedPresentation"); Game game = GameOf(form);
            if (game.World.Seed != 73421 || !game.GuidedJourneysEnabled || !game.FantasyCommitmentsEnabled || !game.MovementPointsEnabled)
                throw new Exception("Campaign must start with the real default seed and current opt-in flags.");
            string name = style.ToString().ToLowerInvariant();
            var log = new StringBuilder(); var rows = new List<string>();
            rows.Add("turn,population,food,food_turns,wood,salt,influence,met_peoples,promises,pending,battle,walking,selection_and_command_ms");
            var times = new Dictionary<int, double>(); var chapters = new HashSet<string>();
            var battles = new List<string>(); var contacts = new Dictionary<int, int>();
            int currentTurn = game.Turn, actions = 0, lastMove = -100, previousRegion = -1, noEffect = 0, consecutiveNoEffect = 0, orders = 0, deliveries = 0, walkingTurns = 0, travelOrders = 0;
            bool moved = false, accepted = false; string acceptedId = "", halted = "", slowCommand = "";
            double slowCommandMs = 0; int slowCommandTurn = 0;
            for (int guard = 0; guard < 700 && !game.IsOver; guard++)
            {
                if (game.Turn != currentTurn)
                {
                    rows.Add(Row(game, currentTurn, Time(times, currentTurn)));
                    currentTurn = game.Turn; actions = 0; moved = false;
                    if (game.GuidedTravelPlan != null) walkingTurns++;
                }
                var selectionClock = Stopwatch.StartNew();
                GuidedDecision decision = game.PendingGuidedDecision;
                if (game.Turn >= 31 && !game.BattleLocked && decision == null) break;
                string command; bool battle = game.BattleLocked, playerAcceptance = false;
                if (battle)
                {
                    if (game.Battle.Phase == BattlePhase.Finished)
                        battles.Add("Turn " + game.Turn + ": " + game.Battle.Result.Outcome + "; player losses " + game.Battle.Result.PlayerLosses + "; enemy losses " + game.Battle.Result.EnemyLosses + (game.Battle.Result.Retreated ? "; retreated" : ""));
                    command = GuidedAutoplayPolicy.BattleCommand(game, style);
                }
                else if (decision != null)
                {
                    command = GuidedAutoplayPolicy.DecisionCommand(game, style, decision);
                    if (command.Length == 0) { halted = "No enabled response to " + decision.Id; break; }
                    if (decision.Id.StartsWith("fantasy:", StringComparison.Ordinal)) chapters.Add(decision.Id);
                }
                else if (game.Turn <= 2) command = GuidedAutoplayPolicy.NextCommand(game, style, actions, moved, lastMove, previousRegion);
                else
                {
                    string preferred = style == GuidedPlaystyle.Exploratory ? "stewardship:" : style == GuidedPlaystyle.Diplomatic || style == GuidedPlaystyle.Aggressive ? "tribute:" : "supply:";
                    FantasyCommitmentInfo offer = !accepted && game.Turn >= 8 && actions < 6 && game.Player.Food >= 2 * game.Upkeep(game.Player) ?
                        game.FantasyCommitments.Where(p => p.Status == "Offered" && p.Actions.Any(a => a.Id == "accept" && a.Enabled))
                            .OrderBy(p => p.Id.StartsWith(preferred, StringComparison.Ordinal) ? 0 : 1).ThenBy(p => p.Id).FirstOrDefault() : null;
                    if (offer != null)
                    { command = "fantasy-commitment:" + offer.Id + ":accept"; accepted = true; acceptedId = offer.Id; playerAcceptance = true; }
                    else command = GuidedAutoplayPolicy.NextCommand(game, style, actions, moved, lastMove, previousRegion);
                }
                if (String.IsNullOrEmpty(command)) { halted = "Autoplay returned no command on turn " + game.Turn; break; }
                selectionClock.Stop();
                int turn = game.Turn, beforeCount = Commands(form).Count, beforeCell = game.Player.CellId;
                int beforeRegion = game.World.Cells[beforeCell].RegionId; string before = State(game);
                var clock = Stopwatch.StartNew();
                if (battle) Call(form, "RunBattleCommand", command, false); else Call(form, "RunGuidedCommand", command);
                clock.Stop(); double elapsed = clock.Elapsed.TotalMilliseconds;
                times[turn] = Time(times, turn) + elapsed + selectionClock.Elapsed.TotalMilliseconds;
                if (elapsed > slowCommandMs) { slowCommandMs = elapsed; slowCommand = command; slowCommandTurn = turn; }
                if (Commands(form).Count != beforeCount + 1 || Commands(form).Last() != command)
                { halted = "Command was not recorded: " + command; break; }
                orders++;
                if (command.StartsWith("fantasy-commitment:", StringComparison.Ordinal) && command.EndsWith(":fulfil", StringComparison.Ordinal)) deliveries++;
                log.Append("Turn ").Append(turn).Append(playerAcceptance ? " [PLAYER SCENARIO] " : " [AUTOPLAY] ").Append(command)
                    .Append(" | ").Append(Number(elapsed)).Append(" ms | pop ").Append(game.Player.Population)
                    .Append(" food ").Append(Number(game.Player.Food)).Append(" wood ").Append(Number(game.Player.Wood))
                    .Append(" salt ").Append(Number(game.Player.Salt)).Append(" influence ").Append(game.Influence)
                    .Append(game.GuidedTravelPlan == null ? "" : " walking " + game.GuidedTravelPlan.StepsRemaining)
                    .Append(" | ").Append(Get(form, "status")).AppendLine();
                if (before == State(game))
                {
                    noEffect++; consecutiveNoEffect++; log.AppendLine("AUDIT: this recorded order changed no tracked outcome.");
                    if (consecutiveNoEffect >= 3) { halted = "Three consecutive orders with no tracked effect"; break; }
                }
                else consecutiveNoEffect = 0;
                if (!battle)
                {
                    actions++;
                    if (command.StartsWith("guided-move:", StringComparison.Ordinal) || command.StartsWith("guided-journey:", StringComparison.Ordinal))
                    {
                        travelOrders++;
                        if (beforeCell != game.Player.CellId || game.GuidedTravelPlan != null) { moved = true; lastMove = game.Turn; previousRegion = beforeRegion; }
                    }
                }
                foreach (int id in game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople)) if (!contacts.ContainsKey(id)) contacts.Add(id, game.Turn);
                if (game.Player.Food < -.00001 || game.Player.Wood < -.00001 || game.Player.Salt < -.00001)
                { halted = "Negative player supplies"; break; }
            }
            if (game.Turn < 31 && !game.IsOver && halted.Length == 0) halted = "Guard exhausted before 30 completed turns";
            rows.Add(Row(game, game.Turn, Time(times, game.Turn)));
            Call(form, "WriteStory", Path.Combine(directory, name + "-turn30.clio"));
            File.WriteAllText(Path.Combine(directory, name + "-commands.log"), log.ToString(), Encoding.UTF8);
            File.WriteAllLines(Path.Combine(directory, name + "-turns.csv"), rows, Encoding.UTF8);
            KeyValuePair<int, double> slowTurn = times.OrderByDescending(p => p.Value).First();
            string known = contacts.Count == 0 ? "none" : String.Join(", ", contacts.OrderBy(p => p.Value).ThenBy(p => p.Key)
                .Select(p => game.PeopleOf(game.Bands[p.Key]) + " on turn " + p.Value));
            FantasyCommitmentInfo promise = game.FantasyCommitments.FirstOrDefault(p => p.Id == acceptedId);
            string promiseText = promise == null ? "No peaceful offer accepted during this campaign." : acceptedId + " — " + promise.Status + ". " + promise.Progress;
            string result = "## " + style + "\n\nReached turn " + game.Turn + "; " + (game.IsOver ? "defeated" : "alive") + "; population " + game.Player.Population +
                "; food " + Number(game.Player.Food) + " (" + Number(game.Player.Food / Math.Max(1, game.Upkeep(game.Player))) + " turns), wood " + Number(game.Player.Wood) +
                ", salt " + Number(game.Player.Salt) + ", influence " + game.Influence + ".\n\nContacts: " + known + ".\n\nFantasy chapters (" + chapters.Count + "): " +
                (chapters.Count == 0 ? "none" : String.Join(", ", chapters.OrderBy(s => s))) + ".\n\nBattles (" + battles.Count + "): " +
                (battles.Count == 0 ? "none" : String.Join("; ", battles)) + ".\n\nTravel: " + travelOrders + " travel orders; " + walkingTurns + " mornings began mid-walk.\n\nPromise: " + promiseText + " Accepted " + (accepted ? 1 : 0) + "; completed " +
                (promise != null && promise.Status == "Completed" ? 1 : 0) + "; expired " + (promise != null && promise.Status == "Expired" ? 1 : 0) +
                "; cancelled " + (promise != null && promise.Status == "Cancelled" ? 1 : 0) + "; delivery orders " + deliveries + ".\n\nRecorded gameplay orders: " + orders +
                "; orders with no tracked effect: " + noEffect + "; pending decision: " + (game.PendingGuidedDecision == null ? "none" : game.PendingGuidedDecision.Id) +
                "; battle open: " + game.BattleLocked + "; halt: " + (halted.Length == 0 ? "none" : halted) + ".\n\nSlowest observed turn: " + slowTurn.Key + " (" + Number(slowTurn.Value) +
                " ms selecting/executing orders). Slowest order: turn " + slowCommandTurn + " " + slowCommand + " (" + Number(slowCommandMs) + " ms).\n\n";
            Console.WriteLine(style + ": turn " + game.Turn + ", pop " + game.Player.Population + ", contacts " + contacts.Count + ", chapters " + chapters.Count + ", battles " + battles.Count +
                ", travel orders " + travelOrders + ", promise " + (promise == null ? "none" : promise.Status) + ", slowest turn " + slowTurn.Key + " = " + Number(slowTurn.Value) + " ms, halt " + (halted.Length == 0 ? "none" : halted));
            return result;
        }
    }

    private static string Row(Game game, int turn, double elapsed)
    { return String.Join(",", new[] { turn.ToString(), game.Player.Population.ToString(), Number(game.Player.Food), Number(game.Player.Food / Math.Max(1, game.Upkeep(game.Player))),
        Number(game.Player.Wood), Number(game.Player.Salt), game.Influence.ToString(), Csv(String.Join(";", game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople).Select(id => game.PeopleOf(game.Bands[id]).ToString()))),
        Csv(String.Join(";", game.FantasyCommitments.Where(p => p.Status != "Offered").Select(p => p.Id + "=" + p.Status))), Csv(game.PendingGuidedDecision == null ? "" : game.PendingGuidedDecision.Id),
        Csv(game.BattleLocked ? game.Battle.Phase.ToString() : ""), Csv(game.GuidedTravelPlan == null ? "" : game.GuidedTravelPlan.Title + " (" + game.GuidedTravelPlan.StepsRemaining + ")"), Number(elapsed) }); }
    private static string State(Game game)
    { return game.Turn + "|" + game.Player.CellId + "|" + game.Player.Population + "|" + game.Influence + "|" + Number(game.Player.Food) + "|" + Number(game.Player.Wood) + "|" + Number(game.Player.Salt) + "|" +
        (game.PendingGuidedDecision == null ? "" : game.PendingGuidedDecision.Id) + "|" + (game.BattleLocked ? game.Battle.Phase.ToString() : "") + "|" +
        (game.GuidedTravelPlan == null ? "" : game.GuidedTravelPlan.DestinationCellId + "/" + game.GuidedTravelPlan.StepsRemaining) + "|" +
        String.Join(";", game.FantasyCommitments.Select(p => p.Id + p.Status + p.Progress)) + "|" + game.Chronicle.LastOrDefault(); }
    private static double Time(Dictionary<int, double> times, int turn) { double time; return times.TryGetValue(turn, out time) ? time : 0; }
    private static string Csv(string text) { return "\"" + text.Replace("\"", "\"\"") + "\""; }
    private static string Number(double value) { return value.ToString("0.###", Invariant); }
    private static Game GameOf(GameForm form) { return (Game)Get(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Get(form, "commands"); }
    private static object Get(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static object Call(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
}

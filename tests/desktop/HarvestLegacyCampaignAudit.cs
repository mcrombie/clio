using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Clio.Desktop;
using Clio.Simulation;

// Branches from genuine replayable checkpoints. The new rules opt-in is
// declared at founding; no world/resource/contact state is manufactured.
internal static class HarvestLegacyCampaignAudit
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static string output, project, preferences;
    private static int failures;
    private static string unavailableReason;
    private sealed class Result
    {
        internal string Context, Branch, Failure = "", Reason = "";
        internal bool Enabled, Replay;
        internal int StartTurn, Turn, Population, Commands, OptionalOrders, Gather, Collect, Moves, InfluenceSpent, Hunger, Harvests, Sowings;
        internal double Food, LocalFood, Wood, LocalWood, Influence, InitialFoodCost, InitialWoodCost, SeedFood, Spoiled, Overflow, Capacity, CapacityAdded;
        internal string Lessons = "", Relations = "", ImmediateRelations = "";
        internal double RecipientFoodGain;
    }
    private sealed class Crop
    {
        internal int Id, Region, Until, Ready, Harvests;
        internal double Food, Capacity, Harvest, Seed;
        internal bool Growing;
    }
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args[0] == "--legacy-snapshot") return LegacySnapshot(args[1], args[2]);
            output = Path.GetFullPath(args[0]); project = Path.GetFullPath(args[1]); Directory.CreateDirectory(output);
            preferences = Path.Combine(output, "advisers.txt"); File.WriteAllText(preferences, "none");
            File.WriteAllText(Path.Combine(output, "voice-muted.txt"), "true");
            var results = new List<Result>();
            string[,] cases = {
                { "73421-resident", "artifacts/agriculture-campaign-audit-first/73421-resident-mixed-turn40.clio" },
                { "713-returned", "artifacts/agriculture-campaign-audit-first-713/713-return-mixed-turn40.clio" }
            };
            for (int i = 0; i < cases.GetLength(0); i++)
            {
                string checkpoint = Checkpoint(cases[i, 0], Path.Combine(project, cases[i, 1]));
                foreach (string branch in new[] { "defer", "teach", "store", "share" })
                    results.Add(checkpoint == null ? new Result { Context = cases[i, 0], Branch = branch, Reason = unavailableReason } : Branch(cases[i, 0], checkpoint, branch));
                Summary(results);
            }
            Summary(results); Console.WriteLine("Harvest legacy audit: " + output); return failures == 0 ? 0 : 1;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static string Checkpoint(string context, string source)
    {
        string[] original = File.ReadAllLines(source); int split = Array.IndexOf(original, "");
        if (split < 0) throw new Exception("Expected a named story header.");
        string[] commands = original.Skip(split + 1).ToArray();
        int ordinary = Array.FindIndex(commands, c => !c.StartsWith("enable-", StringComparison.Ordinal));
        var founding = original.Take(split + 1).Concat(commands.Take(ordinary)).ToList();
        Type header = typeof(GameForm).Assembly.GetType("Clio.Desktop.StoryHeader");
        founding[0] = (string)header.GetField("CurrentVersion", BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();
        founding.Add("enable-guided-harvest-legacy");
        string initial = Path.Combine(output, context + "-founding.clio"); File.WriteAllLines(initial, founding, Encoding.UTF8);
        string checkpoint = Path.Combine(output, context + "-checkpoint.clio");
        var trace = new StringBuilder("New rules declared at founding; original recorded orders replayed through desktop handlers.\n");
        using (GameForm form = NewForm())
        {
            Call(form, "ReadStory", initial); Game game = GameOf(form);
            if (!game.GuidedHarvestLegacyEnabled || game.Turn != 1) throw new Exception("Founding opt-in was not applied.");
            foreach (string command in commands.Skip(ordinary))
            {
                Run(form, command); trace.AppendLine("Turn " + game.Turn + " after " + command + " | " + Pending(game));
                if (game.GuidedHarvestLegacyAvailable && !game.BattleLocked && game.PendingGuidedDecision == null && HasEnabledInvestment(game))
                {
                    Call(form, "WriteStory", checkpoint);
                    string state = State(game); Call(form, "ReadStory", checkpoint);
                    if (state != State(GameOf(form))) throw new Exception("Checkpoint replay mismatch.");
                    File.WriteAllText(Path.Combine(output, context + "-checkpoint-trace.txt"), trace.ToString(), Encoding.UTF8);
                    Run(form, "guided-harvest-open"); game = GameOf(form);
                    GuidedDecision offer = game.PendingGuidedDecision;
                    if (offer == null || !offer.Id.StartsWith("harvest-legacy:", StringComparison.Ordinal)) throw new Exception("Eligible report could not open.");
                    var notes = new StringBuilder("First eligible checkpoint: turn " + game.Turn + "\n" + State(game) + "\n\n");
                    foreach (GuidedDecisionOption option in offer.Options) notes.AppendLine(option.Id + " / enabled=" + option.Enabled + " / " + option.Effect);
                    notes.AppendLine("\nActual known contacts at checkpoint:");
                    foreach (int id in game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople))
                    {
                        FantasyRelationInfo relation = game.FantasyRelationship(game.Player.Id, id);
                        notes.AppendLine(game.PeopleOf(game.Bands[id]) + " / population=" + game.Bands[id].Population + " / meeting distance=" +
                            game.GuidedBandsWithinMeetingDistance(game.Player.Id, id) + " / at war=" + (relation != null && relation.AtWar) +
                            " / recipient food room=" + N(game.GuidedStorageForecast(id, 10000, 0, 0).Food));
                    }
                    File.WriteAllText(Path.Combine(output, context + "-options.txt"), notes.ToString(), Encoding.UTF8);
                    Console.WriteLine(context + " checkpoint T" + game.Turn + "; " + String.Join(", ", offer.Options.Select(o => o.Id + "=" + o.Enabled)));
                    return checkpoint;
                }
            }
            unavailableReason = "No eligible nonblocking report by turn " + game.Turn + ". " + game.GuidedHarvestLegacySummary +
                " Last recorded ordinary decision turn: " + Get(game, "agricultureLastDecisionTurn") + ". " + String.Join(" ", game.GuidedHarvestLegacyNews);
            trace.AppendLine(unavailableReason);
            File.WriteAllText(Path.Combine(output, context + "-checkpoint-trace.txt"), trace.ToString(), Encoding.UTF8);
            Call(form, "WriteStory", Path.Combine(output, context + "-no-eligible-report.clio"));
            Console.WriteLine(context + ": " + unavailableReason);
        }
        return null;
    }
    private static Result Branch(string context, string checkpoint, string branch)
    {
        var result = new Result { Context = context, Branch = branch };
        using (GameForm form = NewForm())
        {
            Call(form, "ReadStory", checkpoint); Game game = GameOf(form); result.StartTurn = game.Turn;
            double food = TotalFood(game), wood = TotalWood(game), capacity = game.GuidedAgricultureSites.Sum(s => s.FoodCapacity);
            double recipientFood = KnownOtherFood(game); string relationsBefore = Relations(game);
            int influence = game.Influence; var log = new StringBuilder();
            if (branch != "defer")
            {
                Run(form, "guided-harvest-open"); result.OptionalOrders++;
                GuidedDecision decision = game.PendingGuidedDecision;
                GuidedDecisionOption option = decision.Options.Single(o => o.Id == branch);
                if (!option.Enabled)
                {
                    result.Reason = option.Effect; Console.WriteLine(context + "/" + branch + ": unavailable naturally"); return result;
                }
                Run(form, "guided-choice:" + decision.Id + ":" + branch); result.OptionalOrders++;
                log.AppendLine("PLAYER CHOICE: " + Get(form, "status"));
                if (!game.GuidedHarvestLegacyResolved) throw new Exception("Enabled branch did not resolve.");
            }
            result.Enabled = true; result.InitialFoodCost = food - TotalFood(game); result.InitialWoodCost = wood - TotalWood(game);
            result.CapacityAdded = game.GuidedAgricultureSites.Sum(s => s.FoodCapacity) - capacity;
            result.RecipientFoodGain = KnownOtherFood(game) - recipientFood;
            result.ImmediateRelations = relationsBefore + " -> " + Relations(game);
            if (branch == "share" && Math.Abs(result.InitialFoodCost - result.RecipientFoodGain) > .01)
                throw new Exception("The actual shared food was not conserved between the household/site and known recipient.");
            result.InfluenceSpent = Math.Max(0, influence - game.Influence);
            int currentTurn = game.Turn, actions = 0;
            for (int step = 0; step < 24 && !game.IsOver; step++)
            {
                // Sixteen ordinary follow-up commands; any already pending
                // outcome at that boundary is resolved without another end.
                if (result.Commands >= 16 && !game.BattleLocked && game.PendingGuidedDecision == null) break;
                if (currentTurn != game.Turn) { currentTurn = game.Turn; actions = 0; }
                GuidedDecision decision = game.PendingGuidedDecision;
                string command;
                if (game.BattleLocked) command = game.Battle.Phase == BattlePhase.Finished ? "battle-close" : "battle-auto";
                else if (decision != null)
                {
                    GuidedDecisionOption selected = GuidedAutoplayPolicy.ChooseDecision(game, GuidedPlaystyle.Defensive, decision);
                    if (selected == null) throw new Exception("No enabled ordinary response to " + decision.Id);
                    command = "guided-choice:" + decision.Id + ":" + selected.Id;
                }
                else command = GuidedAutoplayPolicy.NextCommand(game, GuidedPlaystyle.Defensive, actions, true, game.Turn, -1);
                if (String.IsNullOrEmpty(command)) throw new Exception("No continuation command.");
                int turn = game.Turn, beforeInfluence = game.Influence, cell = game.Player.CellId;
                double carried = game.Player.Food; Dictionary<int, Crop> crops = Crops(game);
                Run(form, command); result.Commands++; actions++;
                result.InfluenceSpent += Math.Max(0, beforeInfluence - game.Influence);
                if (command == "guided-gather") result.Gather++;
                if (command.StartsWith("guided-agriculture:collect:", StringComparison.Ordinal)) result.Collect++;
                if (cell != game.Player.CellId) result.Moves++;
                if (command == "end")
                {
                    EconomyForecast economy = game.Encounters.LastPlayerEconomy;
                    if (economy != null) result.Hunger += economy.HungerLosses;
                    CountCrops(result, crops, Crops(game), game, carried);
                }
                log.AppendLine("Turn " + turn + " " + command + " | " + N(game.Player.Food) + " carried food / " + N(game.GuidedAgricultureSites.Sum(s => s.FoodStored)) +
                    " local / " + N(game.Player.Wood) + " carried wood / " + game.Influence + " influence | " + Get(form, "status"));
            }
            result.Turn = game.Turn; result.Population = game.Player.Population; result.Food = game.Player.Food; result.Wood = game.Player.Wood; result.Influence = game.Influence;
            result.LocalFood = game.GuidedAgricultureSites.Sum(s => s.FoodStored); result.LocalWood = game.GuidedAgricultureSites.Sum(s => s.WoodStored);
            result.Capacity = game.GuidedAgricultureSites.Sum(s => s.FoodCapacity); result.Lessons = String.Join(";", game.GuidedHarvestGrowingLessons);
            result.Relations = Relations(game);
            if (game.IsOver || game.PendingGuidedDecision != null || game.BattleLocked) result.Failure = "Defeat or unresolved outcome at bounded continuation end";
            string name = context + "-" + branch; string save = Path.Combine(output, name + ".clio"); Call(form, "WriteStory", save);
            string state = State(game), commands = String.Join("\n", Commands(form)); Call(form, "ReadStory", save);
            result.Replay = state == State(GameOf(form)) && commands == String.Join("\n", Commands(form));
            if (!result.Replay) result.Failure = "Final replay differs";
            File.WriteAllText(Path.Combine(output, name + "-commands.txt"), log.ToString(), Encoding.UTF8);
            if (result.Failure.Length > 0) failures++;
            Console.WriteLine(context + "/" + branch + ": T" + result.StartTurn + "->" + result.Turn + ", gather " + result.Gather + ", seed " + N(result.SeedFood) +
                ", total food " + N(result.Food + result.LocalFood) + ", local lost " + N(result.Spoiled + result.Overflow) + ", replay " + result.Replay);
        }
        return result;
    }
    private static void CountCrops(Result result, Dictionary<int, Crop> before, Dictionary<int, Crop> after, Game game, double carried)
    {
        foreach (Crop crop in after.Values)
        {
            Crop old = before[crop.Id]; double local = old.Food;
            if (old.Region == game.World.Cells[game.Player.CellId].RegionId && game.Encounters.LastPlayerEconomy != null)
                local -= Math.Max(0, game.Encounters.LastPlayerEconomy.StartingFood - carried);
            if (local > 0 && game.Turn > old.Until)
            { double kept = Math.Round(local * .8, 1); if (kept < .1) kept = 0; result.Spoiled += local - kept; local = kept; }
            if (crop.Harvests > old.Harvests)
            { double kept = Math.Min(crop.Harvest, Math.Max(0, crop.Capacity - local)); result.Overflow += crop.Harvest - kept; local += kept; result.Harvests += crop.Harvests - old.Harvests; }
            if (crop.Growing && crop.Ready != old.Ready)
            { result.Sowings++; result.SeedFood += crop.Seed; local -= Math.Min(local, crop.Seed); }
            if (Math.Abs(local - crop.Food) > .01) throw new Exception("Local crop mass mismatch: " + N(local) + " vs " + N(crop.Food));
        }
    }
    private static Dictionary<int, Crop> Crops(Game game)
    {
        var result = new Dictionary<int, Crop>();
        foreach (object site in (IEnumerable)Get(game, "agricultureSites"))
        {
            var crop = new Crop { Id = (int)Get(site, "Id"), Region = (int)Get(site, "Region"), Until = (int)Get(site, "ReturnUntil"), Ready = (int)Get(site, "ReadyTurn"),
                Harvests = (int)Get(site, "Harvests"), Food = (double)Get(site, "Food"), Capacity = (double)Get(site, "Capacity"), Harvest = (double)Get(site, "LastHarvest"),
                Seed = (double)Get(site, "SeedCost"), Growing = (bool)Get(site, "Growing") }; result.Add(crop.Id, crop);
        }
        return result;
    }
    private static void Summary(List<Result> results)
    {
        var rows = new List<string> { "context,branch,available,start_turn,end_turn,population,ordinary_commands,optional_orders,gather,collect,moves,influence_spent,initial_food_cost,initial_wood_cost,recipient_food_gain,immediate_relations,food,local_food,wood,local_wood,influence,harvests,future_sowings,future_seed_food,local_spoiled,harvest_overflow,local_capacity,capacity_added,hunger_losses,lessons,relations,replay,reason,failure" };
        var md = new StringBuilder("# Harvest legacy: short actual campaign branches\n\nTwo existing recorded mixed-plot paths are replayed as new learning-50 stories with the explicit harvest-legacy rules flag declared at founding. No world, resource, or contact state is overridden. Each checkpoint is the first available report with ordinary decisions/battles settled. One path previously remained resident; the other made and completed its real return trip. Following the checkpoint, both remain with their site under the same Steward resource/event policy for sixteen ordinary commands; only already pending outcomes may add a short cleanup. This compares the choices under the same intent, not an optimized policy for each branch.\n\nDeferral leaves the optional report unopened and requires zero extra orders. Other branches add exactly open + choose. A disabled share is reported, not manufactured. Every enabled branch checks local-food accounting and final saved-story measured-state replay. Commands and exact initial option text are retained alongside this report.\n\n| Context / turn | Choice | Follow-up gathers | Influence spent | Initial food / wood cost | Future sowings / seed | Final carried + local food | Local loss | Added local capacity |\n|---|---|---:|---:|---:|---:|---:|---:|---:|\n");
        foreach (Result r in results)
        {
            rows.Add(String.Join(",", new[] { r.Context, r.Branch, r.Enabled.ToString(), r.StartTurn.ToString(), r.Turn.ToString(), r.Population.ToString(), r.Commands.ToString(), r.OptionalOrders.ToString(),
                r.Gather.ToString(), r.Collect.ToString(), r.Moves.ToString(), r.InfluenceSpent.ToString(), N(r.InitialFoodCost), N(r.InitialWoodCost), N(r.RecipientFoodGain), Csv(r.ImmediateRelations), N(r.Food), N(r.LocalFood), N(r.Wood), N(r.LocalWood), N(r.Influence),
                r.Harvests.ToString(), r.Sowings.ToString(), N(r.SeedFood), N(r.Spoiled), N(r.Overflow), N(r.Capacity), N(r.CapacityAdded), r.Hunger.ToString(), Csv(r.Lessons), Csv(r.Relations), r.Replay.ToString(), Csv(r.Reason), Csv(r.Failure) }));
            if (!r.Enabled) { md.AppendLine("| " + r.Context + " / " + r.StartTurn + " | " + r.Branch + " unavailable | — | — | — | — | — | — | — |"); continue; }
            md.AppendLine("| " + r.Context + " / " + r.StartTurn + "→" + r.Turn + " | " + r.Branch + " | " + r.Gather + " | " + r.InfluenceSpent + " | " + N(r.InitialFoodCost) + " / " + N(r.InitialWoodCost) +
                " | " + r.Sowings + " / " + N(r.SeedFood) + " | " + N(r.Food + r.LocalFood) + " | " + N(r.Spoiled + r.Overflow) + " | " + N(r.CapacityAdded) + " |");
        }
        foreach (Result r in results.Where(r => !r.Enabled)) md.AppendLine("\n" + r.Context + " / " + r.Branch + ": " + r.Reason);
        md.AppendLine("\nThis short horizon can reveal an immediate cost or wasted order without proving lifetime utility. Teaching affects future sowings in the remembered habitat, and may need several cycles to repay its meal; storage helps only if its original capacity would bind. The follow-up command limit can produce different final turns, so compare elapsed turns and costs alongside endpoint reserves. Declining is valid and adds no recurring prompt or paid order. The two opening files list actual known-neighbor distance, war status and carrying room to explain any unavailable sharing branch. Synthetic reciprocity fixtures elsewhere must not be presented as outcomes of these real campaigns.");
        File.WriteAllLines(Path.Combine(output, "summary.csv"), rows, Encoding.UTF8); File.WriteAllText(Path.Combine(output, "summary.md"), md.ToString(), Encoding.UTF8);
    }
    private static void Run(GameForm form, string command)
    {
        Game game = GameOf(form); int count = Commands(form).Count; string before = State(game);
        if (command.StartsWith("battle-", StringComparison.Ordinal)) Call(form, "RunBattleCommand", command, false); else Call(form, "RunGuidedCommand", command);
        if (Commands(form).Count != count + 1 || Commands(form).Last() != command) throw new Exception("Command not recorded: " + command);
        if (before == State(game)) throw new Exception("Recorded command has no measured effect: " + command);
    }
    private static string Relations(Game game)
    { return String.Join(";", game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople).Select(id => { FantasyRelationInfo r = game.FantasyRelationship(game.Player.Id, id); return game.PeopleOf(game.Bands[id]) + ":" + r.Score + ":" + r.AtWar; })); }
    private static bool HasEnabledInvestment(Game game)
    {
        // Quote construction is a pure read. Do not record an unsuccessful
        // opening merely to search for a legitimately affordable checkpoint.
        string before = State(game); object quote = Call(game, "CreateGuidedHarvestLegacyQuote");
        GuidedDecisionOption[] options = (GuidedDecisionOption[])Call(game, "GuidedHarvestLegacyOptions", quote);
        if (before != State(game)) throw new Exception("Reading proposed investments mutated the campaign.");
        return options.Any(o => o.Enabled);
    }
    private static int LegacySnapshot(string story, string destination)
    {
        // This method deliberately references only the V22 API. The same
        // harness executable can run next to either build in separate processes.
        output = Path.GetDirectoryName(destination); Directory.CreateDirectory(output);
        preferences = Path.Combine(output, "advisers.txt"); File.WriteAllText(preferences, "none");
        File.WriteAllText(Path.Combine(output, "voice-muted.txt"), "true");
        using (GameForm form = NewForm())
        {
            Call(form, "ReadStory", story); Game game = GameOf(form);
            PropertyInfo flag = typeof(Game).GetProperty("GuidedHarvestLegacyEnabled");
            bool enabled = flag != null && (bool)flag.GetValue(game, null);
            if (enabled) throw new Exception("Loading the unchanged V22 story enabled a new ruleset.");
            var snapshot = new StringBuilder("harvest-legacy=false\nturn=" + game.Turn + "\ninfluence=" + game.Influence + "\n");
            foreach (Band band in game.Bands.OrderBy(b => b.Id))
                snapshot.AppendLine("band=" + band.Id + "," + band.CellId + "," + band.Population + "," + Exact(band.Food) + "," + Exact(band.Wood) + "," + Exact(band.Salt));
            foreach (AgricultureSiteInfo site in game.GuidedAgricultureSites.OrderBy(s => s.Id))
                snapshot.AppendLine("site=" + site.Id + "," + site.RegionId + "," + site.CellId + "," + site.Practice + "," + site.ReadyTurn + "," + site.ReturnUntilTurn + "," +
                    site.SownPopulation + "," + site.CompletedHarvests + "," + site.Running + "," + site.Growing + "," + Exact(site.FoodStored) + "," + Exact(site.WoodStored) + "," +
                    Exact(site.FoodCapacity) + "," + Exact(site.WoodCapacity) + "," + Exact(site.CycleFoodCost) + "," + Exact(site.CycleWoodCost) + "," + Exact(site.ExpectedHarvest));
            snapshot.AppendLine("commands:"); foreach (string command in Commands(form)) snapshot.AppendLine(command);
            File.WriteAllText(destination, snapshot.ToString(), Encoding.UTF8);
            Console.WriteLine("Unchanged V22 snapshot: turn " + game.Turn + ", pop " + game.Player.Population + ", new flag false.");
        }
        return 0;
    }
    private static string State(Game game)
    {
        return game.Turn + "|" + game.Player.Population + "|" + game.Player.CellId + "|" + game.Influence + "|" + N(game.Player.Food) + "|" + N(game.Player.Wood) + "|" + N(game.Player.Salt) + "|" + Pending(game) + "|" +
            game.GuidedHarvestLegacyAvailable + "|" + game.GuidedHarvestLegacyOpen + "|" + game.GuidedHarvestLegacyResolved + "|" + String.Join(";", game.GuidedHarvestGrowingLessons) + "|" +
            String.Join(";", game.GuidedAgricultureSites.Select(s => s.Id + ":" + s.ReadyTurn + ":" + s.ReturnUntilTurn + ":" + s.CompletedHarvests + ":" + N(s.FoodStored) + ":" + N(s.WoodStored) + ":" + N(s.FoodCapacity))) + "|" +
            Relations(game) + "|" + String.Join(";", game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople).Select(id => id + ":" + game.Bands[id].Population + ":" + N(game.Bands[id].Food))) +
            "|" + String.Join(";", game.GuidedHarvestLegacyNews) + "|" + game.Chronicle.LastOrDefault();
    }
    private static string Pending(Game game) { return game.BattleLocked ? "battle:" + game.Battle.Phase : game.PendingGuidedDecision == null ? "" : game.PendingGuidedDecision.Id; }
    private static double TotalFood(Game game) { return game.Player.Food + game.GuidedAgricultureSites.Sum(s => s.FoodStored); }
    private static double TotalWood(Game game) { return game.Player.Wood + game.GuidedAgricultureSites.Sum(s => s.WoodStored); }
    private static double KnownOtherFood(Game game) { return game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople).Sum(id => game.Bands[id].Food); }
    private static string N(double value) { return value.ToString("0.###", CultureInfo.InvariantCulture); }
    private static string Exact(double value) { return value.ToString("R", CultureInfo.InvariantCulture); }
    private static string Csv(string value) { return "\"" + value.Replace("\"", "\"\"") + "\""; }
    private static GameForm NewForm()
    { var form = (GameForm)typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences }); Call(form, "ResetGuidedPresentation"); return form; }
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

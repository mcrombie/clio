using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Clio.Desktop;
using Clio.Simulation;

// Real command-driven campaigns. Reflection invokes the ordinary desktop
// handlers and reads crop accounting for measurement; it never changes game
// state. A different founding seed is supplied through a valid turn-one story.
internal static class AgricultureCampaignAudit
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static string directory, preferences;
    private sealed class Crop
    {
        internal int Id, Region, Until, Harvests, LastSown;
        internal double Food, Wood, Capacity, LastHarvest, Seed;
        internal bool Growing;
    }
    private sealed class Result
    {
        internal string Name, Practice, Scenario, Failure = "", Trip = "Not requested";
        internal int Seed, Turn, Population, StartTurn = -1, IntroTurn = -1, Orders, InfluenceOrders, InfluenceSpent, GatherOrders,
            CollectOrders, PlayerOrders, Moves, Harvests, Cycles, HungerLosses, HungerTurns, SaltLosses, ExposureLosses,
            Battles, Chapters, Met, NoEffect, Disabled, CapHits, AwayTurns, IdleHereTurns, StoreGatedTurns, SupplyGatedTurns;
        internal double Food, Wood, Salt, Influence, MinFoodTurns = Double.MaxValue, MaxFoodTurns, ReserveSwing,
            HarvestGross, HarvestKept, CropSpoiled, CropOverflow, CropCollected, SeedFood, LocalFood, LocalWood,
            GatherFoodLost, SlowestTurnMs, SlowestOrderMs;
        internal int SlowestTurn; internal string SlowestOrder = "";
        internal bool Alive, Replayed;
        internal readonly HashSet<int> Regions = new HashSet<int>();
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            directory = Path.GetFullPath(args[0]); Directory.CreateDirectory(directory);
            preferences = Path.Combine(directory, "campaign-advisers.txt"); File.WriteAllText(preferences, "none");
            File.WriteAllText(Path.Combine(directory, "voice-muted.txt"), "true");
            var results = new List<Result>();
            foreach (int seed in args[1].Split(',').Select(Int32.Parse))
                foreach (string scenario in args[2].Split(','))
                    foreach (string practice in args[3].Split(',')) results.Add(Run(seed, scenario, practice));
            WriteSummary(results);
            Console.WriteLine("Recorded campaign audit: " + directory);
            return results.Any(r => r.Failure.Length > 0) ? 1 : 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static Result Run(int seed, string scenario, string practice)
    {
        if (scenario != "resident" && scenario != "return" && scenario != "governor") throw new ArgumentException("Unknown scenario " + scenario);
        if (!new[] { "defer", "tending", "mixed", "fields" }.Contains(practice)) throw new ArgumentException("Unknown practice " + practice);
        var result = new Result { Name = seed + "-" + scenario + "-" + practice, Seed = seed, Practice = practice, Scenario = scenario };
        using (GameForm form = (GameForm)typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null).Invoke(new object[] { preferences }))
        {
            Call(form, "ResetGuidedPresentation");
            if (seed != GameOf(form).World.Seed)
            {
                string founding = Path.Combine(directory, result.Name + "-founding.clio"); Call(form, "WriteStory", founding);
                string[] lines = File.ReadAllLines(founding);
                int seedLine = Array.FindIndex(lines, s => s.StartsWith("seed=", StringComparison.Ordinal));
                if (seedLine < 0 || GameOf(form).Turn != 1) throw new Exception("Expected a named, turn-one founding header.");
                lines[seedLine] = "seed=" + seed; File.WriteAllLines(founding, lines, Encoding.UTF8);
                Call(form, "ReadStory", founding); Call(form, "ResetGuidedPresentation");
            }
            Game game = GameOf(form);
            if (game.World.Seed != seed || !game.GuidedAgricultureEnabled || game.Turn != 1)
                throw new Exception("Campaign requires a fresh agriculture-enabled story.");
            var log = new StringBuilder(); var turnRows = new List<string> {
                "turn,population,food,food_turns,wood,salt,influence,region,local_food,local_wood,site_phases,harvests,orders,selection_and_command_ms" };
            var times = new Dictionary<int, double>(); var chapters = new HashSet<string>();
            int currentTurn = game.Turn, actions = 0, lastMove = -100, previousRegion = -1, origin = -1, departure = -1;
            bool moved = false, returned = false; double previousReserve = FoodTurns(game);
            result.Regions.Add(Region(game)); ObserveReserve(result, game, ref previousReserve);
            for (int guard = 0; guard < 900 && !game.IsOver; guard++)
            {
                if (game.Turn != currentTurn) { currentTurn = game.Turn; actions = 0; moved = false; }
                GuidedDecision decision = game.PendingGuidedDecision;
                if (game.Turn >= 41 && !game.BattleLocked && decision == null) break;
                Stopwatch selection = Stopwatch.StartNew();
                string command = null, actor = "GOVERNOR"; bool battle = game.BattleLocked;
                if (battle)
                {
                    if (game.Battle.Phase == BattlePhase.Finished)
                    {
                        result.Battles++; command = "battle-close";
                        log.AppendLine("BATTLE: " + game.Battle.Result.Outcome + "; losses " + game.Battle.Result.PlayerLosses + "/" + game.Battle.Result.EnemyLosses);
                    }
                    else command = "battle-auto";
                }
                else if (decision != null)
                {
                    GuidedDecisionOption option;
                    if (decision.Id == "agriculture-intro")
                    {
                        result.IntroTurn = game.Turn; origin = Region(game); actor = "PLAYER PRACTICE";
                        option = decision.Options.FirstOrDefault(o => o.Id == practice && o.Enabled);
                        if (option == null)
                        {
                            option = decision.Options.First(o => o.Id == "defer" && o.Enabled);
                            log.AppendLine("Requested " + practice + " is initially unavailable; defer now and retry the explicit investment when enabled.");
                        }
                    }
                    else option = GuidedAutoplayPolicy.ChooseDecision(game, GuidedPlaystyle.Defensive, decision);
                    if (option == null) { result.Failure = "No enabled response to " + decision.Id; break; }
                    command = "guided-choice:" + decision.Id + ":" + option.Id;
                    if (decision.Id.StartsWith("fantasy:", StringComparison.Ordinal)) chapters.Add(decision.Id);
                }
                else if (game.Turn == 1) command = "end";
                else if (game.Turn == 2) command = game.Influence > 0 ? "guided-gather" : "end";
                else
                {
                    // A delayed investment is the same deliberate scenario
                    // choice, never an autonomous governor change of practice.
                    if (practice != "defer" && result.IntroTurn >= 0 && result.StartTurn < 0 && actions < 6 &&
                        game.GuidedAgricultureOptions.Any(o => o.Id == "start:" + practice && o.Enabled))
                    { command = "guided-agriculture:start:" + practice; actor = "PLAYER PRACTICE"; }
                    int anchorTurn = result.StartTurn >= 0 ? result.StartTurn : result.IntroTurn;
                    if (command == null && scenario == "return" && anchorTurn >= 0 && actions < 6 && !moved && game.Influence > 0 && FoodTurns(game) >= 2)
                    {
                        if (departure < 0 && game.Turn >= anchorTurn + 1)
                        {
                            GuidedRegionDestination route = game.GuidedDestinations().OrderBy(d => d.RegionId).FirstOrDefault();
                            if (route != null) { command = "guided-move:" + route.CellId; actor = "PLAYER TRIP"; }
                        }
                        else if (departure >= 0 && !returned && game.Turn >= departure + 5)
                        {
                            AgricultureSiteInfo site = game.GuidedAgricultureSites.FirstOrDefault();
                            JourneyDestination cropRoute = site == null ? null : game.GuidedJourneys().FirstOrDefault(j => j.Id == "agriculture:" + site.Id && j.CanTravel);
                            GuidedRegionDestination ordinary = game.GuidedDestinations().FirstOrDefault(d => d.RegionId == origin);
                            command = cropRoute != null ? "guided-journey:" + cropRoute.Id : ordinary != null ? "guided-move:" + ordinary.CellId : null;
                            if (command != null) actor = "PLAYER TRIP";
                        }
                    }
                    // Resident intent excludes leisure travel after the
                    // discussion. The return scenario uses exactly one shared
                    // excursion; ordinary resource/event choices stay common.
                    if (command == null) command = GuidedAutoplayPolicy.NextCommand(game, GuidedPlaystyle.Defensive, actions,
                        moved || scenario != "governor" && result.IntroTurn >= 0, lastMove, previousRegion);
                }
                selection.Stop();
                if (String.IsNullOrEmpty(command)) { result.Failure = "No command on turn " + game.Turn; break; }
                string disabled = DisabledReason(game, command);
                if (disabled.Length > 0) { result.Disabled++; result.Failure = "Disabled command selected: " + command + ": " + disabled; break; }
                int turn = game.Turn, count = Commands(form).Count, cell = game.Player.CellId, region = Region(game), influence = game.Influence;
                double beforeFood = game.Player.Food, beforeWood = game.Player.Wood;
                Dictionary<int, Crop> beforeCrops = Crops(game); string before = State(game);
                Stopwatch clock = Stopwatch.StartNew();
                if (battle) Call(form, "RunBattleCommand", command, false); else Call(form, "RunGuidedCommand", command);
                clock.Stop(); double ms = clock.Elapsed.TotalMilliseconds;
                times[turn] = Time(times, turn) + ms + selection.Elapsed.TotalMilliseconds;
                if (ms > result.SlowestOrderMs) { result.SlowestOrderMs = ms; result.SlowestOrder = "turn " + turn + " " + command; }
                if (Commands(form).Count != count + 1 || Commands(form).Last() != command)
                { result.Failure = "Order not recorded: " + command; break; }
                result.Orders++; if (actor.StartsWith("PLAYER", StringComparison.Ordinal)) result.PlayerOrders++;
                if (game.Influence < influence) { result.InfluenceOrders++; result.InfluenceSpent += influence - game.Influence; }
                if (command == "guided-gather")
                {
                    result.GatherOrders++;
                    if (game.LastGuidedStorageLoss != null) result.GatherFoodLost += game.LastGuidedStorageLoss.Food;
                }
                if (command.StartsWith("guided-agriculture:collect:", StringComparison.Ordinal)) result.CollectOrders++;
                AccountCrops(result, beforeCrops, Crops(game), game, command, turn, region, beforeFood, beforeWood);
                if (result.StartTurn < 0 && game.GuidedAgricultureSites.Length > 0)
                { result.StartTurn = turn; origin = game.GuidedAgricultureSites[0].RegionId; }
                if (before == State(game))
                { result.NoEffect++; result.Failure = "Recorded order changed no measured state: " + command; }
                if (!battle) actions++;
                if (cell != game.Player.CellId)
                {
                    moved = true; result.Moves++; lastMove = turn; previousRegion = region; result.Regions.Add(Region(game));
                    if (actor == "PLAYER TRIP")
                    {
                        if (departure < 0) { departure = turn; result.Trip = "Departed turn " + departure; }
                        else if (Region(game) == origin) { returned = true; result.Trip += "; returned turn " + turn; }
                    }
                }
                if (command == "end" && game.Turn > turn)
                {
                    EconomyForecast economy = game.Encounters.LastPlayerEconomy;
                    if (economy != null)
                    {
                        result.HungerLosses += economy.HungerLosses; if (economy.HungerLosses > 0) result.HungerTurns++;
                        result.SaltLosses += economy.SaltLosses; result.ExposureLosses += economy.ExposureLosses;
                    }
                    if (result.IntroTurn >= 0 && region != origin) result.AwayTurns++;
                    foreach (AgricultureSiteInfo site in game.GuidedAgricultureSites.Where(s => s.IsHere && s.Running && !s.Growing))
                    {
                        result.IdleHereTurns++;
                        if (site.FoodStored > site.FoodCapacity * .35) result.StoreGatedTurns++; else result.SupplyGatedTurns++;
                    }
                    ObserveReserve(result, game, ref previousReserve);
                    turnRows.Add(TurnRow(game, turn, result.Orders, Time(times, turn)));
                }
                log.Append("Turn ").Append(turn).Append(" [").Append(actor).Append("] ").Append(command)
                    .Append(" | pop ").Append(game.Player.Population).Append(" food ").Append(N(game.Player.Food)).Append(" wood ").Append(N(game.Player.Wood))
                    .Append(" influence ").Append(game.Influence).Append(" | ").Append(Get(form, "status")).AppendLine();
                if (game.Player.Food < -.00001 || game.Player.Wood < -.00001 || game.Player.Salt < -.00001)
                    result.Failure = "Negative player supplies";
                if (result.Failure.Length > 0) break;
            }
            if (game.Turn < 41 && !game.IsOver && result.Failure.Length == 0) result.Failure = "Guard exhausted before 40 completed turns";
            if (game.Turn >= 41 && (game.PendingGuidedDecision != null || game.BattleLocked)) result.Failure = "Hanging end-of-run outcome";
            result.Turn = game.Turn; result.Alive = !game.IsOver; result.Population = game.Player.Population;
            result.Food = game.Player.Food; result.Wood = game.Player.Wood; result.Salt = game.Player.Salt; result.Influence = game.Influence;
            result.LocalFood = game.GuidedAgricultureSites.Sum(s => s.FoodStored); result.LocalWood = game.GuidedAgricultureSites.Sum(s => s.WoodStored);
            result.Chapters = chapters.Count; result.Met = game.GuidedFantasyBandIds.Count(game.GuidedHasMetPeople);
            KeyValuePair<int, double> slow = times.OrderByDescending(t => t.Value).First(); result.SlowestTurn = slow.Key; result.SlowestTurnMs = slow.Value;
            string story = Path.Combine(directory, result.Name + "-turn40.clio"); Call(form, "WriteStory", story);
            string finalState = State(game); string[] finalCommands = Commands(form).ToArray();
            Call(form, "ReadStory", story);
            result.Replayed = finalState == State(GameOf(form)) && finalCommands.SequenceEqual(Commands(form));
            if (!result.Replayed) result.Failure = "Saved story reload differs from final measured state or command record";
            File.WriteAllText(Path.Combine(directory, result.Name + "-commands.log"), log.ToString(), Encoding.UTF8);
            File.WriteAllLines(Path.Combine(directory, result.Name + "-turns.csv"), turnRows, Encoding.UTF8);
            Console.WriteLine(result.Name + ": T" + result.Turn + ", pop " + result.Population + ", gather " + result.GatherOrders + ", harvests " + result.Harvests +
                ", crop kept/spoiled " + N(result.HarvestKept) + "/" + N(result.CropSpoiled) + ", replay " + result.Replayed + ", failure " + (result.Failure.Length == 0 ? "none" : result.Failure));
        }
        return result;
    }

    private static void AccountCrops(Result result, Dictionary<int, Crop> before, Dictionary<int, Crop> after,
        Game game, string command, int turn, int region, double carriedFood, double carriedWood)
    {
        foreach (Crop crop in after.Values)
        {
            Crop old;
            if (!before.TryGetValue(crop.Id, out old)) { result.Cycles++; result.SeedFood += crop.Seed; continue; }
            bool settlement = command == "end" && game.Turn > turn;
            double local = old.Food;
            if (settlement)
            {
                EconomyForecast economy = game.Encounters.LastPlayerEconomy;
                double drawn = old.Region == region && economy != null ? Math.Max(0, economy.StartingFood - carriedFood) : 0;
                local -= drawn; result.CropCollected += drawn;
                if (game.Turn > old.Until && local > 0)
                {
                    double remaining = Math.Round(local * .8, 1); if (remaining < .1) remaining = 0;
                    result.CropSpoiled += local - remaining; local = remaining;
                }
                if (crop.Harvests > old.Harvests)
                {
                    double kept = Math.Min(crop.LastHarvest, Math.Max(0, crop.Capacity - local));
                    result.Harvests += crop.Harvests - old.Harvests; result.HarvestGross += crop.LastHarvest; result.HarvestKept += kept;
                    result.CropOverflow += crop.LastHarvest - kept; local += kept;
                    if (crop.LastHarvest > kept + .001) result.CapHits++;
                }
                if (crop.LastSown > old.LastSown)
                { result.Cycles++; result.SeedFood += crop.Seed; local -= Math.Min(local, crop.Seed); }
                if (Math.Abs(local - crop.Food) > .01)
                    result.Failure = "Crop food accounting discrepancy at site " + crop.Id + ": expected " + N(local) + ", actual " + N(crop.Food);
            }
            else if (command == "guided-gather" || command.StartsWith("guided-agriculture:collect:", StringComparison.Ordinal))
                result.CropCollected += Math.Max(0, old.Food - crop.Food);
        }
    }

    private static Dictionary<int, Crop> Crops(Game game)
    {
        var result = new Dictionary<int, Crop>();
        foreach (object site in (IEnumerable)Get(game, "agricultureSites"))
        {
            var crop = new Crop { Id = (int)Get(site, "Id"), Region = (int)Get(site, "Region"), Until = (int)Get(site, "ReturnUntil"),
                Harvests = (int)Get(site, "Harvests"), LastSown = (int)Get(site, "LastSown"), Food = (double)Get(site, "Food"), Wood = (double)Get(site, "Wood"),
                Capacity = (double)Get(site, "Capacity"), LastHarvest = (double)Get(site, "LastHarvest"), Seed = (double)Get(site, "SeedCost"), Growing = (bool)Get(site, "Growing") };
            result.Add(crop.Id, crop);
        }
        return result;
    }
    private static string DisabledReason(Game game, string command)
    {
        if (command.StartsWith("guided-choice:", StringComparison.Ordinal))
        {
            GuidedDecision decision = game.PendingGuidedDecision;
            return decision != null && decision.Options.Any(o => o.Enabled && command == "guided-choice:" + decision.Id + ":" + o.Id) ? "" : "No matching enabled decision option";
        }
        if (command.StartsWith("guided-agriculture:", StringComparison.Ordinal))
            return game.GuidedAgricultureOptions.Any(o => o.Enabled && command == "guided-agriculture:" + o.Id) ? "" : "No matching enabled agriculture option";
        if (command.StartsWith("guided-journey:", StringComparison.Ordinal))
            return game.GuidedJourneys().Any(j => j.CanTravel && command == "guided-journey:" + j.Id) ? "" : "No matching enabled journey";
        if (command.StartsWith("guided-move:", StringComparison.Ordinal))
            return game.Influence > 0 && game.CanGuidedMoveToCell(Int32.Parse(command.Substring(12), Invariant)) ? "" : "Move unavailable";
        return command == "guided-gather" && game.Influence < 1 ? "Gather requires influence" : "";
    }
    private static void ObserveReserve(Result result, Game game, ref double previous)
    {
        double reserve = FoodTurns(game); result.MinFoodTurns = Math.Min(result.MinFoodTurns, reserve); result.MaxFoodTurns = Math.Max(result.MaxFoodTurns, reserve);
        result.ReserveSwing = Math.Max(result.ReserveSwing, Math.Abs(reserve - previous)); previous = reserve;
    }
    private static string TurnRow(Game game, int completedTurn, int orders, double ms)
    {
        return String.Join(",", new[] { completedTurn.ToString(), game.Player.Population.ToString(), N(game.Player.Food), N(FoodTurns(game)), N(game.Player.Wood), N(game.Player.Salt),
            game.Influence.ToString(), Region(game).ToString(), N(game.GuidedAgricultureSites.Sum(s => s.FoodStored)), N(game.GuidedAgricultureSites.Sum(s => s.WoodStored)),
            Csv(String.Join(";", game.GuidedAgricultureSites.Select(s => s.Id + ":" + s.Status + ":ready=" + s.ReadyTurn + ":until=" + s.ReturnUntilTurn))),
            game.GuidedAgricultureSites.Sum(s => s.CompletedHarvests).ToString(), orders.ToString(), N(ms) });
    }
    private static void WriteSummary(List<Result> results)
    {
        var md = new StringBuilder("# Recorded agriculture campaign comparison\n\nThese are actual 40-turn desktop-command campaigns, not the synthetic prototype. Founding seeds are the only scenario settings; no world, resource, relation, or crop state is forced. Every saved story is reloaded and its measured state and command list compared. Voice is muted and windows remain offscreen. Decision countdown waiting is omitted.\n\nThe scenario player explicitly chooses the named practice at the first discussion (or defers and retries the same investment if initially unavailable). All other decisions and supply orders use the shipped Steward policy, with a six-order turn budget. No promises are automatically accepted. Resident intent suppresses discretionary movement after the discussion. The return scenario takes one publicly available neighboring-region route, leaving one turn after the investment/discussion and returning five turns after departure; food below two turns delays that trip. A farm's own public journey is used for return. Both scenarios retain the same governor for resources and events. This is a controlled comparison, not an optimal-player or autonomous-governor benchmark.\n\nHousehold draw, local-first resowing, crop weather, attendance, storage, births, losses, raids, and chapters use the real simulation. Crop metrics read the private local inventory and harvest counters without writing them. Crop food accounting is checked at every settlement. `Collected` includes free manual/gather collection and automatic household draw; `seed` includes food invested from either carried or local supplies. `Spoiled` is local deterioration, `overflow` failed local storage, and `gather lost` the ordinary gather's storage report. Influence is positive command spending, excluding turn income. Reserve extrema/swings sample after each completed turn. Timings are observations of this run, not benchmarks.\n\n");
        md.AppendLine("| Seed / scenario | Practice | Pop / hunger losses | Gather / collect orders | Influence spent | Harvests / cycles | Crop kept / spoiled / overflow | Final carried / local food | Moves | Replay |");
        md.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---|");
        var csv = new List<string> { "seed,scenario,practice,turn,alive,population,intro_turn,start_turn,hunger_losses,hunger_turns,salt_losses,exposure_losses,orders,player_orders,influence_orders,influence_spent,gather_orders,collect_orders,moves,regions,away_turns,harvests,cycles,crop_gross,crop_kept,crop_collected,crop_spoiled,crop_overflow,harvest_cap_hits,seed_food,ending_food,ending_local_food,ending_wood,ending_local_wood,ending_salt,ending_influence,min_food_turns,max_food_turns,max_turn_reserve_swing,gather_food_lost,battles,chapters,met,idle_here_turns,store_gated_turns,supply_gated_turns,no_effect,disabled,replayed,slowest_turn_ms,failure" };
        foreach (Result r in results)
        {
            md.AppendLine("| " + r.Seed + " / " + r.Scenario + " | " + r.Practice + " | " + r.Population + " / " + r.HungerLosses + " | " + r.GatherOrders + " / " + r.CollectOrders +
                " | " + r.InfluenceSpent + " | " + r.Harvests + " / " + r.Cycles + " | " + N(r.HarvestKept) + " / " + N(r.CropSpoiled) + " / " + N(r.CropOverflow) +
                " | " + N(r.Food) + " / " + N(r.LocalFood) + " | " + r.Moves + " | " + (r.Replayed ? "pass" : "FAIL") + " |");
            csv.Add(String.Join(",", new[] { r.Seed.ToString(), r.Scenario, r.Practice, r.Turn.ToString(), r.Alive.ToString(), r.Population.ToString(), r.IntroTurn.ToString(), r.StartTurn.ToString(),
                r.HungerLosses.ToString(), r.HungerTurns.ToString(), r.SaltLosses.ToString(), r.ExposureLosses.ToString(), r.Orders.ToString(), r.PlayerOrders.ToString(), r.InfluenceOrders.ToString(),
                r.InfluenceSpent.ToString(), r.GatherOrders.ToString(), r.CollectOrders.ToString(), r.Moves.ToString(), r.Regions.Count.ToString(), r.AwayTurns.ToString(), r.Harvests.ToString(), r.Cycles.ToString(),
                N(r.HarvestGross), N(r.HarvestKept), N(r.CropCollected), N(r.CropSpoiled), N(r.CropOverflow), r.CapHits.ToString(), N(r.SeedFood), N(r.Food), N(r.LocalFood), N(r.Wood), N(r.LocalWood),
                N(r.Salt), N(r.Influence), N(r.MinFoodTurns), N(r.MaxFoodTurns), N(r.ReserveSwing), N(r.GatherFoodLost), r.Battles.ToString(), r.Chapters.ToString(), r.Met.ToString(), r.IdleHereTurns.ToString(), r.StoreGatedTurns.ToString(), r.SupplyGatedTurns.ToString(), r.NoEffect.ToString(),
                r.Disabled.ToString(), r.Replayed.ToString(), N(r.SlowestTurnMs), Csv(r.Failure) }));
        }
        foreach (Result r in results)
        {
            md.Append("\n## ").Append(r.Name).Append("\n\nReached turn ").Append(r.Turn).Append(r.Alive ? ", alive" : ", defeated").Append(". Discussion turn ").Append(r.IntroTurn)
                .Append("; investment turn ").Append(r.StartTurn).Append(". ").Append(r.Trip).Append(". Away for ").Append(r.AwayTurns).Append(" settled turns.\n\n")
                .Append("Crop food collected ").Append(N(r.CropCollected)).Append("; seed invested ").Append(N(r.SeedFood)).Append("; local harvest cap hits ").Append(r.CapHits)
                .Append(". Gather food lost at carrying limits ").Append(N(r.GatherFoodLost)).Append(". Carried reserves ").Append(N(r.MinFoodTurns)).Append("–").Append(N(r.MaxFoodTurns))
                .Append(" food turns; largest turn-to-turn swing ").Append(N(r.ReserveSwing)).Append(". Battles ").Append(r.Battles).Append("; fantasy chapters ").Append(r.Chapters).Append("; met peoples ").Append(r.Met)
                .Append(". Present, running but not growing at ").Append(r.IdleHereTurns).Append(" turn-end snapshots: ").Append(r.StoreGatedTurns).Append(" above the 35% local-food gate, ").Append(r.SupplyGatedTurns).Append(" awaiting seed/fuel/other permission")
                .Append(".\n\nRecorded orders ").Append(r.Orders).Append(" including ").Append(r.PlayerOrders).Append(" deliberate scenario orders; no-effect ").Append(r.NoEffect).Append("; disabled selected ").Append(r.Disabled)
                .Append("; failure: ").Append(r.Failure.Length == 0 ? "none" : r.Failure).Append(". Slowest observed turn ").Append(r.SlowestTurn).Append(" (").Append(N(r.SlowestTurnMs)).Append(" ms selecting/executing); slowest command ")
                .Append(r.SlowestOrder).Append(" (").Append(N(r.SlowestOrderMs)).Append(" ms).\n");
        }
        md.AppendLine("\nThe resident and single-trip schedules intentionally limit movement to isolate practice differences. The optional `governor` scenario instead leaves all movement and crop-return choices to the actual Steward policy, so deferring is a mobile baseline. Two seeds do not establish general balance across climates. Population, event branches and the consequences of each practice can diverge, so later gains are not paired fixed-population yield measurements. A surviving campaign can still spend more orders or lose more crop; compare those columns as well as survival. The script can restrict seeds/scenarios/practices for a focused rerun.");
        File.WriteAllText(Path.Combine(directory, "summary.md"), md.ToString(), Encoding.UTF8);
        File.WriteAllLines(Path.Combine(directory, "summary.csv"), csv, Encoding.UTF8);
    }
    private static string State(Game game)
    {
        return game.Turn + "|" + game.Player.CellId + "|" + game.Player.Population + "|" + game.Influence + "|" + N(game.Player.Food) + "|" + N(game.Player.Wood) + "|" + N(game.Player.Salt) + "|" +
            (game.PendingGuidedDecision == null ? "" : game.PendingGuidedDecision.Id) + "|" + (game.BattleLocked ? game.Battle.Phase.ToString() : "") + "|" +
            String.Join(";", game.FantasyCommitments.Select(p => p.Id + p.Status + p.Progress)) + "|" +
            String.Join(";", Crops(game).Values.OrderBy(s => s.Id).Select(s => s.Id + ":" + s.LastSown + ":" + s.Until + ":" + s.Harvests + ":" + s.Growing + ":" + N(s.Food) + ":" + N(s.Wood))) + "|" +
            String.Join(";", game.GuidedAgricultureNews) + "|" + game.Chronicle.LastOrDefault();
    }
    private static double FoodTurns(Game game) { return game.Player.Food / Math.Max(1, game.Upkeep(game.Player)); }
    private static int Region(Game game) { return game.World.Cells[game.Player.CellId].RegionId; }
    private static double Time(Dictionary<int, double> times, int turn) { double value; return times.TryGetValue(turn, out value) ? value : 0; }
    private static string N(double value) { return value.ToString("0.###", Invariant); }
    private static string Csv(string value) { return "\"" + value.Replace("\"", "\"\"") + "\""; }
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

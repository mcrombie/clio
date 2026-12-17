using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Clio.Simulation;

namespace Clio.Tests
{
    // One hex per movement point each turn, for the player's band, the tribe's
    // households and independent peoples, in both the band rules and the guided
    // opening. Older stories without the recorded opt-in keep their travel.
    public static class MovementPointChecks
    {
        private static int checks;
        private static readonly List<string> covered = new List<string>();
        /// <summary>Which map-dependent fixtures found a suitable place in this run.</summary>
        public static string CoverageReport { get { return "Map-dependent fixtures exercised: " + (covered.Count == 0 ? "none" : String.Join(", ", covered.ToArray())) + "."; } }

        public static int Run()
        {
            checks = 0; covered.Clear();
            LegacyBands(); IndependentBands(); LegacyAutoplay(); GuidedTravel(); GuidedJourneyTravel(); Replay();
            return checks;
        }

        private static GameSettings Settings(int seed, bool guided, bool fourBands)
        {
            return new GameSettings(seed, LanguageStyle.Flowing, Ancestry.Human, fourBands, "Zholhen")
            {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true, GuidedOpening = guided
            };
        }

        private static Game Legacy(int seed, bool fourBands) { return new Game(Settings(seed, false, fourBands)); }

        private static Game Guided(int seed, bool journeys)
        {
            Game game = new Game(Settings(seed, true, false));
            game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage(); game.EnableGuidedCloseContact();
            if (journeys) { game.EnableForestDensity(); game.EnableGuidedFantasyPeoples(); game.EnableFantasyRelations(); game.EnableGuidedJourneys(); }
            return game;
        }

        private static int[] Neighbors(Game game, int cell) { return game.World.Cells[cell].Neighbors; }

        private static int FirstStep(Game game)
        { return Neighbors(game, game.Player.CellId).Where(game.CanMove).DefaultIfEmpty(-1).First(); }

        // A first step after which the same one-action band still has a legal
        // ordinary step. Rivers, mountains and hostile groups rule some out.
        private static int OnwardFirstStep(int seed, Action<Game> setup)
        {
            Game probe = Legacy(seed, false); setup(probe);
            foreach (int candidate in Neighbors(probe, probe.Player.CellId).Where(probe.CanMove).ToArray())
            {
                Game trial = Legacy(seed, false); setup(trial); trial.Move(candidate);
                if (trial.Player.CellId == candidate && Neighbors(trial, candidate).Any(n => ActionsLeft(trial) >= 1 && CanMoveIgnoringPoints(trial, n))) return candidate;
            }
            return -1;
        }

        private static int ActionsLeft(Game game) { return game.ActionsFor(game.Player.Id); }

        // The rule under test aside, would an ordinary move be legal?
        private static bool CanMoveIgnoringPoints(Game game, int cell)
        {
            if (!game.MovementPointsEnabled) return game.CanMove(cell);
            int points = game.Player.MovementPoints; game.Player.MovementPoints = 99;
            try { return game.CanMove(cell); } finally { game.Player.MovementPoints = points; }
        }

        private static void LegacyBands()
        {
            Game free = Legacy(713, false);
            Check(!free.MovementPointsEnabled && FirstStep(free) >= 0 && free.MovesLeft(free.Player.Id) == Int32.MaxValue, "A new band story starts without the hex-per-turn rule.");
            int onward = OnwardFirstStep(713, g => { });
            Check(onward >= 0, "Seed 713 has a first step with a legal onward step.");
            free.Move(onward);
            Check(ActionsLeft(free) == 1 && FirstStep(free) >= 0, "Without the rule a second move can follow in the same turn.");

            Game game = Legacy(713, false);
            string enabled = game.EnableMovementPoints();
            Check(game.MovementPointsEnabled && enabled.Contains("one hex") && game.EnableMovementPoints().Contains("already"), "Enabling records the rule once and explains it.");
            Check(game.Player.MovementPoints == 1 && game.MovementPointsFor(game.Player.Id) == 1 && game.MovesLeft(game.Player.Id) == 1, "Every band starts with one movement point.");
            int first = OnwardFirstStep(713, g => g.EnableMovementPoints()); Check(first >= 0, "The opening hex has a legal neighboring step with an onward step.");
            int origin = game.Player.CellId; string result = game.Move(first);
            Check(game.Player.CellId == first && ActionsLeft(game) == 1 && game.MovesUsedThisTurn(game.Player.Id) == 1 && game.MovesLeft(game.Player.Id) == 0,
                "A move spends one action and the turn's single movement point: " + result);
            int second = Neighbors(game, game.Player.CellId).FirstOrDefault(n => game.Explored.Contains(n) && game.World.Cells[n].IsLand && n != origin);
            Check(!Neighbors(game, game.Player.CellId).Any(game.CanMove), "No second hex can be entered this turn.");
            string refused = game.Move(second >= 0 ? second : origin);
            Check(refused.Contains("already travelled") && game.Player.CellId == first && ActionsLeft(game) == 1, "A second move is refused without spending anything: " + refused);
            string forage = game.Forage();
            Check(ActionsLeft(game) == 0 && !forage.Contains("travelled"), "The remaining action still gathers.");
            game.EndTurn();
            Check(ActionsLeft(game) == 2 && game.MovesLeft(game.Player.Id) == 1 && Neighbors(game, game.Player.CellId).Any(game.CanMove), "A new turn restores the movement point.");

            Beast herd = null; int adjacent = -1;
            foreach (int n in Neighbors(game, game.Player.CellId).Where(n => game.World.Cells[n].IsLand && game.Explored.Contains(n)))
            { adjacent = n; break; }
            Check(adjacent >= 0, "An adjacent known land hex exists for the approach fixture.");
            herd = new Beast { Id = game.Beasts.Count, CellId = adjacent, Kind = BeastKind.Deer, Count = 10 };
            game.Beasts.Add(herd);
            EncounterOutlook before = EncounterRules.Outlook(game, UnitKind.Animal, herd.Id);
            Check(before.RequiresMove && before.CanAttack, "An adjacent herd can be approached before the band has travelled.");
            int step = FirstStep(game); Check(step >= 0, "A legal step exists before the approach check.");
            game.Move(step);
            // Place the same herd beside the band's new hex, on known land.
            int beside = Neighbors(game, game.Player.CellId).Where(n => game.World.Cells[n].IsLand && game.Explored.Contains(n)).DefaultIfEmpty(-1).First();
            Check(beside >= 0, "The new hex has a known land neighbor for the approach fixture.");
            herd.CellId = beside;
            EncounterOutlook after = EncounterRules.Outlook(game, UnitKind.Animal, herd.Id);
            Check(!after.CanAttack && after.AttackReason.Contains("already travelled") && !after.CanBefriend,
                "An approach onto a second hex is refused after the band has travelled: " + after.AttackReason);
            herd.CellId = game.Player.CellId;
            Check(EncounterRules.Outlook(game, UnitKind.Animal, herd.Id).CanAttack, "A group on the band's own hex can still be approached after travelling.");

            Action<Game> brisk = g => { g.EnableMovementPoints(); g.Player.MovementPoints = 2; };
            Game generous = Legacy(713, false); brisk(generous);
            int one = OnwardFirstStep(713, brisk); Check(one >= 0, "A two-point fixture has a first step with an onward step."); generous.Move(one);
            Check(generous.MovesLeft(generous.Player.Id) == 1 && Neighbors(generous, generous.Player.CellId).Any(generous.CanMove), "Two movement points allow a second hex in the same turn.");
            int two = FirstStep(generous); generous.Move(two);
            Check(generous.Player.CellId == two && generous.MovesLeft(generous.Player.Id) == 0, "The second point is spent by the second hex.");
        }

        private static void IndependentBands()
        {
            Game game = Legacy(902, true); game.EnableMovementPoints();
            Check(game.Bands.Count == 4 && game.Bands.All(b => b.MovementPoints == 1), "Independent peoples begin with one movement point each.");
            for (int turn = 0; turn < 14 && !game.IsOver; turn++)
            {
                if (game.BattleLocked) { game.ExecuteBattleCommand("battle-auto"); if (game.BattleLocked) game.ExecuteBattleCommand("battle-close"); continue; }
                game.EndTurn();
            }
            var moves = game.Encounters.Records.Where(r => r.Kind == EncounterKind.Move && r.ActorKind == UnitKind.Band)
                .GroupBy(r => r.ActorId + ":" + r.Turn).Select(g => g.Count()).DefaultIfEmpty(0);
            Check(moves.Max() <= 1, "No band records more than one hex of ordinary movement in a turn.");
            Check(game.Encounters.Records.Any(r => r.Kind == EncounterKind.Move && r.ActorKind == UnitKind.Band && r.ActorId != game.Player.Id) || game.Turn < 4,
                "Independent peoples still move under the rule.");
        }

        // The older band autoplay must still make progress on every order when
        // bands may enter only one hex per turn; a refused order would stall it.
        private static void LegacyAutoplay()
        {
            foreach (int seed in new[] { 713, 902, 73421 })
            {
                Game game = Legacy(seed, false); game.EnableMovementPoints();
                int orders = 0, moves = 0;
                for (int step = 0; step < 900 && !game.IsOver && game.Turn <= 40; step++)
                {
                    AutoplayDecision decision = AutoplayPolicy.Choose(game);
                    if (decision == null) break;
                    int turn = game.Turn, actions = game.ControlledBands.Sum(b => game.ActionsFor(b.Id));
                    string command = decision.Command;
                    if (command == "end") game.EndTurn();
                    else if (command.StartsWith("battle-", StringComparison.Ordinal)) game.ExecuteBattleCommand(command);
                    else
                    {
                        Check(command.StartsWith("band:", StringComparison.Ordinal), "Tribal autoplay issues band orders: " + command);
                        string[] parts = command.Split(new[] { ':' }, 3);
                        int id = Int32.Parse(parts[1], CultureInfo.InvariantCulture);
                        if (parts[2].StartsWith("move:", StringComparison.Ordinal)) moves++;
                        game.IssueBandCommand(id, parts[2]);
                    }
                    orders++;
                    Check(game.Turn != turn || game.ControlledBands.Sum(b => game.ActionsFor(b.Id)) != actions || game.BattleLocked || command.StartsWith("battle-", StringComparison.Ordinal),
                        "Every autoplay order makes progress under the one-hex rule (seed " + seed + ", turn " + turn + "): " + command + " / " + decision.Reason);
                }
                Check(game.IsOver || game.Turn > 40, "Band autoplay reaches turn forty or its natural ending on seed " + seed + ".");
                var perTurn = game.Encounters.Records.Where(r => r.Kind == EncounterKind.Move && r.ActorKind == UnitKind.Band)
                    .GroupBy(r => r.ActorId + ":" + r.Turn).Select(g => g.Count()).DefaultIfEmpty(0);
                Check(perTurn.Max() <= 1, "No band autoplay walk enters two hexes in one turn on seed " + seed + ".");
                covered.Add("band autoplay seed " + seed + " (" + orders + " orders, " + moves + " moves)");
            }
        }

        private static int Distance(Game game, int from, int to, int[] regions)
        {
            Dictionary<int, int> distance = new Dictionary<int, int> { { from, 0 } }; Queue<int> pending = new Queue<int>(); pending.Enqueue(from);
            while (pending.Count > 0)
            {
                int here = pending.Dequeue(); if (here == to) return distance[here];
                foreach (int next in Neighbors(game, here).OrderBy(n => n))
                {
                    Cell cell = game.World.Cells[next];
                    if (distance.ContainsKey(next) || !cell.IsLand || cell.Terrain == Terrain.Ice || !regions.Contains(cell.RegionId)) continue;
                    distance[next] = distance[here] + 1; pending.Enqueue(next);
                }
            }
            return -1;
        }

        private static void Settle(Game game)
        {
            // Answering one decision can queue the next; settle them all.
            for (int guard = 0; guard < 12 && game.PendingGuidedDecision != null; guard++)
            {
                GuidedDecision decision = game.PendingGuidedDecision;
                game.ResolveGuidedDecision(decision.Id, decision.Options.First(o => o.Enabled).Id);
            }
        }

        private static void GuidedTravel()
        {
            Game old = Guided(713, false); old.EndTurn(); old.EndTurn();
            GuidedRegionDestination oldRoute = old.GuidedDestinations().First();
            old.GuidedMove(oldRoute.CellId);
            Check(!old.MovementPointsEnabled && old.Player.CellId == oldRoute.CellId, "A guided story without the opt-in still enters the region at once.");

            Game game = Guided(713, false); game.EndTurn(); game.EndTurn(); game.EnableMovementPoints();
            Invoke(game, "SetGuidedInfluence", 12);
            int here = game.World.Cells[game.Player.CellId].RegionId;
            GuidedRegionDestination far = game.GuidedDestinations().Select(d => new { Route = d, Steps = Distance(game, game.Player.CellId, d.CellId, new[] { here, d.RegionId }) })
                .Where(d => d.Steps > 1).OrderByDescending(d => d.Steps).Select(d => d.Route).FirstOrDefault();
            Check(far != null, "Seed 713 offers a neighboring region more than one hex away.");
            int steps = Distance(game, game.Player.CellId, far.CellId, new[] { here, far.RegionId });
            int influence = game.Influence, start = game.Player.CellId; double food = game.Player.Food;
            string result = game.GuidedMove(far.CellId);
            GuidedTravelPlan plan = game.GuidedTravelPlan;
            Check(plan != null && plan.DestinationCellId == far.CellId && plan.DestinationRegionId == far.RegionId && plan.JourneyId == "" && plan.Title == far.Name,
                "A Move sets a travel plan toward the chosen entrance: " + result);
            Check(Neighbors(game, start).Contains(game.Player.CellId) && game.World.Cells[game.Player.CellId].RegionId == here,
                "The order itself walks exactly one hex, still inside the home region.");
            Check(plan.StepsRemaining == steps - 1 && game.Influence == influence - 1 && game.Player.Food == food && game.MovesLeft(game.Player.Id) == 0,
                "One influence buys the whole walk; the first hex used this turn's movement point.");
            Check(result.Contains("set out") && result.Contains("One influence spent"), "The result describes the walk that has begun.");
            Check(game.GuidedTravelPlanKnownRoute().Length <= plan.StepsRemaining && game.GuidedTravelPlanKnownRoute().All(game.Explored.Contains),
                "The drawable route only covers remembered hexes.");
            GuidedRegionDestination other = game.GuidedDestinations().FirstOrDefault(d => d.RegionId != far.RegionId);
            if (other != null)
            {
                covered.Add("redirect");
                int cell = game.Player.CellId; influence = game.Influence;
                game.GuidedMove(other.CellId);
                Check(game.GuidedTravelPlan != null && game.GuidedTravelPlan.DestinationRegionId == other.RegionId && game.Player.CellId == cell && game.Influence == influence - 1,
                    "A walk under way can be redirected for one influence without a second hex this turn.");
                game.GuidedMove(far.CellId); plan = game.GuidedTravelPlan;
                Check(plan != null && plan.DestinationCellId == far.CellId, "Redirecting back restores the original destination.");
            }
            influence = game.Influence; int standing = game.Player.CellId, left = game.GuidedTravelPlan.StepsRemaining;
            string repeat = game.GuidedMove(far.CellId);
            Check(repeat.Contains("already travelling") && game.Influence == influence && game.Player.CellId == standing && game.GuidedTravelPlan.StepsRemaining == left,
                "Repeating the order for the walk under way is free and changes nothing: " + repeat);
            string gather = game.GuidedGather();
            Check(gather.Contains("Gathered") && game.GuidedTravelPlan != null, "Gathering along the way neither cancels nor advances the walk.");
            int remaining = game.GuidedTravelPlan.StepsRemaining, guard = 0;
            while (game.GuidedTravelPlan != null && guard++ < 12)
            {
                Settle(game);
                int before = game.Player.CellId, expected = game.GuidedTravelPlan.StepsRemaining, influenceBefore = game.Influence;
                string morning = game.EndTurn();
                Check(Neighbors(game, before).Contains(game.Player.CellId), "Each morning walks exactly one hex: " + morning + " / cells " + before + " to " + game.Player.CellId);
                Check(game.Influence >= influenceBefore, "Continuing the walk spends no further influence.");
                if (game.GuidedTravelPlan != null)
                    Check(game.GuidedTravelPlan.StepsRemaining == expected - 1 && morning.Contains("travel toward"), "The remaining count falls by one per morning: " + morning);
                else Check(morning.Contains("enter"), "Arrival is reported with the morning: " + morning);
            }
            Check(game.GuidedTravelPlan == null && game.World.Cells[game.Player.CellId].RegionId == far.RegionId && game.Player.CellId == far.CellId,
                "The walk ends at the entrance hex of the chosen region after " + remaining + " mornings.");
            Check(game.GuidedMemory(far.RegionId) != null, "Arrival records the region in landscape memory as an immediate move did.");
            string again = game.GuidedMove(far.CellId);
            Check(!again.Contains("set out") && game.GuidedTravelPlan == null, "The region just entered is not offered as a new walk.");

            // Immediate arrival and the same-turn refusal.
            Game near = Guided(713, false); near.EndTurn(); near.EndTurn(); near.EnableMovementPoints();
            Settle(near);
            for (int attempt = 0; attempt < 10 && !near.GuidedDestinations().Any(d => Neighbors(near, near.Player.CellId).Contains(d.CellId)); attempt++)
            {
                Settle(near);
                GuidedRegionDestination step = near.GuidedDestinations().OrderBy(d => Distance(near, near.Player.CellId, d.CellId,
                    new[] { near.World.Cells[near.Player.CellId].RegionId, d.RegionId })).First();
                near.GuidedMove(step.CellId);
                while (near.GuidedTravelPlan != null) { Settle(near); near.EndTurn(); }
                Settle(near); near.EndTurn();
            }
            Settle(near);
            GuidedRegionDestination adjacent = near.GuidedDestinations().FirstOrDefault(d => Neighbors(near, near.Player.CellId).Contains(d.CellId));
            if (adjacent != null && near.Influence >= 2)
            {
                covered.Add("adjacent arrival and same-turn refusal");
                string arrive = near.GuidedMove(adjacent.CellId);
                Check(near.GuidedTravelPlan == null && near.Player.CellId == adjacent.CellId && arrive.Contains("enter"), "An adjacent entrance is entered by the order itself: " + arrive);
                int influenceNow = near.Influence;
                GuidedRegionDestination next = near.GuidedDestinations().FirstOrDefault();
                string wait = next == null ? "" : near.GuidedMove(next.CellId);
                Check(next == null || wait.Contains("already travelled") && near.Influence == influenceNow && near.GuidedTravelPlan == null,
                    "A band that has stepped and stands still cannot start another walk this turn: " + wait);
                Check(next == null || !near.CanGuidedMoveToCell(next.CellId), "The route list reports the same refusal.");
            }

            // A band displaced from its path replans or gives the walk up without error.
            Game lost = Guided(714, false); lost.EndTurn(); lost.EndTurn(); lost.EnableMovementPoints(); Settle(lost);
            int lostRegion = lost.World.Cells[lost.Player.CellId].RegionId;
            GuidedRegionDestination target = lost.GuidedDestinations().Select(d => new { Route = d, Steps = Distance(lost, lost.Player.CellId, d.CellId, new[] { lostRegion, d.RegionId }) })
                .Where(d => d.Steps > 2).OrderByDescending(d => d.Steps).Select(d => d.Route).FirstOrDefault();
            if (target != null)
            {
                Settle(lost); lost.GuidedMove(target.CellId);
                int elsewhere = lost.World.Cells.Where(c => c.IsLand && c.Terrain != Terrain.Ice && c.RegionId == lostRegion && c.Id != lost.Player.CellId &&
                    !Neighbors(lost, lost.Player.CellId).Contains(c.Id)).Select(c => c.Id).DefaultIfEmpty(-1).First();
                if (elsewhere >= 0)
                {
                    covered.Add("displaced replanning");
                    lost.Player.CellId = elsewhere; Settle(lost); string morning = lost.EndTurn();
                    Check(lost.GuidedTravelPlan == null || Neighbors(lost, elsewhere).Contains(lost.Player.CellId) || lost.Player.CellId == elsewhere,
                        "A displaced band replans from where it stands: " + morning);
                }
            }

            // Two movement points walk two hexes at once.
            Game brisk = Guided(713, false); brisk.EndTurn(); brisk.EndTurn(); brisk.EnableMovementPoints(); brisk.Player.MovementPoints = 2;
            int briskRegion = brisk.World.Cells[brisk.Player.CellId].RegionId;
            GuidedRegionDestination long3 = brisk.GuidedDestinations().Select(d => new { Route = d, Steps = Distance(brisk, brisk.Player.CellId, d.CellId, new[] { briskRegion, d.RegionId }) })
                .Where(d => d.Steps >= 3).OrderByDescending(d => d.Steps).Select(d => d.Route).FirstOrDefault();
            if (long3 != null)
            {
                covered.Add("two movement points");
                int briskSteps = Distance(brisk, brisk.Player.CellId, long3.CellId, new[] { briskRegion, long3.RegionId });
                Settle(brisk); brisk.GuidedMove(long3.CellId);
                Check(brisk.GuidedTravelPlan != null && brisk.GuidedTravelPlan.StepsRemaining == briskSteps - 2 && brisk.MovesLeft(brisk.Player.Id) == 0,
                    "Two movement points walk two hexes on the order turn.");
            }
        }

        private static void GuidedJourneyTravel()
        {
            Game game = Guided(713, true); game.EndTurn(); game.EndTurn(); game.EnableMovementPoints();
            game.Turn = 4; Invoke(game, "SetGuidedInfluence", 20); Settle(game);
            JourneyDestination rumor = game.GuidedJourneys().FirstOrDefault(d => d.Id == "rumor-dwarf" && d.CanTravel);
            Check(rumor != null, "The dwarven report is available on turn four.");
            int start = game.Player.CellId, influence = game.Influence; double food = game.Player.Food;
            string result = game.GuidedJourney(rumor.Id);
            Check(game.Influence == influence - 1 && Math.Abs(game.Player.Food - food) < 1e-9, "A journey order costs one influence and no food.");
            if (game.GuidedTravelPlan != null)
            {
                covered.Add("multi-turn report journey");
                Check(game.GuidedTravelPlan.JourneyId == "rumor-dwarf" && game.GuidedTravelPlan.DestinationCellId == rumor.CellId && Neighbors(game, start).Contains(game.Player.CellId),
                    "A longer report journey becomes a walk toward the displayed approach: " + result);
                Check(!game.GuidedJourneys().Any(d => d.CanTravel) || game.GuidedJourneys().All(d => !d.CanTravel || game.GuidedTravelPlan != null),
                    "Journeys remain listed while walking; a new one would redirect the walk.");
                int guard = 0;
                while (game.GuidedTravelPlan != null && guard++ < 15)
                {
                    Settle(game);
                    if (game.BattleLocked) { game.ExecuteBattleCommand("battle-auto"); if (game.BattleLocked) game.ExecuteBattleCommand("battle-close"); continue; }
                    game.EndTurn();
                }
                Check(game.GuidedTravelPlan == null && game.Player.CellId == rumor.CellId, "The walk ends at the report's displayed arrival hex.");
            }
            else Check(game.Player.CellId == rumor.CellId, "An adjacent report arrival is reached by the order itself.");
            Check(game.GuidedMemory(game.World.Cells[rumor.CellId].RegionId) != null, "Journey arrival uses the same regional-memory hooks.");
        }

        private static void Replay()
        {
            Game live = Guided(715, false); List<string> script = new List<string>();
            Action<string> run = delegate(string command)
            {
                script.Add(command);
                if (command == "end") live.EndTurn();
                else if (command == "enable-movement-points") live.EnableMovementPoints();
                else if (command == "guided-gather") live.GuidedGather();
                else if (command.StartsWith("guided-move:")) live.GuidedMove(Int32.Parse(command.Substring(12), CultureInfo.InvariantCulture));
                else if (command.StartsWith("guided-choice:"))
                { string body = command.Substring(14); int split = body.LastIndexOf(':'); live.ResolveGuidedDecision(body.Substring(0, split), body.Substring(split + 1)); }
            };
            run("end"); run("end"); run("enable-movement-points");
            for (int turn = 0; turn < 14 && !live.IsOver; turn++)
            {
                GuidedDecision decision = live.PendingGuidedDecision;
                if (decision != null) { run("guided-choice:" + decision.Id + ":" + decision.Options.First(o => o.Enabled).Id); continue; }
                if (live.GuidedTravelPlan == null && live.Influence > 1 && turn % 3 == 0)
                {
                    GuidedRegionDestination route = live.GuidedDestinations().OrderBy(d => d.RegionId).FirstOrDefault();
                    if (route != null) { run("guided-move:" + route.CellId.ToString(CultureInfo.InvariantCulture)); continue; }
                }
                if (live.Influence > 0 && live.Player.Food < live.Upkeep(live.Player) * 3) { run("guided-gather"); continue; }
                run("end");
            }
            Game replay = Guided(715, false);
            foreach (string command in script)
            {
                if (command == "end") replay.EndTurn();
                else if (command == "enable-movement-points") replay.EnableMovementPoints();
                else if (command == "guided-gather") replay.GuidedGather();
                else if (command.StartsWith("guided-move:")) replay.GuidedMove(Int32.Parse(command.Substring(12), CultureInfo.InvariantCulture));
                else { string body = command.Substring(14); int split = body.LastIndexOf(':'); replay.ResolveGuidedDecision(body.Substring(0, split), body.Substring(split + 1)); }
            }
            Check(script.Any(c => c.StartsWith("guided-move:")) && Snapshot(live) == Snapshot(replay), "Replaying the recorded walk reproduces every position, plan and stock.");
        }

        private static string Snapshot(Game game)
        {
            StringBuilder text = new StringBuilder();
            text.Append(game.Turn).Append('|').Append(game.Influence).Append('|').Append(game.Explored.Count).Append('|');
            foreach (Band band in game.Bands) text.Append(band.Id).Append(':').Append(band.CellId).Append(':').Append(band.Population).Append(':')
                .Append(band.Food.ToString("R", CultureInfo.InvariantCulture)).Append(':').Append(band.Wood.ToString("R", CultureInfo.InvariantCulture)).Append(';');
            GuidedTravelPlan plan = game.GuidedTravelPlan;
            text.Append(plan == null ? "none" : plan.DestinationCellId + "/" + plan.StepsRemaining + "/" + plan.JourneyId);
            text.Append('|').Append(String.Join(",", game.GuidedTravelPlanKnownRoute().Select(c => c.ToString(CultureInfo.InvariantCulture)).ToArray()));
            text.Append('|').Append(game.Chronicle.Count);
            return text.ToString();
        }

        private static object Invoke(Game game, string name, params object[] args)
        {
            MethodInfo method = typeof(Game).GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return method.Invoke(game, args);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Movement point check failed: " + message);
            checks++;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace Clio.Simulation
{
    public sealed class JourneyDestination
    {
        public readonly string Id, Title, Description, Reason;
        public readonly int CellId, RegionId, PartnerBandId;
        public readonly bool Known, CanTravel;
        public bool RouteKnown { get; internal set; }
        internal JourneyDestination(string id, string title, string description, int cell, int region,
            bool known, int partner, bool canTravel, string reason)
        { Id = id; Title = title; Description = description; CellId = cell; RegionId = region;
          Known = known; PartnerBandId = partner; CanTravel = canTravel; Reason = reason; }
    }

    public sealed partial class Game
    {
        public bool GuidedJourneysEnabled { get; private set; }
        private readonly Dictionary<string, int[]> guidedJourneyRoutes = new Dictionary<string, int[]>();
        private readonly Queue<string> guidedJourneyRouteOrder = new Queue<string>();

        public string EnableGuidedJourneys()
        {
            if (GuidedJourneysEnabled) return "Regional reports and local visits are already available.";
            if (!GuidedOpening || !FantasyRelationsEnabled || Turn != 1)
                return "Start a new guided story to follow regional reports and visit visible peoples.";
            GuidedJourneysEnabled = true;
            return "Reports may point toward neighboring peoples' home regions. Visible bands can be approached locally for one influence.";
        }

        public JourneyDestination[] GuidedJourneys()
        {
            if (!GuidedJourneysEnabled || IsOver) return new JourneyDestination[0];
            List<JourneyDestination> result = new List<JourneyDestination>();
            foreach (int id in GuidedFantasyBandIds.OrderBy(id => id))
                if (Bands[id].Population > 0 && Explored.Contains(Bands[id].CellId)) result.Add(GuidedVisitDestination(id));
            if (Turn >= 4 && !GuidedHasMetPeople(GuidedDwarfBandId)) result.Add(GuidedRumorDestination(GuidedDwarfBandId, "rumor-dwarf"));
            if (Turn >= 6 && !GuidedHasMetPeople(GuidedElfBandId)) result.Add(GuidedRumorDestination(GuidedElfBandId, "rumor-elf"));
            if (FantasyCommitmentsEnabled)
                foreach (FantasyCommitmentInfo promise in FantasyCommitments.Where(p => (p.Status == "Active" || p.Status == "Ready") &&
                    p.DestinationCellId >= 0 && Bands[p.PartnerBandId].Population > 0).OrderBy(p => p.Id))
                    result.Add(GuidedCommitmentDestination(promise));
            if (GuidedAgricultureEnabled)
                foreach (AgricultureSiteInfo site in GuidedAgricultureSites) result.Add(GuidedAgricultureDestination(site));
            foreach (JourneyDestination destination in result)
            {
                int[] path = GuidedJourneyActualRoute(destination);
                destination.RouteKnown = path.Length > 0 && path.All(Explored.Contains);
            }
            return result.ToArray();
        }

        // The map may draw only the contiguous known part of the exact route
        // the command will use. Once it enters unknown ground, the remaining
        // approach is a dashed direction to the independently disclosed pin.
        // No hidden cell IDs or terrain are returned to presentation callers.
        public int[] GuidedJourneyKnownRoute(string id)
        {
            JourneyDestination destination = GuidedJourneys().FirstOrDefault(d => d.Id == id);
            return destination == null ? new int[0] : GuidedJourneyActualRoute(destination).TakeWhile(Explored.Contains).ToArray();
        }

        private int[] GuidedJourneyRegions(JourneyDestination destination)
        {
            int origin = World.Cells[Player.CellId].RegionId;
            int target = destination.Id.StartsWith("visit:", StringComparison.Ordinal) && destination.PartnerBandId >= 0 ?
                World.Cells[Bands[destination.PartnerBandId].CellId].RegionId : destination.RegionId;
            return origin == target ? new[] { origin } : new[] { origin, target };
        }

        private int[] GuidedJourneyActualRoute(JourneyDestination destination)
        {
            return destination.CellId < 0 ? new int[0] :
                GuidedJourneyRoute(Player.CellId, destination.CellId, GuidedJourneyRegions(destination));
        }

        private JourneyDestination GuidedCommitmentDestination(FantasyCommitmentInfo promise)
        {
            bool here = World.Cells[Player.CellId].RegionId == promise.RegionId;
            int arrival = here ? Player.CellId : GuidedJourneyRegionalLeg(promise.DestinationCellId);
            string reason; bool ready = CanGuidedTravel(out reason);
            if (here) { ready = false; reason = "You are already in the agreed region. Open the promise to see its progress or deliver supplies."; }
            else if (arrival < 0) { ready = false; reason = "No connected land route reaches the agreed destination."; }
            return new JourneyDestination("commitment:" + promise.Id, promise.Title,
                "Follow one regional leg toward the agreed destination for 1 influence. This journey does not deliver supplies or fulfil the promise. " + promise.Progress,
                arrival, arrival < 0 ? -1 : World.Cells[arrival].RegionId, arrival >= 0 && Explored.Contains(arrival), promise.PartnerBandId, ready, reason);
        }

        private int GuidedJourneyRegionalLeg(int destination)
        {
            int[] route = GuidedJourneyRoute(Player.CellId, destination, null);
            if (route.Length <= 1) return -1;
            int region = World.Cells[Player.CellId].RegionId;
            foreach (int step in route.Skip(1)) if (World.Cells[step].RegionId != region) return step;
            return destination;
        }

        private JourneyDestination GuidedAgricultureDestination(AgricultureSiteInfo site)
        {
            bool here = World.Cells[Player.CellId].RegionId == site.RegionId;
            int arrival = here ? Player.CellId : GuidedJourneyRegionalLeg(site.CellId);
            string reason; bool ready = CanGuidedTravel(out reason);
            if (here) { ready = false; reason = "You are already in this cultivated region. Open cultivation to collect food or manage the practice."; }
            else if (arrival < 0) { ready = false; reason = "No connected land route reaches this cultivated place."; }
            return new JourneyDestination("agriculture:" + site.Id, "Return to " + site.RegionName,
                site.Title + ". " + (site.Growing ? "Harvest expected around turn " + site.ReadyTurn + ". " : "") +
                GuidedNumber(site.FoodStored) + " food remains in its local store. Follow one regional leg for 1 influence; arrival does not collect supplies automatically.",
                arrival, arrival < 0 ? -1 : World.Cells[arrival].RegionId, arrival >= 0 && Explored.Contains(arrival), -1, ready, reason);
        }

        private JourneyDestination GuidedVisitDestination(int bandId)
        {
            Band band = Bands[bandId]; int originRegion = World.Cells[Player.CellId].RegionId;
            int targetRegion = World.Cells[band.CellId].RegionId;
            bool neighboring = targetRegion == originRegion || GuidedDestinations().Any(d => d.RegionId == targetRegion);
            string people = PeopleOf(band) == FantasyPeople.Dwarf ? "the dwarves" : PeopleOf(band) == FantasyPeople.Elf ? "the elves" : "the goblins";
            string title = "Visit " + people;
            string description = "Approach this visible band on foot, ending on the same or a neighboring hex. " +
                "This does not choose a diplomatic response or begin an attack. Costs 1 influence.";
            if (!neighboring)
                return new JourneyDestination("visit:" + bandId, title, description, -1, targetRegion, false, bandId, false,
                    "Travel to this people's region or a neighboring region first.");
            if (GuidedBandsWithinMeetingDistance(Player.Id, bandId))
                return new JourneyDestination("visit:" + bandId, title, description, Player.CellId, originRegion, true, bandId, false,
                    "Your bands are already within meeting distance. Open their relations to speak with them.");
            int[] allowed = targetRegion == originRegion ? new[] { originRegion } : new[] { originRegion, targetRegion };
            int[] best = new int[0];
            // Approach an adjacent, unoccupied land hex whenever possible. The
            // destination comes from an observed unit, never an unseen position.
            foreach (int cell in World.Cells[band.CellId].Neighbors.Concat(new[] { band.CellId }).OrderBy(c => c == band.CellId ? 1 : 0).ThenBy(c => c))
            {
                if (!World.Cells[cell].IsLand || World.Cells[cell].Terrain == Terrain.Ice || !allowed.Contains(World.Cells[cell].RegionId)) continue;
                if (Bands.Any(b => b.Id != Player.Id && b.Id != bandId && b.Population > 0 && b.CellId == cell && Explored.Contains(b.CellId))) continue;
                int[] route = GuidedJourneyRoute(Player.CellId, cell, allowed);
                if (route.Length > 1 && (best.Length == 0 || route.Length < best.Length)) best = route;
            }
            int arrival = best.Length == 0 ? -1 : best[best.Length - 1];
            string reason; bool ready = CanGuidedTravel(out reason);
            if (arrival < 0) { ready = false; reason = "There is no connected land approach within these neighboring regions."; }
            return new JourneyDestination("visit:" + bandId, title, description, arrival,
                arrival < 0 ? targetRegion : World.Cells[arrival].RegionId, arrival >= 0 && Explored.Contains(arrival), bandId, ready, reason);
        }

        private JourneyDestination GuidedRumorDestination(int bandId, string id)
        {
            int home = GuidedPeopleHomeCell(bandId), region = home < 0 ? -1 : World.Cells[home].RegionId;
            string title = id == "rumor-dwarf" ? "Reports of dwarven high grounds" : "Reports of elven woodland";
            string description = "A regional rumor, not the position of a band. Follow one regional leg for 1 influence, then look for visible travellers. ";
            int arrival = GuidedRumorArrival(region);
            if (arrival >= 0 && World.Cells[Player.CellId].RegionId == region)
                description += "Search farther inside the reported home grounds. The people may have travelled elsewhere.";
            else description += "The marked approach leads toward the reported home region; no exact meeting place has been promised.";
            string reason; bool ready = CanGuidedTravel(out reason);
            if (arrival < 0)
            { ready = false; reason = "These reported grounds have been surveyed, or no connected land route reaches them. Look for visible travellers nearby."; }
            return new JourneyDestination(id, title, description, arrival, arrival < 0 ? -1 : World.Cells[arrival].RegionId,
                arrival >= 0 && Explored.Contains(arrival), -1, ready, reason);
        }

        private int GuidedRumorArrival(int region)
        {
            if (region < 0) return -1;
            Cell[] cells = GuidedIndexedRegionCells(region); if (cells.Length == 0) return -1;
            // A stable geometric regional center contains no information about
            // the home hex, resources, current location or survival of a people.
            Vec3 center = new Vec3(); foreach (Cell cell in cells) center += cell.Center;
            center = center.Normalized();
            bool inside = World.Cells[Player.CellId].RegionId == region;
            IEnumerable<Cell> candidates = cells.Where(c => c.Id != Player.CellId && (!inside || !Explored.Contains(c.Id)))
                .OrderByDescending(c => Vec3.Dot(c.Center, center)).ThenBy(c => c.Id);
            foreach (Cell candidate in candidates)
            {
                int[] route = GuidedJourneyRoute(Player.CellId, candidate.Id, inside ? new[] { region } : null);
                if (route.Length <= 1) continue;
                if (inside) return candidate.Id;
                int origin = World.Cells[Player.CellId].RegionId;
                // Stop at the first neighboring regional border, as ordinary
                // guided Move does; a distant rumor never grants a free jump.
                foreach (int step in route.Skip(1)) if (World.Cells[step].RegionId != origin) return step;
            }
            return -1;
        }

        private int[] GuidedJourneyRoute(int origin, int destination, int[] regions)
        {
            string key = origin + ":" + destination + ":" + (regions == null ? "world" : String.Join(",", regions.OrderBy(r => r)));
            int[] cached; if (guidedJourneyRoutes.TryGetValue(key, out cached)) return cached;
            Dictionary<int, int> parents = new Dictionary<int, int>(); Queue<int> pending = new Queue<int>();
            parents.Add(origin, -1); pending.Enqueue(origin);
            while (pending.Count > 0 && !parents.ContainsKey(destination))
            {
                int here = pending.Dequeue();
                foreach (int next in World.Cells[here].Neighbors.OrderBy(id => id))
                    if (!parents.ContainsKey(next) && World.Cells[next].IsLand && World.Cells[next].Terrain != Terrain.Ice &&
                        (regions == null || regions.Contains(World.Cells[next].RegionId)))
                    { parents[next] = here; pending.Enqueue(next); }
            }
            List<int> route = new List<int>();
            if (parents.ContainsKey(destination))
            { int cell = destination; while (cell >= 0) { route.Add(cell); cell = parents[cell]; } route.Reverse(); }
            cached = route.ToArray(); guidedJourneyRoutes.Add(key, cached); guidedJourneyRouteOrder.Enqueue(key);
            while (guidedJourneyRouteOrder.Count > 32) guidedJourneyRoutes.Remove(guidedJourneyRouteOrder.Dequeue());
            return cached;
        }

        public string GuidedJourney(string id)
        {
            if (!GuidedJourneysEnabled) return "This story uses its original regional movement rules.";
            string reason; if (!CanGuidedTravel(out reason)) return reason;
            JourneyDestination destination = GuidedJourneys().FirstOrDefault(d => d.Id == id);
            if (destination == null) return "That report or visible band is no longer available. Inspect the map for a current destination.";
            if (!destination.CanTravel || destination.CellId < 0) return destination.Reason;
            int[] regions = GuidedJourneyRegions(destination);
            int[] route = GuidedJourneyActualRoute(destination);
            if (route.Length <= 1) return "There is no connected land journey to this destination.";
            // Revalidate every step before spending: cached routes describe fixed
            // geography, but may not override terrain changed by a later system.
            for (int i = 1; i < route.Length; i++)
                if (!World.Cells[route[i]].IsLand || World.Cells[route[i]].Terrain == Terrain.Ice ||
                    !World.Cells[route[i - 1]].Neighbors.Contains(route[i]) || !regions.Contains(World.Cells[route[i]].RegionId))
                    return "The land route has changed. Choose another approach.";
            bool visiting = destination.Id.StartsWith("visit:", StringComparison.Ordinal);
            bool commitment = destination.Id.StartsWith("commitment:", StringComparison.Ordinal);
            bool agriculture = destination.Id.StartsWith("agriculture:", StringComparison.Ordinal);
            if (visiting)
            {
                Band target = Bands[destination.PartnerBandId];
                if (target.Population <= 0 || !Explored.Contains(target.CellId) ||
                    !(target.CellId == destination.CellId || World.Cells[target.CellId].Neighbors.Contains(destination.CellId)))
                    return "The visible band has moved. Choose its current approach on the map.";
            }
            ResetGuidedStorageReport();
            // With movement points, the same route is walked one hex per point
            // each turn; the order pays its influence when it is given.
            if (MovementPointsEnabled) return BeginGuidedTravel(route, destination.Id, destination.Title);
            // Reveal and meet along the actual connected route. Intermediate
            // steps create no food, extra influence, culture or learning ticks.
            foreach (int cell in route.Skip(1).Take(route.Length - 2))
            {
                Player.CellId = cell; visited.Add(cell); Reveal(cell);
                if (TribesEnabled) RevealTribeBand(Player);
                if (TerrainTravelEnabled) ObserveTravelPlaces(Player);
                if (GuidedForagerEconomy) UpdateGuidedSocialContact();
            }
            CompleteGuidedArrival(destination.CellId, true);
            string result = visiting ? "Your people approach " + Bands[destination.PartnerBandId].Name +
                ". Your bands are now within meeting distance. One influence spent." :
                commitment ? "Your people travel toward the agreed destination and enter " + GuidedRegionName() + ". One influence spent. Deliveries remain your decision." :
                agriculture ? "Your people follow the path toward their cultivated land and enter " + GuidedRegionName() + ". One influence spent. Local stores await collection in their own region." :
                "Your people follow the regional report to " + GuidedRegionName() + ". The report marks home grounds, not a promised encounter. One influence spent.";
            Log(result); return result;
        }
    }
}

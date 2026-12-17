using System;
using System.Collections.Generic;
using System.Linq;

namespace Clio.Simulation
{
    /// <summary>
    /// A walk still in progress: one hex per movement point each turn toward a
    /// chosen destination. Presentation reads it; only the simulation advances it.
    /// </summary>
    public sealed class GuidedTravelPlan
    {
        /// <summary>Empty for an ordinary regional move; otherwise the journey id that started the walk.</summary>
        public readonly string JourneyId, Title;
        public readonly int DestinationCellId, DestinationRegionId, StartTurn;
        public int StepsRemaining { get; internal set; }
        internal GuidedTravelPlan(string journeyId, string title, int destination, int region, int startTurn, int steps)
        { JourneyId = journeyId ?? ""; Title = title; DestinationCellId = destination; DestinationRegionId = region; StartTurn = startTurn; StepsRemaining = steps; }
    }

    public sealed partial class Game
    {
        // Recorded as an explicit story command, like every other rule change.
        // Older stories replay their original travel until the command appears.
        public bool MovementPointsEnabled { get; private set; }
        private readonly Dictionary<int, int> bandMoveTurn = new Dictionary<int, int>();
        private readonly Dictionary<int, int> bandMoveCount = new Dictionary<int, int>();
        private GuidedTravelPlan guidedTravelPlan;
        private int[] guidedTravelRoute = new int[0];
        private const string GuidedAlreadyTravelled = "Your people have already travelled this turn. End the turn; they continue at first light.";
        private const string BandAlreadyTravelled = "This band has already travelled this turn. End the turn before it moves again.";

        public string EnableMovementPoints()
        {
            if (MovementPointsEnabled) return "Bands already travel one hex per movement point each turn.";
            MovementPointsEnabled = true;
            return "Each band now travels one hex per turn for every movement point it holds. Bands begin with one movement point; a longer journey continues at the start of each new turn.";
        }

        public int MovementPointsFor(int bandId)
        { Band band = Bands.Find(b => b.Id == bandId); return band == null ? 0 : Math.Max(1, band.MovementPoints); }

        public int MovesUsedThisTurn(int bandId)
        { int turn; return bandMoveTurn.TryGetValue(bandId, out turn) && turn == Turn ? bandMoveCount[bandId] : 0; }

        /// <summary>Hexes this band may still enter this turn; unlimited before the rule is enabled.</summary>
        public int MovesLeft(int bandId)
        { return !MovementPointsEnabled ? Int32.MaxValue : Math.Max(0, MovementPointsFor(bandId) - MovesUsedThisTurn(bandId)); }

        public bool CanBandMoveAgain(int bandId) { return MovesLeft(bandId) > 0; }

        private void RecordBandMove(int bandId)
        {
            int turn;
            if (bandMoveTurn.TryGetValue(bandId, out turn) && turn == Turn) bandMoveCount[bandId]++;
            else { bandMoveTurn[bandId] = Turn; bandMoveCount[bandId] = 1; }
        }

        public GuidedTravelPlan GuidedTravelPlan { get { return guidedTravelPlan; } }

        /// <summary>The remaining walk while it crosses remembered land, for map drawing only.</summary>
        public int[] GuidedTravelPlanKnownRoute()
        { return guidedTravelPlan == null ? new int[0] : guidedTravelRoute.TakeWhile(Explored.Contains).ToArray(); }

        /// <summary>Whether a new Move or journey order can be given now, with the reason when it cannot.</summary>
        public bool GuidedTravelAvailable(out string reason) { return CanGuidedTravel(out reason); }

        private bool CanGuidedTravel(out string reason)
        {
            if (!CanSpendGuidedInfluence(out reason)) return false;
            // A walk already under way may be redirected; a band that has
            // already stepped this turn and stands still must wait for morning.
            if (MovementPointsEnabled && guidedTravelPlan == null && !CanBandMoveAgain(Player.Id)) { reason = GuidedAlreadyTravelled; return false; }
            return true;
        }

        private int[] GuidedTravelRegions()
        { return guidedTravelPlan == null ? null : new[] { World.Cells[Player.CellId].RegionId, guidedTravelPlan.DestinationRegionId }; }

        // The order pays its influence now. Steps follow the band's movement
        // points: some this turn, the rest at the start of later turns.
        private string BeginGuidedTravel(int[] route, string journeyId, string title)
        {
            int destination = route[route.Length - 1];
            // Repeating the order for the walk already under way changes nothing
            // and costs nothing; only a different destination redirects it.
            if (guidedTravelPlan != null && guidedTravelPlan.DestinationCellId == destination && guidedTravelPlan.JourneyId == (journeyId ?? ""))
                return "Your people are already travelling toward " + guidedTravelPlan.Title + "; " + guidedTravelPlan.StepsRemaining +
                    (guidedTravelPlan.StepsRemaining == 1 ? " hex remains." : " hexes remain.");
            guidedTravelRoute = route.Skip(1).ToArray();
            guidedTravelPlan = new GuidedTravelPlan(journeyId, title, destination, World.Cells[destination].RegionId, Turn, guidedTravelRoute.Length);
            SetGuidedInfluence(Influence - 1);
            string news = AdvanceGuidedTravel();
            string result = guidedTravelPlan == null ? news + " One influence spent." :
                "Your people set out toward " + title + ". " + guidedTravelPlan.StepsRemaining + (guidedTravelPlan.StepsRemaining == 1 ? " hex remains" : " hexes remain") +
                "; they travel " + (MovementPointsFor(Player.Id) == 1 ? "one hex" : MovementPointsFor(Player.Id) + " hexes") + " each turn. One influence spent.";
            Log(result); return result;
        }

        /// <summary>Walks as far as this turn's movement points allow. Returns the arrival sentence, or "" while still travelling.</summary>
        private string AdvanceGuidedTravel()
        {
            string news = "";
            while (guidedTravelPlan != null && CanBandMoveAgain(Player.Id) && Player.Population > 0 && !BattleLocked)
            {
                if (guidedTravelRoute.Length == 0) { guidedTravelPlan = null; break; }
                int next = guidedTravelRoute[0];
                if (!World.Cells[Player.CellId].Neighbors.Contains(next) || !World.Cells[next].IsLand || World.Cells[next].Terrain == Terrain.Ice)
                {
                    // A retreat or another system moved the band off its path.
                    // Replan from where it actually stands, or give the walk up.
                    int[] route = Player.CellId == guidedTravelPlan.DestinationCellId ? new[] { Player.CellId } :
                        GuidedJourneyRoute(Player.CellId, guidedTravelPlan.DestinationCellId, GuidedTravelRegions());
                    if (route.Length <= 1)
                    {
                        Log("The path toward " + guidedTravelPlan.Title + " is lost; your people stay where they stand.");
                        guidedTravelPlan = null; guidedTravelRoute = new int[0]; break;
                    }
                    guidedTravelRoute = route.Skip(1).ToArray(); guidedTravelPlan.StepsRemaining = guidedTravelRoute.Length; continue;
                }
                guidedTravelRoute = guidedTravelRoute.Skip(1).ToArray();
                RecordBandMove(Player.Id);
                if (guidedTravelRoute.Length > 0)
                {
                    // Intermediate steps reveal and meet; they create no food,
                    // influence, culture or learning, exactly as journeys did.
                    Player.CellId = next; visited.Add(next); Reveal(next);
                    if (TribesEnabled) RevealTribeBand(Player);
                    if (TerrainTravelEnabled) ObserveTravelPlaces(Player);
                    if (GuidedForagerEconomy) UpdateGuidedSocialContact();
                    guidedTravelPlan.StepsRemaining = guidedTravelRoute.Length;
                    continue;
                }
                GuidedTravelPlan finished = guidedTravelPlan; guidedTravelPlan = null;
                CompleteGuidedArrival(next, false);
                news = GuidedArrivalNews(finished);
                Log(news);
            }
            return news;
        }

        private string GuidedArrivalNews(GuidedTravelPlan plan)
        {
            string id = plan.JourneyId;
            if (id.StartsWith("visit:", StringComparison.Ordinal))
            {
                int partner; Band other = Int32.TryParse(id.Substring(6), out partner) && partner >= 0 && partner < Bands.Count ? Bands[partner] : null;
                if (other == null || other.Population <= 0) return "Your people reach the meeting place, but that band is gone.";
                return "Your people approach " + other.Name + (GuidedBandsWithinMeetingDistance(Player.Id, other.Id) ?
                    ". Your bands are now within meeting distance." : ", but that band has moved on. Look for it on the map.");
            }
            if (id.StartsWith("commitment:", StringComparison.Ordinal))
                return "Your people travel toward the agreed destination and enter " + GuidedRegionName() + ". Deliveries remain your decision.";
            if (id.StartsWith("agriculture:", StringComparison.Ordinal))
                return "Your people follow the path toward their cultivated land and enter " + GuidedRegionName() + ". Local stores await collection in their own region.";
            if (id.StartsWith("rumor-", StringComparison.Ordinal))
                return "Your people follow the regional report to " + GuidedRegionName() + ". The report marks home grounds, not a promised encounter.";
            return "Your people enter " + GuidedRegionName() + ".";
        }

        /// <summary>Morning travel for the new turn. Returns a short sentence for the turn report, or "".</summary>
        private string ContinueGuidedTravel()
        {
            if (!MovementPointsEnabled || guidedTravelPlan == null || IsOver) return "";
            string title = guidedTravelPlan.Title;
            string news = AdvanceGuidedTravel();
            if (news.Length > 0) return " " + news;
            if (guidedTravelPlan == null) return "";
            return " Your people travel toward " + title + "; " + guidedTravelPlan.StepsRemaining + (guidedTravelPlan.StepsRemaining == 1 ? " hex remains." : " hexes remain.");
        }

        // One real step along the shortest land path, for households that
        // used to jump straight to a border or to the leader's hex.
        private int GuidedFirstStep(int from, int destination, int[] regions)
        {
            if (from == destination) return -1;
            int[] route = GuidedJourneyRoute(from, destination, regions);
            return route.Length > 1 ? route[1] : -1;
        }
    }
}

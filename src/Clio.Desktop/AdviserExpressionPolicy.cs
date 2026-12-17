using System;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    // Resource contract: row-major positions in every adviser's 3 x 3 atlas.
    // Do not reorder: the values select artwork, and are not simulation state.
    public enum AdviserExpression
    {
        Welcoming = 0, Serious = 1, Concerned = 2,
        Alarmed = 3, Pleased = 4, Curious = 5,
        Skeptical = 6, Resolute = 7, Grieving = 8
    }

    // The report producer supplies its meaning once, when facts change. No
    // portrait selection depends on translated prose, random numbers or time.
    public enum GuidedReportIntent
    {
        Situation, Gathering, Arrival, Opportunity, Wildlife, LandMemory,
        Cooperation, Disagreement, Recovery, PopulationLoss, DecisionOutcome, Danger
    }

    public static class AdviserExpressionPolicy
    {
        public static AdviserExpression ForGuided(Game game, GuidedReportIntent intent)
        {
            if (game == null) return AdviserExpression.Serious;
            if (game.IsOver || intent == GuidedReportIntent.PopulationLoss) return AdviserExpression.Grieving;
            AdviserExpression? need = Survival(game, game.Player);
            if (need == AdviserExpression.Alarmed) return need.Value;
            // These two first reports have deliberately different performances.
            if (game.Turn == 1) return AdviserExpression.Welcoming;
            if (game.Turn == 2) return AdviserExpression.Serious;
            if (intent == GuidedReportIntent.Danger) return AdviserExpression.Alarmed;
            if (intent == GuidedReportIntent.Wildlife && ObservedAnimalDanger(game)) return AdviserExpression.Concerned;
            if (need.HasValue) return need.Value;
            switch (intent)
            {
                case GuidedReportIntent.Gathering:
                case GuidedReportIntent.Recovery:
                case GuidedReportIntent.LandMemory: return AdviserExpression.Pleased;
                case GuidedReportIntent.Arrival:
                case GuidedReportIntent.Opportunity:
                case GuidedReportIntent.Wildlife: return AdviserExpression.Curious;
                case GuidedReportIntent.Cooperation: return AdviserExpression.Welcoming;
                case GuidedReportIntent.Disagreement: return AdviserExpression.Skeptical;
                case GuidedReportIntent.DecisionOutcome: return AdviserExpression.Resolute;
                default: return AdviserExpression.Serious;
            }
        }

        public static AdviserExpression ForDecision(Game game, string decisionId)
        {
            if (game != null && game.IsOver) return AdviserExpression.Grieving;
            AdviserExpression? need = game == null ? null : Survival(game, game.Player);
            if (need.HasValue) return need.Value;
            // A colon introduces a serial or an actual subject ID. Match the
            // schema's whole decision kind, never words in the story text.
            string kind = DecisionKind(decisionId);
            switch (kind)
            {
                case "leadership": return AdviserExpression.Serious;
                case "contact": return AdviserExpression.Curious;
                case "second-adviser": return AdviserExpression.Welcoming;
                case "surplus": return AdviserExpression.Pleased;
                case "households": return AdviserExpression.Concerned;
                case "hunt": return AdviserExpression.Resolute;
                case "agriculture-intro": return AdviserExpression.Curious;
                case "harvest-legacy": return AdviserExpression.Pleased;
                default: return AdviserExpression.Serious;
            }
        }

        public static AdviserExpression ForSecondAdviser(Game game, string role, int affinity)
        {
            if (game != null && game.IsOver) return AdviserExpression.Grieving;
            AdviserExpression? need = game == null ? null : Survival(game, game.Player);
            if (need.HasValue) return need.Value;
            if (affinity <= -3) return AdviserExpression.Skeptical;
            if (affinity >= 3) return AdviserExpression.Pleased;
            // IDs are preferred. Exact title aliases support the current public
            // society API without guessing at any words in the adviser's speech.
            switch (role)
            {
                case "stores": case "Stores Keeper":
                    return game != null && game.GuidedPreservedFood >= Math.Max(1, game.Upkeep(game.Player)) ?
                        AdviserExpression.Resolute : AdviserExpression.Serious;
                case "paths": case "Pathfinder": return AdviserExpression.Curious;
                case "peace": case "Peace Speaker": return AdviserExpression.Welcoming;
                default: return AdviserExpression.Serious;
            }
        }

        public static AdviserExpression ForAdvisory(Game game, Advisory report)
        { return ForCouncil(game, report, CouncilPerspectives.Lead(report)); }

        public static AdviserExpression ForCouncil(Game game, Advisory report, CounsellorId voice)
        {
            if (game != null && game.IsOver) return AdviserExpression.Grieving;
            if (report == null) return AdviserExpression.Serious;
            Band actor = game == null ? null : game.Bands.FirstOrDefault(b => b.Id == report.ActorBandId);
            if (actor != null && actor.Population <= 0) return AdviserExpression.Grieving;
            AdviserExpression? need = game == null || actor == null ? null : Survival(game, actor);
            if (need == AdviserExpression.Alarmed || report.Severity == AdvisorySeverity.Critical ||
                report.Severity == AdvisorySeverity.Urgent) return AdviserExpression.Alarmed;
            if (report.Role == AdviserRole.Military || report.RecommendedAction == AdviserAction.InspectThreat)
                return voice == CounsellorId.Watch ? AdviserExpression.Resolute : AdviserExpression.Concerned;
            if (need.HasValue || report.Severity == AdvisorySeverity.Warning) return AdviserExpression.Concerned;
            if (game != null && report.RecommendedAction == AdviserAction.ReviewGathering)
            {
                AdviserExpression? meeting = GatheringExpression(game, report);
                if (meeting.HasValue) return meeting.Value;
            }
            switch (report.RecommendedAction)
            {
                case AdviserAction.ReviewCulture: return AdviserExpression.Curious;
                case AdviserAction.ReviewAnimals:
                    return voice == CounsellorId.Watch ? AdviserExpression.Skeptical : AdviserExpression.Curious;
                case AdviserAction.ReviewMap:
                    return voice == CounsellorId.Watch || voice == CounsellorId.Memory ? AdviserExpression.Curious : AdviserExpression.Serious;
                case AdviserAction.ReviewDiplomacy:
                case AdviserAction.ReviewGathering:
                    return voice == CounsellorId.Watch ? AdviserExpression.Skeptical :
                        voice == CounsellorId.Bonds ? AdviserExpression.Welcoming : AdviserExpression.Serious;
                case AdviserAction.ReviewUnits:
                    return voice == CounsellorId.Bonds ? AdviserExpression.Concerned : AdviserExpression.Serious;
                default: return AdviserExpression.Serious;
            }
        }

        private static AdviserExpression? Survival(Game game, Band actor)
        {
            if (actor == null || actor.Population <= 0) return AdviserExpression.Grieving;
            double foodTurns = actor.Food / Math.Max(1, game.Upkeep(actor));
            if (foodTurns < 1) return AdviserExpression.Alarmed;
            if (foodTurns < 2) return AdviserExpression.Concerned;
            // Collected salt no longer represents dietary sodium in the new
            // opening. Empty preservation stock must not look like starvation.
            if (game.SaltEnabled && !game.GuidedForagerEconomy && SaltEconomy.ReserveTurns(actor) < 2)
                return SaltEconomy.ReserveTurns(actor) < 1 ? AdviserExpression.Alarmed : AdviserExpression.Concerned;
            if (game.WoodEnabled && WoodEconomy.ReserveTurns(actor) < 2) return AdviserExpression.Concerned;
            return null;
        }

        private static bool ObservedAnimalDanger(Game game)
        {
            if (game.Rules != SimulationRules.MobileUnits) return false;
            int cell = game.Player.CellId;
            // Inspect only groups the player knows, near this household. Remote
            // or hidden predators cannot leak their existence via a portrait.
            return game.Beasts.Any(b => b.Count > 0 && !b.Domestic && game.Explored.Contains(b.CellId) &&
                (b.CellId == cell || game.World.Cells[cell].Neighbors.Contains(b.CellId)) && EncounterRules.Animal(game, b).Hostile);
        }

        private static string DecisionKind(string id)
        {
            if (String.IsNullOrEmpty(id)) return "";
            int separator = id.IndexOf(':');
            return separator < 0 ? id : id.Substring(0, separator);
        }

        private static AdviserExpression? GatheringExpression(Game game, Advisory report)
        {
            const string prefix = "guidance:gathering:"; int id;
            if (report.Key == null || !report.Key.StartsWith(prefix, StringComparison.Ordinal) ||
                !Int32.TryParse(report.Key.Substring(prefix.Length), out id)) return null;
            GatheringEvent entry = game.GatheringEvents.FirstOrDefault(e => e.Id == id && e.VisibleToPlayer &&
                e.HostBandId == report.ActorBandId && e.GuestBandId == report.TargetBandId);
            if (entry == null) return null;
            switch (entry.Kind)
            {
                case GatheringEventKind.ReturnFulfilled:
                case GatheringEventKind.AidGiven:
                case GatheringEventKind.Completed: return AdviserExpression.Pleased;
                case GatheringEventKind.Missed:
                case GatheringEventKind.Interrupted: return AdviserExpression.Concerned;
                case GatheringEventKind.InvitationRefused: return AdviserExpression.Skeptical;
                case GatheringEventKind.FirstMeeting:
                case GatheringEventKind.InvitationAccepted: return AdviserExpression.Welcoming;
                default: return AdviserExpression.Serious;
            }
        }
    }
}

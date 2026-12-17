using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    // Detached presentation records rebuilt alongside the normal save replay.
    // Reading this ledger never changes the simulation or consumes randomness.
    internal sealed class GuidedArchiveObservation
    {
        internal readonly int Turn, People, Influence, Cell, KnownPlaces;
        internal readonly double Food, Salt, Wood;
        internal readonly string Place, Opportunity, Relation;
        internal readonly Dictionary<int, int> Animals;
        internal readonly string[] FantasyNews;
        internal readonly string[] PromiseOffers;
        internal readonly string[] AgricultureNews;
        internal GuidedArchiveObservation(Game game)
        {
            Turn = game.Turn; People = game.Player.Population; Influence = game.Influence;
            Cell = game.Player.CellId; KnownPlaces = game.Explored.Count;
            Food = game.Player.Food; Salt = game.Player.Salt; Wood = game.Player.Wood;
            Place = game.GuidedRegionName(); Opportunity = game.GuidedOpportunityReport ?? "";
            Relation = game.GuidedRelationMemories.LastOrDefault() ?? "";
            Animals = game.Beasts.Where(b => b.Count > 0 && game.Explored.Contains(b.CellId)).ToDictionary(b => b.Id, b => b.CellId);
            FantasyNews = GuidedReportArchive.NeighborNews(game);
            AgricultureNews = game.GuidedAgricultureNews.Concat(game.GuidedHarvestLegacyNews).ToArray();
            PromiseOffers = GuidedReportArchive.PromiseOffers(game);
        }
    }

    internal sealed class GuidedArchiveReport
    {
        internal readonly int Id, Turn;
        internal readonly string Title, Text, Category;
        internal readonly GuidedArchiveObservation Before, After;
        internal readonly bool TurnSummary;
        internal GuidedArchiveReport(int id, int turn, string title, string text, string category,
            GuidedArchiveObservation before, GuidedArchiveObservation after, bool summary)
        { Id = id; Turn = turn; Title = title; Text = text; Category = category; Before = before; After = after; TurnSummary = summary; }
    }

    internal sealed class GuidedReportArchive
    {
        private readonly Game owner;
        private readonly List<GuidedArchiveReport> reports = new List<GuidedArchiveReport>();
        private readonly List<GuidedArchiveReport> turns = new List<GuidedArchiveReport>();
        private readonly List<string> currentTurn = new List<string>();
        private GuidedArchiveObservation morning;
        internal ReadOnlyCollection<GuidedArchiveReport> Reports { get { return reports.AsReadOnly(); } }
        internal ReadOnlyCollection<GuidedArchiveReport> Turns { get { return turns.AsReadOnly(); } }
        internal bool BelongsTo(Game game) { return Object.ReferenceEquals(owner, game); }
        internal GuidedReportArchive(Game game)
        {
            owner = game; morning = Capture(game);
            if (!game.GuidedOpening) return;
            turns.Add(OpeningReport(game.Turn));
        }
        private GuidedArchiveReport OpeningReport(int turn)
        {
            return new GuidedArchiveReport(0, turn, "The first evening",
                "Your people begin their journey in " + morning.Place + ". Rest tonight; the first choices begin in the morning.",
                "Beginning", morning, morning, true);
        }
        internal static GuidedArchiveObservation Capture(Game game) { return game.GuidedOpening ? new GuidedArchiveObservation(game) : null; }
        internal static string[] NeighborNews(Game game)
        {
            return (game.FantasyRelationsEnabled ? game.FantasyWorldNews : new string[0])
                .Concat(game.FantasyCommitmentsEnabled ? game.FantasyCommitmentNews : new string[0]).ToArray();
        }
        internal static string[] PromiseOffers(Game game)
        { return game.FantasyCommitmentsEnabled ? game.FantasyCommitments.Where(p => p.Status == "Offered").Select(p => p.Id).ToArray() : new string[0]; }
        internal static string TravelNews(Game game, int previousTurn)
        {
            if (!game.GuidedJourneysEnabled || game.Turn <= previousTurn) return "";
            if (game.Turn == 4 && !game.GuidedHasMetPeople(game.GuidedDwarfBandId))
                return "Travellers speak of dwarven hearths among the high grounds. Open Move, then People & reports, to preview the next leg toward their homeland. Look for travelling bands when you arrive, then approach to meet them.";
            if (game.Turn == 6 && !game.GuidedHasMetPeople(game.GuidedElfBandId))
                return "Word reaches us of elven paths in deep woodland. Open Move, then People & reports, to follow the report. Use Visit to approach a band you can see. Your people meet when their units reach neighboring hexes.";
            return "";
        }
        internal GuidedArchiveReport Record(Game game, GuidedArchiveObservation before, string command, string result)
        {
            if (before == null || !game.GuidedOpening || !BelongsTo(game) || command == null) return null;
            if (command == "guided-harvest-open" || command == "guided-harvest-postpone") return null;
            bool ended = command == "end" && game.Turn > before.Turn;
            bool battleEnded = command == "battle-close" && game.Battle == null;
            bool diplomacy = command.StartsWith("fantasy-diplomacy:", StringComparison.Ordinal);
            bool commitment = command.StartsWith("fantasy-commitment:", StringComparison.Ordinal);
            bool agriculture = command.StartsWith("guided-agriculture:", StringComparison.Ordinal) ||
                command.StartsWith("guided-choice:harvest-legacy:", StringComparison.Ordinal);
            bool journey = command.StartsWith("guided-move:", StringComparison.Ordinal) || command.StartsWith("guided-journey:", StringComparison.Ordinal);
            bool action = command.StartsWith("guided-", StringComparison.Ordinal) && !command.StartsWith("guided-select-neighbor:", StringComparison.Ordinal) || diplomacy || commitment || battleEnded;
            if (!ended && !action)
            {
                // Ruleset upgrades are command-replayed before the first player
                // action. Reflect their initial resource/place-name state just
                // as a newly opened desktop story does, without an extra report.
                if (reports.Count == 0 && command.StartsWith("enable-", StringComparison.Ordinal))
                { morning = Capture(game); turns[0] = OpeningReport(game.Turn); }
                return null;
            }
            GuidedArchiveObservation after = Capture(game);
            List<string> body = new List<string>();
            string title = battleEnded ? "Battle concluded" : agriculture ? "Work at the growing grounds" : commitment ? CommitmentTitle(game, command) : diplomacy ? "An exchange between peoples" : ended ? "Report for turn " + game.Turn : command == "guided-gather" ? "The gathering returns" :
                journey ? "Along the path" : "A decision takes effect";
            string category = battleEnded ? "Battle" : agriculture ? "Farming" : commitment ? "Promise" : diplomacy ? "Diplomacy" : ended ? "Turn report" : command == "guided-gather" ? "Gathering" :
                journey ? "Journey" : "Decision";
            if (!String.IsNullOrWhiteSpace(result)) body.Add(result);
            if (ended)
            {
                EconomyForecast economy = game.Encounters.LastPlayerEconomy;
                if (before.Turn > 1 && economy != null)
                    body.Add("At turn's close: " + Number(economy.Upkeep) + " food eaten, " + Number(economy.Spoilage) + " spoiled; " +
                        Number(Math.Max(0, before.Wood - after.Wood)) + " firewood used.");
                if (game.GuidedStorageEnabled && game.LastGuidedStorageLoss.Any) body.Add(game.GuidedStorageLossSummary());
            }
            if (after.Opportunity.Length > 0 && before.Opportunity != after.Opportunity) body.Add(after.Opportunity);
            if (after.Relation.Length > 0 && before.Relation != after.Relation) body.Add(after.Relation);
            string travelNews = TravelNews(game, before.Turn);
            if (travelNews.Length > 0) body.Add(travelNews);
            foreach (FantasyCommitmentInfo offer in game.FantasyCommitments.Where(p => after.PromiseOffers.Except(before.PromiseOffers).Contains(p.Id)))
                body.Add("Optional promise offered: " + offer.Title + ". " + offer.Description + " Open People & land, then Promises, to read its terms before accepting.");
            body.AddRange(after.FantasyNews.Except(before.FantasyNews));
            body.AddRange(after.AgricultureNews.Except(before.AgricultureNews));
            if (before.People != after.People) body.Add("People: " + before.People + " to " + after.People + ".");
            var arrivals = game.Beasts.Where(b => b.Count > 0 && after.Animals.ContainsKey(b.Id) && !before.Animals.ContainsKey(b.Id)).ToArray();
            if (arrivals.Length > 0)
                body.Add("New sightings: " + String.Join(", ", arrivals.GroupBy(b => b.Kind).Select(g => g.Sum(b => b.Count) + " " + g.Key.ToString().ToLowerInvariant()).ToArray()) + ".");
            int departed = before.Animals.Keys.Count(id => !after.Animals.ContainsKey(id));
            int moved = after.Animals.Count(a => before.Animals.ContainsKey(a.Key) && before.Animals[a.Key] != a.Value);
            if (departed > 0) body.Add(departed + (departed == 1 ? " animal group left sight." : " animal groups left sight."));
            if (moved > 0) body.Add(moved + (moved == 1 ? " observed animal group changed ground." : " observed animal groups changed ground."));
            if (after.KnownPlaces > before.KnownPlaces) body.Add((after.KnownPlaces - before.KnownPlaces) + " newly known places.");
            string text = String.Join("\n\n", body.Where(t => !String.IsNullOrWhiteSpace(t)).Distinct().ToArray());
            GuidedArchiveReport report = new GuidedArchiveReport(reports.Count + 1, after.Turn, title, text, category, before, after, false);
            reports.Add(report);
            if (ended)
            {
                string actions = currentTurn.Count == 0 ? "" : "During turn " + before.Turn + ":\n\n" + String.Join("\n\n", currentTurn.ToArray()) + "\n\nAt the next morning:\n\n";
                turns.Add(new GuidedArchiveReport(report.Id, after.Turn, title, actions + text, "Turn summary", morning, after, true));
                morning = after; currentTurn.Clear();
            }
            else currentTurn.Add(title + ". " + text);
            return report;
        }
        private static string Number(double number) { return number.ToString("0.#", CultureInfo.InvariantCulture); }
        internal static string CommitmentTitle(Game game, string command)
        {
            int split = command.LastIndexOf(':');
            string id = command.Substring(19, split - 19), action = command.Substring(split + 1);
            FantasyCommitmentInfo promise = game.FantasyCommitments.FirstOrDefault(p => p.Id == id);
            if (promise == null) return "A promise between peoples";
            string people = game.PeopleOf(game.Bands[promise.PartnerBandId]) == FantasyPeople.Dwarf ? "the dwarves" :
                game.PeopleOf(game.Bands[promise.PartnerBandId]) == FantasyPeople.Elf ? "the elves" : "the goblins";
            return action == "accept" ? "A promise to " + people : action == "abandon" ? "A promise released" :
                promise.Status == "Completed" ? "Promise kept: " + people : "Supplies delivered: " + people;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private string guidedBriefTitle = "The tribe's position", guidedBriefText = "";
        private string guidedLastConcern = "";
        private int guidedLastConcernTurn = -10, guidedAnimalCell = -1, guidedAnimalIndex;
        private bool guidedAnimalLesson;
        private GuidedReportIntent guidedReportIntent = GuidedReportIntent.Situation;
        private bool guidedKeyReport;
        private string guidedReportJourneyId = "";
        private int guidedReportPromisePartner = -1;
        private bool guidedReportFarming;
        private string guidedDeferredHarvestTitle = "", guidedDeferredHarvestText = "";

        private sealed class GuidedObservation
        {
            internal double Food, Salt, Wood, Preserved;
            internal int Population, Turn;
            internal string LandName, OpportunityReport, RelationMemory, SecondAdviser;
            internal bool Home, Contact;
            internal Dictionary<int, int> Animals;
            internal string[] FantasyNews;
            internal string[] PromiseOffers;
            internal string[] ActivePromises;
            internal string[] AgricultureNews;
            internal int AgricultureHarvests;
            internal bool HarvestLegacyAvailable;
        }

        private Beast[] GuidedObservedAnimals()
        { return game.Beasts.Where(b => b.Count > 0 && game.Explored.Contains(b.CellId)).OrderBy(b => b.Id).ToArray(); }

        private GuidedObservation CaptureGuidedObservation()
        {
            var memory = game.GuidedMemory(game.World.Cells[game.Player.CellId].RegionId);
            return new GuidedObservation { Turn = game.Turn, Food = game.Player.Food, Salt = game.Player.Salt, Wood = game.Player.Wood,
                Preserved = game.GuidedPreservedFood, Population = game.Player.Population,
                LandName = memory == null ? "" : memory.Name, Home = memory != null && memory.Home,
                OpportunityReport = game.GuidedOpportunityReport, Contact = game.GuidedContactMade,
                RelationMemory = game.GuidedRelationMemories.LastOrDefault() ?? "", SecondAdviser = game.GuidedSecondAdviserTitle,
                Animals = GuidedObservedAnimals().ToDictionary(b => b.Id, b => b.CellId),
                FantasyNews = GuidedReportArchive.NeighborNews(game), PromiseOffers = GuidedReportArchive.PromiseOffers(game),
                ActivePromises = game.FantasyCommitments.Where(p => p.Status == "Active" || p.Status == "Ready").Select(p => p.Id).ToArray(),
                AgricultureNews = game.GuidedAgricultureNews.Concat(game.GuidedHarvestLegacyNews).ToArray(),
                AgricultureHarvests = game.GuidedAgricultureSites.Sum(s => s.CompletedHarvests), HarvestLegacyAvailable = game.GuidedHarvestLegacyAvailable };
        }

        private void ResetGuidedReports()
        {
            guidedReportIntent = GuidedReportIntent.Situation; guidedKeyReport = false;
            guidedReportJourneyId = ""; guidedReportPromisePartner = -1;
            guidedReportFarming = false;
            guidedDeferredHarvestTitle = guidedDeferredHarvestText = "";
            guidedAnimalCell = -1; guidedAnimalIndex = 0; guidedAnimalLesson = game.Turn > 3;
            guidedLastConcern = ""; guidedLastConcernTurn = -10;
            guidedBriefTitle = "The tribe's position";
            guidedBriefText = GuidedReserveSummary() + "\n\n" + GuidedAnimalSummary(GuidedObservedAnimals());
        }

        private string GuidedReserveSummary()
        {
            return GuidedAmount(game.Player.Food) + " food in reserve, enough for about " +
                (game.Player.Food / Math.Max(1, game.Upkeep(game.Player))).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                " turns before spoilage. " + (game.GuidedForagerEconomy ? GuidedAmount(game.GuidedPreservedFood) + " is preserved. " : "") +
                "Wood: " + WoodEconomy.ReserveTurns(game.Player).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " turns of firewood.";
        }

        private static string GuidedAnimalSummary(Beast[] animals)
        {
            if (animals.Length == 0) return "No animal groups are currently observed on your mapped land.";
            string[] groups = animals.GroupBy(b => b.Kind).OrderByDescending(g => g.Sum(b => b.Count)).Take(3)
                .Select(g => g.Sum(b => b.Count) + " " + g.Key.ToString().ToLowerInvariant()).ToArray();
            return "Observed on mapped land: " + String.Join(", ", groups) +
                (animals.Select(b => b.Kind).Distinct().Count() > 3 ? ", and other wildlife." : ".");
        }

        private string GuidedConcern(out string key)
        {
            double foodTurns = game.Player.Food / Math.Max(1, game.Upkeep(game.Player));
            double saltTurns = SaltEconomy.ReserveTurns(game.Player);
            if (foodTurns < 2)
            {
                key = foodTurns < 1 ? "food-critical" : "food-low";
                return foodTurns < 1 ? "There is not enough food for the next turn. Gather before ending it." : "Food will last fewer than two turns. Gather before a long journey.";
            }
            if (!game.GuidedForagerEconomy && saltTurns < 2)
            {
                key = saltTurns < 1 ? "salt-critical" : "salt-low";
                return game.GuidedGatherForecast().Salt > 0 ? "Salt is low. Gather here to replenish it with food and wood." : "Salt is low, and this region has no source. Seek a new region before reserves run out.";
            }
            if (WoodEconomy.ReserveTurns(game.Player) < 2)
            { key = "wood-low"; return "Firewood is low. Gathering replenishes wood; cooking fires help food go further."; }
            key = ""; return "";
        }

        private void UpdateGuidedReport(GuidedObservation before, string command)
        {
            // Receipts and observations change after a command, never while a
            // frame is painted. Routine turn accounting is available on demand.
            Beast[] animals = GuidedObservedAnimals();
            HashSet<int> observedIds = new HashSet<int>(animals.Select(b => b.Id));
            Beast[] arrivals = animals.Where(b => !before.Animals.ContainsKey(b.Id)).ToArray();
            int departures = before.Animals.Keys.Count(id => !observedIds.Contains(id));
            int movedAnimals = animals.Count(b => before.Animals.ContainsKey(b.Id) && before.Animals[b.Id] != b.CellId);
            List<string> details = new List<string>();
            bool gather = command == "guided-gather", move = command.StartsWith("guided-move:", StringComparison.Ordinal) || command.StartsWith("guided-journey:", StringComparison.Ordinal);
            bool populationChanged = game.Player.Population != before.Population;
            if (gather)
            {
                guidedBriefTitle = "The gathering returns";
                details.Add("Brought back " + GuidedAmount(game.Player.Food - before.Food) + " food, " +
                    GuidedAmount(game.Player.Wood - before.Wood) + " wood and " + GuidedAmount(game.Player.Salt - before.Salt) + " salt.");
                if (game.GuidedStorageEnabled && game.LastGuidedStorageLoss.Any) details.Add(game.GuidedStorageLossSummary());
            }
            else if (move && game.GuidedTravelPlan != null)
            {
                // The walk has begun but the border is still ahead; the arrival
                // report comes with the morning that reaches it.
                guidedBriefTitle = "Setting out";
                details.Add(guidedResult);
            }
            else if (move)
            {
                guidedBriefTitle = "A new region";
                GuidedResourceYield yield = game.GuidedGatherForecast();
                details.Add(game.GuidedRegionName() + ". The land offers about " + GuidedAmount(yield.Food) + " food, " + GuidedAmount(yield.Wood) + " wood and " + GuidedAmount(yield.Salt) + " salt per gathering." +
                    (game.GuidedStorageEnabled ? " We can only carry what fits in our stores." : ""));
            }
            else if (command.StartsWith("guided-choice:", StringComparison.Ordinal) || command.StartsWith("guided-direct:", StringComparison.Ordinal) ||
                command.StartsWith("guided-neighbor:", StringComparison.Ordinal) || command.StartsWith("fantasy-diplomacy:", StringComparison.Ordinal) ||
                command.StartsWith("fantasy-commitment:", StringComparison.Ordinal) || command.StartsWith("guided-agriculture:", StringComparison.Ordinal))
            {
                guidedBriefTitle = "Your decision takes effect";
                details.Add(guidedResult);
                if (game.GuidedPreservedFood > before.Preserved)
                    details.Add(GuidedAmount(game.GuidedPreservedFood - before.Preserved) + " food has been preserved against ordinary spoilage.");
            }
            else
            {
                guidedBriefTitle = "Report for turn " + game.Turn;
                EconomyForecast balance = game.Encounters.LastPlayerEconomy;
                if (balance != null && game.Turn > 2)
                    details.Add("Food " + GuidedAmount(before.Food) + " to " + GuidedAmount(game.Player.Food) + ": " + GuidedAmount(balance.Upkeep) +
                        " eaten, " + GuidedAmount(balance.Spoilage) + " spoiled. Firewood used: " +
                        GuidedAmount(Math.Max(0, before.Wood - game.Player.Wood)) + ".");
            }
            string opportunity = game.GuidedOpportunityReport;
            bool newOpportunity = !String.IsNullOrEmpty(opportunity) && opportunity != before.OpportunityReport;
            if (newOpportunity) details.Insert(0, opportunity);
            var memory = game.GuidedMemory(game.World.Cells[game.Player.CellId].RegionId);
            bool memoryChanged = !move && memory != null && (memory.Name != before.LandName || memory.Home != before.Home);
            if (memoryChanged)
                details.Insert(0, "Your people now call this place " + memory.Name + ": " + memory.Meaning +
                    ". Repeated gathering builds knowledge that remains when you return.");
            string relation = game.GuidedRelationMemories.LastOrDefault() ?? "";
            bool relationChanged = relation.Length > 0 && relation != before.RelationMemory;
            if (relationChanged) details.Insert(0, relation);
            string[] worldNews = GuidedReportArchive.NeighborNews(game).Except(before.FantasyNews ?? new string[0]).ToArray();
            bool neighborsChanged = worldNews.Length > 0;
            string travelNews = GuidedReportArchive.TravelNews(game, before.Turn);
            guidedReportJourneyId = travelNews.Length == 0 ? "" : game.Turn == 4 ? "rumor-dwarf" : "rumor-elf";
            string[] newOffers = GuidedReportArchive.PromiseOffers(game).Except(before.PromiseOffers ?? new string[0]).ToArray();
            FantasyCommitmentInfo offer = game.FantasyCommitments.FirstOrDefault(p => newOffers.Contains(p.Id));
            guidedReportPromisePartner = offer == null ? -1 : offer.PartnerBandId;
            if (offer != null)
            {
                details.Insert(0, "An optional promise is offered: " + offer.Title + ". Read its supplies, deadline and reward before accepting. You need not take it on.");
                guidedBriefTitle = "A chance to earn their trust";
            }
            if (travelNews.Length > 0)
            {
                details.Insert(0, travelNews);
                guidedBriefTitle = game.Turn == 4 ? "Word from the high grounds" : "Word from the deep woods";
            }
            if (neighborsChanged)
            {
                details.InsertRange(0, worldNews.Reverse().Take(2));
                guidedBriefTitle = GuidedFantasyHeadline(worldNews.Last());
                if (command.StartsWith("fantasy-commitment:", StringComparison.Ordinal))
                    guidedBriefTitle = GuidedReportArchive.CommitmentTitle(game, command);
            }
            bool promiseBroken = game.FantasyCommitments.Any(p => p.Status == "Expired" && (before.ActivePromises ?? new string[0]).Contains(p.Id));
            if (promiseBroken) guidedBriefTitle = "A promise has been broken";
            string[] farmNews = game.GuidedAgricultureNews.Concat(game.GuidedHarvestLegacyNews).Except(before.AgricultureNews ?? new string[0]).ToArray();
            bool firstHarvest = before.AgricultureHarvests == 0 && game.GuidedAgricultureSites.Any(s => s.CompletedHarvests > 0);
            bool harvestDiscussion = game.GuidedHarvestLegacyAvailable && !before.HarvestLegacyAvailable;
            guidedReportFarming = farmNews.Length > 0 && (firstHarvest || harvestDiscussion || command.StartsWith("guided-agriculture:", StringComparison.Ordinal) ||
                command.StartsWith("guided-choice:agriculture", StringComparison.Ordinal) || command.StartsWith("guided-choice:harvest-legacy:", StringComparison.Ordinal));
            if (guidedReportFarming)
            {
                details.InsertRange(0, farmNews.Reverse().Take(2));
                guidedBriefTitle = firstHarvest ? "The first harvest is ready" : harvestDiscussion ? "What should the harvest leave behind?" : "A new way to feed the households";
                if (command.StartsWith("guided-choice:harvest-legacy:", StringComparison.Ordinal))
                    guidedBriefTitle = command.EndsWith(":teach", StringComparison.Ordinal) ? "Growing knowledge to carry" :
                        command.EndsWith(":store", StringComparison.Ordinal) ? "Room for another harvest" : "A harvest shared";
                guidedReportJourneyId = ""; guidedReportPromisePartner = -1;
            }
            bool adviserChosen = game.GuidedSecondAdviserTitle != before.SecondAdviser && !String.IsNullOrEmpty(game.GuidedSecondAdviserTitle);
            if (adviserChosen)
                details.Insert(0, game.GuidedSecondAdviserTitle + " joins your counsel. " + game.GuidedSecondAdviserCounsel);
            if (populationChanged) details.Add("Your people: " + before.Population + " to " + game.Player.Population + ".");
            if (arrivals.Length > 0)
                details.Add("New sightings: " + String.Join(", ", arrivals.GroupBy(b => b.Kind).Take(2).Select(g => g.Sum(b => b.Count) + " " + g.Key.ToString().ToLowerInvariant()).ToArray()) + ".");
            else if (departures > 0) details.Add(departures + " animal " + (departures == 1 ? "group has" : "groups have") + " moved out of sight.");
            else if (movedAnimals > 0) details.Add(movedAnimals + " observed animal " + (movedAnimals == 1 ? "group changed" : "groups changed") + " ground this turn.");
            string concernKey; string concern = GuidedConcern(out concernKey);
            bool freshConcern = concernKey.Length > 0 && (concernKey != guidedLastConcern || game.Turn - guidedLastConcernTurn >= 4);
            bool recovered = concernKey.Length == 0 && guidedLastConcern.Length > 0;
            bool losses = game.Player.Population < before.Population && (command == "end" || command.StartsWith("guided-choice:hunt:", StringComparison.Ordinal));
            guidedReportIntent = losses ? GuidedReportIntent.PopulationLoss : promiseBroken ? GuidedReportIntent.Disagreement :
                guidedReportFarming ? (command.EndsWith(":share", StringComparison.Ordinal) ? GuidedReportIntent.Cooperation : GuidedReportIntent.Recovery) : newOpportunity ? GuidedReportIntent.Opportunity :
                memoryChanged ? GuidedReportIntent.LandMemory : recovered ? GuidedReportIntent.Recovery :
                neighborsChanged ? GuidedReportIntent.DecisionOutcome :
                relationChanged ? (command.EndsWith(":exclude", StringComparison.Ordinal) ? GuidedReportIntent.Disagreement : GuidedReportIntent.Cooperation) :
                gather ? GuidedReportIntent.Gathering : move ? GuidedReportIntent.Arrival : GuidedReportIntent.Situation;
            guidedKeyReport = newOpportunity || memoryChanged || relationChanged || neighborsChanged || adviserChosen || losses || freshConcern || recovered || travelNews.Length > 0 || offer != null || guidedReportFarming;
            if (concern.Length > 0) details.Insert(0, concern);
            else if (!move) details.Add(GuidedReserveSummary());
            if (freshConcern) guidedLastConcernTurn = game.Turn;
            guidedLastConcern = concernKey;
            bool lesson = game.Turn >= 3 && !guidedAnimalLesson;
            if (lesson)
            {
                guidedAnimalLesson = true; guidedBriefTitle = "The land is alive";
                details.Add("Animal counters mark roaming groups. Click one to learn what is there. Their movements and local food opportunities can open new choices.");
            }
            if (details.Count == 0) details.Add(GuidedReserveSummary());
            // The side report leads with changed conditions. Accounting and the
            // lasting record remain in Supplies and People & land.
            guidedBriefText = String.Join("\n\n", details.Take(3).ToArray());
            guidedReport = game.Turn == 2 && command == "end" || game.IsOver || lesson || freshConcern || recovered ||
                move || gather && game.Turn >= 3 || arrivals.Length > 0 || populationChanged ||
                newOpportunity || memoryChanged || relationChanged || neighborsChanged || adviserChosen || travelNews.Length > 0 || offer != null || guidedReportFarming;
            guidedAnimalCell = -1;
            guidedRoutineTurnReport = command == "end" && guidedReport && game.Turn >= 3 && !game.IsOver && !guidedKeyReport && !lesson && concernKey.Length == 0;
            // A hunt or other decision can arrive on the first harvest's turn.
            // Present the choice first, then restore the harvest explanation
            // once those decisions are resolved instead of silently losing it.
            if (guidedReportFarming && (firstHarvest || harvestDiscussion) && GuidedDecisionPending)
            {
                guidedDeferredHarvestTitle = guidedBriefTitle;
                guidedDeferredHarvestText = guidedBriefText;
            }
            else if (guidedDeferredHarvestTitle.Length > 0 && !GuidedDecisionPending && !game.BattleLocked && !game.IsOver)
            {
                guidedBriefTitle = guidedDeferredHarvestTitle; guidedBriefText = guidedDeferredHarvestText;
                guidedDeferredHarvestTitle = guidedDeferredHarvestText = "";
                guidedReport = guidedReportFarming = guidedKeyReport = true; guidedRoutineTurnReport = false;
                guidedReportJourneyId = ""; guidedReportPromisePartner = -1;
            }
            if (command == "end" && game.Turn > 2)
                guidedResult = "Food " + GuidedAmount(before.Food) + " \u2192 " + GuidedAmount(game.Player.Food) +
                    "  /  " + animals.Length + " animal groups observed  /  " + game.Influence + " influence" +
                    (game.GuidedStorageEnabled && game.LastGuidedStorageLoss.Any ? " / " + game.GuidedStorageLossSummary() : "");
            UpdateGuidedPointer(before.OpportunityReport, newOpportunity);
        }

        private string GuidedSituationAdvice(out string title)
        {
            title = guidedBriefTitle;
            if (commands.Count >= MaximumCommands) { title = "A full chronicle"; return guidedResult; }
            return String.IsNullOrEmpty(guidedBriefText) ? GuidedReserveSummary() : guidedBriefText;
        }

        private static string GuidedFantasyHeadline(string news)
        {
            string title = news ?? "News from neighboring peoples";
            if (title.StartsWith("Turn ", StringComparison.Ordinal))
            {
                int separator = title.IndexOf(':');
                if (separator >= 0) title = title.Substring(separator + 1).Trim();
            }
            int sentence = title.IndexOf('.');
            if (sentence > 0) title = title.Substring(0, sentence);
            if (title.Length > 60)
            {
                int space = title.LastIndexOf(' ', 57);
                title = title.Substring(0, space > 30 ? space : 57) + "...";
            }
            return title;
        }

        private void ToggleGuidedReport()
        {
            PinGuidedReport();
            if (GuidedDecisionPending) { OpenGuidedDecision(); return; }
            guidedReport = !guidedReport; guidedSupplies = guidedMenu = guidedPeople = false; guidedAnimalCell = -1;
            if (guidedReport) SpeakGuidedAdviser(); else StopFirstAdviserVoice();
        }

        private bool TryGuidedAnimalClick(PointF point)
        {
            int cell = map.PickUnitStack(point.X, point.Y);
            int id = map.PeekAnimal(point.X, point.Y);
            Beast selectedAnimal = game.Beasts.FirstOrDefault(b => b.Id == id && b.Count > 0 && game.Explored.Contains(b.CellId));
            if (selectedAnimal != null) cell = selectedAnimal.CellId;
            if (cell < 0 || !game.Explored.Contains(cell)) return false;
            Beast[] animals = game.Beasts.Where(b => b.Count > 0 && b.CellId == cell).OrderBy(b => b.Id).ToArray();
            if (animals.Length == 0) return false;
            guidedAnimalCell = cell; guidedAnimalIndex = Math.Max(0, Array.FindIndex(animals, b => b.Id == id));
            guidedReport = guidedSupplies = guidedMenu = guidedPeople = false; StopFirstAdviserVoice(); Invalidate(); return true;
        }

        private void DrawGuidedAnimalCard(Graphics g)
        {
            if (guidedAnimalCell < 0 || !game.Explored.Contains(guidedAnimalCell)) return;
            Beast[] animals = game.Beasts.Where(b => b.Count > 0 && b.CellId == guidedAnimalCell).OrderBy(b => b.Id).ToArray();
            if (animals.Length == 0) { guidedAnimalCell = -1; return; }
            guidedAnimalIndex = Math.Min(guidedAnimalIndex, animals.Length - 1);
            Beast animal = animals[guidedAnimalIndex];
            GuidedSheet(g, new RectangleF(24, 630, 380, 218));
            Typography.Line(g, animal.Count + " " + animal.Kind.ToString().ToLowerInvariant(), new RectangleF(44, 648, 290, 43), 28, MapPaper.Ink, TypeRole.Heading, true);
            GuidedButton(g, "\u00d7", new RectangleF(354, 643, 31, 29), delegate { guidedAnimalCell = -1; }, "Close wildlife details.");
            Typography.Draw(g, "Wild group in " + game.Place(animal.CellId) + ".\nMoves independently when turns end. Food opportunities may draw wildlife and people to the same region.", new RectangleF(46, 704, 337, 89), 18, MapPaper.Ink, TypeRole.Body);
            if (animals.Length > 1) GuidedButton(g, "Next group  " + (guidedAnimalIndex + 1) + "/" + animals.Length, new RectangleF(46, 803, 336, 30),
                delegate { guidedAnimalIndex = (guidedAnimalIndex + 1) % animals.Length; }, "Read each animal group sharing this place.");
        }
    }
}

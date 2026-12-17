using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    public static class FantasyCommitmentChecks
    {
        private static int checks;
        public static int Run()
        {
            checks = 0;
            CheckOffersAndLimits();
            CheckConservedDeliveries();
            CheckWoodlandPromise();
            CheckGoblinOutcomes();
            CheckGoblinProvisionUse();
            CheckBlockedSupplyDeadline();
            CheckDeadlinesAndLoss();
            return checks;
        }
        private static Game Create(bool commitments = true)
        {
            Game game = new Game(new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage(); game.EnableGuidedCloseContact();
            game.EnableGuidedFantasyPeoples(); game.EnableFantasyRelations();
            if (commitments) game.EnableFantasyCommitments();
            game.Turn = 12; Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "peace");
            Set(game, "guidedHouseholdOfferTurn", 100); Set(game, "guidedNextHuntOfferTurn", 100);
            IDictionary states = (IDictionary)Get(game, "guidedFantasy");
            foreach (DictionaryEntry entry in states) { Set(entry.Value, "Met", true); Set(entry.Value, "Chosen", true); }
            Set(game, "guidedContactChosen", true);
            var choices = (Dictionary<string, string>)Get(game, "fantasyStoryChoices");
            foreach (object story in (Array)Call(game, "FantasyStoryCatalog", game.GuidedDwarfBandId, game.GuidedElfBandId, game.GuidedGoblinBandId))
                choices.Add((string)Get(story, "Key"), "fixture");
            foreach (int partner in game.GuidedFantasyBandIds)
            {
                Call(game, "SetFantasyPeace", game.Player.Id, partner, "fixture peace");
                // Controlled in-person negotiation, not a natural meeting fixture.
                game.Bands[partner].CellId = game.Player.CellId;
                game.Bands[partner].Food = game.Bands[partner].Wood = game.Bands[partner].Salt = 0;
            }
            Call(game, "SetFantasyTruce", game.Player.Id, game.GuidedGoblinBandId, 4, "fixture truce");
            game.Player.Food = 280; game.Player.Wood = 40; game.Player.Salt = 30;
            Call(game, "SetGuidedInfluence", 8);
            return game;
        }
        private static string Id(Game game, string kind)
        { return kind + ":" + (kind == "supply" ? game.GuidedDwarfBandId : kind == "stewardship" ? game.GuidedElfBandId : game.GuidedGoblinBandId); }
        private static FantasyCommitmentInfo View(Game game, string kind) { return game.FantasyCommitments.Single(c => c.Id == Id(game, kind)); }
        private static void Home(Game game, string kind)
        { game.Player.CellId = game.GuidedPeopleHomeCell(View(game, kind).PartnerBandId); }
        private static void CheckOffersAndLimits()
        {
            Game legacy = Create(false);
            Check(legacy.FantasyCommitments.Length == 0 && legacy.FantasyCommitmentNews.Length == 0, "Legacy stories have no new contract ledger.");
            legacy.EnableFantasyCommitments();
            Check(!legacy.FantasyCommitmentsEnabled, "An old story cannot acquire new commitment rules mid-replay.");
            Game game = Create();
            Check(game.FantasyCommitments.Length == 3 && game.FantasyCommitments.All(c => c.Status == "Offered"), "Each peaceful met people offers its distinctive optional promise.");
            Check(game.FantasyCommitments.All(c => c.DestinationCellId == -1 && c.RegionId == -1 && c.DeadlineTurn == -1), "Offers do not leak the promised home coordinates.");
            int playerCell = game.Player.CellId;
            game.Player.CellId = game.World.Cells.First(c => c.IsLand && c.Id != playerCell && !c.Neighbors.Contains(playerCell)).Id;
            Check(!View(game, "supply").Actions[0].Enabled && View(game, "supply").Actions[0].Effect.Contains("Approach their band"),
                "A remembered meeting does not authorize making a new promise from afar.");
            int remoteInfluence = game.Influence; game.FantasyCommitmentAction(Id(game, "supply"), "accept");
            Check(game.Influence == remoteInfluence && View(game, "supply").Status == "Offered", "A remote acceptance cannot spend influence or start a hidden deadline.");
            game.Player.CellId = playerCell;
            object dwarfState = ((IDictionary)Get(game, "guidedFantasy"))[game.GuidedDwarfBandId];
            int originalHome = (int)Get(dwarfState, "HomeCell");
            Set(dwarfState, "HomeCell", game.World.Cells.First(c => !c.IsLand).Id);
            Check(!View(game, "supply").Actions[0].Enabled && View(game, "supply").Actions[0].Effect.Contains("no land route"),
                "Even an in-person offer cannot start a promise with an unreachable delivery ground.");
            game.FantasyCommitmentAction(Id(game, "supply"), "accept");
            Check(game.Influence == remoteInfluence && View(game, "supply").DestinationCellId == -1,
                "Rejecting an unreachable promise spends nothing and reveals no hidden destination.");
            Set(dwarfState, "HomeCell", originalHome);
            int influence = game.Influence, known = game.Explored.Count;
            for (int i = 0; i < 10; i++) { var read = game.FantasyCommitments; }
            Check(game.Influence == influence && game.Explored.Count == known && game.FantasyCommitmentNews.Length == 0, "Reading offers does not accept or reveal anything.");
            int home = game.GuidedPeopleHomeCell(game.GuidedDwarfBandId); HashSet<int> explored = new HashSet<int>(game.Explored);
            game.FantasyCommitmentAction(Id(game, "supply"), "accept");
            Check(game.Influence == influence - 1 && View(game, "supply").DeadlineTurn == 20, "Acceptance pays one influence and fixes an eight-turn deadline.");
            Check(game.Explored.Contains(home) && game.Explored.Except(explored).All(id => id == home), "Acceptance shares only the fixed rendezvous cell.");
            Check(View(game, "supply").DestinationCellId == home, "The accepted map goal exposes that rendezvous.");
            int paid = game.Influence; game.FantasyCommitmentAction(Id(game, "supply"), "accept");
            Check(game.Influence == paid && game.FantasyCommitments.Count(c => c.Id == Id(game, "supply")) == 1, "Repeated acceptance cannot duplicate the commitment.");
            game.FantasyCommitmentAction(Id(game, "stewardship"), "accept");
            Check(!View(game, "tribute").Actions.Single(a => a.Id == "accept").Enabled, "Only two promises may be active.");
            game.FantasyCommitmentAction(Id(game, "tribute"), "accept");
            Check(View(game, "tribute").Status == "Offered", "A disabled third acceptance does not secretly create state.");
            game.FantasyCommitmentAction(Id(game, "supply"), "abandon");
            Check(View(game, "supply").Status == "Cancelled" && View(game, "tribute").Actions[0].Enabled, "Releasing a promise frees a slot.");
            game.FantasyCommitmentAction(Id(game, "supply"), "accept");
            Check(View(game, "supply").Status == "Cancelled", "A released promise never becomes a repeatable influence or reward farm.");
        }
        private static void CheckConservedDeliveries()
        {
            Game game = Create(); string id = Id(game, "supply");
            game.FantasyCommitmentAction(id, "accept");
            game.Player.CellId = game.World.Cells.First(c => c.IsLand && c.RegionId != View(game, "supply").RegionId).Id;
            Check(!View(game, "supply").Actions.Single(a => a.Id == "fulfil").Enabled, "Supplies cannot teleport from a different region.");
            Home(game, "supply"); Band other = game.Bands[game.GuidedDwarfBandId];
            GuidedStorageLimit capacity = game.GuidedStorageCapacity(other.Id);
            other.Food = capacity.Food - 5; other.Wood = capacity.Wood - 3;
            double food = game.Player.Food, wood = game.Player.Wood, otherFood = other.Food, otherWood = other.Wood;
            int trust = game.GuidedTrust, score = game.FantasyRelationship(game.Player.Id, other.Id).Score;
            game.FantasyCommitmentAction(id, "fulfil");
            Check(game.Player.Food == food - 5 && game.Player.Wood == wood - 3 && other.Food == otherFood + 5 && other.Wood == otherWood + 3,
                "Partial deliveries conserve each resource and respect recipient storage.");
            Check(View(game, "supply").Status == "Active" && View(game, "supply").Progress.Contains("30 food") && View(game, "supply").Progress.Contains("9 wood"),
                "The ledger retains the exact unpaid remainder.");
            Check(game.GuidedTrust == trust && game.FantasyRelationship(game.Player.Id, other.Id).Score == score, "A partial delivery cannot claim the completion reward.");
            food = game.Player.Food; game.FantasyCommitmentAction(id, "fulfil");
            Check(game.Player.Food == food, "A recipient with no room cannot consume a duplicate gift.");
            other.Food = other.Wood = 0; double oldCapacity = game.GuidedStorageCapacity(game.Player.Id).Food;
            game.FantasyCommitmentAction(id, "fulfil");
            Check(View(game, "supply").Status == "Completed" && other.Food == 30 && other.Wood == 9, "The final delivery completes and transfers only what remained.");
            Check(game.FantasyRelationship(game.Player.Id, other.Id).Score == score + 20 && game.GuidedTrust == trust + 6, "Honoring the supply promise earns the displayed relationship and trust rewards.");
            Check(game.GuidedStorageCapacity(game.Player.Id).Food > oldCapacity, "Dwarf teaching creates an actual carrying-capacity benefit.");
            IDictionary states = (IDictionary)Get(game, "guidedFantasy");
            Check((int)Get(states[other.Id], "Reciprocity") == 2, "The dwarves remember two real favors for later reciprocal aid.");
            food = game.Player.Food; trust = game.GuidedTrust;
            game.FantasyCommitmentAction(id, "fulfil");
            Check(game.Player.Food == food && game.GuidedTrust == trust, "Completed deliveries cannot be repeated.");
        }
        private static void CheckWoodlandPromise()
        {
            Game game = Create(); string id = Id(game, "stewardship");
            game.FantasyCommitmentAction(id, "accept"); Home(game, "stewardship");
            Check(!View(game, "stewardship").Actions[0].Enabled, "Stewardship cannot finish before four full quiet turns.");
            game.Turn += 3; Call(game, "AdvanceFantasyCommitments");
            Check(View(game, "stewardship").Status == "Active", "Three quiet turns are insufficient.");
            game.Turn++; Call(game, "AdvanceFantasyCommitments");
            Check(View(game, "stewardship").Status == "Ready", "Four quiet turns and arrival make stewardship ready.");
            int influence = game.Influence, priorSkill = 0;
            ((Dictionary<string, int>)Get(game, "guidedHabitatExperience")).TryGetValue("woodland plants", out priorSkill);
            game.FantasyCommitmentAction(id, "fulfil");
            Check(View(game, "stewardship").Status == "Completed" && game.Influence == influence + 2, "Honoring stewardship earns two real influence.");
            Check(((Dictionary<string, int>)Get(game, "guidedHabitatExperience"))["woodland plants"] == Math.Min(6, priorSkill + 1), "Elf teaching adds real woodland-foraging knowledge.");
            Game broken = Create(); HomeForFixture(broken, broken.GuidedElfBandId); Call(broken, "VisitGuidedLand");
            broken.GuidedGather(); Set(broken, "guidedSurplusFood", 0.0);
            broken.FantasyCommitmentAction(Id(broken, "stewardship"), "accept");
            broken.GuidedGather();
            Check(View(broken, "stewardship").Status == "Expired", "A second gathering in the acceptance turn still breaks the promise despite deduplicated land memory.");
            int count = broken.FantasyCommitmentNews.Length;
            broken.Turn++; Call(broken, "AdvanceFantasyCommitments");
            Check(broken.FantasyCommitmentNews.Length == count, "A broken promise is reported and penalized only once.");
        }
        private static void HomeForFixture(Game game, int partner)
        { game.Player.CellId = game.GuidedPeopleHomeCell(partner); game.Bands[partner].CellId = game.Player.CellId; }
        private static void CheckGoblinOutcomes()
        {
            foreach (string action in new[] { "fulfil", "peace" })
            {
                Game game = Create(); string id = Id(game, "tribute");
                game.FantasyCommitmentAction(id, "accept"); Home(game, "tribute");
                int expiry = game.FantasyRelationship(game.Player.Id, game.GuidedGoblinBandId).TruceUntil;
                Check(expiry >= View(game, "tribute").DeadlineTurn, "A provision promise holds the goblin truce through its payment deadline.");
                int influence = game.Influence; double food = game.Player.Food, salt = game.Player.Salt;
                game.FantasyCommitmentAction(id, action); FantasyRelationInfo relation = game.FantasyRelationship(game.Player.Id, game.GuidedGoblinBandId);
                Check(View(game, "tribute").Status == "Completed" && game.Player.Food == food - 30 && game.Player.Salt == salt - 8, "The goblin bargain consumes the promised provisions.");
                Check(View(game, "tribute").ProvisionFoodUsed == 30 && View(game, "tribute").ProvisionSaltUsed == 8 &&
                    game.Bands[game.GuidedGoblinBandId].Food == 0 && game.Bands[game.GuidedGoblinBandId].Salt == 0,
                    "Tribute use is recorded exactly instead of pretending to increase household reserves.");
                Check(!relation.AtWar, "Successful provisions keep the road peaceful.");
                if (action == "fulfil") Check(relation.TruceUntil == expiry + 6 && game.Influence == influence, "Regular completion extends the existing truce by six full turns.");
                else Check(relation.TruceUntil < game.Turn && game.Influence == influence - 1, "The alternative spends one additional influence for lasting peace.");
            }
        }
        private static void CheckGoblinProvisionUse()
        {
            Game game = Create(); string id = Id(game, "tribute");
            game.FantasyCommitmentAction(id, "accept"); Home(game, "tribute");
            Band goblin = game.Bands[game.GuidedGoblinBandId];
            GuidedStorageLimit beforeLoss = game.GuidedStorageCapacity(goblin.Id);
            goblin.Food = beforeLoss.Food; goblin.Salt = beforeLoss.Salt;
            goblin.Population = 2; Call(game, "NormalizeGuidedStorage", goblin);
            double recipientFood = goblin.Food, recipientSalt = goblin.Salt;
            Check(recipientFood == game.GuidedStorageCapacity(goblin.Id).Food && recipientSalt == game.GuidedStorageCapacity(goblin.Id).Salt,
                "The casualty fixture leaves both goblin stores full at their smaller population capacity.");
            int relation = game.FantasyRelationship(game.Player.Id, goblin.Id).Score;
            game.Player.Food = 0; game.Player.Salt = 8;
            Check(!View(game, "tribute").Actions.First(a => a.Id == "fulfil").Enabled && View(game, "tribute").DeliverySalt == 0,
                "Salt cannot be consumed before any meal food has been provided.");
            game.FantasyCommitmentAction(id, "fulfil");
            Check(game.Player.Salt == 8 && View(game, "tribute").ProvisionSaltUsed == 0, "A disabled salt-only attempt has no effect.");
            game.Player.Food = 10; game.Player.Salt = 8;
            FantasyCommitmentInfo preview = View(game, "tribute");
            Check(preview.DeliveryFood == 10 && Near(preview.DeliverySalt, 8.0 / 3) && preview.Actions.First(a => a.Id == "fulfil").Enabled,
                "Full goblin stores accept meal provisions, with salt proportional to ten food.");
            Check(!preview.Actions.First(a => a.Id == "peace").Enabled, "A partial meal cannot claim the final peace agreement.");
            double playerFood = game.Player.Food, playerSalt = game.Player.Salt;
            for (int i = 0; i < 4; i++) View(game, "tribute");
            Check(game.Player.Food == playerFood && game.Player.Salt == playerSalt && View(game, "tribute").ProvisionFoodUsed == 0,
                "Repeated provision forecasts never spend or consume resources.");
            game.FantasyCommitmentAction(id, "fulfil");
            FantasyCommitmentInfo first = View(game, "tribute");
            Check(Near(playerFood + recipientFood - game.Player.Food - goblin.Food, first.ProvisionFoodUsed) &&
                Near(playerSalt + recipientSalt - game.Player.Salt - goblin.Salt, first.ProvisionSaltUsed),
                "Total food and salt stock loss equals the exact recorded meal use.");
            Check(first.ProvisionFoodUsed == 10 && Near(first.ProvisionSaltUsed, 8.0 / 3) && first.Progress.Contains("Meals used 10 food"),
                "The visible ledger records actual partial meal use.");
            Check(game.FantasyRelationship(game.Player.Id, goblin.Id).Score == relation, "No relationship reward is granted for a partial meal.");
            game.Player.Food = 20; game.Player.Salt = 0;
            game.FantasyCommitmentAction(id, "fulfil");
            FantasyCommitmentInfo second = View(game, "tribute");
            Check(second.ProvisionFoodUsed == 30 && Near(second.ProvisionSaltUsed, 8.0 / 3) && second.Status == "Active",
                "A second partial food delivery leaves its salt preparation payment outstanding.");
            game.Player.Food = 0; game.Player.Salt = 8 - second.ProvisionSaltUsed;
            preview = View(game, "tribute");
            Check(preview.DeliveryFood == 0 && Near(preview.DeliverySalt, game.Player.Salt) && preview.Actions.First(a => a.Id == "peace").Enabled,
                "Previously supplied food allows the last salt payment when no food remains to deliver.");
            int influence = game.Influence;
            game.FantasyCommitmentAction(id, "peace");
            FantasyCommitmentInfo complete = View(game, "tribute");
            Check(complete.Status == "Completed" && complete.ProvisionFoodUsed == 30 && Near(complete.ProvisionSaltUsed, 8),
                "Multiple partial provisions finish with exactly thirty food and eight salt consumed.");
            Check(goblin.Food == recipientFood && goblin.Salt == recipientSalt && game.Player.Food == 0 && Near(game.Player.Salt, 0),
                "A full recipient never loses or gains hidden reserves while all remaining player provisions are used.");
            Check(game.Influence == influence - 1 && !game.FantasyRelationship(game.Player.Id, goblin.Id).AtWar &&
                game.FantasyRelationship(game.Player.Id, goblin.Id).Score == relation + 18,
                "The final payment spends the stated influence and grants peace and relations only once.");
            game.FantasyCommitmentAction(id, "fulfil"); game.FantasyCommitmentAction(id, "accept");
            Check(View(game, "tribute").Status == "Completed" && game.Influence == influence - 1 &&
                Near(View(game, "tribute").ProvisionSaltUsed, 8), "Finished meal promises cannot consume twice or be renewed for reward farming.");
        }
        private static bool Near(double a, double b) { return Math.Abs(a - b) < .000001; }
        private static void CheckBlockedSupplyDeadline()
        {
            foreach (bool partial in new[] { false, true })
            {
                Game game = Create(); string id = Id(game, "supply");
                game.FantasyCommitmentAction(id, "accept"); Home(game, "supply");
                Band dwarf = game.Bands[game.GuidedDwarfBandId];
                GuidedStorageLimit capacity = game.GuidedStorageCapacity(dwarf.Id);
                dwarf.Food = capacity.Food - (partial ? 5 : 0); dwarf.Wood = capacity.Wood - (partial ? 3 : 0);
                if (partial) game.FantasyCommitmentAction(id, "fulfil");
                Check(View(game, "supply").Progress.Contains("released without reward or penalty"),
                    "Blocked delivery effort explains its fair deadline outcome before the deadline.");
                if (partial)
                {
                    game.Player.CellId = game.World.Cells.First(c => c.IsLand && c.RegionId != View(game, "supply").RegionId).Id;
                    game.Player.Food = game.Player.Wood = 0;
                }
                int relation = game.FantasyRelationship(game.Player.Id, dwarf.Id).Score, trust = game.GuidedTrust, influence = game.Influence;
                double food = game.Player.Food, wood = game.Player.Wood, recipientFood = dwarf.Food, recipientWood = dwarf.Wood;
                double carrying = game.GuidedStorageCapacity(game.Player.Id).Food;
                game.Turn = View(game, "supply").DeadlineTurn + 1; Call(game, "AdvanceFantasyCommitments");
                Check(View(game, "supply").Status == "Cancelled" && game.FantasyRelationship(game.Player.Id, dwarf.Id).Score == relation && game.GuidedTrust == trust,
                    partial ? "A begun supply delivery is released if full recipient stores block its remaining balance." :
                    "Arriving with the full balance qualifies for release when the recipient cannot store it.");
                Check(game.Player.Food == food && game.Player.Wood == wood && dwarf.Food == recipientFood && dwarf.Wood == recipientWood,
                    "Deadline release neither returns prior gifts nor consumes undelivered supplies.");
                Check(game.GuidedStorageCapacity(game.Player.Id).Food == carrying &&
                    (int)Get(((IDictionary)Get(game, "guidedFantasy"))[dwarf.Id], "Reciprocity") == 0,
                    "A capacity-blocked release grants no carrying knowledge or reciprocal favors.");
                int reports = game.FantasyCommitmentNews.Length;
                game.FantasyCommitmentAction(id, "fulfil"); game.FantasyCommitmentAction(id, "accept");
                game.Turn++; Call(game, "AdvanceFantasyCommitments");
                Check(game.FantasyCommitmentNews.Length == reports && game.Influence == influence && View(game, "supply").Status == "Cancelled",
                    "A released promise cannot repeat its outcome or be reopened for a free reward.");
            }
            foreach (string caseName in new[] { "absent", "empty-handed", "room-after-partial" })
            {
                Game game = Create(); string id = Id(game, "supply");
                game.FantasyCommitmentAction(id, "accept"); Home(game, "supply");
                Band dwarf = game.Bands[game.GuidedDwarfBandId];
                if (caseName == "room-after-partial")
                { game.Player.Food = 5; game.Player.Wood = 3; game.FantasyCommitmentAction(id, "fulfil"); }
                else
                {
                    GuidedStorageLimit capacity = game.GuidedStorageCapacity(dwarf.Id);
                    dwarf.Food = capacity.Food; dwarf.Wood = capacity.Wood;
                }
                if (caseName == "empty-handed") game.Player.Food = game.Player.Wood = 0;
                else game.Player.CellId = game.World.Cells.First(c => c.IsLand && c.RegionId != View(game, "supply").RegionId).Id;
                int relation = game.FantasyRelationship(game.Player.Id, dwarf.Id).Score, trust = game.GuidedTrust;
                game.Turn = View(game, "supply").DeadlineTurn + 1; Call(game, "AdvanceFantasyCommitments");
                Check(View(game, "supply").Status == "Expired" && game.FantasyRelationship(game.Player.Id, dwarf.Id).Score == relation - 15 && game.GuidedTrust == trust - 3,
                    "Neglected supplies still expire normally: " + caseName + ".");
            }
        }
        private static void CheckDeadlinesAndLoss()
        {
            Game late = Create(); string id = Id(late, "supply");
            late.FantasyCommitmentAction(id, "accept"); Home(late, "supply");
            int deadline = View(late, "supply").DeadlineTurn;
            late.Turn = deadline; Call(late, "AdvanceFantasyCommitments");
            Check(View(late, "supply").Status == "Ready", "The displayed deadline includes its final turn.");
            int score = late.FantasyRelationship(late.Player.Id, late.GuidedDwarfBandId).Score;
            late.Turn++; Call(late, "AdvanceFantasyCommitments");
            Check(View(late, "supply").Status == "Expired" && late.FantasyRelationship(late.Player.Id, late.GuidedDwarfBandId).Score == score - 15, "A missed deadline expires and worsens the relationship.");
            int news = late.FantasyCommitmentNews.Length;
            late.Turn++; Call(late, "AdvanceFantasyCommitments");
            Check(late.FantasyCommitmentNews.Length == news, "Expiration creates one report, not an endless warning.");
            Game lost = Create(); id = Id(lost, "supply");
            lost.FantasyCommitmentAction(id, "accept"); lost.Bands[lost.GuidedDwarfBandId].Population = 0;
            double food = lost.Player.Food; int trust = lost.GuidedTrust;
            lost.FantasyCommitmentAction(id, "fulfil");
            Check(lost.Player.Food == food, "No supplies can be delivered to a dead partner.");
            lost.Turn++; Call(lost, "AdvanceFantasyCommitments");
            Check(View(lost, "supply").Status == "Cancelled" && lost.GuidedTrust == trust, "The fall of a partner releases the promise without blaming the player.");
        }
        private static object Get(object instance, string field)
        { return instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(instance); }
        private static void Set(object instance, string field, object value)
        { instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(instance, value); }
        private static object Call(object instance, string method, params object[] values)
        { return instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(instance, values); }
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    }
}

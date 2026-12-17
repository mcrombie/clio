using System;
using System.Collections.Generic;
using System.Linq;

namespace Clio.Simulation
{
    public sealed class FantasyCommitmentInfo
    {
        public readonly string Id, Title, Description, Status, Progress;
        public readonly int PartnerBandId, DestinationCellId, RegionId, DeadlineTurn;
        public readonly double DeliveryFood, DeliverySalt, DeliveryWood;
        public readonly double ProvisionFoodUsed, ProvisionSaltUsed;
        public readonly GuidedDecisionOption[] Actions;
        internal FantasyCommitmentInfo(string id, int partner, string title, string description, string status, string progress,
            int destination, int region, int deadline, GuidedDecisionOption[] actions, double deliveryFood, double deliverySalt, double deliveryWood,
            double provisionFoodUsed, double provisionSaltUsed)
        { Id = id; PartnerBandId = partner; Title = title; Description = description; Status = status; Progress = progress;
          DestinationCellId = destination; RegionId = region; DeadlineTurn = deadline; Actions = actions;
          DeliveryFood = deliveryFood; DeliverySalt = deliverySalt; DeliveryWood = deliveryWood;
          ProvisionFoodUsed = provisionFoodUsed; ProvisionSaltUsed = provisionSaltUsed; }
    }

    public sealed partial class Game
    {
        private sealed class FantasyCommitmentState
        {
            internal string Id, Kind, Status = "Active", Reason = "";
            internal int Partner, Cell, Region, Accepted, Deadline, Gatherings;
            internal double Food, Wood, Salt;
            internal double FoodUsed, SaltUsed;
        }
        public bool FantasyCommitmentsEnabled { get; private set; }
        private readonly Dictionary<string, FantasyCommitmentState> fantasyCommitments =
            new Dictionary<string, FantasyCommitmentState>(StringComparer.Ordinal);
        private readonly List<string> fantasyCommitmentNews = new List<string>();
        private int fantasyCommitmentLastTurn = -1;

        public string EnableFantasyCommitments()
        {
            if (FantasyCommitmentsEnabled) return "The neighboring peoples already offer voluntary promises.";
            if (!FantasyRelationsEnabled || Turn != 1) return "Start a new story to make promises with map destinations.";
            FantasyCommitmentsEnabled = true;
            return "Known neighbors can offer voluntary supply and stewardship promises. Accepting one costs one influence.";
        }
        public string[] FantasyCommitmentNews { get { return fantasyCommitmentNews.ToArray(); } }

        // Derived offers are not accepted, timed or announced by UI inspection.
        // Only commands and the turn/action hooks change contract state.
        public FantasyCommitmentInfo[] FantasyCommitments
        {
            get
            {
                if (!FantasyCommitmentsEnabled) return new FantasyCommitmentInfo[0];
                List<FantasyCommitmentInfo> result = new List<FantasyCommitmentInfo>();
                foreach (int id in GuidedFantasyBandIds)
                {
                    if (!GuidedHasMetPeople(id)) continue;
                    string kind = FantasyCommitmentKind(id), key = kind + ":" + id;
                    FantasyCommitmentState state;
                    if (fantasyCommitments.TryGetValue(key, out state)) result.Add(FantasyCommitmentView(state, false));
                    else if (FantasyCanOfferCommitment(id)) result.Add(FantasyCommitmentView(FantasyNewCommitment(id), true));
                }
                return result.ToArray();
            }
        }

        private string FantasyCommitmentKind(int id)
        { return PeopleOf(Bands[id]) == FantasyPeople.Dwarf ? "supply" : PeopleOf(Bands[id]) == FantasyPeople.Elf ? "stewardship" : "tribute"; }
        private bool FantasyCanOfferCommitment(int id)
        {
            if (!FantasyCommitmentsEnabled || IsOver || Turn < 8 || !GuidedHasMetPeople(id) || Bands[id].Population <= 0) return false;
            FantasyRelationInfo relation = FantasyRelationship(Player.Id, id);
            return relation != null && !relation.AtWar && (PeopleOf(Bands[id]) != FantasyPeople.Goblin || relation.TruceUntil >= Turn);
        }
        private FantasyCommitmentState FantasyNewCommitment(int partner)
        {
            string kind = FantasyCommitmentKind(partner);
            int cell = GuidedPeopleHomeCell(partner), region = World.Cells[cell].RegionId;
            return new FantasyCommitmentState { Id = kind + ":" + partner, Kind = kind, Partner = partner, Cell = cell, Region = region,
                Accepted = Turn, Deadline = Turn + (kind == "tribute" ? 6 : 8),
                Gatherings = FantasyCommitmentGatherings(region), Food = kind == "supply" ? 35 : kind == "tribute" ? 30 : 0,
                Wood = kind == "supply" ? 12 : 0, Salt = kind == "tribute" ? 8 : 0 };
        }
        private int FantasyCommitmentGatherings(int region)
        { GuidedMemoryState memory; return guidedLandMemories.TryGetValue(region, out memory) ? memory.Gatherings : 0; }
        private bool FantasyCommitmentOpen(FantasyCommitmentState state) { return state.Status == "Active"; }
        private bool FantasyCommitmentHere(FantasyCommitmentState state) { return World.Cells[Player.CellId].RegionId == state.Region; }
        private bool FantasyCommitmentReachable(FantasyCommitmentState state)
        {
            int[] route = GuidedJourneyRoute(Player.CellId, state.Cell, null);
            if (route.Length == 0) return false;
            int transitions = 0;
            for (int i = 1; i < route.Length; i++)
                if (World.Cells[route[i - 1]].RegionId != World.Cells[route[i]].RegionId) transitions++;
            // Leave two turns beyond the regional journey for provisioning.
            // Shared woodland recovery may run while the player travels.
            return transitions <= state.Deadline - state.Accepted - 2;
        }
        private bool FantasyCommitmentReady(FantasyCommitmentState state)
        {
            if (!FantasyCommitmentOpen(state) || Turn > state.Deadline || !FantasyCommitmentHere(state) || Bands[state.Partner].Population <= 0) return false;
            if (state.Kind == "stewardship") return Turn - state.Accepted >= 4 && FantasyCommitmentGatherings(state.Region) == state.Gatherings;
            GuidedStorageGain offered = FantasyCommitmentDelivery(state);
            return offered.Food > 0 || offered.Salt > 0 || offered.Wood > 0;
        }
        private GuidedStorageGain FantasyCommitmentDelivery(FantasyCommitmentState state)
        {
            if (state.Kind == "tribute")
            {
                // A one-off provision promise pays for the road watch's meals,
                // not an addition to its household stores. Salt is preparation
                // material and cannot get ahead of the food already supplied.
                // Both uses are recorded, so nothing is discarded or conjured
                // into a larger storage allowance when population falls.
                double food = Math.Min(state.Food, Math.Max(0, Player.Food));
                double saltForFood = Math.Max(0, (30 - state.Food + food) * 8 / 30 - (8 - state.Salt));
                double salt = Math.Min(state.Salt, Math.Min(Math.Max(0, Player.Salt), saltForFood));
                return new GuidedStorageGain(food, salt, 0, food, salt, 0);
            }
            return GuidedStorageForecast(state.Partner, Math.Min(state.Food, Math.Max(0, Player.Food)),
                Math.Min(state.Salt, Math.Max(0, Player.Salt)), Math.Min(state.Wood, Math.Max(0, Player.Wood)));
        }
        private bool FantasySupplyDeadlineRelease(FantasyCommitmentState state)
        {
            if (state.Kind != "supply" || !FantasyCommitmentOpen(state) || Bands[state.Partner].Population <= 0) return false;
            GuidedStorageGain room = GuidedStorageForecast(state.Partner, state.Food, 0, state.Wood);
            bool blocked = room.Food + .00001 < state.Food || room.Wood + .00001 < state.Wood;
            bool begun = state.Food < 35 - .00001 || state.Wood < 12 - .00001;
            bool broughtBalance = FantasyCommitmentHere(state) && Player.Food + .00001 >= state.Food && Player.Wood + .00001 >= state.Wood;
            return blocked && (begun || broughtBalance);
        }
        private string FantasyCommitmentTitle(FantasyCommitmentState state)
        { return state.Kind == "supply" ? "A promise for the high hearth" : state.Kind == "stewardship" ? "Let the woodland breathe" : "Provisions for a quiet road"; }
        private string FantasyCommitmentDescription(FantasyCommitmentState state)
        {
            if (state.Kind == "supply") return "Bring 35 food and 12 wood within eight turns. Partial deliveries count. Completion: +20 relations, +6 trust, two remembered favors and food-keeping capacity (non-stacking). If their stores block the balance at the deadline, an earlier partial delivery or your arrival with the full balance releases the promise without reward or penalty. Prior deliveries remain theirs.";
            if (state.Kind == "stewardship") return "Leave the elves' agreed woodland region ungathered and unhunted for four full turns, then visit it and honor the promise before turn " +
                state.Deadline + ". Gathering there before completion breaks the promise. Completion earns +18 relations, +5 trust, two influence and woodland-foraging knowledge (up to +2 percentage points, capped).";
            return "Provide 30 food and 8 salt for the goblins' road-watch meals within six turns. Supplies are used directly, even when their stores are full; salt deliveries follow food supplied. Acceptance holds the truce through the deadline. Completion earns +18 relations and six more turns of truce; pay one extra influence at final delivery for lasting peace instead.";
        }
        private FantasyCommitmentInfo FantasyCommitmentView(FantasyCommitmentState state, bool offered)
        {
            string status = offered ? "Offered" : FantasyCommitmentReady(state) ? "Ready" : state.Status;
            string progress = offered ? "Optional. Accept for 1 influence; the agreed destination is shared only after acceptance." :
                !FantasyCommitmentOpen(state) ? state.Reason :
                state.Kind == "stewardship" ? Math.Min(4, Math.Max(0, Turn - state.Accepted)) + "/4 quiet turns. " +
                    (FantasyCommitmentHere(state) ? "You are in the agreed woodland." : "Return to the agreed woodland to complete the promise.") :
                "Still owed: " + GuidedNumber(state.Food) + " food" + (state.Kind == "supply" ? ", " + GuidedNumber(state.Wood) + " wood." : ", " + GuidedNumber(state.Salt) + " salt.") +
                    (FantasyCommitmentHere(state) ? " You are at the delivery region." : " Travel to the agreed delivery region.");
            if (!offered && FantasyCommitmentOpen(state)) progress += " Due by the end of turn " + state.Deadline + ".";
            if (!offered && FantasySupplyDeadlineRelease(state))
                progress += " Their stores block completion. If still blocked at the deadline, the promise is released without reward or penalty.";
            if (!offered && state.Kind == "tribute" && state.Status != "Completed" && state.FoodUsed + state.SaltUsed > 0)
                progress += " Meals used " + GuidedNumber(state.FoodUsed) + " food and " + GuidedNumber(state.SaltUsed) + " salt.";
            List<GuidedDecisionOption> actions = new List<GuidedDecisionOption>();
            if (offered) actions.Add(FantasyCommitmentOption(state, "accept", "Make the promise", "Accept this optional commitment.", "Costs 1 influence. At most two promises can be active."));
            else if (FantasyCommitmentOpen(state))
            {
                string delivery = state.Kind == "stewardship" ? "Complete the woodland promise." : FantasyCommitmentDeliveryText(state);
                actions.Add(FantasyCommitmentOption(state, "fulfil", state.Kind == "stewardship" ? "Honor the promise" : "Deliver supplies", delivery,
                    state.Kind == "tribute" ? "After the final delivery: +18 relations and six more turns of truce." : state.Kind == "supply" ?
                    "After the final delivery: +20 relations, +6 trust, two remembered favors and food-keeping capacity." :
                    "+18 relations, +5 trust, 2 influence and woodland-foraging knowledge."));
                if (state.Kind == "tribute") actions.Add(FantasyCommitmentOption(state, "peace", "Deliver and make peace", delivery,
                    "Complete the entire remaining delivery and spend 1 additional influence. +18 relations and lasting peace."));
                actions.Add(FantasyCommitmentOption(state, "abandon", "Release the promise", "Stop pursuing this commitment.",
                    "Lose 8 relations and 2 trust. Supplies already delivered are not returned."));
            }
            GuidedStorageGain currentDelivery = !offered && FantasyCommitmentOpen(state) && state.Kind != "stewardship" ? FantasyCommitmentDelivery(state) : null;
            return new FantasyCommitmentInfo(state.Id, state.Partner, FantasyCommitmentTitle(state), FantasyCommitmentDescription(state), status, progress,
                offered ? -1 : state.Cell, offered ? -1 : state.Region, offered ? -1 : state.Deadline, actions.ToArray(),
                currentDelivery == null ? 0 : currentDelivery.Food, currentDelivery == null ? 0 : currentDelivery.Salt, currentDelivery == null ? 0 : currentDelivery.Wood,
                state.FoodUsed, state.SaltUsed);
        }
        private string FantasyCommitmentDeliveryText(FantasyCommitmentState state)
        {
            GuidedStorageGain offered = FantasyCommitmentDelivery(state);
            if (state.Kind == "tribute")
                return "Provide now: " + GuidedNumber(offered.Food) + " food and " + GuidedNumber(offered.Salt) +
                    " salt. These exact amounts leave your stores: food is eaten by the road watch and salt used preparing its meals. Their stored reserves do not change. Partial deliveries count.";
            return "Deliver now: " + GuidedNumber(offered.Food) + " food, " + GuidedNumber(offered.Salt) + " salt and " + GuidedNumber(offered.Wood) +
                " wood. These exact amounts leave your stores and enter theirs. Any undeliverable remainder stays with you." +
                (FantasySupplyDeadlineRelease(state) ? " If their stores still block completion at the deadline, this promise is released without reward or penalty." : "");
        }
        private GuidedDecisionOption FantasyCommitmentOption(FantasyCommitmentState state, string action, string title, string description, string effect)
        {
            string reason = FantasyCommitmentReason(state, action);
            return new GuidedDecisionOption(action, title, description, effect + (reason.Length == 0 ? "" : " " + reason), reason.Length == 0);
        }
        private string FantasyCommitmentReason(FantasyCommitmentState state, string action)
        {
            if (!FantasyCommitmentsEnabled || !GuidedHasMetPeople(state.Partner)) return "Meet these people first.";
            if (IsOver || Bands[state.Partner].Population <= 0) return "There is no living partner to receive this promise.";
            if (BattleLocked) return "Finish the battle first.";
            if (PendingGuidedDecision != null) return "Answer the current story decision first.";
            if (action == "accept")
            {
                if (fantasyCommitments.ContainsKey(state.Id)) return "This promise has already been considered.";
                if (!FantasyCanOfferCommitment(state.Partner)) return "A peaceful relationship is required; goblins also require an active truce.";
                if (!GuidedBandsWithinMeetingDistance(Player.Id, state.Partner)) return "Approach their band to agree to this promise.";
                if (!FantasyCommitmentReachable(state)) return "The agreed grounds are too far away or have no land route within this promise's deadline.";
                if (state.Kind == "stewardship" && GuidedAgricultureEnabled && agricultureSites.Any(s => !s.Abandoned && s.Region == state.Region && (s.Growing || s.Running)))
                    return "Pause cultivation and let the current crop finish before promising untouched woodland.";
                if (fantasyCommitments.Values.Count(FantasyCommitmentOpen) >= 2) return "Complete or release a promise before accepting a third.";
                if (Influence < 1) return "Accepting a promise needs one influence.";
                return "";
            }
            if (!fantasyCommitments.ContainsKey(state.Id) || !FantasyCommitmentOpen(state)) return "This promise is no longer active.";
            if (Turn > state.Deadline) return "The deadline has passed.";
            if (action == "abandon") return "";
            if (action != "fulfil" && action != "peace") return "Choose delivery, completion or release.";
            FantasyRelationInfo relation = FantasyRelationship(Player.Id, state.Partner);
            if (relation.AtWar) return "Agree to peace or a truce before attempting a delivery.";
            if (!FantasyCommitmentHere(state)) return "Travel to the agreed region first.";
            if (state.Kind == "stewardship")
            {
                if (action == "peace") return "This is a woodland promise.";
                if (FantasyCommitmentGatherings(state.Region) != state.Gatherings) return "Gathering broke the woodland promise.";
                if (Turn - state.Accepted < 4) return "Let the woodland rest for four full turns first.";
                return "";
            }
            GuidedStorageGain deliver = FantasyCommitmentDelivery(state);
            if (deliver.Food + deliver.Salt + deliver.Wood <= 0) return state.Kind == "tribute" ?
                "Bring the remaining food or salt. Salt can be provided only for food already supplied or delivered with it." :
                "You need deliverable supplies and the recipients need storage room.";
            if (action == "peace")
            {
                if (state.Kind != "tribute") return "Only the goblin provision promise has this peace option.";
                if (Influence < 1) return "Agreeing to lasting peace needs one additional influence.";
                if (deliver.Food + .00001 < state.Food || deliver.Salt + .00001 < state.Salt) return "Bring the entire remaining food and salt payment to conclude peace.";
            }
            return "";
        }

        public string FantasyCommitmentAction(string id, string action)
        {
            if (!FantasyCommitmentsEnabled || String.IsNullOrEmpty(id)) return "This story does not use voluntary promises.";
            FantasyCommitmentState state;
            if (!fantasyCommitments.TryGetValue(id, out state))
            {
                int partner = GuidedFantasyBandIds.FirstOrDefault(n => FantasyCommitmentKind(n) + ":" + n == id);
                if (!guidedFantasy.ContainsKey(partner) || FantasyCommitmentKind(partner) + ":" + partner != id) return "That promise is not available.";
                state = FantasyNewCommitment(partner);
            }
            string reason = FantasyCommitmentReason(state, action); if (reason.Length > 0) return reason;
            ResetGuidedStorageReport();
            if (action == "accept")
            {
                SetGuidedInfluence(Influence - 1); fantasyCommitments.Add(state.Id, state);
                if (state.Kind == "tribute") SetFantasyTruce(Player.Id, state.Partner, 6, "The goblin council will wait for the promised provisions through the delivery deadline.");
                // The partner shares one fixed rendezvous, not its current unit
                // position, surrounding terrain or its entire explored map.
                Explored.Add(state.Cell);
                if (CulturalPlaceNames)
                {
                    PlaceKnowledge place = KnownPlace(state.Partner, state.Cell);
                    if (place != null) AdoptPlaces(Player, state.Partner, new[] { place }, PlaceAcquisition.Shared);
                }
                FantasyCommitmentAnnounce(state, "Accepted. The agreed region is marked on your map; due by the end of turn " + state.Deadline + ".");
                return FantasyCommitmentTitle(state) + ": accepted for one influence.";
            }
            if (action == "abandon")
            {
                FinishFantasyCommitment(state, "Cancelled", "You released the promise; -8 relations and -2 trust.", -8, -2);
                return state.Reason;
            }
            if (state.Kind != "stewardship")
            {
                GuidedStorageGain deliver = FantasyCommitmentDelivery(state); Band recipient = Bands[state.Partner];
                Player.Food -= deliver.Food; Player.Salt -= deliver.Salt; Player.Wood -= deliver.Wood;
                if (state.Kind == "tribute") { state.FoodUsed += deliver.Food; state.SaltUsed += deliver.Salt; }
                else StoreGuidedResources(recipient, deliver.Food, deliver.Salt, deliver.Wood);
                state.Food = Math.Max(0, state.Food - deliver.Food); state.Salt = Math.Max(0, state.Salt - deliver.Salt); state.Wood = Math.Max(0, state.Wood - deliver.Wood);
                GuidedPreservedFood = Math.Min(GuidedPreservedFood, Player.Food);
                if (state.Food + state.Salt + state.Wood > .00001)
                {
                    string partial = state.Kind == "tribute" ? "The road watch used " + GuidedNumber(deliver.Food) + " food and " + GuidedNumber(deliver.Salt) +
                        " salt preparing its meals; stored reserves are unchanged." : "Delivered " + GuidedNumber(deliver.Food) + " food, " + GuidedNumber(deliver.Salt) + " salt and " + GuidedNumber(deliver.Wood) + " wood.";
                    partial += " The unpaid remainder is still due by turn " + state.Deadline + ".";
                    FantasyCommitmentAnnounce(state, partial); return partial;
                }
            }
            if (state.Kind == "supply")
            {
                GuidedFantasyState partner = guidedFantasy[state.Partner]; partner.Reciprocity += 2;
                if (GuidedNeighborBandId == state.Partner) guidedReciprocityCredit = partner.Reciprocity;
                guidedStorageKnowledge[Player.Id] = GuidedCarryingKnowledge(Player) | 1;
                FinishFantasyCommitment(state, "Completed", "The high hearth is supplied. +20 relations, +6 trust, two remembered favors and food-keeping carrying knowledge.", 20, 6);
            }
            else if (state.Kind == "stewardship")
            {
                int skill; guidedHabitatExperience.TryGetValue("woodland plants", out skill);
                guidedHabitatExperience["woodland plants"] = Math.Min(6, skill + 1);
                SetGuidedInfluence(Influence + 2);
                FinishFantasyCommitment(state, "Completed", "The woodland promise is honored. +18 relations, +5 trust, 2 influence and woodland-foraging knowledge (capped at six lessons).", 18, 5);
            }
            else
            {
                if (action == "peace") { SetGuidedInfluence(Influence - 1); SetFantasyPeace(Player.Id, state.Partner, "The completed provision promise becomes lasting peace."); }
                else SetFantasyTruce(Player.Id, state.Partner, Math.Max(Turn, FantasyRelationship(Player.Id, state.Partner).TruceUntil) - Turn + 6,
                    "The completed provision promise extends the quiet road by six turns.");
                string used = "The road watch's meals used " + GuidedNumber(state.FoodUsed) + " food and " + GuidedNumber(state.SaltUsed) + " salt; stored reserves are unchanged. ";
                FinishFantasyCommitment(state, "Completed", used + (action == "peace" ? "Lasting peace is agreed. +18 relations." :
                    "+18 relations and six more turns of truce."), 18, 0);
            }
            return state.Reason;
        }

        private void FantasyCommitmentAnnounce(FantasyCommitmentState state, string message)
        {
            string text = "Turn " + Turn + ": " + FantasyCommitmentTitle(state) + ". " + message;
            fantasyCommitmentNews.Add(text); if (fantasyCommitmentNews.Count > 32) fantasyCommitmentNews.RemoveAt(0);
            Log(text);
        }
        private void FinishFantasyCommitment(FantasyCommitmentState state, string status, string reason, int relations, int trust)
        {
            if (!FantasyCommitmentOpen(state)) return;
            state.Status = status; state.Reason = reason;
            if (Bands[state.Partner].Population > 0) ChangeFantasyRelation(Player.Id, state.Partner, relations, FantasyCommitmentTitle(state) + ": " + reason);
            GuidedTrust = Math.Max(0, Math.Min(100, GuidedTrust + trust));
            FantasyCommitmentAnnounce(state, reason);
        }
        private void AdvanceFantasyCommitments()
        {
            if (!FantasyCommitmentsEnabled || fantasyCommitmentLastTurn == Turn) return;
            fantasyCommitmentLastTurn = Turn;
            foreach (FantasyCommitmentState state in fantasyCommitments.Values.Where(FantasyCommitmentOpen).OrderBy(s => s.Id).ToArray())
            {
                if (Bands[state.Partner].Population <= 0)
                    FinishFantasyCommitment(state, "Cancelled", "The partner's band has fallen. The promise is released without penalty; supplies already delivered remain part of its history.", 0, 0);
                else if (state.Kind == "stewardship" && FantasyCommitmentGatherings(state.Region) != state.Gatherings)
                    FinishFantasyCommitment(state, "Expired", "Gathering broke the woodland promise. -15 relations and -3 trust.", -15, -3);
                else if (Turn > state.Deadline)
                {
                    if (FantasySupplyDeadlineRelease(state))
                        FinishFantasyCommitment(state, "Cancelled", "The dwarves could not store the remaining supplies despite your delivery effort. The deadline releases the promise without reward or penalty. Prior deliveries remain theirs.", 0, 0);
                    else FinishFantasyCommitment(state, "Expired", "The promised deadline passed. -15 relations and -3 trust; delivered supplies are not returned.", -15, -3);
                }
            }
        }
        private void CheckFantasyCommitmentGather(string action)
        {
            if (!FantasyCommitmentsEnabled || action != "gather" && action != "hunt") return;
            int region = World.Cells[Player.CellId].RegionId;
            // LearnGuidedGathering deliberately counts at most once per turn.
            // This explicit action hook also catches a second gather after a
            // same-turn acceptance, which that memory counter cannot represent.
            foreach (FantasyCommitmentState state in fantasyCommitments.Values.Where(s => FantasyCommitmentOpen(s) &&
                s.Kind == "stewardship" && s.Region == region).ToArray())
                FinishFantasyCommitment(state, "Expired", "Gathering or hunting broke the woodland promise. -15 relations and -3 trust.", -15, -3);
        }
    }
}

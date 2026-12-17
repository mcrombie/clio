using System;
using System.Collections.Generic;
using System.Linq;

namespace Clio.Simulation
{
    public sealed class FantasyRelationInfo
    {
        public readonly int FirstBandId, SecondBandId, Score, TruceUntil;
        public readonly string Status;
        public readonly bool AtWar;
        public readonly string[] Memories;
        internal FantasyRelationInfo(FantasyRelationState state, int turn, bool alive)
        {
            FirstBandId = state.First; SecondBandId = state.Second; Score = state.Score;
            TruceUntil = state.TruceUntil; AtWar = alive && state.War && state.TruceUntil < turn;
            Status = !alive ? "Dispersed" : state.TruceUntil >= turn ? "Truce" : AtWar ? "At war" :
                state.Alliance ? "Allied" : state.Score >= 35 ? "Friendly" : state.Score <= -35 ? "Hostile" :
                state.Score < 0 ? "Wary" : "Neutral";
            Memories = state.Memories.ToArray();
        }
    }

    internal sealed class FantasyRelationState
    {
        internal int First, Second, Score, TruceUntil = -1, LastExchange = -10, LastClash = -10, Battles;
        internal bool War, Alliance, ResumeWar;
        internal readonly List<string> Memories = new List<string>();
    }

    public sealed partial class Game
    {
        public bool FantasyRelationsEnabled { get; private set; }
        private int fantasyHumanBandId = -1, fantasyLastWorldTurn = -1;
        private readonly Dictionary<long, FantasyRelationState> fantasyRelations = new Dictionary<long, FantasyRelationState>();
        private readonly List<string> fantasyWorldNews = new List<string>();
        private readonly Dictionary<int, int> fantasyLastDiplomacy = new Dictionary<int, int>();
        private readonly Dictionary<int, int> fantasyRecoverUntil = new Dictionary<int, int>();
        private readonly HashSet<int> fantasyDefeatRecorded = new HashSet<int>();

        public FantasyRelationInfo[] FantasyRelationships
        { get { return fantasyRelations.Values.OrderBy(r => r.First).ThenBy(r => r.Second).Select(FantasySnapshot).ToArray(); } }
        public string[] FantasyWorldNews { get { return fantasyWorldNews.ToArray(); } }

        public FantasyRelationInfo FantasyRelationship(int first, int second)
        { FantasyRelationState state = FantasyPair(first, second); return state == null ? null : FantasySnapshot(state); }

        private FantasyRelationInfo FantasySnapshot(FantasyRelationState state)
        { return new FantasyRelationInfo(state, Turn, FantasyPartyAlive(state.First) && FantasyPartyAlive(state.Second)); }

        private int FantasyPartyId(int id)
        { return FantasyRelationsEnabled && (id == Player.Id || IsPlayerTribe(id)) ? fantasyHumanBandId : id; }
        private bool FantasyPartyAlive(int id)
        { return id == fantasyHumanBandId ? Player.Population > 0 : id >= 0 && id < Bands.Count && Bands[id].Population > 0; }
        private Band FantasyPartyBand(int id) { return id == fantasyHumanBandId ? Player : Bands[id]; }
        private bool FantasyPartyKnown(int id)
        { return id == fantasyHumanBandId || GuidedHasMetPeople(id); }
        private FantasyRelationState FantasyPair(int first, int second)
        {
            if (!FantasyRelationsEnabled || first < 0 || second < 0) return null;
            FantasyRelationState state;
            return fantasyRelations.TryGetValue(EncounterState.Pair(FantasyPartyId(first), FantasyPartyId(second)), out state) ? state : null;
        }
        private string FantasyPartyName(int id)
        {
            if (id == fantasyHumanBandId) return "your people";
            FantasyPeople people = PeopleOf(Bands[id]);
            return people == FantasyPeople.Dwarf ? "the dwarves" : people == FantasyPeople.Elf ? "the elves" : "the goblins";
        }

        public string EnableFantasyRelations()
        {
            if (FantasyRelationsEnabled) return "The neighboring peoples already remember friendship, grievances and pacts.";
            if (!FantasyPeoplesEnabled || !GuidedSocietyEnabled || Turn != 1)
                return "Start a new guided story with the three neighboring peoples to use their relationship arcs.";
            fantasyHumanBandId = Player.Id; FantasyRelationsEnabled = true;
            int[] ids = new[] { fantasyHumanBandId }.Concat(GuidedFantasyBandIds).OrderBy(id => id).ToArray();
            for (int a = 0; a < ids.Length; a++) for (int b = a + 1; b < ids.Length; b++)
            {
                bool goblin = ids[a] == GuidedGoblinBandId || ids[b] == GuidedGoblinBandId;
                bool human = ids[a] == fantasyHumanBandId || ids[b] == fantasyHumanBandId;
                FantasyRelationState relation = new FantasyRelationState { First = ids[a], Second = ids[b],
                    Score = goblin ? human ? -55 : -60 : human ? 0 : 40, War = goblin };
                fantasyRelations.Add(EncounterState.Pair(ids[a], ids[b]), relation);
                RememberFantasyRelation(relation, goblin ? "Past raids have left a bitter grievance." : human ?
                    "No promises have yet been made." : "The high ground and deep woods have a cautious tradition of cooperation.");
                SyncFantasyWar(relation);
            }
            foreach (GuidedFantasyState state in guidedFantasy.Values) RefreshFantasyLegacy(state.BandId);
            return "Each people now remembers its own friendships, rivalries and promises. Meetings can change inherited hostility.";
        }

        internal void ChangeFantasyRelation(int first, int second, int delta, string reason)
        {
            FantasyRelationState state = FantasyPair(first, second); if (state == null) return;
            int previous = state.Score; state.Score = Math.Max(-100, Math.Min(100, state.Score + delta));
            if (state.Score < 25) state.Alliance = false;
            RememberFantasyRelation(state, reason + (delta == 0 ? "" : " (" + (delta > 0 ? "+" : "") + (state.Score - previous) + ")"));
            if (previous >= -35 && state.Score < -35 && state.TruceUntil < Turn)
            { state.War = true; state.Alliance = false; AddFantasyNews(state, "Old grievances become open war between " + FantasyPartyName(state.First) + " and " + FantasyPartyName(state.Second) + "."); }
            if (previous < 35 && state.Score >= 35 && !state.War)
                AddFantasyNews(state, "A friendship has grown between " + FantasyPartyName(state.First) + " and " + FantasyPartyName(state.Second) + ".");
            SyncFantasyWar(state); RefreshFantasyLegacy(first); RefreshFantasyLegacy(second);
        }

        internal void SetFantasyTruce(int first, int second, int turns, string reason)
        {
            FantasyRelationState state = FantasyPair(first, second); if (state == null) return;
            state.ResumeWar = state.ResumeWar || state.War; state.War = false; state.Alliance = false;
            state.TruceUntil = Math.Max(state.TruceUntil, Turn + Math.Max(1, turns));
            RememberFantasyRelation(state, reason + " No attacks through turn " + state.TruceUntil + ".");
            SyncFantasyWar(state); RefreshFantasyLegacy(first); RefreshFantasyLegacy(second);
            AddFantasyNews(state, "A truce between " + FantasyPartyName(state.First) + " and " + FantasyPartyName(state.Second) + " lasts through turn " + state.TruceUntil + ".");
        }

        internal void SetFantasyWar(int first, int second, string reason)
        {
            FantasyRelationState state = FantasyPair(first, second); if (state == null) return;
            bool broken = state.TruceUntil >= Turn || state.Alliance;
            state.War = true; state.ResumeWar = false; state.Alliance = false; state.TruceUntil = -1;
            state.Score = Math.Min(state.Score, -45);
            RememberFantasyRelation(state, reason + (broken ? " A sworn promise was broken." : ""));
            SyncFantasyWar(state); RefreshFantasyLegacy(first); RefreshFantasyLegacy(second);
            AddFantasyNews(state, "War now divides " + FantasyPartyName(state.First) + " and " + FantasyPartyName(state.Second) + ".");
        }

        internal void SetFantasyPeace(int first, int second, string reason)
        {
            FantasyRelationState state = FantasyPair(first, second); if (state == null) return;
            state.War = state.ResumeWar = false; state.TruceUntil = -1; state.Score = Math.Max(-15, state.Score);
            RememberFantasyRelation(state, reason); SyncFantasyWar(state);
            RefreshFantasyLegacy(first); RefreshFantasyLegacy(second);
            AddFantasyNews(state, "Peace is agreed between " + FantasyPartyName(state.First) + " and " + FantasyPartyName(state.Second) + ". The old losses are still remembered.");
        }

        private void RememberFantasyRelation(FantasyRelationState state, string reason)
        {
            if (String.IsNullOrEmpty(reason)) return;
            string line = "Turn " + Turn + ": " + reason;
            if (state.Memories.Count == 0 || state.Memories[state.Memories.Count - 1] != line) state.Memories.Add(line);
            if (state.Memories.Count > 24) state.Memories.RemoveAt(0);
        }
        private void AddFantasyNews(FantasyRelationState state, string text)
        {
            // Reports never expose the existence or location of an unmet people.
            if (!FantasyPartyKnown(state.First) || !FantasyPartyKnown(state.Second)) return;
            string line = "Turn " + Turn + ": " + text;
            if (fantasyWorldNews.Count > 0 && fantasyWorldNews[fantasyWorldNews.Count - 1] == line) return;
            fantasyWorldNews.Add(line); if (fantasyWorldNews.Count > 48) fantasyWorldNews.RemoveAt(0);
            Log(text);
        }
        private void SyncFantasyWar(FantasyRelationState state)
        {
            Band first = FantasyPartyBand(state.First), second = FantasyPartyBand(state.Second);
            // Remove both the founding pair and current leader pair after succession.
            long founding = EncounterState.Pair(state.First, state.Second), current = EncounterState.Pair(first.Id, second.Id);
            if (state.War && state.TruceUntil < Turn && first.Population > 0 && second.Population > 0)
            { Encounters.Wars.Add(founding); Encounters.Wars.Add(current); }
            else { Encounters.Wars.Remove(founding); Encounters.Wars.Remove(current); }
        }

        // Existing contact/gift actions change the selected partner fields. Import
        // exactly that delta before saving; new pair changes publish immediately.
        internal void SyncFantasyLegacyRelationship()
        {
            if (!FantasyRelationsEnabled) return;
            FantasyRelationState state = FantasyPair(Player.Id, GuidedNeighborBandId); if (state == null) return;
            int delta = guidedRelationship - state.Score;
            if (delta != 0)
            {
                string reason = guidedRelationMemories.LastOrDefault() ?? "Your latest exchange changed the relationship.";
                ChangeFantasyRelation(Player.Id, GuidedNeighborBandId, delta, reason);
            }
            foreach (string memory in guidedRelationMemories.ToArray())
                if (!state.Memories.Contains(memory)) { state.Memories.Add(memory); if (state.Memories.Count > 24) state.Memories.RemoveAt(0); }
        }
        private void RefreshFantasyLegacy(int bandId)
        {
            GuidedFantasyState legacy; FantasyRelationState state = FantasyPair(fantasyHumanBandId, bandId);
            if (state == null || !guidedFantasy.TryGetValue(bandId, out legacy)) return;
            legacy.Relationship = state.Score; legacy.Memories.Clear(); legacy.Memories.AddRange(state.Memories);
            if (bandId == GuidedNeighborBandId)
            { guidedRelationship = state.Score; guidedRelationMemories.Clear(); guidedRelationMemories.AddRange(state.Memories); }
        }

        public int FantasyBattlesFought(int bandId)
        { FantasyRelationState state = FantasyPair(Player.Id, bandId); return state == null ? 0 : state.Battles; }
        public bool FantasyPeopleDefeated(int bandId)
        { return FantasyRelationsEnabled && guidedFantasy.ContainsKey(bandId) && Bands[bandId].Population <= 0; }

        public string FantasyPeopleStorySummary(int bandId)
        {
            if (!FantasyRelationsEnabled) return GuidedFantasyPeopleSummary(bandId);
            if (!guidedFantasy.ContainsKey(bandId)) return "A travelling human household.";
            if (!GuidedHasMetPeople(bandId)) return "These people have not yet met your band. Approach to the same or a neighboring hex for first contact.";
            FantasyRelationInfo relation = FantasyRelationship(Player.Id, bandId);
            if (Bands[bandId].Population <= 0) return "This band has been dispersed. Its losses remain in the memories of surviving peoples; it does not return as a fresh army.";
            string character = PeopleOf(Bands[bandId]) == FantasyPeople.Dwarf ? "The dwarves value kept promises, secure passes and fair exchange." :
                PeopleOf(Bands[bandId]) == FantasyPeople.Elf ? "The elves value living woodland, reciprocal welcome and patient trust." :
                "Goblin leaders value supplies and strength, but a kept bargain can outlive a raid.";
            return character + " " + (relation.TruceUntil >= Turn ? "Your truce lasts through turn " + relation.TruceUntil + "; gifts may turn it into a lasting peace." :
                relation.AtWar ? "You are at war; close encounters may become battles, while a nearby parley can halt attacks." :
                relation.Status == "Allied" ? "You have an alliance: nearby companions can exchange aid and support a shared defense." :
                relation.Score >= 35 ? "Friendship can deepen into an alliance, but broken promises still carry a cost." :
                "You can remain independent neighbors, build trust through exchanges, or create a lasting feud.");
        }

        public GuidedDecisionOption[] FantasyDiplomacyOptions(int bandId)
        {
            if (!FantasyRelationsEnabled || !guidedFantasy.ContainsKey(bandId) || !GuidedHasMetPeople(bandId)) return new GuidedDecisionOption[0];
            double gift = Math.Max(8, Math.Ceiling(Player.Population * .3));
            return new[] {
                FantasyDiplomacyOption(bandId, "gift-food", "Offer food", "Let a real gift begin to repair old distrust.", "1 influence + " + GuidedNumber(gift) + " food. +12 relations. Requires peaceful meeting distance."),
                FantasyDiplomacyOption(bandId, "exchange-wood", "Trade for wood", "Trade some of your food for timber from their stores.", "1 influence + 12 food for up to 6 wood. +6 relations. Both sides need storage room; meeting distance required."),
                FantasyDiplomacyOption(bandId, "hospitality", "Share these grounds", "Offer food and welcome them to gather beside your people.", "1 influence + " + GuidedNumber(gift) + " food. +10 relations and cooperative gathering here. Requires peaceful meeting distance."),
                FantasyDiplomacyOption(bandId, "truce", "Offer a truce", "Feed the parley and swear to stop attacks for a while.", "2 influence + " + GuidedNumber(gift) + " food. +10 relations and 8 turns without attacks. Meeting distance required."),
                FantasyDiplomacyOption(bandId, "alliance", "Swear an alliance", "Promise mutual aid while keeping each people independent.", "2 influence. Requires peaceful relations of +35 or higher. +8 relations; nearby allies may support your battles."),
                FantasyDiplomacyOption(bandId, "declare-war", "Declare war", "Openly name these people your enemies.", "1 influence. Relations fall to at most -45. Broken pacts damage trust with other known peoples."),
                FantasyDiplomacyOption(bandId, "attack", "Attack this band", "Lead your formations against these people on the map.", "1 influence. Opens a tactical battle. Requires the same or an adjacent hex and an existing war.")
            };
        }
        private GuidedDecisionOption FantasyDiplomacyOption(int bandId, string action, string title, string description, string effect)
        {
            string reason = FantasyDiplomacyReason(bandId, action);
            return new GuidedDecisionOption(action, title, description, effect + (reason.Length == 0 ? "" : " " + reason), reason.Length == 0);
        }
        private string FantasyDiplomacyReason(int bandId, string action)
        {
            if (!FantasyRelationsEnabled || !guidedFantasy.ContainsKey(bandId) || !GuidedHasMetPeople(bandId)) return "Meet these people first.";
            if (IsOver || Bands[bandId].Population <= 0) return "There is no living band with whom to negotiate.";
            if (BattleLocked) return "Finish the battle first.";
            if (PendingGuidedDecision != null) return "Answer the current story decision first.";
            int cost = action == "truce" || action == "alliance" ? 2 : 1;
            if (Influence < cost) return "You need " + cost + " influence.";
            FantasyRelationState state = FantasyPair(Player.Id, bandId);
            int last; if (action != "attack" && fantasyLastDiplomacy.TryGetValue(bandId, out last) && last == Turn)
                return "Allow this people until next turn to consider another offer.";
            if (action != "declare-war" && action != "alliance" && !GuidedBandsWithinMeetingDistance(Player.Id, bandId))
                return "Come to the same or a neighboring hex.";
            bool war = state.War && state.TruceUntil < Turn;
            if (action == "attack") return war ? "" : "Declare war before ordering an attack.";
            if (action == "declare-war") return war ? "You are already at war." : "";
            if (action == "alliance") return war ? "Make peace before proposing an alliance." : state.Alliance ? "The alliance is already sworn." : state.Score < 35 ? "Build relations to +35 first." : "";
            if (action == "truce" && !war) return "You are not currently at war.";
            if (action != "truce" && war) return "Arrange a truce before making peaceful exchanges.";
            Band other = Bands[bandId];
            double offer = action == "exchange-wood" ? 12 : Math.Max(8, Math.Ceiling(Player.Population * .3));
            if (Player.Food < offer) return "Your food stores cannot cover the offer.";
            if (GuidedStorageForecast(bandId, offer, 0, 0).Food < offer) return "Their food stores need room for the whole offer.";
            if (action == "exchange-wood" && (other.Wood < 1 || GuidedStorageForecast(Player.Id, 0, 0, Math.Min(6, other.Wood)).Wood < 1))
                return "They need wood to offer and your stores need room to receive it.";
            return "";
        }

        public string FantasyDiplomacyAction(int bandId, string action)
        {
            if (!new[] { "gift-food", "exchange-wood", "hospitality", "truce", "alliance", "declare-war", "attack" }.Contains(action)) return "Choose a diplomatic offer.";
            string reason = FantasyDiplomacyReason(bandId, action); if (reason.Length > 0) return reason;
            Band other = Bands[bandId]; FantasyRelationState state = FantasyPair(Player.Id, bandId);
            SetGuidedInfluence(Influence - (action == "truce" || action == "alliance" ? 2 : 1));
            fantasyLastDiplomacy[bandId] = Turn;
            if (action == "attack") return BeginRegionalBattle(UnitKind.Band, Player.Id, UnitKind.Band, bandId);
            if (action == "declare-war")
            {
                bool broken = state.Alliance || state.TruceUntil >= Turn;
                SetFantasyWar(Player.Id, bandId, "Your people declared war.");
                if (broken) foreach (int id in GuidedFantasyBandIds.Where(id => id != bandId && GuidedHasMetPeople(id) && Bands[id].Population > 0))
                    ChangeFantasyRelation(Player.Id, id, -8, "Your broken promise made other agreements harder to trust.");
            }
            else if (action == "alliance")
            {
                SetFantasyPeace(Player.Id, bandId, "Your people swore mutual aid without surrendering their independence.");
                state.Alliance = true; ChangeFantasyRelation(Player.Id, bandId, 8, "A mutual aid alliance was sworn.");
            }
            else
            {
                double offer = action == "exchange-wood" ? 12 : Math.Max(8, Math.Ceiling(Player.Population * .3));
                double given = TransferGuidedFood(Player, other, offer);
                if (action == "exchange-wood")
                {
                    double timber = Math.Min(6, Math.Min(other.Wood, GuidedStorageForecast(Player.Id, 0, 0, other.Wood).Wood));
                    other.Wood -= timber; StoreGuidedResources(Player, 0, 0, timber);
                    ChangeFantasyRelation(Player.Id, bandId, 6, "You exchanged " + GuidedNumber(given) + " food for " + GuidedNumber(timber) + " wood.");
                }
                else if (action == "truce")
                { SetFantasyTruce(Player.Id, bandId, 8, "Your food sustained a parley and both sides swore to halt attacks."); ChangeFantasyRelation(Player.Id, bandId, 10, "A paid parley opened a path away from war."); }
                else
                {
                    GuidedFantasyState legacy = guidedFantasy[bandId]; legacy.Reciprocity++;
                    if (action == "hospitality") legacy.Hospitality.Add(World.Cells[Player.CellId].RegionId);
                    if (bandId == GuidedNeighborBandId)
                    { guidedReciprocityCredit = legacy.Reciprocity; guidedHospitality.UnionWith(legacy.Hospitality); }
                    ChangeFantasyRelation(Player.Id, bandId, action == "hospitality" ? 10 : 12,
                        "You gave " + GuidedNumber(given) + " food" + (action == "hospitality" ? " and shared the gathering grounds." : " without demanding submission."));
                    if (state.TruceUntil >= Turn && state.Score >= -15)
                        SetFantasyPeace(Player.Id, bandId, "Repeated generosity turned a temporary truce into lasting peace.");
                }
            }
            RefreshFantasyLegacy(bandId);
            string result = FantasyPartyName(bandId) + ": " + FantasySnapshot(state).Status + " (" + GuidedAxis(state.Score) + ").";
            Log(result); return result;
        }

        private bool FantasyAtWar(int first, int second)
        { FantasyRelationState state = FantasyPair(first, second); return state != null && state.War && state.TruceUntil < Turn && FantasyPartyAlive(state.First) && FantasyPartyAlive(state.Second); }
        private bool FantasyRecovering(int bandId)
        { int until; return fantasyRecoverUntil.TryGetValue(bandId, out until) && until >= Turn; }

        private Band FantasyEnemyFor(Band band)
        {
            // Preserve the small, teachable first raid. A truce can prevent it.
            if (band.Id == GuidedGoblinBandId && guidedFirstRaidTurn < 0 && FantasyAtWar(band.Id, Player.Id)) return Player;
            Dictionary<int, int> distances = GuidedFantasyDistances(band.CellId);
            return new[] { Player }.Concat(GuidedFantasyBandIds.Select(id => Bands[id]))
                .Where(other => other.Id != band.Id && other.Population > 0 && FantasyAtWar(band.Id, other.Id) && distances.ContainsKey(other.CellId))
                .OrderBy(other => distances[other.CellId]).ThenBy(other => other.Population).ThenBy(other => other.Id).FirstOrDefault();
        }

        private bool MoveFantasyRelationsBand(Band band)
        {
            if (!FantasyRelationsEnabled) return false;
            Band enemy = FantasyEnemyFor(band);
            if (FantasyRecovering(band.Id) || band.Id == GuidedGoblinBandId && Turn - guidedLastRaidTurn < 5)
            {
                if (enemy != null) RetreatFantasyBand(band, enemy.CellId);
                return true;
            }
            if (enemy != null)
            {
                // Dwarves and elves keep their homes unless a real war calls them out.
                if (band.Id != GuidedGoblinBandId && guidedFirstRaidTurn < 0 && enemy.Id == GuidedGoblinBandId) return false;
                if (!GuidedBandsWithinMeetingDistance(band.Id, enemy.Id)) GuidedFantasyStep(band, enemy.CellId);
                return true;
            }
            // Peaceful goblins also forage and choose nearby usable land; they no
            // longer pursue the player simply because of their ancestry.
            if (PeopleOf(band) == FantasyPeople.Goblin)
            {
                int destination = World.Cells[band.CellId].Neighbors.Concat(new[] { band.CellId })
                    .Where(id => World.Cells[id].IsLand && World.Cells[id].Terrain != Terrain.Ice)
                    .OrderByDescending(id => World.Cells[id].Forage - Depletion[id] * .4)
                    .ThenBy(id => PersonalityHash(Seed, id + band.Id, Turn)).First();
                GuidedMoveSocialBand(band, destination); return true;
            }
            return false;
        }

        private void BeginFantasyWorldTurn()
        {
            if (!FantasyRelationsEnabled) return;
            foreach (FantasyRelationState state in fantasyRelations.Values.OrderBy(r => r.First).ThenBy(r => r.Second))
            {
                if (state.TruceUntil >= 0 && state.TruceUntil < Turn)
                {
                    state.TruceUntil = -1; state.War = state.ResumeWar && state.Score < -15; state.ResumeWar = false;
                    RememberFantasyRelation(state, state.War ? "The truce expired before the grievance was settled." : "The truce ended without renewed fighting.");
                    AddFantasyNews(state, "The truce between " + FantasyPartyName(state.First) + " and " + FantasyPartyName(state.Second) +
                        (state.War ? " has expired; the war has resumed." : " has given way to peace."));
                }
                SyncFantasyWar(state);
            }
        }

        private void AdvanceFantasyWorldRelations()
        {
            if (!FantasyRelationsEnabled || fantasyLastWorldTurn == Turn) return;
            fantasyLastWorldTurn = Turn;
            foreach (FantasyRelationState state in fantasyRelations.Values.OrderBy(r => r.First).ThenBy(r => r.Second))
            {
                if (!FantasyPartyAlive(state.First) || !FantasyPartyAlive(state.Second)) { SyncFantasyWar(state); continue; }
                Band first = FantasyPartyBand(state.First), second = FantasyPartyBand(state.Second);
                if (first.Id == Player.Id || second.Id == Player.Id) continue;
                bool adjacent = GuidedBandsWithinMeetingDistance(first.Id, second.Id);
                if (FantasyAtWar(first.Id, second.Id))
                {
                    if (guidedFirstRaidTurn >= 0 && adjacent && !FantasyRecovering(first.Id) && !FantasyRecovering(second.Id) && Turn - state.LastClash >= 3)
                        ResolveFantasyNpcClash(first, second, state);
                    continue;
                }
                if (Turn % 4 == 0 && adjacent && Turn - state.LastExchange >= 4)
                {
                    if (state.Score >= 15)
                    {
                        Band giver = first.Food / Math.Max(1, Upkeep(first)) >= second.Food / Math.Max(1, Upkeep(second)) ? first : second;
                        Band taker = giver == first ? second : first;
                        double amount = TransferGuidedFood(giver, taker, Math.Min(12, Math.Max(0, giver.Food - Upkeep(giver) * 2)));
                        if (amount > 0)
                        {
                            state.LastExchange = Turn;
                            ChangeFantasyRelation(first.Id, second.Id, 5, "Nearby households shared " + GuidedNumber(amount) + " food from their surplus.");
                            AddFantasyNews(state, FantasyPartyName(giver.Id) + " brought food to " + FantasyPartyName(taker.Id) + ", strengthening their friendship.");
                        }
                    }
                    double pressure = (Depletion[first.CellId] + Depletion[second.CellId]) * .5;
                    if (pressure > .55)
                    {
                        ChangeFantasyRelation(first.Id, second.Id, -9, "Crowded, depleted gathering grounds caused a quarrel over access.");
                        AddFantasyNews(state, "Food pressure has strained relations between " + FantasyPartyName(first.Id) + " and " + FantasyPartyName(second.Id) + ".");
                    }
                }
                if (Turn % 6 == 0 && first.Id != GuidedGoblinBandId && second.Id != GuidedGoblinBandId && Bands[GuidedGoblinBandId].Population > 0 &&
                    FantasyAtWar(first.Id, GuidedGoblinBandId) && FantasyAtWar(second.Id, GuidedGoblinBandId))
                    ChangeFantasyRelation(first.Id, second.Id, 3, "A shared fear of goblin raids encouraged cooperation.");
                if (!state.War && state.Score >= 55 && !state.Alliance)
                {
                    state.Alliance = true;
                    RememberFantasyRelation(state, "The two peoples swore to stand together while keeping their own households.");
                    AddFantasyNews(state, FantasyPartyName(first.Id) + " and " + FantasyPartyName(second.Id) + " have sworn an alliance.");
                }
            }
            RecordFantasyDefeats();
            // Every incoming fight is checked on actual hexes, after movement and
            // economic settlement. A truce therefore suppresses the old raid too.
            if (BattleLocked || IsOver || Turn < 7) return;
            foreach (int id in GuidedFantasyBandIds.OrderBy(id => id == GuidedGoblinBandId ? 0 : 1).ThenBy(id => id))
            {
                Band enemy = Bands[id];
                if (!FantasyAtWar(Player.Id, id) || !GuidedBandsWithinMeetingDistance(Player.Id, id) || FantasyRecovering(id) ||
                    (id == GuidedGoblinBandId && Turn - guidedLastRaidTurn < 5)) continue;
                if (id == GuidedGoblinBandId)
                { guidedLastRaidTurn = Turn; if (guidedFirstRaidTurn < 0) guidedFirstRaidTurn = Turn; }
                Explored.Add(enemy.CellId);
                AddFantasyNews(FantasyPair(Player.Id, id), FantasyPartyName(id) + " have closed on your band. Prepare to defend your people.");
                BeginRegionalBattle(UnitKind.Band, id, UnitKind.Band, Player.Id); break;
            }
        }

        private void ResolveFantasyNpcClash(Band first, Band second, FantasyRelationState state)
        {
            if (!GuidedBandsWithinMeetingDistance(first.Id, second.Id) || first.Population <= 0 || second.Population <= 0) return;
            int beforeFirst = first.Population, beforeSecond = second.Population;
            double firstPower = FantasyNpcPower(first), secondPower = FantasyNpcPower(second);
            int firstLoss = Math.Min(beforeFirst, Math.Max(1, (int)Math.Ceiling(secondPower * .14)));
            int secondLoss = Math.Min(beforeSecond, Math.Max(1, (int)Math.Ceiling(firstPower * .14)));
            first.Population -= firstLoss; second.Population -= secondLoss;
            first.Cohesion = Math.Max(.2, first.Cohesion - .035); second.Cohesion = Math.Max(.2, second.Cohesion - .035);
            state.LastClash = Turn; state.Battles++;
            ChangeFantasyRelation(first.Id, second.Id, -6, "A close battle cost " + firstLoss + " and " + secondLoss + " lives respectively.");
            AddFantasyNews(state, "A battle between " + FantasyPartyName(first.Id) + " and " + FantasyPartyName(second.Id) +
                " cost " + firstLoss + " and " + secondLoss + " lives. Survivors withdrew to recover.");
            // Actual supplies change hands only at the same encounter, never by
            // a distant event. No survivor pool or respawn can restore a lost band.
            if (first.Population <= 0 && second.Population > 0) LootFantasySupplies(second, first);
            if (second.Population <= 0 && first.Population > 0) LootFantasySupplies(first, second);
            if (first.Population > 0 && second.Population > 0)
            {
                Band loser = firstPower < secondPower ? first : second, winner = loser == first ? second : first;
                TransferGuidedFood(loser, winner, Math.Min(8, loser.Food));
                RetreatFantasyBand(loser, winner.CellId);
            }
            fantasyRecoverUntil[first.Id] = Turn + 2; fantasyRecoverUntil[second.Id] = Turn + 2;
            NormalizeGuidedStorage(first); NormalizeGuidedStorage(second);
        }
        private double FantasyNpcPower(Band band)
        {
            Cell cell = World.Cells[band.CellId]; FantasyPeople people = PeopleOf(band);
            bool home = people == FantasyPeople.Dwarf && (cell.Terrain == Terrain.Hills || cell.Terrain == Terrain.Mountains) ||
                people == FantasyPeople.Elf && ForestEcology.Density(World, cell) >= .65;
            return band.Population * (.7 + band.Cohesion * .3) * (home ? 1.18 : 1);
        }
        private void LootFantasySupplies(Band survivor, Band defeated)
        {
            StoreGuidedResources(survivor, defeated.Food, defeated.Salt, defeated.Wood);
            defeated.Food = defeated.Salt = defeated.Wood = 0;
        }
        private void RetreatFantasyBand(Band band, int enemyCell)
        {
            int destination = World.Cells[band.CellId].Neighbors.Where(id => World.Cells[id].IsLand && World.Cells[id].Terrain != Terrain.Ice &&
                id != enemyCell && !GuidedFantasyBandIds.Any(other => other != band.Id && Bands[other].Population > 0 && Bands[other].CellId == id))
                .OrderByDescending(id => 1 - Vec3.Dot(World.Cells[id].Center, World.Cells[enemyCell].Center))
                .ThenBy(id => id).DefaultIfEmpty(band.CellId).First();
            GuidedMoveSocialBand(band, destination, true);
        }
        private void RecordFantasyDefeats()
        {
            foreach (int id in GuidedFantasyBandIds.Where(id => Bands[id].Population <= 0 && !fantasyDefeatRecorded.Contains(id)))
            {
                fantasyDefeatRecorded.Add(id);
                foreach (FantasyRelationState state in fantasyRelations.Values.Where(r => r.First == id || r.Second == id))
                {
                    state.War = state.ResumeWar = state.Alliance = false; state.TruceUntil = -1;
                    RememberFantasyRelation(state, FantasyPartyName(id) + " no longer survives as an independent band.");
                    SyncFantasyWar(state);
                    AddFantasyNews(state, FantasyPartyName(id) + " have been dispersed. Their old friends and enemies remember the loss.");
                }
            }
        }

        private void FinishFantasyRelationshipBattle(BattleState state)
        {
            if (!FantasyRelationsEnabled || state.AttackerKind != UnitKind.Band || state.DefenderKind != UnitKind.Band) return;
            FantasyRelationState relation = FantasyPair(state.AttackerId, state.DefenderId); if (relation == null) return;
            relation.Battles++; relation.LastClash = Turn;
            ChangeFantasyRelation(state.AttackerId, state.DefenderId, -8,
                "A battle cost " + state.Result.PlayerLosses + " of your side and " + state.Result.EnemyLosses + " of the opposing side.");
            foreach (BattleParticipant participant in state.Participants.Where(p => p.Before.Kind == UnitKind.Band))
                fantasyRecoverUntil[participant.Before.Id] = Turn + 3;
            int enemyId = IsPlayerTribe(state.AttackerId) ? state.DefenderId : state.AttackerId;
            if (enemyId == GuidedGoblinBandId)
                foreach (int id in new[] { GuidedDwarfBandId, GuidedElfBandId }.Where(id => id >= 0 && Bands[id].Population > 0 &&
                    GuidedHasMetPeople(id) && FantasyAtWar(id, enemyId)))
                    ChangeFantasyRelation(Player.Id, id, state.Result.WinnerSide == 0 ? 6 : 2, "Your stand against goblin raiders served a common cause.");
            RecordFantasyDefeats();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace Clio.Simulation
{
    public enum FantasyPeople { Human, Dwarf, Elf, Goblin }

    internal sealed class GuidedFantasyState
    {
        internal int BandId, HomeCell, LastCell, Relationship, Reciprocity, LastAid = -10, LastMeeting = -1;
        internal int ExclusionUntil = -1, ExcludedRegion = -1;
        internal bool Met, Chosen;
        internal readonly List<string> Memories = new List<string>();
        internal readonly HashSet<int> Hospitality = new HashSet<int>();
    }

    public sealed partial class Game
    {
        public bool FantasyPeoplesEnabled { get; private set; }
        private readonly Dictionary<int, GuidedFantasyState> guidedFantasy = new Dictionary<int, GuidedFantasyState>();
        private int guidedFirstRaidTurn = -1, guidedLastRaidTurn = -10;
        public int[] GuidedFantasyBandIds { get { return guidedFantasy.Keys.OrderBy(id => id).ToArray(); } }
        public int GuidedDwarfBandId { get { return GuidedPeopleBandId(FantasyPeople.Dwarf); } }
        public int GuidedElfBandId { get { return GuidedPeopleBandId(FantasyPeople.Elf); } }
        public int GuidedGoblinBandId { get { return GuidedPeopleBandId(FantasyPeople.Goblin); } }
        public int GuidedFirstRaidTurn { get { return guidedFirstRaidTurn; } }

        public FantasyPeople PeopleOf(Band band)
        {
            if (band == null) return FantasyPeople.Human;
            return band.Ancestry == Ancestry.Dwarf ? FantasyPeople.Dwarf : band.Ancestry == Ancestry.Elf ? FantasyPeople.Elf :
                band.Ancestry == Ancestry.Goblin ? FantasyPeople.Goblin : FantasyPeople.Human;
        }

        private int GuidedPeopleBandId(FantasyPeople people)
        { return guidedFantasy.Keys.Where(id => PeopleOf(Bands[id]) == people).OrderBy(id => id).DefaultIfEmpty(-1).First(); }

        public bool GuidedHasMetPeople(int bandId)
        { GuidedFantasyState state; return guidedFantasy.TryGetValue(bandId, out state) && state.Met; }

        public int GuidedPeopleHomeCell(int bandId)
        { GuidedFantasyState state; return guidedFantasy.TryGetValue(bandId, out state) ? state.HomeCell : -1; }

        public string GuidedFantasyPeopleSummary(int bandId)
        {
            if (FantasyRelationsEnabled) return FantasyPeopleStorySummary(bandId);
            GuidedFantasyState state;
            if (!guidedFantasy.TryGetValue(bandId, out state)) return "A travelling human band.";
            Band band = Bands[bandId]; FantasyPeople people = PeopleOf(band);
            string habit = people == FantasyPeople.Dwarf ? "Dwarves follow the mountain ridges and wooded hills around their home grounds." :
                people == FantasyPeople.Elf ? "Elves keep to dense forest and return to their familiar woodland grounds." :
                "These goblin raiders roam between camps, pursuing your band to take its supplies.";
            return habit + " " + (state.Met ? people == FantasyPeople.Goblin ? "Hostile: prepare for an attack when they close in." :
                "You have met these people. Exchanges require the same hex or neighboring hexes." :
                "You have not met these people. A visible counter is an observation, not first contact.");
        }

        // A new-story opt-in. Previous guided stories keep their original bands,
        // movement rules and diplomacy when replayed without this command.
        public string EnableGuidedFantasyPeoples()
        {
            if (!GuidedSocietyEnabled) return "These people belong to the guided foraging story.";
            if (FantasyPeoplesEnabled) return "The three neighboring peoples are already present.";
            if (Turn != 1 || GuidedContactMade || guidedHouseholds.Count > 0)
                return "Existing stories keep the people they have already encountered. Start a new story to meet the three neighboring peoples.";
            EnableGuidedCloseContact(); EnableTacticalBattles();
            Dictionary<int, int> distance = GuidedFantasyDistances(Player.CellId);
            HashSet<int> occupied = new HashSet<int> { Player.CellId };
            foreach (FantasyPeople people in new[] { FantasyPeople.Dwarf, FantasyPeople.Elf, FantasyPeople.Goblin })
            {
                Cell origin = GuidedFantasyOrigin(people, distance, occupied);
                Band band = people == FantasyPeople.Dwarf && GuidedNeighborBandId >= 0 ? Bands[GuidedNeighborBandId] : null;
                if (band == null)
                {
                    int id = Bands.Count, languageId = Languages.Count;
                    LanguageProfile language = LanguageGenerator.Create(unchecked(Seed + 7141 + id * 173), LanguageStyle.Resonant, languageId);
                    Languages.Add(language);
                    band = new Band { Id = id, LanguageId = languageId,
                        Name = LanguageGenerator.PlaceName(language, "people", id), Culture = new double[] { .55, .45, .2, .2 } };
                    Bands.Add(band);
                    if (TribesEnabled) tribeMembers.Add(id, new TribeMemberState { TribeId = id, LastReunionTurn = Turn });
                }
                band.CellId = origin.Id; band.Ancestry = people == FantasyPeople.Dwarf ? Ancestry.Dwarf :
                    people == FantasyPeople.Elf ? Ancestry.Elf : Ancestry.Goblin;
                band.Population = people == FantasyPeople.Goblin ? 14 : people == FantasyPeople.Dwarf ? 38 : 34;
                band.Food = band.Population * 4; band.Wood = 10; band.Salt = 8;
                band.Cohesion = people == FantasyPeople.Goblin ? .65 : .8;
                InitializeGuidedBandSkills(band, null);
                if (CulturalPlaceNames) { PlaceAtlas(band.Id).Clear(); DiscoverPlaces(band.Id, origin.Id); }
                NormalizeGuidedStorage(band);
                guidedFantasy.Add(band.Id, new GuidedFantasyState { BandId = band.Id, HomeCell = origin.Id, LastCell = origin.Id });
                occupied.Add(origin.Id);
            }
            FantasyPeoplesEnabled = true;
            GuidedNeighborBandId = GuidedDwarfBandId;
            Encounters.Wars.Add(EncounterState.Pair(Player.Id, GuidedGoblinBandId));
            Log("Three other peoples travel this land: dwarves of the high ground, elves of the deep woods, and a small roaming goblin raiding band.");
            return "Dwarves, elves and goblin raiders now inhabit the guided world.";
        }

        private Cell GuidedFantasyOrigin(FantasyPeople people, Dictionary<int, int> distances, HashSet<int> occupied)
        {
            IEnumerable<Cell> reachable = World.Cells.Where(c => distances.ContainsKey(c.Id) && !occupied.Contains(c.Id));
            if (people == FantasyPeople.Goblin)
                return reachable.OrderBy(c => distances[c.Id] < 6 ? 6 - distances[c.Id] : distances[c.Id] > 8 ? distances[c.Id] - 8 : 0)
                    .ThenBy(c => Explored.Contains(c.Id) ? 1 : 0).ThenBy(c => PersonalityHash(Seed, c.Id, 781)).First();
            // Prefer suitable homes near enough to discover by walking, then
            // follow connected land if the nearest climate lacks that habitat.
            return reachable.OrderByDescending(c => GuidedFantasyHabitat(people, c) >= (people == FantasyPeople.Elf ? .73 : .8))
                .ThenBy(c => distances[c.Id] < 4 ? 4 - distances[c.Id] : distances[c.Id] > 10 ? distances[c.Id] - 10 : 0)
                .ThenBy(c => Explored.Contains(c.Id) ? 1 : 0).ThenByDescending(c => GuidedFantasyHabitat(people, c))
                .ThenBy(c => distances[c.Id]).ThenBy(c => PersonalityHash(Seed, c.Id, 419)).First();
        }

        private double GuidedFantasyHabitat(FantasyPeople people, Cell cell)
        {
            if (people == FantasyPeople.Dwarf) return cell.Terrain == Terrain.Mountains ? 1 : cell.Terrain == Terrain.Hills ? .85 : .1;
            if (people == FantasyPeople.Elf) return ForestEcology.Density(World, cell);
            return .4 + cell.Forage * .4;
        }

        private Dictionary<int, int> GuidedFantasyDistances(int origin)
        {
            Dictionary<int, int> result = new Dictionary<int, int>(); Queue<int> pending = new Queue<int>();
            result.Add(origin, 0); pending.Enqueue(origin);
            while (pending.Count > 0)
            {
                int here = pending.Dequeue();
                foreach (int next in World.Cells[here].Neighbors)
                    if (!result.ContainsKey(next) && World.Cells[next].IsLand && World.Cells[next].Terrain != Terrain.Ice)
                    { result.Add(next, result[here] + 1); pending.Enqueue(next); }
            }
            return result;
        }

        private void GuidedFantasyStep(Band band, int destination)
        {
            if (band.CellId == destination) return;
            Dictionary<int, int> distance = GuidedFantasyDistances(destination);
            int here;
            if (!distance.TryGetValue(band.CellId, out here)) return;
            int next = World.Cells[band.CellId].Neighbors.Where(n => distance.ContainsKey(n) && distance[n] < here)
                .OrderBy(n => distance[n]).ThenBy(n => n).DefaultIfEmpty(-1).First();
            if (next >= 0) GuidedMoveSocialBand(band, next);
        }

        private void AdvanceGuidedFantasyPeoples()
        {
            SaveGuidedFantasyRelationship();
            BeginFantasyWorldTurn();
            foreach (GuidedFantasyState state in guidedFantasy.Values.OrderBy(s => s.BandId))
            {
                Band band = Bands[state.BandId]; if (band.Population <= 0) continue;
                FantasyPeople people = PeopleOf(band); int previous = band.CellId;
                if (FantasyRelationsEnabled && MoveFantasyRelationsBand(band)) { }
                else if (people == FantasyPeople.Goblin)
                {
                    Encounters.Wars.Add(EncounterState.Pair(Player.Id, band.Id));
                    // The opening party is small enough to teach deployment and
                    // strikes. A routed survivor gets time to recover and roam.
                    if (Turn - guidedLastRaidTurn < 5)
                    {
                        int away = World.Cells[band.CellId].Neighbors.Where(n => World.Cells[n].IsLand && World.Cells[n].Terrain != Terrain.Ice)
                            .OrderByDescending(n => 1 - Vec3.Dot(World.Cells[n].Center, World.Cells[Player.CellId].Center))
                            .ThenBy(n => n).DefaultIfEmpty(band.CellId).First();
                        GuidedMoveSocialBand(band, away);
                    }
                    else if (!GuidedBandsWithinMeetingDistance(Player.Id, band.Id)) GuidedFantasyStep(band, Player.CellId);
                }
                else if (Turn % 2 == 0 || state.ExclusionUntil >= Turn)
                {
                    Dictionary<int, int> home = GuidedFantasyDistances(state.HomeCell);
                    if (state.ExclusionUntil >= Turn && World.Cells[band.CellId].RegionId == state.ExcludedRegion)
                    {
                        Dictionary<int, int> route = GuidedFantasyDistances(band.CellId);
                        int exit = World.Cells.Where(c => route.ContainsKey(c.Id) && c.RegionId != state.ExcludedRegion)
                            .OrderBy(c => route[c.Id]).ThenByDescending(c => GuidedFantasyHabitat(people, c)).ThenBy(c => c.Id)
                            .Select(c => c.Id).DefaultIfEmpty(band.CellId).First();
                        GuidedFantasyStep(band, exit);
                    }
                    else
                    {
                        int destination = World.Cells[band.CellId].Neighbors.Concat(new[] { band.CellId })
                        .Where(n => home.ContainsKey(n) && (state.ExclusionUntil < Turn || World.Cells[n].RegionId != state.ExcludedRegion))
                        .OrderByDescending(n => GuidedFantasyHabitat(people, World.Cells[n]) * 3 + World.Cells[n].Forage * .4 -
                            Depletion[n] * .3 - Math.Max(0, home[n] - 2) * .8 - (n == state.LastCell ? .15 : 0))
                        .ThenBy(n => PersonalityHash(Seed, n + band.Id, Turn)).DefaultIfEmpty(band.CellId).First();
                        GuidedMoveSocialBand(band, destination);
                    }
                }
                state.LastCell = previous;
                GuidedAutonomousForage(band);
                if (state.Met && state.Relationship >= 10 && state.Reciprocity > 0 && Turn - state.LastAid >= 4 &&
                    (!GuidedHarvestLegacyEnabled || !FantasyAtWar(Player.Id, band.Id)) &&
                    GuidedBandsWithinMeetingDistance(Player.Id, band.Id) && Player.Food < Upkeep(Player) * 1.5 && band.Food > Upkeep(band) * 2)
                {
                    double amount = TransferGuidedFood(band, Player, Math.Min(Upkeep(Player), band.Food - Upkeep(band) * 2));
                    if (amount > 0)
                    {
                        state.Reciprocity--; state.LastAid = Turn;
                        state.Memories.Add("Turn " + Turn + ": They returned " + GuidedNumber(amount) + " food when your stores were low.");
                        if (state.Memories.Count > 24) state.Memories.RemoveAt(0);
                        if (state.BandId == GuidedNeighborBandId)
                        {
                            guidedReciprocityCredit = state.Reciprocity; guidedLastAidTurn = state.LastAid;
                            guidedRelationMemories.Clear(); guidedRelationMemories.AddRange(state.Memories);
                        }
                        Log(band.Name + " remembers your help and brings " + GuidedNumber(amount) + " food from its own surplus.");
                    }
                }
                ResolveSaltHousehold(band);
            }
            UpdateGuidedFantasyContact();
            if (FantasyRelationsEnabled) { AdvanceFantasyWorldRelations(); return; }
            Band goblins = Bands[GuidedGoblinBandId];
            if (Turn >= 7 && !BattleLocked && !IsOver && goblins.Population > 0 && Turn - guidedLastRaidTurn >= 5 &&
                GuidedBandsWithinMeetingDistance(Player.Id, goblins.Id))
            {
                guidedLastRaidTurn = Turn;
                if (guidedFirstRaidTurn < 0) guidedFirstRaidTurn = Turn;
                Explored.Add(goblins.CellId);
                Log("The goblin raiders close on your people. The First Adviser calls for a defense: deploy your formations, then move beside the enemy and strike. You may also retreat.");
                BeginRegionalBattle(UnitKind.Band, goblins.Id, UnitKind.Band, Player.Id);
            }
        }

        private void UpdateGuidedFantasyContact()
        {
            foreach (GuidedFantasyState state in guidedFantasy.Values.OrderBy(s => s.BandId))
            {
                if (state.Met || !GuidedBandsWithinMeetingDistance(Player.Id, state.BandId)) continue;
                state.Met = true; Explored.Add(Bands[state.BandId].CellId);
                FantasyPeople people = PeopleOf(Bands[state.BandId]);
                Log("You meet " + Bands[state.BandId].Name + ", a " + people.ToString().ToLowerInvariant() + " band. " +
                    (people == FantasyPeople.Goblin ? FantasyRelationsEnabled && !FantasyAtWar(Player.Id, state.BandId) ?
                        "An existing bargain has kept the raiders from attacking. Their leaders watch whether that promise will hold." :
                        "These raiders are hostile and seek your supplies." : "Their first exchange awaits your decision."));
                if (state.BandId == GuidedNeighborBandId) GuidedContactMade = true;
            }
            GuidedFantasyState current;
            bool unanswered = guidedFantasy.TryGetValue(GuidedNeighborBandId, out current) && current.Met && !current.Chosen;
            if (!unanswered)
            {
                GuidedFantasyState next = guidedFantasy.Values.Where(s => s.Met && !s.Chosen && PeopleOf(Bands[s.BandId]) != FantasyPeople.Goblin)
                    .OrderBy(s => s.BandId).FirstOrDefault();
                if (next != null && next.BandId != GuidedNeighborBandId) SelectGuidedFantasyRelationship(next.BandId);
            }
        }

        private void SaveGuidedFantasyRelationship()
        {
            GuidedFantasyState state;
            if (!FantasyPeoplesEnabled || !guidedFantasy.TryGetValue(GuidedNeighborBandId, out state)) return;
            SyncFantasyLegacyRelationship();
            state.Met = GuidedContactMade; state.Chosen = guidedContactChosen; state.Relationship = guidedRelationship;
            state.Reciprocity = guidedReciprocityCredit; state.LastAid = guidedLastAidTurn; state.LastMeeting = guidedLastMeetingTurn;
            state.ExclusionUntil = guidedExclusionUntil; state.ExcludedRegion = guidedExcludedRegion;
            state.Hospitality.Clear(); state.Hospitality.UnionWith(guidedHospitality);
            state.Memories.Clear(); state.Memories.AddRange(guidedRelationMemories);
        }

        private void SelectGuidedFantasyRelationship(int id)
        {
            SaveGuidedFantasyRelationship(); GuidedFantasyState state = guidedFantasy[id];
            GuidedNeighborBandId = id; GuidedContactMade = state.Met; guidedContactChosen = state.Chosen;
            guidedRelationship = state.Relationship; guidedReciprocityCredit = state.Reciprocity; guidedLastAidTurn = state.LastAid;
            guidedLastMeetingTurn = state.LastMeeting; guidedExcludedRegion = state.ExcludedRegion; guidedExclusionUntil = state.ExclusionUntil;
            guidedHospitality.Clear(); guidedHospitality.UnionWith(state.Hospitality);
            guidedRelationMemories.Clear(); guidedRelationMemories.AddRange(state.Memories);
        }

        public string GuidedSelectNeighbor(int bandId)
        {
            GuidedFantasyState state;
            if (!FantasyPeoplesEnabled || !guidedFantasy.TryGetValue(bandId, out state) || Bands[bandId].Population <= 0)
                return "Choose a living neighboring people.";
            if (BattleLocked) return "Finish the battle before meeting other people.";
            if (PeopleOf(Bands[bandId]) == FantasyPeople.Goblin) return "These raiders are hostile. Prepare to defend your people.";
            SaveGuidedFantasyRelationship();
            if (guidedFantasy.Values.Any(s => s.BandId != bandId && s.Met && !s.Chosen && PeopleOf(Bands[s.BandId]) != FantasyPeople.Goblin))
                return "Answer the first exchange already awaiting your decision.";
            SelectGuidedFantasyRelationship(bandId);
            return GuidedFantasyPeopleSummary(bandId);
        }

        public string GuidedNeighborAction(int bandId, string action)
        {
            string selected = GuidedSelectNeighbor(bandId);
            if (!FantasyPeoplesEnabled || GuidedNeighborBandId != bandId || PeopleOf(Bands[bandId]) == FantasyPeople.Goblin) return selected;
            string result = GuidedNeighborAction(action); SaveGuidedFantasyRelationship(); return result;
        }

        private double GuidedFantasySocialGatherMultiplier(int region)
        {
            SaveGuidedFantasyRelationship();
            GuidedFantasyState[] neighbors = guidedFantasy.Values.Where(s => Bands[s.BandId].Population > 0 &&
                World.Cells[Bands[s.BandId].CellId].RegionId == region && (s.Met || Explored.Contains(Bands[s.BandId].CellId))).ToArray();
            if (neighbors.Length == 0) return 1;
            return neighbors.Any(s => s.Hospitality.Contains(region) && s.Relationship >= 0) ? 1.05 : .9;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Clio.Simulation
{
    /// <summary>A regional memory, separate from the original atlas coinage and its provenance.</summary>
    public sealed class GuidedLandMemory
    {
        public readonly int RegionId, CellId, Visits, Gatherings;
        public readonly string Name, OriginalName, Meaning;
        public readonly double FamiliarityBonus;
        public readonly bool Home, ForeignName;
        internal GuidedLandMemory(int region, int cell, int visits, int gatherings, string name,
            string original, string meaning, double bonus, bool home, bool foreign)
        { RegionId = region; CellId = cell; Visits = visits; Gatherings = gatherings; Name = name;
          OriginalName = original; Meaning = meaning; FamiliarityBonus = bonus; Home = home; ForeignName = foreign; }
    }

    /// <summary>A report about a regional opportunity. Unseen animal identities are never exposed.</summary>
    public sealed class GuidedOpportunity
    {
        public readonly int Id, RegionId, CellId, StartTurn, EndTurn, AnimalId;
        public readonly string Title, Description;
        public readonly double FoodMultiplier;
        public readonly bool IsRumor;
        internal GuidedOpportunity(int id, int region, int cell, int start, int end, int animal,
            string title, string description, double food, bool rumor)
        { Id = id; RegionId = region; CellId = cell; StartTurn = start; EndTurn = end; AnimalId = animal;
          Title = title; Description = description; FoodMultiplier = food; IsRumor = rumor; }
    }

    public sealed partial class Game
    {
        private sealed class GuidedMemoryState
        {
            internal int Region, Cell, Visits, Gatherings, LastVisit = -1, LastGather = -1, Stage;
            internal string Name, Original, BaseName, Meaning, BaseMeaning;
            internal bool Home, Foreign;
        }
        private sealed class GuidedRegionProfile
        {
            internal int Id;
            internal Cell[] Cells;
            internal int[] Neighbors;
            internal bool River, Coast;
            internal string Habitat;
        }
        private sealed class GuidedOpportunityState
        {
            internal int Id, Region, Cell, Start, End, Animal = -1, Announced;
            internal string Title, Description;
            internal double Food;
        }
        private sealed class GuidedOpportunityKind
        {
            internal string Title, Description;
            internal double Food;
            internal int Animal = -1;
            internal GuidedOpportunityKind(string title, string description, double food)
            { Title = title; Description = description; Food = food; }
        }

        private readonly Dictionary<int, GuidedRegionProfile> guidedRegionIndex = new Dictionary<int, GuidedRegionProfile>();
        private readonly Dictionary<int, GuidedMemoryState> guidedLandMemories = new Dictionary<int, GuidedMemoryState>();
        private readonly Dictionary<string, int> guidedHabitatExperience = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<int, Dictionary<string, int>> guidedBandSkills = new Dictionary<int, Dictionary<string, int>>();
        private readonly Dictionary<int, int> guidedBandSkillTurn = new Dictionary<int, int>();
        private readonly Dictionary<int, int> guidedKnownRegionAnchors = new Dictionary<int, int>();
        private readonly Dictionary<int, int> guidedOpportunityLastEnd = new Dictionary<int, int>();
        private readonly List<GuidedOpportunityState> guidedOpportunities = new List<GuidedOpportunityState>();
        private int guidedKnownCellCount = -1, guidedFoundingRegion = -1, guidedLandscapeLastTurn = -1;
        private int guidedLandscapeLastLearningTurn = -1, guidedNextOpportunityId = 1, guidedOpeningOpportunityRegion = -1;
        private int guidedOpeningOpportunityCell = -1, guidedOpportunityReportTurn = -1;
        private string guidedOpportunityReport = "";
        public bool GuidedLandscapeEnabled { get; private set; }
        public int GuidedOpeningOpportunityRegionId { get { return guidedOpeningOpportunityRegion; } }
        public int GuidedOpeningOpportunityCellId { get { return guidedOpeningOpportunityCell; } }

        // Build once in O(cells + edges). Per-turn work uses known regions and at
        // most four opportunities; it never repeatedly filters the whole globe.
        internal void InitializeGuidedLandscape()
        {
            if (!GuidedOpening || GuidedLandscapeEnabled) return;
            GuidedLandscapeEnabled = true;
            Dictionary<int, List<Cell>> cells = new Dictionary<int, List<Cell>>();
            foreach (Cell cell in World.Cells)
            {
                if (!cell.IsLand || cell.Terrain == Terrain.Ice) continue;
                List<Cell> region;
                if (!cells.TryGetValue(cell.RegionId, out region)) { region = new List<Cell>(); cells.Add(cell.RegionId, region); }
                region.Add(cell);
            }
            HashSet<int> riverRegions = new HashSet<int>();
            foreach (RiverEdge edge in TravelRules.RiverEdges(this))
            { riverRegions.Add(World.Cells[edge.FromCell].RegionId); riverRegions.Add(World.Cells[edge.ToCell].RegionId); }
            foreach (KeyValuePair<int, List<Cell>> entry in cells.OrderBy(p => p.Key))
            {
                Cell[] region = entry.Value.OrderBy(c => c.Id).ToArray();
                HashSet<int> adjacent = new HashSet<int>(); bool coastal = false;
                foreach (Cell cell in region)
                foreach (int neighbor in cell.Neighbors)
                {
                    Cell next = World.Cells[neighbor];
                    if (!next.IsLand) coastal = true;
                    else if (next.Terrain != Terrain.Ice && next.RegionId != entry.Key) adjacent.Add(next.RegionId);
                }
                Terrain common = region.GroupBy(c => c.Terrain).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
                string habitat = common == Terrain.Forest ? "woodland plants" : common == Terrain.Wetland ? "wetland foods" :
                    common == Terrain.Mountains || common == Terrain.Hills ? "upland paths" : common == Terrain.Desert ? "dryland foods" :
                    common == Terrain.Tundra ? "cold-country tracking" : coastal ? "shore gathering" : "grassland foraging";
                guidedRegionIndex.Add(entry.Key, new GuidedRegionProfile { Id = entry.Key, Cells = region,
                    Neighbors = adjacent.OrderBy(id => id).ToArray(), River = riverRegions.Contains(entry.Key), Coast = coastal, Habitat = habitat });
            }
            guidedFoundingRegion = World.Cells[Player.CellId].RegionId;
            GuidedRegionProfile founding;
            if (guidedRegionIndex.TryGetValue(guidedFoundingRegion, out founding))
                guidedHabitatExperience[founding.Habitat] = 1;
            VisitGuidedLand();
            GuidedRegionDestination[] destinations = GuidedDestinations();
            if (destinations.Length > 0)
            {
                GuidedRegionDestination destination = destinations.OrderBy(d => GuidedLandscapeHash(d.RegionId, 7)).ThenBy(d => d.RegionId).First();
                guidedOpeningOpportunityRegion = destination.RegionId; guidedOpeningOpportunityCell = destination.CellId;
            }
            AdvanceGuidedLandscape();
        }

        internal Cell[] GuidedIndexedRegionCells(int regionId)
        {
            GuidedRegionProfile profile;
            return guidedRegionIndex.TryGetValue(regionId, out profile) ? profile.Cells : new Cell[0];
        }
        public int[] GuidedRegionNeighborIds(int regionId)
        {
            GuidedRegionProfile profile;
            return guidedRegionIndex.TryGetValue(regionId, out profile) ? (int[])profile.Neighbors.Clone() : new int[0];
        }
        private void RefreshGuidedKnownRegions()
        {
            if (guidedKnownCellCount == Explored.Count) return;
            guidedKnownRegionAnchors.Clear();
            foreach (int id in Explored.OrderBy(n => n))
            {
                Cell cell = World.Cells[id];
                if (cell.IsLand && cell.Terrain != Terrain.Ice && !guidedKnownRegionAnchors.ContainsKey(cell.RegionId))
                    guidedKnownRegionAnchors.Add(cell.RegionId, id);
            }
            guidedKnownCellCount = Explored.Count;
        }
        public GuidedLandMemory GuidedMemory(int regionId)
        {
            GuidedMemoryState memory;
            if (!GuidedLandscapeEnabled || !guidedLandMemories.TryGetValue(regionId, out memory)) return null;
            return new GuidedLandMemory(memory.Region, memory.Cell, memory.Visits, memory.Gatherings,
                memory.Name, memory.Original, memory.Meaning, GuidedMemoryBonus(memory), memory.Home, memory.Foreign);
        }
        public GuidedLandMemory[] GuidedKnownLandMemories
        { get { return guidedLandMemories.Keys.OrderBy(id => id).Select(GuidedMemory).ToArray(); } }
        public string GuidedRegionDisplayName(int regionId)
        {
            GuidedMemoryState memory;
            if (guidedLandMemories.TryGetValue(regionId, out memory)) return memory.Name;
            RefreshGuidedKnownRegions(); int anchor;
            if (!guidedKnownRegionAnchors.TryGetValue(regionId, out anchor)) return "Uncharted region";
            PlaceKnowledge known = KnownPlace(Player.Id, anchor);
            return known == null ? "Region of " + Place(anchor) : "Region of " + known.Name;
        }
        internal string GuidedEvolvedPlaceName(int cellId, int bandId)
        {
            if (!GuidedLandscapeEnabled || bandId != Player.Id || cellId < 0 || cellId >= World.Cells.Length) return null;
            GuidedMemoryState memory;
            return guidedLandMemories.TryGetValue(World.Cells[cellId].RegionId, out memory) && memory.Cell == cellId ? memory.Name : null;
        }

        internal void VisitGuidedLand()
        {
            if (!GuidedLandscapeEnabled || Player.Population <= 0) return;
            int region = World.Cells[Player.CellId].RegionId; GuidedMemoryState memory;
            if (!guidedLandMemories.TryGetValue(region, out memory))
            {
                PlaceKnowledge place = TribesEnabled ? ObserverKnownPlace(Player.CellId) : KnownPlace(Player.Id, Player.CellId);
                string original = place == null ? Place(Player.CellId) : place.Name;
                bool foreign = place != null && (place.Acquisition == PlaceAcquisition.Shared || place.OriginBandId != Player.Id);
                string concept, meaning; GuidedObservedLandDescription(Player.CellId, out concept, out meaning);
                string name = original;
                if (!foreign)
                {
                    int divider = original.IndexOf('-');
                    string local = divider < 0 ? original.ToLowerInvariant() : original.Substring(divider + 1);
                    name = GuidedNativeWord(concept, "grass");
                    name = Char.ToUpperInvariant(name[0]) + name.Substring(1) + "-" + local;
                }
                memory = new GuidedMemoryState { Region = region, Cell = Player.CellId, Name = name, BaseName = name,
                    Original = original, BaseMeaning = meaning, Meaning = foreign ? "A name learned from another people; its original meaning is retained by its speakers." : meaning,
                    Foreign = foreign };
                guidedLandMemories.Add(region, memory);
                Log("Your people remember " + memory.Name + ": " + memory.Meaning +
                    (memory.Name != memory.Original ? " First recorded as " + memory.Original + "." : ""));
            }
            if (memory.LastVisit != Turn) { memory.Visits++; memory.LastVisit = Turn; }
            UpdateGuidedMemoryName(memory);
            GuidedOpportunityState opportunity = guidedOpportunities.FirstOrDefault(o => o.Region == region && o.Start <= Turn && o.End >= Turn);
            if (opportunity != null)
                SetGuidedOpportunityReport("You reach " + memory.Name + ". " + opportunity.Title + " is active through turn " + opportunity.End + ". " + opportunity.Description, opportunity.Id);
        }
        private string GuidedNativeWord(string concept, string fallback)
        {
            string word; LanguageProfile language = Languages[Player.LanguageId];
            // These are transparent new compounds of existing native roots,
            // not additions to or mutations of the saved founding vocabulary.
            if (concept == "mammoth" && !language.Words.ContainsKey(concept)) return language.Words["mountain"] + "-" + language.Words["cattle"];
            if (concept == "deer" && !language.Words.ContainsKey(concept)) return language.Words["grass"] + "-" + language.Words["cattle"];
            if (concept == "goat" && !language.Words.ContainsKey(concept)) return language.Words["stone"] + "-" + language.Words["cattle"];
            return language.Words.TryGetValue(concept, out word) ? word : language.Words[fallback];
        }
        private void GuidedObservedLandDescription(int cellId, out string concept, out string meaning)
        {
            Cell cell = World.Cells[cellId];
            // Only animals on the observed arrival hex contribute to its name.
            Beast observed = Beasts.Where(b => b.Count > 0 && b.CellId == cellId && Explored.Contains(b.CellId) && !b.Domestic)
                .OrderByDescending(b => b.Count).ThenBy(b => b.Id).FirstOrDefault();
            if (observed != null && observed.Kind == BeastKind.Wolves) { concept = "wolf"; meaning = "The place where wolves were seen"; return; }
            if (observed != null && observed.Kind == BeastKind.Aurochs) { concept = "cattle"; meaning = "The place of wild cattle"; return; }
            if (observed != null && observed.Kind == BeastKind.Mammoths) { concept = "mammoth"; meaning = "The place of mammoths, the mountain-cattle"; return; }
            if (observed != null && observed.Kind == BeastKind.Deer) { concept = "deer"; meaning = "The place of deer, the grass-cattle"; return; }
            if (observed != null && observed.Kind == BeastKind.Goats) { concept = "goat"; meaning = "The place of goats, the stone-cattle"; return; }
            if (TerrainTravelEnabled && cell.Neighbors.Any(n => TravelRules.HasRiver(this, cellId, n)))
            { concept = "river"; meaning = "The river crossing"; return; }
            concept = cell.Terrain == Terrain.Forest ? "forest" : cell.Terrain == Terrain.Wetland ? "water" :
                cell.Terrain == Terrain.Mountains || cell.Terrain == Terrain.Hills ? "mountain" :
                cell.Terrain == Terrain.Desert ? "stone" : "grass";
            meaning = cell.Terrain == Terrain.Forest ? "The woodland" : cell.Terrain == Terrain.Wetland ? "The reed waters" :
                cell.Terrain == Terrain.Mountains ? "The high ridges" : cell.Terrain == Terrain.Hills ? "The rising ground" :
                cell.Terrain == Terrain.Desert ? "The stony country" : cell.Terrain == Terrain.Tundra ? "The cold grass country" : "The open grass country";
        }
        internal void LearnGuidedGathering()
        {
            if (!GuidedLandscapeEnabled || Player.Population <= 0) return;
            int region = World.Cells[Player.CellId].RegionId; GuidedMemoryState memory;
            if (!guidedLandMemories.TryGetValue(region, out memory)) { VisitGuidedLand(); memory = guidedLandMemories[region]; }
            if (memory.LastGather == Turn) return;
            memory.Gatherings++; memory.LastGather = Turn;
            GuidedRegionProfile profile;
            if (guidedLandscapeLastLearningTurn != Turn && guidedRegionIndex.TryGetValue(region, out profile))
            {
                int experience; guidedHabitatExperience.TryGetValue(profile.Habitat, out experience);
                guidedHabitatExperience[profile.Habitat] = Math.Min(6, experience + 1); guidedLandscapeLastLearningTurn = Turn;
                if (experience == 2) Log("Repeated practice gives your people a shared knowledge of " + profile.Habitat + ". This travels with them to similar country.");
            }
            UpdateGuidedMemoryName(memory);
        }
        private static double GuidedMemoryBonus(GuidedMemoryState memory)
        { return Math.Min(.18, Math.Min(6, memory.Gatherings) * .02 + Math.Min(3, Math.Max(0, memory.Visits - 1)) * .02); }
        private void UpdateGuidedMemoryName(GuidedMemoryState memory)
        {
            int stage = memory.Gatherings >= 6 && (memory.Region == guidedFoundingRegion || memory.Visits >= 3) ? 2 :
                memory.Gatherings >= 3 || memory.Visits >= 3 ? 1 : 0;
            memory.Home = stage == 2;
            if (stage <= memory.Stage) return;
            memory.Stage = stage;
            if (memory.Foreign)
            {
                // Adopted names keep their original spelling and origin. Local
                // affection changes the regional memory, never the source atlas.
                memory.Meaning = "The borrowed name now marks " + (memory.Home ? "a hearthland" : "a familiar returning place") + " of your people.";
                Log(memory.Name + " has become " + (memory.Home ? "a hearthland" : "a familiar returning place") + ". Your people keep its inherited name.");
            }
            else
            {
                string previous = memory.Name;
                memory.Name = memory.BaseName + "-" + GuidedNativeWord(memory.Home ? "home" : "people", "people");
                memory.Meaning = memory.BaseMeaning + (memory.Home ? ", now a hearthland of your people" : ", now a place of return and meeting");
                Log("Through repeated visits and gathering, " + previous + " becomes known as " + memory.Name + ": " + memory.Meaning + ".");
            }
        }
        public double GuidedLandscapeBonus()
        {
            if (!GuidedLandscapeEnabled) return 0;
            int region = World.Cells[Player.CellId].RegionId, experience = 0;
            GuidedMemoryState memory; GuidedRegionProfile profile;
            double local = guidedLandMemories.TryGetValue(region, out memory) ? GuidedMemoryBonus(memory) : 0;
            if (guidedRegionIndex.TryGetValue(region, out profile)) guidedHabitatExperience.TryGetValue(profile.Habitat, out experience);
            return Math.Min(.30, local + experience * .02);
        }

        internal void InitializeGuidedBandSkills(Band band, Band parent)
        {
            Dictionary<string, int> inherited;
            if (parent != null && parent.Id == Player.Id) inherited = guidedHabitatExperience;
            else if (parent != null && guidedBandSkills.TryGetValue(parent.Id, out inherited)) { }
            else inherited = new Dictionary<string, int>();
            guidedBandSkills[band.Id] = new Dictionary<string, int>(inherited, StringComparer.Ordinal);
            GuidedRegionProfile region;
            if (guidedRegionIndex.TryGetValue(World.Cells[band.CellId].RegionId, out region) && !guidedBandSkills[band.Id].ContainsKey(region.Habitat))
                guidedBandSkills[band.Id][region.Habitat] = 1;
        }

        internal double GuidedBandSkillBonus(Band band)
        {
            Dictionary<string, int> skills; GuidedRegionProfile region; int experience;
            if (!guidedBandSkills.TryGetValue(band.Id, out skills) || !guidedRegionIndex.TryGetValue(World.Cells[band.CellId].RegionId, out region)) return 0;
            return skills.TryGetValue(region.Habitat, out experience) ? experience * .02 : 0;
        }

        internal void LearnGuidedBandSkills(Band band)
        {
            int learnedTurn; if (guidedBandSkillTurn.TryGetValue(band.Id, out learnedTurn) && learnedTurn == Turn) return;
            Dictionary<string, int> skills; GuidedRegionProfile region; int experience;
            if (!guidedBandSkills.TryGetValue(band.Id, out skills)) { InitializeGuidedBandSkills(band, null); skills = guidedBandSkills[band.Id]; }
            if (!guidedRegionIndex.TryGetValue(World.Cells[band.CellId].RegionId, out region)) return;
            skills.TryGetValue(region.Habitat, out experience); skills[region.Habitat] = Math.Min(6, experience + 1);
            guidedBandSkillTurn[band.Id] = Turn;
        }

        internal void InheritGuidedMainSkills(Band successor)
        {
            Dictionary<string, int> skills;
            if (!guidedBandSkills.TryGetValue(successor.Id, out skills)) return;
            // Shared founding traditions survive; the successor also brings the
            // abilities its households learned while travelling separately.
            foreach (KeyValuePair<string, int> skill in skills)
            { int current; guidedHabitatExperience.TryGetValue(skill.Key, out current); guidedHabitatExperience[skill.Key] = Math.Max(current, skill.Value); }
        }
        public string GuidedLandSummary
        {
            get
            {
                if (!GuidedLandscapeEnabled) return "";
                GuidedLandMemory memory = GuidedMemory(World.Cells[Player.CellId].RegionId);
                if (memory == null) return "This country is unfamiliar to your people.";
                string learned = String.Join(", ", guidedHabitatExperience.Where(p => p.Value >= 3).OrderBy(p => p.Key).Select(p => p.Key).ToArray());
                return memory.Name + ": " + memory.Meaning + ". " + memory.Visits + " visits; " + memory.Gatherings +
                    " gathering turns. Familiarity adds " + (memory.FamiliarityBonus * 100).ToString("0", CultureInfo.InvariantCulture) +
                    "% food here. Total local and cultural advantage: " + (GuidedLandscapeBonus() * 100).ToString("0", CultureInfo.InvariantCulture) + "%." +
                    (memory.OriginalName != memory.Name ? " First recorded as " + memory.OriginalName + "." : "") +
                    (learned.Length > 0 ? " Shared skills: " + learned + "." : " Your people are learning this environment through practice.");
            }
        }

        public GuidedOpportunity[] GuidedOpportunities
        {
            get
            {
                if (!GuidedLandscapeEnabled) return new GuidedOpportunity[0];
                RefreshGuidedKnownRegions(); List<GuidedOpportunity> result = new List<GuidedOpportunity>();
                foreach (GuidedOpportunityState opportunity in guidedOpportunities.Where(o => o.Announced <= Turn && o.End >= Turn).OrderBy(o => o.Start).ThenBy(o => o.Id))
                {
                    bool known = guidedKnownRegionAnchors.ContainsKey(opportunity.Region);
                    bool rumor = !guidedLandMemories.ContainsKey(opportunity.Region) || Turn < opportunity.Start;
                    if (!known && opportunity.Announced < 0) continue;
                    Beast animal = opportunity.Animal < 0 ? null : Beasts.Find(b => b.Id == opportunity.Animal && b.Count > 0 && Explored.Contains(b.CellId));
                    string text = (rumor ? "Unconfirmed local report: " : "") + opportunity.Description;
                    result.Add(new GuidedOpportunity(opportunity.Id, opportunity.Region, opportunity.Cell, opportunity.Start, opportunity.End,
                        animal == null ? -1 : animal.Id, opportunity.Title, text, opportunity.Food, rumor));
                }
                return result.ToArray();
            }
        }
        public double GuidedOpportunityFoodMultiplier(int regionId)
        {
            if (!GuidedLandscapeEnabled) return 1;
            return guidedOpportunities.Where(o => o.Region == regionId && o.Start <= Turn && o.End >= Turn)
                .Select(o => o.Food).DefaultIfEmpty(1).Max();
        }
        public string GuidedOpportunityReport { get { return guidedOpportunityReportTurn == Turn ? guidedOpportunityReport : ""; } }
        private int guidedOpportunityReportId = -1;
        public int GuidedOpportunityReportId { get { return guidedOpportunityReportTurn == Turn ? guidedOpportunityReportId : -1; } }
        private void SetGuidedOpportunityReport(string report, int opportunityId = -1)
        {
            guidedOpportunityReport = guidedOpportunityReportTurn == Turn && guidedOpportunityReport.Length > 0 ? guidedOpportunityReport + " " + report : report;
            guidedOpportunityReportTurn = Turn;
            guidedOpportunityReportId = opportunityId;
        }
        internal void AdvanceGuidedLandscape()
        {
            if (!GuidedLandscapeEnabled || guidedLandscapeLastTurn == Turn) return;
            guidedLandscapeLastTurn = Turn;
            foreach (GuidedOpportunityState expired in guidedOpportunities.Where(o => o.End < Turn).ToArray())
            {
                SetGuidedOpportunityReport(expired.Title + " in " + GuidedRegionDisplayName(expired.Region) + " has passed. The land can become bountiful again on a later return.");
                guidedOpportunities.Remove(expired);
            }
            if (Turn >= 3 && guidedOpeningOpportunityRegion >= 0 && !guidedOpportunityLastEnd.ContainsKey(guidedOpeningOpportunityRegion))
            {
                int start = Turn <= 6 ? 6 : Turn + 2;
                CreateGuidedOpportunity(guidedOpeningOpportunityRegion, guidedOpeningOpportunityCell, start, start + 3, 0);
            }
            foreach (GuidedOpportunityState opening in guidedOpportunities.Where(o => o.Start == Turn).ToArray())
                SetGuidedOpportunityReport(opening.Title + " is now expected in " + GuidedRegionDisplayName(opening.Region) +
                    ", through turn " + opening.End + ". Reports should be checked on arrival.", opening.Id);
            if (Turn < 11 || Turn % 4 != 3 || guidedOpportunities.Count >= 4) return;
            RefreshGuidedKnownRegions(); HashSet<int> candidates = new HashSet<int>(guidedKnownRegionAnchors.Keys);
            foreach (int region in guidedKnownRegionAnchors.Keys)
            { GuidedRegionProfile profile; if (guidedRegionIndex.TryGetValue(region, out profile)) foreach (int neighbor in profile.Neighbors) candidates.Add(neighbor); }
            int episode = Turn / 4;
            foreach (int region in candidates.Where(r => guidedRegionIndex.ContainsKey(r)).OrderBy(r => GuidedLandscapeHash(r, episode)).Take(16))
            {
                int last; if (guidedOpportunityLastEnd.TryGetValue(region, out last) && Turn - last < 6) continue;
                if (guidedOpportunities.Any(o => o.Region == region)) continue;
                GuidedRegionProfile profile = guidedRegionIndex[region]; int cell;
                if (!guidedKnownRegionAnchors.TryGetValue(region, out cell)) cell = profile.Cells[0].Id;
                CreateGuidedOpportunity(region, cell, Turn + 1, Turn + 3 + (int)(GuidedLandscapeHash(region, episode + 91) % 2), episode);
                break;
            }
        }
        private void CreateGuidedOpportunity(int regionId, int cellId, int start, int end, int episode)
        {
            GuidedRegionProfile profile;
            if (!guidedRegionIndex.TryGetValue(regionId, out profile)) return;
            List<GuidedOpportunityKind> kinds = GuidedOpportunityKinds(profile);
            if (kinds.Count == 0) return;
            GuidedOpportunityKind kind = kinds[(int)(GuidedLandscapeHash(regionId, episode + 317) % (uint)kinds.Count)];
            GuidedOpportunityState opportunity = new GuidedOpportunityState { Id = guidedNextOpportunityId++, Region = regionId,
                Cell = cellId, Start = start, End = end, Animal = kind.Animal, Announced = Turn,
                Title = kind.Title, Description = kind.Description, Food = kind.Food };
            guidedOpportunities.Add(opportunity); guidedOpportunityLastEnd[regionId] = end;
            string report = "Local reports point to " + kind.Title.ToLowerInvariant() + " in " + GuidedRegionDisplayName(regionId) +
                ", expected during turns " + start + "-" + end + ". " + kind.Description + " This is a rumor until your people investigate.";
            SetGuidedOpportunityReport(report, opportunity.Id); Log(report);
        }
        private List<GuidedOpportunityKind> GuidedOpportunityKinds(GuidedRegionProfile region)
        {
            List<GuidedOpportunityKind> result = new List<GuidedOpportunityKind>(); Cell[] cells = region.Cells;
            if (region.River && cells.Any(c => c.Temperature > .18 && c.Temperature < .62))
                result.Add(new GuidedOpportunityKind("Fish moving upriver", "Fish are expected to gather in the river shallows. A short fishing opportunity can bring extra food.", 1.7));
            if (region.River || cells.Any(c => c.Terrain == Terrain.Wetland))
                result.Add(new GuidedOpportunityKind("Fish in the shallows", "Falling water concentrates fish in pools and shallows for a few turns.", 1.5));
            if (region.Coast)
                result.Add(new GuidedOpportunityKind("Shellfish on the shore", "Exposed shore beds offer a brief abundance of shellfish within this coastal region.", 1.5));
            if (cells.Any(c => c.Terrain == Terrain.Forest && c.Temperature > .25 && c.Temperature < .72))
                result.Add(new GuidedOpportunityKind("A woodland nut fall", "Nuts are falling in the woodland. Gathering parties can collect them before animals take the windfall.", 1.55));
            if (cells.Any(c => (c.Terrain == Terrain.Forest || c.Terrain == Terrain.Hills) && c.Moisture > .4 && c.Temperature > .25 && c.Temperature < .8))
                result.Add(new GuidedOpportunityKind("Berries along the paths", "A flush of ripe berries offers easy food, but the fruit will not last long.", 1.45));
            if (cells.Any(c => c.Terrain == Terrain.Forest && c.Temperature > .62 && c.Moisture > .5))
                result.Add(new GuidedOpportunityKind("Fruit in the warm forest", "Several stands of fruit are ripening together in the warm forest. Animals will be feeding there too.", 1.6));
            if (cells.Any(c => c.Terrain == Terrain.Forest && c.Temperature > .58 && c.Moisture > .35))
                result.Add(new GuidedOpportunityKind("A cicada emergence", "Cicadas are expected to emerge in the warm woodland. This edible insect abundance lasts only a few turns.", 1.6));
            if (cells.Any(c => (c.Terrain == Terrain.Grassland || c.Terrain == Terrain.Desert) && c.Temperature > .58 && c.Moisture < .55))
                result.Add(new GuidedOpportunityKind("Locusts on the grasslands", "A locust swarm offers a brief insect harvest while threatening the plants on which it feeds.", 1.45));
            if (cells.Any(c => c.Terrain == Terrain.Grassland && c.Temperature > .3))
                result.Add(new GuidedOpportunityKind("Wild grasses heavy with seed", "Wild seed heads are ready to collect. Birds and grazing herds will also be drawn to this food.", 1.4));
            if (cells.Any(c => c.Terrain == Terrain.Wetland && c.Temperature > .28))
            {
                result.Add(new GuidedOpportunityKind("Roots in the receding marsh", "Receding water exposes edible wetland roots. Your gatherers have a short opportunity to reach them.", 1.45));
                result.Add(new GuidedOpportunityKind("Waterbirds gathering", "Waterbirds are gathering on the marsh. Fish, insects and accessible eggs make this a promising place to forage.", 1.4));
            }
            if (cells.Any(c => c.Terrain == Terrain.Forest && c.Moisture > .6 && c.Temperature > .3 && c.Temperature < .72))
                result.Add(new GuidedOpportunityKind("Mushrooms after rain", "Known edible mushrooms are appearing on damp woodland ground. Local plant knowledge helps the gatherers use the flush.", 1.35));
            if (cells.Any(c => c.Terrain == Terrain.Forest && c.Temperature > .55))
                result.Add(new GuidedOpportunityKind("Honey along the forest edge", "Foragers report several active bee nests near the forest edge, offering a short-lived honey opportunity.", 1.35));
            if (cells.Any(c => c.Terrain == Terrain.Desert && c.Forage > .12))
                result.Add(new GuidedOpportunityKind("A desert flowering", "A local rain pulse has brought edible shoots and seeds to sheltered dryland ground.", 1.45));
            if (cells.Any(c => c.Terrain == Terrain.Tundra && c.Temperature > .08))
                result.Add(new GuidedOpportunityKind("Berries on the cold heath", "Low-growing berries are ripening on sheltered heath. The brief crop can reward a timely return.", 1.4));
            // Animal opportunities require a living herd actually in the region;
            // no herd is created or moved to make a story claim come true.
            foreach (Beast herd in Beasts.Where(b => b.Count > 0 && !b.Domestic && World.Cells[b.CellId].RegionId == region.Id &&
                (b.Kind == BeastKind.Mammoths || b.Kind == BeastKind.Aurochs || b.Kind == BeastKind.Deer || b.Kind == BeastKind.Goats)).OrderBy(b => b.Id).Take(4))
            {
                string title = herd.Kind == BeastKind.Mammoths ? "Reported mammoth feeding grounds" : herd.Kind == BeastKind.Aurochs ? "Reported wild-cattle pasture" :
                    herd.Kind == BeastKind.Goats ? "Reported goat feeding slopes" : "Reported deer feeding grounds";
                GuidedOpportunityKind kind = new GuidedOpportunityKind(title,
                    "A herd was seen at fresh feeding grounds. The same new growth offers extra plant food. The animals may have moved by the time your people arrive.", 1.35);
                kind.Animal = herd.Id; result.Add(kind);
            }
            if (result.Count == 0 && cells.Any(c => c.Forage > .05))
                result.Add(new GuidedOpportunityKind("Fresh growth after rain", "A local rainfall has renewed patches of edible growth. The opportunity will fade as plants and animals use it.", 1.3));
            return result;
        }
        internal int GuidedWildlifeOpportunityTarget(Beast animal, int[] options)
        {
            if (!GuidedLandscapeEnabled || animal == null || animal.Domestic || options == null || options.Length == 0) return -1;
            int region = World.Cells[animal.CellId].RegionId; GuidedRegionProfile profile;
            if (!guidedRegionIndex.TryGetValue(region, out profile)) return -1;
            GuidedOpportunityState opportunity = guidedOpportunities.Where(o => o.Start <= Turn && o.End >= Turn &&
                (o.Region == region || profile.Neighbors.Contains(o.Region)))
                .OrderByDescending(o => o.Animal == animal.Id).ThenByDescending(o => o.Food).ThenBy(o => o.Id).FirstOrDefault();
            if (opportunity == null || animal.Kind == BeastKind.Dragon) return -1;
            // A one-edge nudge toward local food. Distant opportunities exert no
            // pull, and selection is still constrained by the normal move list.
            Vec3 destination = World.Cells[opportunity.Cell].Center;
            int target = options.OrderByDescending(n => Vec3.Dot(World.Cells[n].Center, destination)).ThenBy(n => n).First();
            return Vec3.Dot(World.Cells[target].Center, destination) > Vec3.Dot(World.Cells[animal.CellId].Center, destination) ? target : -1;
        }
        private uint GuidedLandscapeHash(int region, int episode)
        { return PlaceMix(unchecked((uint)Seed ^ PlaceMix((uint)region + 0x94d049bbu) ^ PlaceMix((uint)episode + 0x369dea0fu))); }
    }
}

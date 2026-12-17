using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private readonly Timer guidedMapTooltipTimer = new Timer { Interval = 420 };
        private PointF guidedMapTooltipAnchor;
        private string guidedMapTooltipTitle = "", guidedMapTooltipText = "";
        private bool guidedMapTooltipVisible;
        private Game guidedMapTooltipGame;
        private int guidedMapTooltipTurn, guidedMapTooltipCommandCount;
        private double guidedMapTooltipLongitude, guidedMapTooltipLatitude, guidedMapTooltipZoom;
        private RectangleF guidedMapTooltipMapBounds;

        private void InitializeGuidedMapTooltips()
        {
            guidedMapTooltipTimer.Tick += delegate { RevealGuidedMapTooltip(); };
            MouseLeave += delegate { HideGuidedMapTooltip(); };
            Deactivate += delegate { HideGuidedMapTooltip(); };
            Disposed += delegate { guidedMapTooltipTimer.Dispose(); };
        }

        private bool GuidedMapTooltipAllowed(PointF point)
        {
            return GuidedGame && !GuidedModal && !guidedTravel && !dragging && !map.IsNavigating &&
                map.Bounds.Contains(point) && !guidedPanels.Any(b => b.Contains(point)) &&
                !buttons.Any(b => b.Bounds.Contains(point));
        }

        private bool GuidedMapTooltipContextMatches()
        {
            return game == guidedMapTooltipGame && game.Turn == guidedMapTooltipTurn &&
                commands.Count == guidedMapTooltipCommandCount && map.Longitude == guidedMapTooltipLongitude &&
                map.Latitude == guidedMapTooltipLatitude && map.Zoom == guidedMapTooltipZoom &&
                map.Bounds == guidedMapTooltipMapBounds;
        }

        private void HideGuidedMapTooltip()
        {
            bool shown = guidedMapTooltipVisible;
            guidedMapTooltipTimer.Stop(); guidedMapTooltipVisible = false;
            guidedMapTooltipTitle = guidedMapTooltipText = ""; guidedMapTooltipGame = null;
            if (shown) Invalidate();
        }

        private void UpdateGuidedMapTooltip(PointF point)
        {
            if (!GuidedMapTooltipAllowed(point)) { HideGuidedMapTooltip(); return; }
            // Only inspect the map after the pointer settles. Moving and painting
            // never build descriptions or calculate gathering forecasts.
            if (GuidedMapTooltipContextMatches() &&
                Math.Abs(point.X - guidedMapTooltipAnchor.X) + Math.Abs(point.Y - guidedMapTooltipAnchor.Y) < 7) return;
            HideGuidedMapTooltip(); guidedMapTooltipAnchor = point;
            guidedMapTooltipGame = game; guidedMapTooltipTurn = game.Turn;
            guidedMapTooltipCommandCount = commands.Count;
            guidedMapTooltipLongitude = map.Longitude; guidedMapTooltipLatitude = map.Latitude;
            guidedMapTooltipZoom = map.Zoom; guidedMapTooltipMapBounds = map.Bounds;
            guidedMapTooltipTimer.Start();
        }

        private void RevealGuidedMapTooltip()
        {
            guidedMapTooltipTimer.Stop();
            if (!GuidedMapTooltipContextMatches() || !GuidedMapTooltipAllowed(hoverPoint))
            { HideGuidedMapTooltip(); return; }
            BuildGuidedMapTooltip(guidedMapTooltipAnchor, out guidedMapTooltipTitle, out guidedMapTooltipText);
            guidedMapTooltipVisible = guidedMapTooltipText.Length > 0;
            if (guidedMapTooltipVisible) Invalidate();
        }

        private void DrawGuidedMapTooltip(Graphics g)
        {
            if (!guidedMapTooltipVisible || !GuidedMapTooltipContextMatches() || !GuidedMapTooltipAllowed(hoverPoint)) return;
            const float width = 424, padding = 17;
            float body = (float)Math.Ceiling(g.MeasureString(guidedMapTooltipText,
                Typography.Font(TypeRole.Body, 17), (int)(width - padding * 2)).Height);
            float height = Math.Max(118, body + 75);
            float left = Math.Max(20, campaignSurface.Left + 16), right = Math.Min(1580, campaignSurface.Right - 16);
            float x = Math.Max(left, Math.Min(right - width, guidedMapTooltipAnchor.X + 20));
            float y = guidedMapTooltipAnchor.Y + 28;
            if (y + height > 846) y = guidedMapTooltipAnchor.Y - height - 18;
            RectangleF box = new RectangleF(x, Math.Max(90, y), width, height);
            using (Brush shadow = new SolidBrush(Color.FromArgb(28, 67, 46, 25)))
                g.FillRectangle(shadow, box.X + 4, box.Y + 5, box.Width, box.Height);
            MapPaper.Surface(g, box, false);
            Typography.Line(g, guidedMapTooltipTitle, new RectangleF(box.X + padding, box.Y + 13, width - padding * 2, 33),
                23, MapPaper.Ink, TypeRole.Heading, true);
            Typography.Draw(g, guidedMapTooltipText, new RectangleF(box.X + padding, box.Y + 54, width - padding * 2, body + 7),
                17, MapPaper.Ink, TypeRole.Body);
        }

        private void BuildGuidedMapTooltip(PointF point, out string title, out string text)
        {
            int farmId = map.PickAgriculture(point);
            AgricultureSiteInfo farm = game.GuidedAgricultureSites.FirstOrDefault(s => s.Id == farmId);
            if (farm != null)
            {
                title = farm.Title + " / " + farm.RegionName;
                text = farm.Status + ". " + GuidedAmount(farm.FoodStored) + " food held here (limit " + GuidedAmount(farm.FoodCapacity) + "). " +
                    (farm.Growing ? "Next harvest is expected on turn " + farm.ReadyTurn + ". " : "") +
                    "Crops and local stores stay in this region when you travel. Click for the harvest forecast, costs and controls.";
                return;
            }
            int animalId = map.PeekAnimal(point.X, point.Y);
            Beast animal = game.Beasts.FirstOrDefault(b => b.Id == animalId && b.Count > 0 && game.Explored.Contains(b.CellId));
            if (animal != null) { GuidedAnimalTooltip(animal, out title, out text); return; }
            int bandId = map.PickBand(point.X, point.Y);
            Band band = game.Bands.FirstOrDefault(b => b.Id == bandId && b.Population > 0 && game.Explored.Contains(b.CellId));
            if (band != null) { GuidedBandTooltip(band, out title, out text); return; }
            int stack = map.PickUnitStack(point.X, point.Y);
            if (stack >= 0 && game.Explored.Contains(stack))
            {
                int animals = game.Beasts.Count(b => b.CellId == stack && b.Count > 0);
                title = "Groups sharing this place";
                text = "Several separate groups occupy this hex. " + animals + " animal " + (animals == 1 ? "group is" : "groups are") +
                    " observed here. Click the count to inspect the wildlife; use each people's counter to identify that band.";
                return;
            }
            int boundary = map.GuidedTooltipBoundary(game, point);
            if (boundary > 0)
            {
                title = boundary == 2 ? "Edge of known land" : "Your gathering region";
                text = boundary == 2 ? "The dashed outline ends where your knowledge ends. Your region may continue into the mist. Faint sketches beyond it are rumors; their terrain and occupants are unconfirmed." :
                    "The solid outline marks the observed edge of your current region. Gather sends people across this region for 1 influence. Move leads the whole tribe into a neighboring region for 1 influence.";
                return;
            }
            int cellId = map.Pick(point.X, point.Y);
            // Unknown cells deliberately return before any terrain, names, yield,
            // population or wildlife information is read from the world.
            if (cellId < 0 || !game.Explored.Contains(cellId))
            {
                title = "Uncharted land";
                text = "Your people have not explored here. Faint animal and mountain sketches are rumors, not confirmed sightings. Traveling reveals the ground and any groups actually there. Use Move to inspect the available routes.";
                return;
            }
            GuidedTerrainTooltip(game.World.Cells[cellId], out title, out text);
        }

        private void GuidedAnimalTooltip(Beast animal, out string title, out string text)
        {
            title = animal.Count + " " + LivestockEconomy.DisplayName(game, animal).ToLowerInvariant();
            string nature = animal.Kind == BeastKind.Deer ? "Skittish grazers; they favor quieter ground away from people." :
                animal.Kind == BeastKind.Goats ? "Wild goats favor quieter ground when people are near." :
                animal.Kind == BeastKind.Aurochs ? "A herd of wild cattle, moving between feeding grounds." :
                animal.Kind == BeastKind.Mammoths ? "A slow-moving mammoth herd. Hunting one is especially dangerous." :
                animal.Kind == BeastKind.Wolves ? "A roaming wolf pack." : "A roaming dragon.";
            if (animal.Domestic)
                text = "A domestic group belonging to a band. The number shows living animals, not food in reserve.";
            else
            {
                bool prey = animal.Kind == BeastKind.Deer || animal.Kind == BeastKind.Goats || animal.Kind == BeastKind.Aurochs || animal.Kind == BeastKind.Mammoths;
                bool local = game.World.Cells[animal.CellId].RegionId == game.World.Cells[game.Player.CellId].RegionId;
                text = nature + " Wild groups move independently as turns end; they do not attack your tribe in this guided beginning.\n\n";
                text += prey ? (local ? "A hunting decision may offer this herd. " : "A herd must be in your current region before a hunting decision can offer it. ") +
                    "A hunt costs 1 influence and can bring meat or cost lives." : "This species is not offered by the guided hunting decisions.";
                text += " Domestication is not an available guided order.";
            }
            text += "\n\nClick the counter for wildlife details.";
        }

        private void GuidedBandTooltip(Band band, out string title, out string text)
        {
            if (band.Id == game.Player.Id)
            {
                title = "Your tribe / " + band.Name;
                text = band.Population + " people, with " + game.Influence + " influence available. Gather and Move each cost 1; unspent influence carries forward.\n\n" +
                    GuidedAmount(band.Food) + " food, " + GuidedAmount(band.Wood) + " wood and " + GuidedAmount(band.Salt) +
                    " salt in reserve. Supplies explains your stores; People & land records your community. [Home] centers this band.";
                return;
            }
            if (IsGuidedFantasyBand(band.Id))
            {
                FantasyPeople people = game.PeopleOf(band);
                bool metPeople = game.GuidedHasMetPeople(band.Id);
                title = UnitArt.PeopleLabel(people) + (metPeople ? " / " + band.Name : "");
                text = (metPeople ? band.Population + " people in this separate band. " : "") +
                    (game.FantasyRelationsEnabled ? metPeople ? GuidedFantasyRelationStatus(band.Id) + ". " + game.FantasyPeopleStorySummary(band.Id) :
                        "An observed band whose intentions and relationships are not yet known." : game.GuidedFantasyPeopleSummary(band.Id));
                text += game.GuidedBandsWithinMeetingDistance(game.Player.Id, band.Id) ?
                    "\n\nYour bands are within one hex of each other." : "\n\nThey are more than one hex away.";
                text += " Click their counter for these people's details.";
                if (people == FantasyPeople.Goblin && metPeople && !game.FantasyRelationsEnabled) text += " Goblins do not offer peaceful exchanges.";
                return;
            }
            GuidedHouseholdInfo household = game.GuidedHouseholds.FirstOrDefault(h => h.BandId == band.Id);
            if (household != null || game.CanControlBand(band.Id) || game.TribeOf(band.Id) == game.PlayerTribeId)
            {
                title = band.Name;
                text = band.Population + " people. " + (household == null ? "A band of your own tribe." : household.Status) +
                    "\n\nOpen People & land to review your households, their journeys and the directions available to them.";
                return;
            }
            bool neighbor = game.GuidedCloseContactEnabled && band.Id == game.GuidedNeighborBandId;
            bool met = neighbor && game.GuidedContactMade || game.Encounters.Records.Any(e => e.PlayerInvolved &&
                e.ActorKind == UnitKind.Band && e.TargetKind == UnitKind.Band && e.Kind != EncounterKind.Move &&
                (e.ActorId == band.Id || e.TargetId == band.Id));
            title = met ? band.Name : "Other people";
            text = met ? band.Population + " people in a separate band. " : "An observed band whose identity your people have not established. ";
            if (neighbor)
            {
                text += game.GuidedBandsWithinMeetingDistance(game.Player.Id, band.Id) ?
                    "You are within one hex, close enough for a meeting." : "They are more than one hex away. A visible counter alone does not begin a meeting.";
                text += "\n\nClick their counter for nearby-people details. First contact and its choices arrive as a decision.";
            }
            else text += "It follows its own paths. Seeing a band does not reveal its stores, intentions or relationships.";
        }

        private void GuidedTerrainTooltip(Cell cell, out string title, out string text)
        {
            string region = game.GuidedRegionDisplayName(cell.RegionId);
            title = cell.Terrain.ToString() + (cell.IsLand ? " / " + region : "");
            switch (cell.Terrain)
            {
                case Terrain.Forest: text = "Woodland provides plants to gather and wood for fires. Gather sends your people across the whole region to collect its resources."; break;
                case Terrain.Mountains: text = "High, rocky ground shapes the resources your people can gather. Move travels between regions; its route preview shows the land entrance your tribe will use."; break;
                case Terrain.Hills: text = "Rounded ridges mark hilly ground. The region can contain several terrain types, each contributing to its gathering yield."; break;
                case Terrain.Wetland: text = "Wetlands mark damp ground and reed waters. Their local productivity contributes to regional gathering."; break;
                case Terrain.Desert: text = "Dry, stony terrain. Gathering is harder on poor ground, and repeated use can reduce what remains available."; break;
                case Terrain.Tundra: text = "Cold-country terrain. Its productivity and your people's adaptation affect the food available from the region."; break;
                case Terrain.Ocean: case Terrain.Coast: text = "Water lies beyond the land. Guided Move uses reachable land entrances between neighboring regions; water is not a gathering destination."; return;
                case Terrain.Ice: text = "Ice is excluded from regional gathering and guided travel destinations."; return;
                default: text = "Open grassland. Plants and prior gathering shape the resources available across the region."; break;
            }
            if (game.ForestDensityEnabled && cell.Terrain == Terrain.Forest)
            {
                double density = ForestEcology.Density(game.World, cell);
                title = ForestEcology.Label(density) + " / " + region;
                text = ForestEcology.Description(density) + " Denser woodland provides more wood; the tree groups on the map show this local abundance.";
            }
            if (game.ForestDensityEnabled && game.WoodEnabled)
                text += "\n\nLocal wood estimate for your band: " + GuidedAmount(WoodEconomy.GatherYield(game, game.Player, cell.Id)) +
                    ". Gather averages these local estimates across the whole region, then accounts for prior gathering.";
            GuidedLandMemory memory = game.GuidedMemory(cell.RegionId);
            if (memory != null) text += "\n\n" + memory.Name + ": " + memory.Meaning + ".";
            if (cell.RegionId == game.World.Cells[game.Player.CellId].RegionId)
            {
                GuidedResourceYield yield = game.GuidedGatherForecast();
                text += "\n\nGather here: about " + GuidedAmount(yield.Food) + " food, " + GuidedAmount(yield.Wood) + " wood and " +
                    GuidedAmount(yield.Salt) + " salt for 1 influence, across the whole region. Storage limits what you keep.";
            }
            else text += "\n\nGather works across your current region. Use Move to reach this region; its gathering forecast is available after arrival.";
        }
    }
}

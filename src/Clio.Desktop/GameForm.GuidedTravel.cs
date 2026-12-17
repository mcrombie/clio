using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private GuidedRegionDestination[] guidedTravelRoutes = new GuidedRegionDestination[0];
        private readonly List<Tuple<RectangleF, int>> guidedTravelRows = new List<Tuple<RectangleF, int>>();
        private int guidedPreviewCell = -1;
        private bool guidedTravelCameraSaved;
        private double guidedBeforeTravelLongitude, guidedBeforeTravelLatitude, guidedBeforeTravelZoom;

        private void BeginGuidedTravelPreview()
        {
            if (!guidedTravelCameraSaved)
            {
                guidedBeforeTravelLongitude = map.Longitude; guidedBeforeTravelLatitude = map.Latitude; guidedBeforeTravelZoom = map.Zoom;
                guidedTravelCameraSaved = true;
            }
            guidedTravelRoutes = game.GuidedDestinations();
            guidedPreviewCell = guidedTravelRoutes.Length > 0 ? guidedTravelRoutes[0].CellId : -1;
            guidedTravelRows.Clear(); guidedRoutePage = 0;
            ResetGuidedJourneyPreview();
            map.SetBounds(campaignSurface);
            map.FitGuidedTravel(game, guidedTravelRoutes, GuidedTravelMapArea());
            buttons.Clear(); hoverPoint = new PointF(-1, -1); Invalidate();
        }

        private RectangleF GuidedTravelMapArea()
        {
            // Reserve only the drawer, rather than shrinking the entire world.
            float left = Math.Max(408, campaignSurface.Left + 20);
            return new RectangleF(left, campaignSurface.Top + 95, Math.Max(240, campaignSurface.Right - left - 28),
                Math.Max(200, campaignSurface.Height - 170));
        }

        private void EndGuidedTravelPreview(bool movedToRegion)
        {
            if (guidedTravelCameraSaved)
            {
                map.Longitude = guidedBeforeTravelLongitude; map.Latitude = guidedBeforeTravelLatitude; map.Zoom = guidedBeforeTravelZoom;
                if (movedToRegion) map.Focus(game.World.Cells[game.Player.CellId]);
                map.InvalidateTerrain();
            }
            guidedTravelCameraSaved = false; guidedTravel = false; guidedPreviewCell = -1;
            guidedTravelRoutes = new GuidedRegionDestination[0]; guidedTravelRows.Clear(); map.ClearGuidedTravelPreview();
            ClearGuidedJourneyPreview();
            buttons.Clear(); hoverPoint = new PointF(-1, -1); Invalidate();
        }

        private void DrawGuidedTravelPreview(Graphics g)
        {
            if (GuidedJourneyTravelActive) { DrawGuidedJourneyPreview(g); return; }
            map.DrawGuidedTravelPreview(g, game, guidedTravelRoutes, guidedPreviewCell);
            guidedTravelRows.Clear();
            float journeyOffset = game.GuidedJourneysEnabled ? 46 : 0;
            GuidedSheet(g, new RectangleF(24, 112, 348, 584 + journeyOffset));
            Typography.Label(g, "Move / 1 influence", new RectangleF(44, 132, 305, 22), 12, MapPaper.Russet);
            Typography.Line(g, "Choose a region", new RectangleF(42, 168, 309, 40), 28, MapPaper.Ink, TypeRole.Heading, true);
            Typography.Draw(g, "Hover to preview. Click or press its number to travel.",
                new RectangleF(45, 216, 299, 47), 17, MapPaper.MutedInk, TypeRole.Body);
            if (game.GuidedJourneysEnabled) DrawGuidedJourneyTabs(g);
            int pages = Math.Max(1, (guidedTravelRoutes.Length + 3) / 4);
            guidedRoutePage = Math.Max(0, Math.Min(pages - 1, guidedRoutePage));
            for (int i = guidedRoutePage * 4; i < Math.Min(guidedTravelRoutes.Length, guidedRoutePage * 4 + 4); i++)
            {
                GuidedRegionDestination route = guidedTravelRoutes[i];
                RectangleF bounds = new RectangleF(44, 282 + journeyOffset + (i % 4) * 66, 307, 59);
                bool selectedRoute = route.CellId == guidedPreviewCell;
                string travelReason; bool canTravel = game.GuidedTravelAvailable(out travelReason);
                Color routeInk = canTravel ? MapPaper.Ink : MapPaper.DisabledInk;
                MapPaper.Surface(g, bounds, false, selectedRoute);
                Typography.Line(g, (i + 1).ToString(), new RectangleF(bounds.X + 7, bounds.Y + 10, 28, 33), 23,
                    canTravel && selectedRoute ? MapPaper.Russet : routeInk, TypeRole.Number, false, StringAlignment.Center);
                Typography.Line(g, GuidedBearing(route.CellId), new RectangleF(bounds.X + 44, bounds.Y + 4, 249, 26), 19, routeInk, TypeRole.Heading);
                Typography.Line(g, route.Name, new RectangleF(bounds.X + 44, bounds.Y + 31, 249, 22), 15, MapPaper.MutedInk, TypeRole.Body, true);
                guidedTravelRows.Add(Tuple.Create(bounds, route.CellId));
                var memory = game.GuidedMemory(route.RegionId);
                var opportunity = game.GuidedOpportunities.FirstOrDefault(o => o.RegionId == route.RegionId);
                string tip = route.Name + ". " + (memory == null ? "Your people have not lived here yet." :
                    memory.Meaning + ". Familiarity: +" + (memory.FamiliarityBonus * 100).ToString("0") + "% gathering food.");
                if (opportunity != null) tip += " " + opportunity.Title + ": turns " + opportunity.StartTurn + "–" + opportunity.EndTurn +
                    ". " + opportunity.Description;
                tip += i < 9 ? " Press " + (i + 1) + " to travel here (number row or numpad)." : " Use Up/Down to preview this route, then Enter to travel.";
                if (!canTravel) tip += game.Influence < 1 ? " You need 1 influence to travel; you can still inspect the route." : " " + travelReason + " You can still inspect the route.";
                else if (game.MovementPointsEnabled) tip += " Your people walk one hex per movement point each turn until they arrive.";
                buttons.Add(new UiButton(bounds, delegate { ChooseGuidedTravelCell(route.CellId); }) { Tip = tip });
            }
            if (guidedTravelRoutes.Length == 0)
                Typography.Draw(g, "No neighboring land region is reachable. Your tribe can remain here and gather supplies.", new RectangleF(46, 300 + journeyOffset, 299, 129), 20, MapPaper.Ink, TypeRole.Body);
            Typography.Draw(g, "Up/Down: preview / Enter: travel\n" + (game.GuidedJourneysEnabled ? "Tab: switch / Page Up/Down: pages" : "Solid ink: known / Dashes: unknown"), new RectangleF(46, 555 + journeyOffset, 299, 44), 16, MapPaper.MutedInk, TypeRole.Annotation);
            GuidedButton(g, "Back", new RectangleF(44, 625 + journeyOffset, 105, 44), delegate { EndGuidedTravelPreview(false); }, "Return to the map without spending influence. [Esc]");
            if (pages > 1)
            {
                GuidedButton(g, "‹", new RectangleF(179, 625 + journeyOffset, 40, 44), delegate { ChangeGuidedTravelPage(-1); }, "Previous routes.", guidedRoutePage > 0);
                Typography.Line(g, (guidedRoutePage + 1) + " / " + pages, new RectangleF(223, 625 + journeyOffset, 74, 44), 17, MapPaper.MutedInk, TypeRole.Body, false, StringAlignment.Center);
                GuidedButton(g, "›", new RectangleF(305, 625 + journeyOffset, 46, 44), delegate { ChangeGuidedTravelPage(1); }, "More routes.", guidedRoutePage + 1 < pages);
            }
            GuidedRegionDestination active = guidedTravelRoutes.FirstOrDefault(d => d.CellId == guidedPreviewCell);
            if (active != null)
            {
                RectangleF caption = new RectangleF(423, 29, 600, 68);
                GuidedSheet(g, caption, false);
                Typography.Line(g, GuidedBearing(active.CellId) + " · " + active.Name, new RectangleF(440, 36, 565, 29), 21, MapPaper.Ink, TypeRole.Heading, true);
                Typography.Line(g, active.Known ? "The pin marks your arrival. Only remembered land is outlined." : "The pin marks your arrival. The land and its resources remain unknown.",
                    new RectangleF(441, 69, 565, 21), 15, MapPaper.MutedInk, TypeRole.Body, true);
                var opportunity = game.GuidedOpportunities.FirstOrDefault(o => o.RegionId == active.RegionId);
                if (opportunity != null)
                {
                    RectangleF report = new RectangleF(423, 110, 600, 79); GuidedSheet(g, report, false);
                    Typography.Line(g, opportunity.Title + " · turns " + opportunity.StartTurn + "–" + opportunity.EndTurn,
                        new RectangleF(439, 119, 568, 26), 19, MapPaper.Russet, TypeRole.Heading, true);
                    Typography.Draw(g, opportunity.IsRumor ? "Reported abundance. Follow the preview; click or press its number to travel for 1 influence." :
                        "Confirmed abundance: Gather here during these turns for extra food.", new RectangleF(440, 150, 566, 34), 15, MapPaper.MutedInk, TypeRole.Body);
                }
            }
            Typography.Line(g, "Drag to pan · Scroll to zoom", new RectangleF(1090, 905, 450, 31), 17, MapPaper.MutedInk, TypeRole.Annotation, false, StringAlignment.Far);
        }

        private void ChangeGuidedTravelPage(int step)
        {
            guidedRoutePage += step;
            int index = guidedRoutePage * 4;
            if (index >= 0 && index < guidedTravelRoutes.Length) guidedPreviewCell = guidedTravelRoutes[index].CellId;
        }

        private void ChooseGuidedTravelCell(int cell)
        {
            if (game.GuidedJourneysEnabled && game.Influence < 1) return;
            RunGuidedCommand("guided-move:" + cell.ToString(CultureInfo.InvariantCulture));
        }

        private bool UpdateGuidedTravelHover(PointF point)
        {
            if (!guidedTravel || dragging) return false;
            if (GuidedJourneyTravelActive) return UpdateGuidedJourneyHover(point);
            int cell = -1;
            foreach (Tuple<RectangleF, int> row in guidedTravelRows)
                if (row.Item1.Contains(point)) { cell = row.Item2; break; }
            if (cell < 0 && !guidedPanels.Any(panel => panel.Contains(point))) cell = map.PickGuidedArrival(point);
            if (cell < 0) return false;
            if (cell != guidedPreviewCell)
            {
                guidedPreviewCell = cell;
                int index = Array.FindIndex(guidedTravelRoutes, route => route.CellId == cell);
                if (index >= 0) guidedRoutePage = index / 4;
                Invalidate();
            }
            return true;
        }

        private bool TryGuidedTravelMapClick(PointF point)
        {
            if (!guidedTravel || guidedPanels.Any(panel => panel.Contains(point))) return false;
            if (GuidedJourneyTravelActive) return TryGuidedJourneyMapClick(point);
            int cell = map.PickGuidedArrival(point);
            if (cell < 0) return false;
            ChooseGuidedTravelCell(cell); return true;
        }
    }
}

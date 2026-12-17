using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private bool guidedJourneyTab;
        private JourneyDestination[] guidedJourneys = new JourneyDestination[0];
        private string guidedPreviewJourney = "";
        private int guidedJourneyPage;
        private readonly List<Tuple<RectangleF, string>> guidedJourneyRows = new List<Tuple<RectangleF, string>>();
        private bool GuidedJourneyTravelActive { get { return game.GuidedJourneysEnabled && guidedTravel && guidedJourneyTab; } }

        private void ResetGuidedJourneyPreview()
        {
            guidedJourneyTab = false; guidedJourneyPage = 0; guidedJourneyRows.Clear();
            guidedJourneys = game.GuidedJourneysEnabled ? game.GuidedJourneys() : new JourneyDestination[0];
            guidedPreviewJourney = guidedJourneys.Length == 0 ? "" : guidedJourneys[0].Id;
        }

        private void ClearGuidedJourneyPreview()
        {
            guidedJourneyTab = false; guidedJourneyPage = 0; guidedPreviewJourney = "";
            guidedJourneys = new JourneyDestination[0]; guidedJourneyRows.Clear();
        }

        // Report and commitment pins can open the same reviewable route drawer.
        // A preview never executes a travel command or reveals a hidden unit.
        private void OpenGuidedJourneyPreview(string id)
        {
            if (!game.GuidedJourneysEnabled || game.BattleLocked) return;
            if (!guidedTravel) OpenGuidedTravel();
            if (!guidedTravel) return;
            SetGuidedJourneyTab(true);
            int index = Array.FindIndex(guidedJourneys, route => route.Id == id);
            if (index >= 0) { guidedPreviewJourney = id; guidedJourneyPage = index / 4; guidedPreviewCell = guidedJourneys[index].CellId; }
            FitGuidedJourneyPage(); buttons.Clear(); Invalidate();
        }

        private void SetGuidedJourneyTab(bool journeys)
        {
            if (!game.GuidedJourneysEnabled || !guidedTravel) return;
            guidedJourneyTab = journeys; map.ClearGuidedTravelPreview();
            guidedTravelRows.Clear(); guidedJourneyRows.Clear();
            map.Zoom = guidedBeforeTravelZoom;
            if (journeys)
            {
                guidedJourneys = game.GuidedJourneys();
                int index = Array.FindIndex(guidedJourneys, route => route.Id == guidedPreviewJourney);
                if (index < 0) index = 0;
                guidedPreviewJourney = guidedJourneys.Length == 0 ? "" : guidedJourneys[index].Id;
                guidedJourneyPage = index / 4;
                guidedPreviewCell = guidedJourneys.Length == 0 ? -1 : guidedJourneys[index].CellId;
                FitGuidedJourneyPage();
            }
            else
            {
                int index = Math.Min(Math.Max(0, guidedRoutePage * 4), guidedTravelRoutes.Length - 1);
                guidedPreviewCell = index >= 0 ? guidedTravelRoutes[index].CellId : -1;
                map.FitGuidedTravel(game, guidedTravelRoutes, GuidedTravelMapArea());
            }
            HideGuidedMapTooltip(); buttons.Clear(); hoverPoint = new PointF(-1, -1); Invalidate();
        }

        private JourneyDestination[] GuidedJourneyPageRoutes()
        { return guidedJourneys.Skip(guidedJourneyPage * 4).Take(4).ToArray(); }

        private void FitGuidedJourneyPage()
        {
            RectangleF area = GuidedTravelMapArea(); area.Y += 190; area.Height = Math.Max(200, area.Height - 190);
            map.FitGuidedJourneys(game, GuidedJourneyPageRoutes(), area);
        }

        private void DrawGuidedJourneyTabs(Graphics g)
        {
            GuidedButton(g, "Regions", new RectangleF(44, 272, 118, 35), delegate { SetGuidedJourneyTab(false); },
                "Choose an ordinary neighboring land region. [Tab] switches travel lists.", true, null, !guidedJourneyTab);
            GuidedButton(g, "People & reports", new RectangleF(170, 272, 181, 35), delegate { SetGuidedJourneyTab(true); },
                "Follow a reported homeland or visit an observed people. Each leg costs 1 influence. [Tab] switches lists.", true, null, guidedJourneyTab);
        }

        private void DrawGuidedJourneyPreview(Graphics g)
        {
            JourneyDestination[] page = GuidedJourneyPageRoutes();
            map.DrawGuidedJourneysPreview(g, game, page, guidedPreviewJourney);
            guidedJourneyRows.Clear();
            foreach (var pin in map.GuidedJourneyTargets)
            {
                JourneyDestination route = page.FirstOrDefault(r => r.Id == pin.Item2);
                if (route == null) continue;
                string id = route.Id;
                buttons.Add(new UiButton(pin.Item1, delegate { ChooseGuidedJourney(id); }) { Tip = GuidedJourneyTip(route) });
            }
            GuidedSheet(g, new RectangleF(24, 112, 348, 630));
            Typography.Label(g, "Move / 1 influence per leg", new RectangleF(44, 132, 305, 22), 12, MapPaper.Russet);
            Typography.Line(g, "People & reports", new RectangleF(42, 168, 309, 40), 28, MapPaper.Ink, TypeRole.Heading, true);
            Typography.Draw(g, "Hover to preview the next leg. Click or press its number to travel.", new RectangleF(45, 216, 299, 47), 17, MapPaper.MutedInk, TypeRole.Body);
            DrawGuidedJourneyTabs(g);
            for (int i = 0; i < page.Length; i++)
            {
                JourneyDestination route = page[i]; string id = route.Id;
                RectangleF row = new RectangleF(44, 328 + i * 66, 307, 59);
                bool preview = id == guidedPreviewJourney;
                MapPaper.Surface(g, row, false, preview);
                Color ink = route.CanTravel ? MapPaper.Ink : MapPaper.DisabledInk;
                Typography.Line(g, (i + 1).ToString(), new RectangleF(row.X + 7, row.Y + 10, 28, 33), 23, preview ? MapPaper.Russet : ink, TypeRole.Number, false, StringAlignment.Center);
                Typography.Line(g, route.Title, new RectangleF(row.X + 43, row.Y + 4, 250, 26), 19, ink, TypeRole.Heading, true);
                string detail = !route.CanTravel ? "Unavailable / hover for reason" : route.Id.StartsWith("rumor-", StringComparison.Ordinal) ? "Reported direction / next approach" :
                    route.Id.StartsWith("visit:", StringComparison.Ordinal) ? "Visit this people / arrive nearby" : "A promise to keep / next leg";
                Typography.Line(g, detail, new RectangleF(row.X + 43, row.Y + 31, 250, 22), 14, MapPaper.MutedInk, TypeRole.Body, true);
                guidedJourneyRows.Add(Tuple.Create(row, id));
                buttons.Add(new UiButton(row, delegate { ChooseGuidedJourney(id); }) { Tip = GuidedJourneyTip(route) });
            }
            if (page.Length == 0)
                Typography.Draw(g, "No reported homeland or observed visitor is available yet. Explore nearby regions; new reports will appear here.", new RectangleF(46, 344, 299, 134), 20, MapPaper.Ink, TypeRole.Body);
            Typography.Draw(g, "1–4: this page / Up/Down: preview\nEnter: travel / Tab: switch lists\nSolid: known / dashes: unknown", new RectangleF(46, 597, 299, 66), 15, MapPaper.MutedInk, TypeRole.Annotation);
            GuidedButton(g, "Back", new RectangleF(44, 671, 105, 44), delegate { EndGuidedTravelPreview(false); }, "Return to the map without spending influence. [Esc]");
            int pages = Math.Max(1, (guidedJourneys.Length + 3) / 4);
            if (pages > 1)
            {
                GuidedButton(g, "\u2039", new RectangleF(179, 671, 40, 44), delegate { ChangeGuidedJourneyPage(-1); }, "Previous journeys. [Page Up]", guidedJourneyPage > 0);
                Typography.Line(g, (guidedJourneyPage + 1) + " / " + pages, new RectangleF(223, 671, 74, 44), 17, MapPaper.MutedInk, TypeRole.Body, false, StringAlignment.Center);
                GuidedButton(g, "\u203a", new RectangleF(305, 671, 46, 44), delegate { ChangeGuidedJourneyPage(1); }, "More journeys. [Page Down]", guidedJourneyPage + 1 < pages);
            }
            JourneyDestination active = guidedJourneys.FirstOrDefault(route => route.Id == guidedPreviewJourney);
            if (active != null)
            {
                GuidedSheet(g, new RectangleF(423, 29, 600, 89), false);
                Typography.Line(g, active.Title, new RectangleF(440, 36, 565, 29), 23, MapPaper.Ink, TypeRole.Heading, true);
                string caption = active.CanTravel ? active.Id.StartsWith("rumor-", StringComparison.Ordinal) ?
                    "Reported approach, not an exact camp. A journey may take several legs." : active.Id.StartsWith("visit:", StringComparison.Ordinal) ?
                    "Arrive beside this observed band, within meeting distance." :
                    "The pin marks the next leg toward this promise's meeting place." : active.Reason;
                if (active.CanTravel && active.Known && !active.RouteKnown) caption = "Known arrival; part of this route is uncharted.";
                Typography.Draw(g, caption, new RectangleF(441, 69, 565, 38), 16, MapPaper.MutedInk, TypeRole.Body);
                GuidedSheet(g, new RectangleF(423, 132, 600, 104), false);
                GuidedFittedText(g, active.Description, new RectangleF(440, 143, 565, 80), 17, 15, MapPaper.Ink, TypeRole.Body);
            }
        }

        private static string GuidedJourneyTip(JourneyDestination route)
        { return route.Description + " " + (route.CanTravel ? "Travel this leg for 1 influence. " : route.Reason + " ") +
            (route.RouteKnown ? "The route and arrival are on remembered land." : route.Known ?
                "Known arrival; part of this route is uncharted." : "Unseen terrain and occupants stay unknown until you arrive."); }

        private void ChooseGuidedJourney(string id)
        {
            JourneyDestination route = game.GuidedJourneys().FirstOrDefault(r => r.Id == id);
            if (route == null || !route.CanTravel || GuidedDecisionPending || game.BattleLocked) return;
            RunGuidedCommand("guided-journey:" + id);
        }

        private void ChangeGuidedJourneyPage(int step)
        {
            int pages = Math.Max(1, (guidedJourneys.Length + 3) / 4);
            guidedJourneyPage = Math.Max(0, Math.Min(pages - 1, guidedJourneyPage + step));
            int index = guidedJourneyPage * 4;
            guidedPreviewJourney = index < guidedJourneys.Length ? guidedJourneys[index].Id : "";
            guidedPreviewCell = index < guidedJourneys.Length ? guidedJourneys[index].CellId : -1;
            FitGuidedJourneyPage(); buttons.Clear(); Invalidate();
        }

        private void PreviewGuidedJourneyStep(int step)
        {
            if (guidedJourneys.Length == 0) return;
            int current = Array.FindIndex(guidedJourneys, r => r.Id == guidedPreviewJourney);
            int index = Math.Max(0, Math.Min(guidedJourneys.Length - 1, current + step));
            int previousPage = guidedJourneyPage; guidedJourneyPage = index / 4;
            guidedPreviewJourney = guidedJourneys[index].Id; guidedPreviewCell = guidedJourneys[index].CellId;
            if (previousPage != guidedJourneyPage) FitGuidedJourneyPage();
            HideGuidedMapTooltip(); buttons.Clear(); Invalidate();
        }

        private bool UpdateGuidedJourneyHover(PointF point)
        {
            string id = guidedJourneyRows.Where(row => row.Item1.Contains(point)).Select(row => row.Item2).FirstOrDefault();
            if (id == null && !guidedPanels.Any(panel => panel.Contains(point))) id = map.PickGuidedJourney(point);
            if (String.IsNullOrEmpty(id)) return false;
            if (guidedPreviewJourney != id)
            {
                guidedPreviewJourney = id;
                JourneyDestination route = guidedJourneys.FirstOrDefault(r => r.Id == id); guidedPreviewCell = route == null ? -1 : route.CellId;
                Invalidate();
            }
            return true;
        }

        private bool TryGuidedJourneyMapClick(PointF point)
        {
            string id = map.PickGuidedJourney(point);
            if (String.IsNullOrEmpty(id)) return false;
            ChooseGuidedJourney(id); return true;
        }
    }
}

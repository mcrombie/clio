using System;
using System.Drawing;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private int guidedPointedOpportunity = -1;
        private bool guidedPointedRoute;

        private GuidedOpportunity GuidedPointedOpportunity
        {
            get
            {
                if (!GuidedGame || !guidedReport || game.Turn < 3 || game.IsOver || GuidedArcModal ||
                    guidedTravel || guidedSupplies || guidedMenu || guidedPeople) return null;
                GuidedOpportunity opportunity = game.GuidedOpportunities.FirstOrDefault(o => o.Id == guidedPointedOpportunity);
                // A queued or expired report must never point to another mark
                // merely because it has the same title or is first in the list.
                return opportunity != null && guidedBriefText.IndexOf(opportunity.Title, StringComparison.OrdinalIgnoreCase) >= 0 ? opportunity : null;
            }
        }

        private float GuidedPointerRowHeight { get { return GuidedPointedOpportunity != null || guidedReportJourneyId.Length > 0 || guidedReportPromisePartner >= 0 || guidedReportFarming ? 54 : 0; } }

        private void ResetGuidedPointer()
        {
            guidedPointedOpportunity = -1; guidedPointedRoute = false;
            UpdateGuidedPointer("", !String.IsNullOrEmpty(game.GuidedOpportunityReport));
        }

        private void UpdateGuidedPointer(string previousReport, bool newOpportunity)
        {
            guidedPointedOpportunity = -1; guidedPointedRoute = false;
            if (!newOpportunity || game.GuidedOpportunityReport == previousReport) return;
            GuidedOpportunity opportunity = game.GuidedOpportunities.FirstOrDefault(o => o.Id == game.GuidedOpportunityReportId);
            if (opportunity != null && guidedBriefText.IndexOf(opportunity.Title, StringComparison.OrdinalIgnoreCase) >= 0)
                guidedPointedOpportunity = opportunity.Id;
        }

        private RectangleF GuidedPointerMapArea()
        {
            return new RectangleF(Math.Max(30, campaignSurface.Left + 20), Math.Max(128, campaignSurface.Top + 110),
                Math.Max(250, Math.Min(1090, campaignSurface.Right - 26) - Math.Max(30, campaignSurface.Left + 20)),
                Math.Max(240, Math.Min(824, campaignSurface.Bottom - 125) - Math.Max(128, campaignSurface.Top + 110)));
        }

        private void DrawGuidedAdviserPointer(Graphics g)
        {
            GuidedOpportunity opportunity = GuidedPointedOpportunity;
            if (opportunity == null) return;
            map.DrawGuidedOpportunityPointer(g, game, opportunity, new PointF(1134, 247), GuidedPointerMapArea(), guidedPointedRoute);
        }

        private void DrawGuidedPointerButton(Graphics g, float y)
        {
            GuidedOpportunity opportunity = GuidedPointedOpportunity;
            if (opportunity == null)
            {
                if (guidedReportFarming)
                {
                    AgricultureSiteInfo[] sites = game.GuidedAgricultureSites;
                    bool discussion = game.GuidedHarvestLegacyAvailable;
                    GuidedButton(g, discussion ? "Consider the harvest" : "Read the growing grounds", new RectangleF(1159, y, sites.Length == 1 ? 243 : 386, 38),
                        delegate { if (discussion) RunGuidedCommand("guided-harvest-open"); else OpenGuidedAgriculture(sites.Length == 1 ? sites[0].Id : -1); },
                        discussion ? "Read three optional ways to use this experience. Opening costs nothing; Consider later returns to the map without choosing." :
                        "Read harvest dates, local stores and standing work. This spends no influence and does not change your farming choices.");
                    if (sites.Length == 1)
                    {
                        string route = "agriculture:" + sites[0].Id;
                        GuidedButton(g, "Show on map", new RectangleF(1409, y, 136, 38),
                            delegate { OpenGuidedJourneyPreview(route); }, "Locate this growing place and preview the return route. No travel or influence is spent.");
                    }
                }
                else if (guidedReportPromisePartner >= 0)
                {
                    int partner = guidedReportPromisePartner;
                    GuidedButton(g, "Read optional promise", new RectangleF(1159, y, 386, 38),
                        delegate { OpenGuidedCommitments(partner); }, "Read the destination, cost and reward. Opening the terms does not accept them or spend influence.");
                }
                else if (guidedReportJourneyId.Length > 0)
                {
                    string journey = guidedReportJourneyId;
                    GuidedButton(g, "Preview the reported route", new RectangleF(1159, y, 386, 38),
                        delegate { OpenGuidedJourneyPreview(journey); }, "Show the next leg on the map without travelling or spending influence.");
                }
                return;
            }
            GuidedButton(g, guidedPointedRoute ? "Show this place again" : "Show on map", new RectangleF(1159, y, 386, 38),
                ShowGuidedPointedOpportunity,
                opportunity.Title + ", turns " + opportunity.StartTurn + "\u2013" + opportunity.EndTurn +
                ". Frame the tribe and the reported place, and preview the route. This does not move anyone or spend influence. Uncharted details remain unknown.");
        }

        private void ShowGuidedPointedOpportunity()
        {
            GuidedOpportunity opportunity = GuidedPointedOpportunity;
            if (opportunity == null) return;
            // Presentation only: never call a simulation command, Reveal, or
            // the clickable travel chooser from this adviser action.
            map.SetBounds(campaignSurface);
            map.FitGuidedOpportunity(game, opportunity.CellId, GuidedPointerMapArea());
            guidedPointedRoute = true; buttons.Clear(); hoverPoint = new PointF(-1, -1); Invalidate();
        }
    }
}

using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private int guidedAgricultureSiteId = -1;
        private int guidedAgricultureSitePage;
        private int guidedAgricultureActionPage;

        private void OpenGuidedAgriculture(int siteId = -1)
        {
            if (!game.GuidedAgricultureEnabled || game.BattleLocked) return;
            if (guidedTravel) EndGuidedTravelPreview(false);
            guidedAgricultureSiteId = game.GuidedAgricultureSites.Any(s => s.Id == siteId) ? siteId : -1;
            if (guidedAgricultureSiteId >= 0)
                guidedAgricultureSitePage = Array.FindIndex(game.GuidedAgricultureSites.OrderBy(s => s.Id).ToArray(), s => s.Id == guidedAgricultureSiteId) / 2;
            guidedAgricultureActionPage = 0;
            ResetGuidedNeighborCard(); HideGuidedMapTooltip();
            OpenGuidedPeople(5);
        }

        // Uses the shared People & land sheet; no second header or permanent HUD.
        private void DrawGuidedAgriculture(Graphics g)
        {
            AgricultureSiteInfo[] sites = game.GuidedAgricultureSites.OrderBy(s => s.Id).ToArray();
            if (guidedAgricultureSiteId >= 0 && !sites.Any(s => s.Id == guidedAgricultureSiteId)) guidedAgricultureSiteId = -1;
            DrawGuidedAgriculturePlaces(g, sites);
            AgricultureSiteInfo site = guidedAgricultureSiteId < 0 ? sites.FirstOrDefault(s => s.IsHere) :
                sites.FirstOrDefault(s => s.Id == guidedAgricultureSiteId);
            DrawGuidedHarvestLegacyEntry(g, site);
            if (!game.GuidedAgricultureIntroduced || site == null)
            {
                DrawGuidedAgricultureBeginning(g);
                return;
            }
            string timing = site.Growing ? "Turn " + site.ReadyTurn : site.FoodStored > 0 || site.WoodStored > 0 ? "Available" : "Not growing";
            Typography.Label(g, site.Status + " / " + (site.IsHere ? "Here" : "Another region") + (!site.Running ? " / Replanting paused" : ""),
                new RectangleF(884, 289, GuidedHarvestLegacyEntryVisible ? 309 : 638, 23), 12, site.FoodStored > 0 ? MapPaper.Green : MapPaper.MutedInk);
            Typography.Line(g, site.Title, new RectangleF(881, 317, 642, 43), 28, MapPaper.Ink, TypeRole.Heading, true);
            string description = site.Growing ? site.Practice == "tending" ?
                "The useful plants grow while you travel; weather affects their yield. " :
                "The crop is growing. Weather and care here affect its yield. " : "Your harvest stays on this land. ";
            description += "While here, households draw food and fuel automatically. Collect extra before travelling. ";
            description += site.Running ? "Replanting uses spare seed food and wood while here." : "Future planting is paused; existing crops remain.";
            GuidedAgricultureText(g, description, new RectangleF(883, 368, 639, 99), 21, 18, MapPaper.Ink, site.Description);
            Art.Line(g, MapPaper.Rule, .8f, 883, 477, 1522, 477);
            DrawGuidedAgricultureMetric(g, 883, "Food stored", GuidedAmount(site.FoodStored) + " / " + GuidedAmount(site.FoodCapacity),
                "Food held at this site and its storage limit. Households draw up to two turns of meals automatically while here. Collect extra into available carrying room before travelling." +
                (game.GuidedHarvestLegacyStoreImproved(site.Id) ? " Your harvest decision enlarged this local store; it did not add food or carrying capacity." : ""));
            DrawGuidedAgricultureMetric(g, 1045, "Wood stored", GuidedAmount(site.WoodStored) + " / " + GuidedAmount(site.WoodCapacity),
                "Dry stalks and prunings become fuel, counted as wood. Households draw their fuel automatically while here; collect more into available carrying room before travelling.");
            DrawGuidedAgricultureMetric(g, 1207, site.Growing ? "Food forecast" : "Last harvest", GuidedAmount(site.ExpectedHarvest),
                site.Growing ? "Expected food from the next harvest before weather and attendance. This is a forecast, not food already stored." :
                "Food produced by the last harvest, before the local storage limit. Stored food and wood are shown separately.");
            DrawGuidedAgricultureMetric(g, 1369, "Timing", timing, site.Growing ? "Harvest expected around turn " + site.ReadyTurn + "." : "There is no crop currently growing.");
            string cycle = "Later sowing: " + GuidedAmount(site.CycleFoodCost) + " food + " + GuidedAmount(site.CycleWoodCost) + " wood. " +
                Math.Round(site.GatherMultiplier * 100) + "% gathering while crops grow. " + site.CompletedHarvests +
                (site.CompletedHarvests == 1 ? " harvest remembered." : " harvests remembered.");
            if (site.FoodStored > 0) cycle += " Best collected by turn " + site.ReturnUntilTurn + "; after that, food loses 20% each turn.";
            GuidedAgricultureText(g, cycle, new RectangleF(883, 555, 639, 67), 18, 17, MapPaper.MutedInk);

            string suffix = ":" + site.Id.ToString(CultureInfo.InvariantCulture);
            GuidedDecisionOption[] actions = game.GuidedAgricultureOptions.Where(o => !o.Id.StartsWith("start:", StringComparison.Ordinal) &&
                o.Id.EndsWith(suffix, StringComparison.Ordinal)).ToArray();
            DrawGuidedAgricultureActions(g, actions, site.Id);
            string route = "agriculture:" + site.Id.ToString(CultureInfo.InvariantCulture);
            GuidedButton(g, site.IsHere ? "Show this place" : "Show route", new RectangleF(883, 753, 217, 43),
                delegate { OpenGuidedJourneyPreview(route); }, "Preview this site's location and the next route leg. No travel or influence is spent.",
                game.GuidedJourneysEnabled && !GuidedDecisionPending && !String.Equals(site.Status, "Abandoned", StringComparison.OrdinalIgnoreCase), "move");
            Typography.Draw(g, site.RegionName, new RectangleF(1120, 750, 400, 51), 18, MapPaper.MutedInk, TypeRole.Annotation);
        }

        private bool GuidedHarvestLegacyEntryVisible
        {
            get { return game.GuidedHarvestLegacyEnabled && (game.GuidedHarvestLegacyAvailable || game.GuidedHarvestLegacyResolved); }
        }

        private void DrawGuidedHarvestLegacyEntry(Graphics g, AgricultureSiteInfo site)
        {
            if (!GuidedHarvestLegacyEntryVisible) return;
            RectangleF entry = new RectangleF(1209, 282, 313, 31);
            if (!game.GuidedHarvestLegacyResolved)
            {
                bool enabled = !game.BattleLocked && !GuidedDecisionPending;
                GuidedButton(g, "What the harvest leaves", entry,
                    delegate { RunGuidedCommand("guided-harvest-open"); },
                    "Optional harvest discussion. Read three possible lasting benefits and their exact costs before choosing. Opening spends nothing; Consider later postpones it." +
                    (enabled ? "" : " Finish the current decision first."), enabled);
                return;
            }
            string[] lessons = game.GuidedHarvestGrowingLessons;
            string label = site != null && game.GuidedHarvestLegacyStoreImproved(site.Id) ? "Local store improved" :
                lessons.Length > 0 ? "Growing lesson: " + String.Join(", ", lessons) : "Harvest legacy remembered";
            Typography.Line(g, label, entry, 17, MapPaper.Green, TypeRole.Annotation, true);
            buttons.Add(new UiButton(entry, delegate { }) { Tip = game.GuidedHarvestLegacySummary });
        }

        private void DrawGuidedAgriculturePlaces(Graphics g, AgricultureSiteInfo[] sites)
        {
            int pages = Math.Max(1, (sites.Length + 1) / 2);
            guidedAgricultureSitePage = Math.Max(0, Math.Min(guidedAgricultureSitePage, pages - 1));
            GuidedButton(g, "Here", new RectangleF(881, 238, 113, 37), delegate { OpenGuidedAgriculture(); },
                "Read cultivation in the tribe's current region. Opening this sheet spends nothing.", true, null, guidedAgricultureSiteId < 0);
            AgricultureSiteInfo[] shown = sites.Skip(guidedAgricultureSitePage * 2).Take(2).ToArray();
            for (int i = 0; i < shown.Length; i++)
            {
                AgricultureSiteInfo place = shown[i]; int id = place.Id;
                GuidedButton(g, place.RegionName, new RectangleF(1003 + i * 216, 238, 208, 37), delegate { OpenGuidedAgriculture(id); },
                    place.Title + " / " + place.RegionName + " / " + place.Status + ". Read this site's record without travelling.",
                    true, null, guidedAgricultureSiteId == id);
            }
            if (pages > 1)
            {
                GuidedButton(g, "\u2039", new RectangleF(1436, 238, 38, 37),
                    delegate { guidedAgricultureSitePage--; buttons.Clear(); Invalidate(); }, "Previous cultivated places.", guidedAgricultureSitePage > 0);
                GuidedButton(g, "\u203a", new RectangleF(1482, 238, 38, 37),
                    delegate { guidedAgricultureSitePage++; buttons.Clear(); Invalidate(); }, "More cultivated places.", guidedAgricultureSitePage + 1 < pages);
            }
        }

        private void DrawGuidedAgricultureBeginning(Graphics g)
        {
            Typography.Label(g, "Current region", new RectangleF(884, 289, GuidedHarvestLegacyEntryVisible ? 309 : 638, 23), 12, MapPaper.MutedInk);
            Typography.Line(g, game.GuidedRegionName(), new RectangleF(881, 317, 642, 43), 28, MapPaper.Ink, TypeRole.Heading, true);
            GuidedAgricultureText(g, game.GuidedAgricultureSummary, new RectangleF(883, 368, 639, 62), 20, 17, MapPaper.MutedInk);
            GuidedDecisionOption[] options = game.GuidedAgricultureOptions.Where(o => o.Id.StartsWith("start:", StringComparison.Ordinal)).Take(3).ToArray();
            if (options.Length == 0)
            {
                Typography.Draw(g, game.GuidedAgricultureIntroduced ? "No new cultivation is available here. The place record explains local conditions; you can keep gathering or travel elsewhere." :
                    "The First Adviser will introduce cultivation when your people are ready to consider it. Gathering and travel remain available.",
                    new RectangleF(884, 457, 637, 133), 21, MapPaper.MutedInk, TypeRole.Body);
                return;
            }
            for (int i = 0; i < options.Length; i++)
            {
                GuidedDecisionOption option = options[i];
                RectangleF card = new RectangleF(883, 442 + i * 118, 639, 109);
                bool enabled = option.Enabled && !GuidedDecisionPending && !game.BattleLocked;
                MapPaper.Surface(g, card, false, enabled && card.Contains(hoverPoint));
                Color ink = enabled ? MapPaper.Ink : MapPaper.DisabledInk;
                Typography.Line(g, option.Title, new RectangleF(card.X + 15, card.Y + 7, card.Width - 30, 29), 22, ink, TypeRole.Heading, true);
                string shortDescription = option.Id == "start:tending" ? "Tend useful plants, then return. Travel remains practical." :
                    option.Id == "start:mixed" ? "Keep gathering; spend one turn here caring for the crop." :
                    "Larger crops need three turns of care here and leave less time to gather.";
                GuidedFittedText(g, shortDescription, new RectangleF(card.X + 15, card.Y + 39, card.Width - 30, 25), 18, 16, ink, TypeRole.Body);
                string visibleEffect = String.Join(". ", option.Effect.Split(new[] { ". " }, StringSplitOptions.None).Take(2)) + ".";
                GuidedFittedText(g, visibleEffect, new RectangleF(card.X + 15, card.Y + 67, card.Width - 30, 38), 17, 16, enabled ? MapPaper.Russet : ink, TypeRole.Body);
                string action = option.Id;
                buttons.Add(new UiButton(card, enabled ? (Action)delegate { RunGuidedAgricultureCommand(action, -1); } : delegate { }) {
                    Tip = option.Title + ". " + option.Description + " " + option.Effect + (enabled ? " Click to begin immediately." : "") });
            }
        }

        private void DrawGuidedAgricultureMetric(Graphics g, float x, string label, string value, string tip)
        {
            RectangleF area = new RectangleF(x, 489, 153, 56);
            Typography.Label(g, label, new RectangleF(x + 1, 489, 151, 20), 11, MapPaper.MutedInk);
            Typography.Line(g, value, new RectangleF(x, 511, 153, 32), 23, MapPaper.Ink, TypeRole.Heading, true);
            buttons.Add(new UiButton(area, delegate { }) { Tip = tip });
        }

        private void DrawGuidedAgricultureActions(Graphics g, GuidedDecisionOption[] options, int siteId)
        {
            int pages = Math.Max(1, (options.Length + 3) / 4);
            guidedAgricultureActionPage = Math.Max(0, Math.Min(guidedAgricultureActionPage, pages - 1));
            if (pages > 1)
            {
                Typography.Label(g, "Actions " + (guidedAgricultureActionPage + 1) + "/" + pages, new RectangleF(884, 609, 449, 20), 11, MapPaper.MutedInk);
                GuidedButton(g, "\u2039", new RectangleF(1436, 608, 38, 25), delegate { guidedAgricultureActionPage--; buttons.Clear(); Invalidate(); },
                    "Previous site actions.", guidedAgricultureActionPage > 0);
                GuidedButton(g, "\u203a", new RectangleF(1482, 608, 38, 25), delegate { guidedAgricultureActionPage++; buttons.Clear(); Invalidate(); },
                    "More site actions.", guidedAgricultureActionPage + 1 < pages);
            }
            GuidedDecisionOption[] shown = options.Skip(guidedAgricultureActionPage * 4).Take(4).ToArray();
            for (int i = 0; i < shown.Length; i++)
            {
                GuidedDecisionOption option = shown[i]; string action = option.Id;
                string title = option.Title.Split(new[] { " / " }, StringSplitOptions.None)[0];
                GuidedButton(g, title, new RectangleF(883 + i % 2 * 326, 640 + i / 2 * 51, 313, 44),
                    delegate { RunGuidedAgricultureCommand(action, siteId); }, option.Description + " " + option.Effect,
                    option.Enabled && !GuidedDecisionPending && !game.BattleLocked, null,
                    option.Enabled && option.Id.StartsWith("collect:", StringComparison.Ordinal));
            }
            if (shown.Length == 0)
                Typography.Draw(g, "This site's record remains available. There are no current actions.", new RectangleF(884, 644, 637, 70), 19,
                    MapPaper.MutedInk, TypeRole.Annotation);
        }

        private void GuidedAgricultureText(Graphics g, string text, RectangleF bounds, float size, float minimum, Color ink, string tooltip = null)
        {
            GuidedFittedText(g, text ?? "", bounds, size, minimum, ink, TypeRole.Body);
            buttons.Add(new UiButton(bounds, delegate { }) { Tip = tooltip ?? text ?? "" });
        }

        private void RunGuidedAgricultureCommand(string action, int siteId)
        {
            RunGuidedCommand("guided-agriculture:" + action);
            if (!game.IsOver && !game.BattleLocked && !GuidedDecisionPending) OpenGuidedAgriculture(siteId);
        }
    }
}

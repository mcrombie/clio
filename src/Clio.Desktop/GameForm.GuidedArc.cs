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
        private bool guidedDecisionOpen, guidedPeople;
        private int guidedPeoplePage, guidedHouseholdPage;
        private string guidedShownDecision = "";
        private readonly List<UiButton> guidedOpportunityButtons = new List<UiButton>();

        private bool GuidedDecisionPending
        { get { return game != null && game.PendingGuidedDecision != null; } }

        private bool GuidedArcModal
        { get { return GuidedDecisionPending && guidedDecisionOpen; } }

        private void ResetGuidedArcPresentation()
        {
            guidedDecisionOpen = guidedPeople = false;
            guidedPeoplePage = guidedHouseholdPage = 0; guidedShownDecision = ""; guidedFantasyRelationBand = -1;
            SyncGuidedArcPresentation();
        }

        private void SyncGuidedArcPresentation()
        {
            var decision = game.PendingGuidedDecision;
            // Establish the plan at decision arrival, before its first paint.
            // This also covers a response that immediately queues another event.
            PlanGuidedAutoplayDecision();
            if (decision == null)
            { guidedShownDecision = ""; guidedDecisionOpen = false; guidedInspectingDecision = false; return; }
            if (decision.Id == guidedShownDecision) return;
            guidedShownDecision = decision.Id;
            OpenGuidedDecision();
        }

        private void OpenGuidedDecision()
        {
            if (!GuidedDecisionPending) return;
            if (guidedTravel) EndGuidedTravelPreview(false);
            guidedDecisionOpen = true; guidedInspectingDecision = false;
            guidedReport = guidedPeople = guidedSupplies = guidedMenu = false;
            guidedAnimalCell = -1; StopFirstAdviserVoice();
            buttons.Clear(); Invalidate(); SpeakGuidedAdviser();
        }

        private void InspectGuidedDecisionMap()
        {
            if (game.GuidedHarvestLegacyOpen)
            { RunGuidedCommand("guided-harvest-postpone"); return; }
            // Inspection never dismisses a saved decision or advances the world.
            // Autoplay waits until the decision is reopened.
            guidedDecisionOpen = false; guidedInspectingDecision = true; StopFirstAdviserVoice();
            buttons.Clear(); Invalidate();
        }

        private static string GuidedDecisionIcon(string id)
        {
            if (id == "stores" || id.Contains("preserv") || id.Contains("food")) return "leaf";
            if (id == "paths" || id.Contains("explor") || id.Contains("roam")) return "move";
            if (id == "peace" || id.Contains("shar") || id.Contains("welcome")) return "heart";
            return "sun";
        }

        private static void GuidedFittedText(Graphics g, string text, RectangleF bounds,
            float size, float minimum, Color color, TypeRole role)
        {
            text = text ?? "";
            while (size > minimum && g.MeasureString(text, Typography.Font(role, size), (int)bounds.Width).Height > bounds.Height)
                size -= .5f;
            Typography.Draw(g, text, bounds, size, color, role);
        }

        private void DrawGuidedDecision(Graphics g)
        {
            var decision = game.PendingGuidedDecision;
            if (decision == null) return;
            var options = decision.Options.ToArray();
            int count = Math.Min(4, options.Length);
            const float footer = 818;
            // No controls beneath a decision can be clicked through the paper.
            buttons.Clear(); GuidedDimMap(g, false);
            GuidedSheet(g, new RectangleF(190, 80, 1220, 792));
            string autoplayCaption = GuidedAutoplayDecisionCaption();
            if (autoplayCaption.Length == 0)
                Typography.Label(g, "A decision for your people / Turn " + game.Turn,
                    new RectangleF(229, 106, 1080, 24), 12, MapPaper.Russet);
            else
                Typography.Line(g, autoplayCaption, new RectangleF(229, 103, 1140, 30),
                    17, MapPaper.Russet, TypeRole.Utility, true);
            Typography.Line(g, decision.Title, new RectangleF(225, 150, 1147, 58),
                38, MapPaper.Ink, TypeRole.Display, true);
            FirstAdviserArt.Draw(g, new RectangleF(231, 221, 137, 137), AdviserExpressionPolicy.ForDecision(game, decision.Id));
            Typography.Line(g, String.IsNullOrEmpty(decision.Speaker) ? "First Adviser" : decision.Speaker,
                new RectangleF(404, 218, 931, 28), 18, MapPaper.Russet, TypeRole.Heading);
            GuidedFittedText(g, decision.Body, new RectangleF(405, 252, 940, 117),
                23, 19, MapPaper.Ink, TypeRole.Body);
            DrawGuidedDecisionIdeology(g, decision, count);
            for (int i = 0; i < count; i++)
            {
                var option = options[i];
                RectangleF card = GuidedDecisionCardBounds(count, i);
                float width = card.Width;
                bool compact = count == 4;
                GuidedIdeologyPreview ideology = game.PreviewGuidedIdeology(decision.Id, option.Id);
                bool hovered = option.Enabled && card.Contains(hoverPoint);
                bool planned = option.Enabled && IsGuidedAutoplayPlannedOption(decision.Id, option.Id);
                MapPaper.Surface(g, card, false, hovered || planned);
                if (planned)
                    using (Pen outline = new Pen(MapPaper.Russet, 2.5f))
                        g.DrawRectangle(outline, card.X + 1, card.Y + 1, card.Width - 2, card.Height - 2);
                Color ink = option.Enabled ? MapPaper.Ink : MapPaper.DisabledInk;
                RectangleF key = new RectangleF(card.X + 18, card.Y + (compact ? 10 : 17), 27, 27);
                MapPaper.Surface(g, key, false, planned);
                Typography.Line(g, (i + 1).ToString(), key, 19,
                    option.Enabled ? MapPaper.Russet : MapPaper.DisabledInk, TypeRole.Number, false, StringAlignment.Center);
                Typography.Line(g, option.Title,
                    new RectangleF(card.X + 54, card.Y + (compact ? 5 : 10), width - 72, compact ? 32 : 40),
                    compact ? 24 : count == 3 ? 25 : 27, ink, TypeRole.Heading, true);
                float descriptionHeight = compact ? 42 : 78;
                GuidedFittedText(g, option.Description,
                    new RectangleF(card.X + 20, card.Y + (compact ? 42 : 60), width - 40, descriptionHeight),
                    compact ? 16 : 20, 15, ink, TypeRole.Body);
                float effectY = compact ? card.Y + 88 : card.Y + 158;
                if (count != 4) Art.Line(g, MapPaper.Rule, .65f, card.X + 20, effectY - 12, card.Right - 20, effectY - 12);
                GuidedFittedText(g, option.Effect,
                    new RectangleF(card.X + 20, effectY, width - 40, compact ? 44 : 79),
                    compact ? 15 : 18, 14, option.Enabled ? MapPaper.MutedInk : MapPaper.DisabledInk, TypeRole.Body);
                DrawGuidedIdeologyChoiceEffect(g, card, ideology, compact);
                string command = "guided-choice:" + decision.Id + ":" + option.Id;
                bool enabled = option.Enabled;
                buttons.Add(new UiButton(card, delegate { if (enabled) RunGuidedCommand(command); })
                { HideTip = !compact && !decision.Id.StartsWith("harvest-legacy:", StringComparison.Ordinal),
                    Tip = option.Description + " " + option.Effect + " " + ideology.Summary + "." + (enabled ? " Click this card to choose immediately." : " This option is not currently available.") });
            }
            GuidedButton(g, game.GuidedHarvestLegacyOpen ? "Consider later" : "Inspect map", new RectangleF(230, footer, 176, 38), InspectGuidedDecisionMap,
                game.GuidedHarvestLegacyOpen ? "Return to the map without choosing. Reopen this optional discussion from Farming whenever you wish. [Esc]" :
                "Look at the land and your supplies. This decision waits for you; no turns or orders advance. [Esc]");
            GuidedButton(g, "Save story", new RectangleF(420, footer, 157, 38), SaveStory,
                "Save with this decision still pending. [Ctrl+S]");
            Typography.Line(g, "Click a card or press 1–" + count + " to choose. Hover to preview its effect.",
                new RectangleF(603, footer + 1, 766, 32), 16, MapPaper.MutedInk, TypeRole.Annotation,
                true, StringAlignment.Far);
        }

        private void DrawGuidedArcMapNotes(Graphics g)
        {
            if (GuidedDecisionPending)
            {
                GuidedButton(g, "Decision waiting: " + game.PendingGuidedDecision.Title,
                    new RectangleF(24, 103, 560, 52), OpenGuidedDecision,
                    "Return to the event and choose a response. The world waits while you inspect it.", true, "chronicle", true);
                return;
            }
            if (!game.GuidedLandscapeEnabled || guidedMenu || guidedPeople || game.Turn < 3) return;
            var opportunity = game.GuidedOpportunities.Where(o => o.EndTurn >= game.Turn)
                .OrderBy(o => o.StartTurn > game.Turn ? 1 : 0).ThenBy(o => o.EndTurn).FirstOrDefault();
            if (opportunity == null) return;
            RectangleF bounds = new RectangleF(24, 104, 528, 73);
            MapPaper.Surface(g, bounds, false, bounds.Contains(hoverPoint)); guidedPanels.Add(bounds);
            Art.Icon(g, "leaf", 40, 124, 26, MapPaper.Green);
            Typography.Line(g, opportunity.Title, new RectangleF(80, 110, 450, 32), 23, MapPaper.Ink, TypeRole.Heading, true);
            string timing = opportunity.StartTurn > game.Turn ? "Expected in " + (opportunity.StartTurn - game.Turn) + " turns" :
                (opportunity.EndTurn - game.Turn + 1) + " turns remaining";
            Typography.Line(g, (opportunity.IsRumor ? "A local report" : "Observed opportunity") + " / " + timing,
                new RectangleF(81, 147, 446, 22), 15, MapPaper.MutedInk, TypeRole.Body, true);
            int region = opportunity.RegionId, cell = opportunity.CellId;
            buttons.Add(new UiButton(bounds, delegate { FocusGuidedOpportunity(region, cell); })
            { Tip = opportunity.Description + " Click to locate it on the map; no influence is spent." });
        }

        private void RegisterGuidedOpportunityButtons()
        {
            guidedOpportunityButtons.Clear();
            if (game.Turn < 3 || GuidedModal || guidedTravel) return;
            foreach (var target in map.GuidedOpportunityTargets)
            {
                var opportunity = target.Item2;
                int region = opportunity.RegionId, cell = opportunity.CellId;
                string boost = ((opportunity.FoodMultiplier - 1) * 100).ToString("0", CultureInfo.InvariantCulture);
                UiButton button = new UiButton(target.Item1, delegate { FocusGuidedOpportunity(region, cell); })
                { Tip = opportunity.Title + ". " + opportunity.Description + " Turns " + opportunity.StartTurn + "-" + opportunity.EndTurn +
                    ": +" + boost + "% gathering food. Click to inspect the destination; no influence is spent." };
                buttons.Add(button); guidedOpportunityButtons.Add(button);
            }
        }

        private void CullGuidedOpportunityButtons()
        {
            buttons.RemoveAll(button => guidedOpportunityButtons.Contains(button) &&
                guidedPanels.Any(panel => panel.IntersectsWith(button.Bounds)));
        }

        private void FocusGuidedOpportunity(int region, int cell)
        {
            guidedReport = guidedSupplies = guidedMenu = guidedPeople = false;
            guidedAnimalCell = -1; StopFirstAdviserVoice();
            int currentRegion = game.World.Cells[game.Player.CellId].RegionId;
            if (!GuidedDecisionPending && game.Influence > 0 && region != currentRegion)
            {
                OpenGuidedTravel();
                int index = Array.FindIndex(guidedTravelRoutes, route => route.RegionId == region);
                if (index >= 0)
                { guidedPreviewCell = guidedTravelRoutes[index].CellId; guidedRoutePage = index / 4; }
                else
                { EndGuidedTravelPreview(false); if (cell >= 0 && cell < game.World.Cells.Length) map.Focus(game.World.Cells[cell]); }
            }
            else if (cell >= 0 && cell < game.World.Cells.Length) map.Focus(game.World.Cells[cell]);
            buttons.Clear(); Invalidate();
        }

        private void OpenGuidedPeople(int section)
        {
            guidedPeople = true; guidedPeoplePage = section;
            guidedSupplies = guidedMenu = guidedReport = false;
            guidedAnimalCell = -1; StopFirstAdviserVoice(); buttons.Clear(); Invalidate();
        }

        private void DrawGuidedPeople(Graphics g)
        {
            GuidedSheet(g, new RectangleF(850, 99, 726, 741));
            Typography.Line(g, "People & land", new RectangleF(876, 118, 595, 42), 31, MapPaper.Ink, TypeRole.Heading);
            GuidedButton(g, "\u00d7", new RectangleF(1531, 110, 31, 29), delegate { guidedPeople = false; }, "Close this record. [Esc]");
            string[] sections = game.FantasyCommitmentsEnabled && game.Turn >= 8 ?
                new[] { "Land", "People", "Relations", "Counsel", "Promises" } : new[] { "Land", "People", "Relations", "Counsel" };
            if (game.GuidedAgricultureEnabled && game.GuidedAgricultureIntroduced) sections = sections.Concat(new[] { "Farming" }).ToArray();
            float sectionWidth = 676f / sections.Length;
            for (int i = 0; i < sections.Length; i++)
            {
                int section = sections[i] == "Farming" ? 5 : i;
                GuidedButton(g, sections[i], new RectangleF(876 + i * sectionWidth, 177, sectionWidth - 10, 39),
                    delegate { guidedPeoplePage = section; }, "Read " + sections[i].ToLowerInvariant() + ".", true, null, guidedPeoplePage == section);
            }
            if (guidedPeoplePage == 0) DrawGuidedLandRecord(g);
            else if (guidedPeoplePage == 1) DrawGuidedHouseholdRecord(g);
            else if (guidedPeoplePage == 2) DrawGuidedRelationRecord(g);
            else if (guidedPeoplePage == 4 && game.FantasyCommitmentsEnabled) DrawGuidedCommitments(g);
            else if (guidedPeoplePage == 5 && game.GuidedAgricultureEnabled && game.GuidedAgricultureIntroduced) DrawGuidedAgriculture(g);
            else DrawGuidedCounselRecord(g);
        }

        private void DrawGuidedLandRecord(Graphics g)
        {
            int region = game.World.Cells[game.Player.CellId].RegionId;
            var memory = game.GuidedMemory(region);
            Typography.Line(g, game.GuidedRegionDisplayName(region), new RectangleF(879, 238, 660, 40), 28, MapPaper.Ink, TypeRole.Heading, true);
            if (memory != null)
            {
                GuidedFittedText(g, memory.Meaning + (memory.Home ? "\nThis is your people's hearthland." : ""),
                    new RectangleF(880, 286, 645, 85), 20, 18, MapPaper.MutedInk, TypeRole.Body);
                string knowledge = memory.Visits + " visits / " + memory.Gatherings + " gatherings";
                Typography.Line(g, knowledge, new RectangleF(881, 379, 640, 31), 21, MapPaper.Ink, TypeRole.Body);
                Typography.Line(g, "Familiarity: +" + (memory.FamiliarityBonus * 100).ToString("0", CultureInfo.InvariantCulture) + "% gathering",
                    new RectangleF(881, 416, 640, 31), 21, MapPaper.Green, TypeRole.Body);
                if (!String.IsNullOrEmpty(memory.OriginalName) && memory.OriginalName != memory.Name)
                    Typography.Line(g, "First known as " + memory.OriginalName, new RectangleF(881, 458, 642, 29), 18, MapPaper.MutedInk, TypeRole.Annotation, true);
            }
            Art.Line(g, MapPaper.Rule, .8f, 880, 504, 1544, 504);
            Typography.Label(g, "Learned from this country", new RectangleF(881, 523, 638, 23), 12, MapPaper.Russet);
            GuidedFittedText(g, game.GuidedLandSummary, new RectangleF(881, 561, 643, 223), 21, 17, MapPaper.Ink, TypeRole.Body);
        }

        private void DrawGuidedHouseholdRecord(Graphics g)
        {
            GuidedFittedText(g, game.GuidedLeadershipSummary,
                new RectangleF(881, 242, 641, 103), 20, 17, MapPaper.Ink, TypeRole.Body);
            Typography.Label(g, "Your people's customs", new RectangleF(881, 351, 641, 23), 12, MapPaper.Russet);
            DrawGuidedIdeologyAxes(g, new RectangleF(883, 383, 638, 132), game.GuidedIdeologyState, null, true);
            var customsBounds = new RectangleF(880, 350, 644, 171);
            buttons.Add(new UiButton(customsBounds, delegate { }) { Tip = game.GuidedIdeologySummary + " Each axis ranges from -100 to +100. Choices and repeated work shape these customs." });
            Art.Line(g, MapPaper.Rule, .8f, 880, 526, 1544, 526);
            GuidedFittedText(g, game.GuidedSocietySummary,
                new RectangleF(881, 542, 643, 61), 20, 17, MapPaper.MutedInk, TypeRole.Body);
            var households = game.GuidedHouseholds.Where(h => h.BandId != game.Player.Id).ToArray();
            if (households.Length == 0)
            {
                Typography.Draw(g, "You directly lead one band. Other households will manage their own work when your people grow; influence lets you give them a direction.",
                    new RectangleF(881, 628, 642, 137), 21, MapPaper.Ink, TypeRole.Body);
                return;
            }
            guidedHouseholdPage = Math.Max(0, Math.Min(households.Length - 1, guidedHouseholdPage));
            var band = households[guidedHouseholdPage];
            Typography.Line(g, band.Name, new RectangleF(881, 609, 630, 34), 26, MapPaper.Ink, TypeRole.Heading, true);
            Typography.Line(g, band.Cost > 0 ? band.Cost + " influence / direction" : "An independent people",
                new RectangleF(881, 650, 643, 27), 19, MapPaper.Russet, TypeRole.Body);
            GuidedFittedText(g, band.Status, new RectangleF(881, 688, 643, 39), 18, 16, MapPaper.MutedInk, TypeRole.Body);
            string[] labels = { "Gather", "Return", "Explore" }, orders = { "gather", "return", "roam" };
            for (int i = 0; i < labels.Length; i++)
            {
                string command = "guided-direct:" + band.BandId.ToString(CultureInfo.InvariantCulture) + ":" + orders[i];
                GuidedButton(g, labels[i], new RectangleF(881 + i * 221, 737, 210, 37),
                    delegate { RunGuidedCommand(command); }, band.Cost > 0 ? "Spend " + band.Cost + " influence to ask " + band.Name + " to " + labels[i].ToLowerInvariant() + "." :
                        "These households have become an independent people. Your influence no longer directs them.",
                    band.Cost > 0 && !GuidedDecisionPending && game.Influence >= band.Cost);
            }
            if (households.Length > 1)
                GuidedButton(g, "Next band  " + (guidedHouseholdPage + 1) + " / " + households.Length,
                    new RectangleF(1155, 784, 385, 34), delegate { guidedHouseholdPage = (guidedHouseholdPage + 1) % households.Length; },
                    "Read another band without taking over its individual actions.");
        }

        private void DrawGuidedRelationRecord(Graphics g)
        {
            if (game.FantasyPeoplesEnabled) { DrawGuidedFantasyRelations(g); return; }
            if (!game.GuidedContactMade)
            {
                Typography.Line(g, "No other people met", new RectangleF(880, 249, 643, 44), 29, MapPaper.Ink, TypeRole.Heading);
                Typography.Draw(g, "The map holds no confirmed relationship yet. Local opportunities may bring other people along the same paths. Their intentions will become clearer when you meet.",
                    new RectangleF(881, 320, 642, 180), 23, MapPaper.Ink, TypeRole.Body);
                return;
            }
            GuidedFittedText(g, game.GuidedRelationshipSummary, new RectangleF(881, 245, 641, 108), 23, 18, MapPaper.Ink, TypeRole.Body);
            Art.Line(g, MapPaper.Rule, .8f, 880, 370, 1544, 370);
            Typography.Label(g, "What each people remembers", new RectangleF(881, 387, 638, 24), 12, MapPaper.Russet);
            var memories = game.GuidedRelationMemories;
            string text = memories == null || memories.Length == 0 ? "Your shared history is just beginning." :
                String.Join("\n\n", memories.Reverse().Take(3).ToArray());
            GuidedFittedText(g, text, new RectangleF(881, 428, 642, 158), 20, 17, MapPaper.MutedInk, TypeRole.Body);
            var options = game.GuidedNeighborOptions;
            for (int i = 0; i < Math.Min(4, options.Length); i++)
            {
                var option = options[i];
                string command = "guided-neighbor:" + option.Id;
                GuidedButton(g, option.Title, new RectangleF(881 + (i % 2) * 333, 614 + (i / 2) * 60, 321, 49),
                    delegate { RunGuidedCommand(command); }, option.Description + " " + option.Effect,
                    option.Enabled && !GuidedDecisionPending);
            }
            if (game.GuidedCloseContactEnabled)
                GuidedButton(g, "Show neighbor", new RectangleF(881, 751, 218, 43), ShowGuidedNeighbor,
                    GuidedNeighborVisible ? "Show the actual band on mapped land. This does not move your people or reveal unknown ground." :
                    "Their current position is outside mapped land; it cannot be shown.", GuidedNeighborVisible);
            Typography.Draw(g, "Each proposal costs one influence. Hover to see its price, consequences and availability.",
                new RectangleF(game.GuidedCloseContactEnabled ? 1122 : 881, 759, game.GuidedCloseContactEnabled ? 402 : 642, 48), 17, MapPaper.MutedInk, TypeRole.Annotation);
        }

        private void DrawGuidedCounselRecord(Graphics g)
        {
            FirstAdviserArt.Draw(g, new RectangleF(882, 244, 86, 86), AdviserExpressionPolicy.ForGuided(game, guidedReportIntent));
            Typography.Line(g, "First Adviser", new RectangleF(991, 248, 513, 39), 28, MapPaper.Ink, TypeRole.Heading);
            Typography.Draw(g, "Keeps the whole journey in view and explains what changes.",
                new RectangleF(991, 293, 525, 65), 19, MapPaper.MutedInk, TypeRole.Body);
            Art.Line(g, MapPaper.Rule, .8f, 880, 378, 1544, 378);
            if (String.IsNullOrEmpty(game.GuidedSecondAdviserTitle))
            {
                Typography.Line(g, "Another voice will join you", new RectangleF(881, 404, 640, 43), 27, MapPaper.Ink, TypeRole.Heading);
                Typography.Draw(g, "Near the end of your first ten turns, choose a companion with a different view of what your people need. Their advice remains a suggestion; you decide which paths to follow.",
                    new RectangleF(881, 479, 641, 180), 22, MapPaper.Ink, TypeRole.Body);
                return;
            }
            string title = game.GuidedSecondAdviserTitle;
            string icon = title.IndexOf("Store", StringComparison.OrdinalIgnoreCase) >= 0 ? "leaf" :
                title.IndexOf("Path", StringComparison.OrdinalIgnoreCase) >= 0 ? "move" : "heart";
            CounsellorId voice = icon == "leaf" ? CounsellorId.Stores : icon == "move" ? CounsellorId.Memory : CounsellorId.Bonds;
            AdviserPortraits.Draw(g, new RectangleF(882, 409, 100, 100), voice, MapPaper.Russet,
                AdviserExpressionPolicy.ForSecondAdviser(game, title, game.GuidedSecondAdviserAffinity));
            Typography.Line(g, title, new RectangleF(1005, 411, 515, 44), 29, MapPaper.Ink, TypeRole.Heading, true);
            GuidedFittedText(g, game.GuidedSecondAdviserCounsel, new RectangleF(882, 535, 642, 166), 23, 18, MapPaper.Ink, TypeRole.Body);
            Typography.Draw(g, "A perspective, not an order. Following another course remains your choice.",
                new RectangleF(882, 727, 640, 62), 18, MapPaper.MutedInk, TypeRole.Annotation);
        }
    }
}

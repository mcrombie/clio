using System;
using System.Drawing;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private string guidedCommitmentId = "";
        private int guidedCommitmentPartner = -1;

        private void OpenGuidedCommitments(int partnerId = -1)
        {
            if (!game.FantasyCommitmentsEnabled || game.BattleLocked) return;
            if (guidedTravel) EndGuidedTravelPreview(false);
            FantasyCommitmentInfo[] promises = game.FantasyCommitments;
            if (partnerId >= 0 && game.GuidedHasMetPeople(partnerId)) guidedCommitmentPartner = partnerId;
            else if (guidedCommitmentPartner < 0 || !game.GuidedHasMetPeople(guidedCommitmentPartner))
            {
                FantasyCommitmentInfo first = promises.OrderBy(p => GuidedCommitmentActive(p) ? 0 : p.Status == "Offered" ? 1 : 2)
                    .ThenBy(p => p.DeadlineTurn).FirstOrDefault();
                guidedCommitmentPartner = first == null ? -1 : first.PartnerBandId;
            }
            FantasyCommitmentInfo selectedPromise = promises.FirstOrDefault(p => p.PartnerBandId == guidedCommitmentPartner);
            guidedCommitmentId = selectedPromise == null ? "" : selectedPromise.Id;
            ResetGuidedNeighborCard(); HideGuidedMapTooltip();
            OpenGuidedPeople(4);
        }

        private static bool GuidedCommitmentActive(FantasyCommitmentInfo promise)
        { return promise.Status == "Active" || promise.Status == "Ready"; }

        // Drawn within the common People & land sheet. Its header and tabs are
        // shared with the other records; this method owns only the content area.
        private void DrawGuidedCommitments(Graphics g)
        {
            int[] partners = game.FantasyCommitmentsEnabled ? game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople).Take(3).ToArray() : new int[0];
            FantasyCommitmentInfo[] promises = game.FantasyCommitments;
            if (partners.Length == 0)
            {
                Typography.Line(g, "Promises begin with a meeting", new RectangleF(881, 244, 642, 45), 29, MapPaper.Ink, TypeRole.Heading, true);
                GuidedFittedText(g, "Meet another people on the map before accepting a shared task. Promises are optional: a destination, a deadline and a clear reward. You may keep at most two active.",
                    new RectangleF(882, 315, 640, 139), 22, 19, MapPaper.MutedInk, TypeRole.Body);
                return;
            }
            if (!partners.Contains(guidedCommitmentPartner)) guidedCommitmentPartner = partners[0];
            float tabWidth = 652f / partners.Length;
            for (int i = 0; i < partners.Length; i++)
            {
                int partner = partners[i];
                GuidedButton(g, UnitArt.PeopleLabel(game.PeopleOf(game.Bands[partner])),
                    new RectangleF(881 + i * tabWidth, 237, tabWidth - 9, 39),
                    delegate { OpenGuidedCommitments(partner); }, "Read this people's offered promise or the outcome of an earlier one. No influence is spent.",
                    true, null, guidedCommitmentPartner == partner);
            }
            FantasyCommitmentInfo promise = promises.FirstOrDefault(p => p.PartnerBandId == guidedCommitmentPartner &&
                (String.IsNullOrEmpty(guidedCommitmentId) || p.Id == guidedCommitmentId)) ??
                promises.FirstOrDefault(p => p.PartnerBandId == guidedCommitmentPartner);
            if (promise == null)
            {
                guidedCommitmentId = "";
                Typography.Line(g, "No promise offered", new RectangleF(881, 306, 640, 42), 29, MapPaper.Ink, TypeRole.Heading);
                string explanation = game.Bands[guidedCommitmentPartner].Population <= 0 ? "This band has fallen. No new task can be agreed with it." :
                    game.PeopleOf(game.Bands[guidedCommitmentPartner]) == FantasyPeople.Goblin ?
                    "The goblins offer a provision promise during a truce. Arrange that truce through Relations first; accepting their promise will remain your choice." :
                    "A peaceful relationship is needed before this people offers a shared task. You can read or change that relationship without accepting a promise.";
                GuidedFittedText(g, explanation, new RectangleF(882, 371, 640, 143), 22, 19, MapPaper.MutedInk, TypeRole.Body);
                int partner = guidedCommitmentPartner;
                GuidedButton(g, "Read the relationship", new RectangleF(883, 728, 303, 46),
                    delegate { OpenGuidedFantasyRelations(partner); }, "Read this people's relations, memories and diplomatic proposals.");
                return;
            }
            guidedCommitmentId = promise.Id;
            bool active = GuidedCommitmentActive(promise), offered = promise.Status == "Offered";
            string deadline = active ? "Due by end of turn " + promise.DeadlineTurn : offered ? "Optional / 1 influence to accept" : "Recorded outcome";
            Typography.Label(g, promise.Status + " / " + deadline, new RectangleF(884, 294, 638, 24), 12,
                promise.Status == "Expired" || promise.Status == "Cancelled" ? MapPaper.Russet : MapPaper.MutedInk);
            Typography.Line(g, promise.Title, new RectangleF(881, 326, 642, 45), 29, MapPaper.Ink, TypeRole.Heading, true);
            GuidedCommitmentText(g, promise.Description, new RectangleF(883, 380, 639, 149), 21, 18, MapPaper.Ink);
            Art.Line(g, MapPaper.Rule, .8f, 883, 539, 1522, 539);
            Typography.Label(g, active ? "Your progress" : offered ? "Before you promise" : "What happened", new RectangleF(884, 551, 637, 22), 12, MapPaper.Russet);
            GuidedCommitmentText(g, promise.Progress, new RectangleF(883, 581, 639, 70), 20, 17,
                promise.Status == "Ready" ? MapPaper.Green : MapPaper.MutedInk);

            GuidedDecisionOption[] actions = promise.Actions.Take(3).ToArray();
            float width = actions.Length == 0 ? 0 : 652f / actions.Length;
            for (int i = 0; i < actions.Length; i++)
            {
                GuidedDecisionOption option = actions[i];
                string command = "fantasy-commitment:" + promise.Id + ":" + option.Id;
                int partner = promise.PartnerBandId;
                GuidedButton(g, option.Title, new RectangleF(881 + i * width, 673, width - 9, 47),
                    delegate { RunGuidedCommitmentCommand(command, partner); },
                    option.Description + " " + option.Effect, option.Enabled && !GuidedDecisionPending && !game.BattleLocked,
                    null, option.Enabled && (offered || promise.Status == "Ready") && option.Id != "abandon");
            }
            if (active && promise.DestinationCellId >= 0)
            {
                string route = "commitment:" + promise.Id;
                GuidedButton(g, "Show route", new RectangleF(883, 746, 215, 42),
                    delegate { OpenGuidedJourneyPreview(route); },
                    "Preview the agreed destination and the next journey leg. This does not travel or spend influence.",
                    game.GuidedJourneysEnabled && !GuidedDecisionPending, "move");
                Typography.Draw(g, "The destination is an agreed meeting place, not a live track of their wandering band.",
                    new RectangleF(1118, 741, 402, 64), 17, MapPaper.MutedInk, TypeRole.Annotation);
            }
            else if (offered && game.GuidedJourneysEnabled && !game.GuidedBandsWithinMeetingDistance(game.Player.Id, promise.PartnerBandId) &&
                game.Explored.Contains(game.Bands[promise.PartnerBandId].CellId))
            {
                string visit = "visit:" + promise.PartnerBandId;
                GuidedButton(g, "Approach their band", new RectangleF(883, 746, 235, 42),
                    delegate { OpenGuidedJourneyPreview(visit); }, "Preview a visit. Agreeing to a new promise requires meeting distance; this does not travel or spend influence.", !GuidedDecisionPending, "move");
                Typography.Draw(g, "Meet to agree the terms. The deadline starts only after you accept.",
                    new RectangleF(1140, 741, 380, 64), 17, MapPaper.MutedInk, TypeRole.Annotation);
            }
            else
                Typography.Draw(g, offered ? "You choose whether to take this on. Accepting shares its destination and starts the deadline." :
                    "This outcome stays in the record. The same promise cannot be accepted or rewarded again.",
                    new RectangleF(883, 753, 638, 58), 18, MapPaper.MutedInk, TypeRole.Annotation);
        }

        private void GuidedCommitmentText(Graphics g, string text, RectangleF bounds, float size, float minimum, Color ink)
        {
            GuidedFittedText(g, text, bounds, size, minimum, ink, TypeRole.Body);
            buttons.Add(new UiButton(bounds, delegate { }) { Tip = text });
        }

        private void RunGuidedCommitmentCommand(string command, int partner)
        {
            RunGuidedCommand(command);
            if (!game.IsOver && !game.BattleLocked && !GuidedDecisionPending) OpenGuidedCommitments(partner);
        }

        private void DrawGuidedCommitmentMapNote(Graphics g)
        {
            if (!game.FantasyCommitmentsEnabled || game.Turn < 3 || game.IsOver || guidedTravel || GuidedArcModal || guidedArchiveOpen) return;
            FantasyCommitmentInfo[] active = game.FantasyCommitments.Where(GuidedCommitmentActive)
                .OrderBy(p => p.RegionId == game.World.Cells[game.Player.CellId].RegionId && p.Id.StartsWith("stewardship:", StringComparison.Ordinal) ? 0 : 1)
                .ThenBy(p => p.DeadlineTurn).ThenBy(p => p.Id, StringComparer.Ordinal).ToArray();
            if (active.Length == 0) return;
            FantasyCommitmentInfo promise = active[0];
            RectangleF row = new RectangleF(24, 184, 440, 58);
            GuidedSheet(g, row, false);
            Art.Icon(g, promise.Status == "Ready" ? "heart" : "book", row.X + 14, row.Y + 16, 24, MapPaper.Russet);
            Typography.Line(g, promise.Title, new RectangleF(row.X + 51, row.Y + 5, 368, 27), 20, MapPaper.Ink, TypeRole.Heading, true);
            string line = promise.Status == "Ready" ? promise.Id.StartsWith("stewardship:", StringComparison.Ordinal) ? "Ready to honor" : "Delivery available" : "Due by turn " + promise.DeadlineTurn;
            if (active.Length > 1) line += " / " + active.Length + " active promises";
            bool protectedWoodland = promise.RegionId == game.World.Cells[game.Player.CellId].RegionId && promise.Id.StartsWith("stewardship:", StringComparison.Ordinal);
            if (protectedWoodland) line = promise.Status == "Ready" ? "Honor this promise before gathering here" : "Gathering here breaks the woodland promise";
            else if (promise.DeadlineTurn == game.Turn) line = "Due this turn / open to review";
            Typography.Line(g, line, new RectangleF(row.X + 52, row.Y + 32, 365, 20), 14, MapPaper.MutedInk, TypeRole.Body, true);
            int partner = promise.PartnerBandId;
            buttons.Add(new UiButton(row, delegate { OpenGuidedCommitments(partner); }) {
                Tip = promise.Progress + " Click to read the promise, deliver supplies or preview its route." });
            // Keep one unobtrusive ledger row on the map. The explicit Show route
            // control opens the existing route-and-pin preview, avoiding another
            // always-visible marker competing with units and opportunities.
        }
    }
}

using System;
using System.Collections.Generic;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private void EnableBattlesForStory()
        {
            if (game.TacticalBattlesEnabled || game.IsOver || commands.Count >= MaximumCommands) return;
            JournalSnapshot before = StoryJournal.Capture(game);
            string result = Execute(game, "enable-tactical-battles");
            commands.Add("enable-tactical-battles");
            journal.Record(game, before, "enable-tactical-battles", result);
        }

        // One hex per movement point each turn, for every band. Recorded like
        // the other rule upgrades so older stories replay unchanged up to here.
        private void EnableMovementPointsForStory()
        {
            if (game.MovementPointsEnabled || game.IsOver || commands.Count >= MaximumCommands) return;
            JournalSnapshot before = StoryJournal.Capture(game);
            string result = Execute(game, "enable-movement-points");
            commands.Add("enable-movement-points");
            journal.Record(game, before, "enable-movement-points", result);
        }

        // Battle orders are global to the active engagement, not ordinary band
        // actions. Every tactical choice still belongs to the saved command log.
        private void BattleCommand(string command)
        { RunBattleCommand(command, false); }

        private void RunBattleCommand(string command, bool automatic)
        {
            if (game.Battle == null || !command.StartsWith("battle-", StringComparison.Ordinal)) return;
            if (commands.Count >= MaximumCommands)
            { StopAutoplay("The story record is full. Save this story before continuing."); return; }
            if (GuidedGame)
            {
                StopFirstAdviserVoice();
                HideGuidedMapTooltip(); PinGuidedReport();
            }
            if (!automatic) StopAutoplay(null);
            HideMapHover();
            JournalSnapshot before = StoryJournal.Capture(game);
            GuidedArchiveObservation archiveBefore = GuidedGame && command == "battle-close" ? GuidedReportArchive.Capture(game) : null;
            BattleResult completed = game.Battle.Result;
            status = Execute(game, command); commands.Add(command); chronicleOffset = 0;
            SynchronizeUnitSelection();
            List<StoryNotice> notices = journal.Record(game, before, command, status);
            if (GuidedGame && game.Battle == null)
                ReturnToGuidedMapAfterBattle(archiveBefore, command, completed);
            else
            {
                PresentBattleOrNotices(notices, automatic);
                if (GuidedGame) { guidedResult = status; guidedReport = guidedDecisionOpen = false; PrepareBattleView(); }
            }
            if (game.Battle == null && game.IsOver) StopAutoplay("Your people's story has ended.");
            buttons.Clear(); Invalidate();
        }

        private void ReturnToGuidedMapAfterBattle(GuidedArchiveObservation before, string command, BattleResult completed)
        {
            // Combat already settled its casualties, supplies and positions.
            // Closing only presents that result and returns to the guided map.
            activeNotice = null; noticeModal = false; noticeTimer.Stop();
            encounterChoice = adviserOpen = false; battleHelpOpen = false;
            guidedTravel = guidedSupplies = guidedMenu = guidedDetails = guidedPeople = false;
            guidedArchiveOpen = guidedAutoplayStyleOpen = false;
            guidedAnimalCell = -1; ResetGuidedNeighborCard();
            selected = game.Player.CellId; map.SelectedBandId = game.Player.Id; map.SelectedAnimalId = -1;
            map.OrderPreviewCell = -1; map.IsNavigating = false; map.Focus(game.World.Cells[selected]); map.InvalidateTerrain();
            guidedResult = completed == null ? status : completed.Summary;
            guidedBriefTitle = completed == null ? "After the battle" : completed.Outcome;
            guidedBriefText = guidedResult + (game.IsOver ? "" : "\n\n" + GuidedReserveSummary());
            guidedReportIntent = completed != null && completed.PlayerLosses > 0 ? GuidedReportIntent.PopulationLoss : GuidedReportIntent.DecisionOutcome;
            guidedKeyReport = true; guidedReport = true; PinGuidedReport();
            RecordGuidedArchive(before, command, guidedResult);
            if (GuidedDecisionPending) guidedShownDecision = "";
            SyncGuidedArcPresentation();
            hoverPoint = new System.Drawing.PointF(-1, -1);
            SpeakGuidedAdviser();
        }

        private void AutoplayBattleStep()
        {
            if (game.Battle == null) return;
            try { RunBattleCommand(game.Battle.Phase == BattlePhase.Finished ? "battle-close" : "battle-auto", true); }
            catch (Exception error) { StopAutoplay("Battle paused: " + error.Message); }
        }

        private void PresentBattleOrNotices(List<StoryNotice> notices, bool automatic)
        {
            if (game.Battle != null)
            {
                // The battle owns the screen. Readings remain in History rather
                // than opening a second modal over deployment or the result.
                activeNotice = null; noticeModal = false; noticeTimer.Stop();
                encounterChoice = false; adviserOpen = false;
                ClearMapTransient(); buttons.Clear(); dragging = false; Capture = false;
                map.IsNavigating = false; settleCamera.Stop();
                if (!automatic) StopAutoplay(null);
            }
            else
            {
                PresentNotices(notices, automatic);
                ReportEndingIfNeeded(); RefreshAdvisers();
            }
            Invalidate();
        }
    }
}

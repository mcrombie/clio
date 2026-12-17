using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        // Autoplay is a toggle: once on, the computer gathers, travels, answers
        // decisions, fights and ends turns until the watcher turns it off. It
        // only waits while the watcher is inspecting something, and resumes on
        // its own when that panel closes.
        private readonly Timer guidedAutoplayTimer = new Timer { Interval = 200 };
        private bool guidedAutoplay, guidedAutoplayExecuting, guidedAutoplayStyleOpen, guidedInspectingDecision;
        private GuidedPlaystyle guidedPlaystyle = GuidedPlaystyle.Balanced;
        private DateTime guidedAutoplayNext = DateTime.MinValue;
        private int guidedAutoplayTurn = -1, guidedAutoplayActions, guidedAutoplayLastMove = -100, guidedAutoplayPreviousRegion = -1, guidedAutoplayRefusals;
        private bool guidedAutoplayMoved;
        private GuidedAutoplayDecisionPlan guidedAutoplayPlan;
        private const double AutoplayOrderSeconds = 1.4, AutoplayTurnSeconds = 2.4;
        // A split button: the wide part toggles autoplay, the narrow part opens
        // the playstyle list. Both stay below every map sheet.
        private static readonly RectangleF GuidedAutoplayButtonBounds = new RectangleF(1188, 864, 139, 68);
        private static readonly RectangleF GuidedPlaystyleBounds = new RectangleF(1331, 864, 42, 68);
        private bool GuidedAutoplayRunning { get { return guidedAutoplay; } }

        private void InitializeGuidedAutoplay()
        {
            guidedAutoplayTimer.Tick += delegate { TickGuidedAutoplay(); };
            Disposed += delegate { guidedAutoplayTimer.Dispose(); };
        }

        private void ResetGuidedAutoplay()
        {
            StopGuidedAutoplay(null);
            guidedAutoplayStyleOpen = guidedInspectingDecision = false;
            guidedAutoplayTurn = -1; guidedAutoplayActions = 0; guidedAutoplayMoved = false;
            guidedAutoplayLastMove = -100; guidedAutoplayPreviousRegion = -1; guidedAutoplayRefusals = 0;
        }

        private void ToggleGuidedAutoplay()
        {
            if (!GuidedGame) return;
            if (guidedAutoplay) { StopGuidedAutoplay("You have control. Autoplay is off."); return; }
            StartGuidedAutoplay(guidedPlaystyle);
        }

        private void StartGuidedAutoplay(GuidedPlaystyle style)
        {
            if (!GuidedGame || game.IsOver) return;
            guidedPlaystyle = style; guidedAutoplay = true;
            guidedAutoplayStyleOpen = guidedInspectingDecision = false; guidedAutoplayRefusals = 0;
            if (guidedAutoplayTurn != game.Turn)
            { guidedAutoplayTurn = game.Turn; guidedAutoplayActions = 0; guidedAutoplayMoved = false; }
            guidedAutoplayPlan = null;
            guidedAutoplayNext = DateTime.UtcNow.AddSeconds(1);
            guidedResult = GuidedAutoplayPolicy.Name(style) + " autoplay is on. The computer plays until you click Autoplay or press P.";
            status = guidedResult;
            PlanGuidedAutoplayDecision();
            if (GuidedDecisionPending && !guidedDecisionOpen) OpenGuidedDecision();
            guidedAutoplayTimer.Start();
            buttons.Clear(); Invalidate();
        }

        private void StopGuidedAutoplay(string reason)
        {
            bool running = guidedAutoplay;
            guidedAutoplay = false; guidedAutoplayTimer.Stop();
            if (guidedAutoplayPlan != null) { guidedAutoplayPlan = null; Invalidate(); }
            if (running && !String.IsNullOrEmpty(reason)) { guidedResult = reason; status = reason; Invalidate(); }
        }

        private void SelectGuidedPlaystyle(GuidedPlaystyle style)
        {
            guidedPlaystyle = style; guidedAutoplayStyleOpen = false; guidedAutoplayPlan = null;
            if (guidedAutoplay)
            {
                guidedResult = GuidedAutoplayPolicy.Name(style) + " autoplay continues.";
                status = guidedResult; PlanGuidedAutoplayDecision();
            }
            buttons.Clear(); Invalidate();
        }

        private void ToggleGuidedPlaystyleMenu()
        {
            guidedAutoplayStyleOpen = !guidedAutoplayStyleOpen;
            HideGuidedMapTooltip(); buttons.Clear(); Invalidate();
        }

        private void CloseGuidedPlaystyleMenu()
        { if (guidedAutoplayStyleOpen) { guidedAutoplayStyleOpen = false; buttons.Clear(); Invalidate(); } }

        // Modal dialogs run their own message loop. Hold the timer while one is
        // open so no order is issued behind a save or load window.
        private bool SuspendGuidedAutoplay()
        {
            bool running = guidedAutoplay && guidedAutoplayTimer.Enabled;
            guidedAutoplayTimer.Stop(); return running;
        }

        private void ResumeGuidedAutoplay(bool resume)
        {
            if (!resume || !guidedAutoplay || IsDisposed) return;
            guidedAutoplayNext = DateTime.UtcNow.AddSeconds(1); guidedAutoplayTimer.Start();
        }

        // A manual order while autoplay is on is simply another recorded order;
        // the computer waits its usual interval before the next one.
        private void DeferGuidedAutoplay()
        { if (guidedAutoplay && !guidedAutoplayExecuting) guidedAutoplayNext = DateTime.UtcNow.AddSeconds(AutoplayOrderSeconds); }

        private bool GuidedAutoplayWaiting
        {
            get
            {
                return guidedArchiveOpen || guidedTravel || guidedSupplies || guidedMenu || guidedPeople || guidedAutoplayStyleOpen ||
                    guidedAnimalCell >= 0 || guidedInspectedNeighbor >= 0 || dragging || map.IsNavigating ||
                    guidedInspectingDecision && GuidedDecisionPending && !guidedDecisionOpen;
            }
        }

        private void PlanGuidedAutoplayDecision()
        {
            GuidedDecision decision = game.PendingGuidedDecision;
            if (!guidedAutoplay || decision == null) { guidedAutoplayPlan = null; return; }
            if (guidedAutoplayPlan != null && guidedAutoplayPlan.IsValid(decision)) return;
            guidedAutoplayPlan = GuidedAutoplayDecisionPlan.Create(game, guidedPlaystyle, decision, Stopwatch.GetTimestamp());
            Invalidate();
        }

        private bool TryGetGuidedAutoplayDecisionCommand(out string command)
        {
            command = "";
            if (!guidedAutoplay) return false;
            PlanGuidedAutoplayDecision();
            if (!GuidedDecisionPending) return true;
            if (!guidedDecisionOpen && !guidedInspectingDecision) OpenGuidedDecision();
            if (guidedAutoplayPlan == null)
            {
                // Nothing displayable can be chosen; an optional discussion is
                // put aside, anything else stops autoplay for the player.
                command = GuidedAutoplayPolicy.DecisionCommand(game, guidedPlaystyle, game.PendingGuidedDecision);
                return command.Length > 0;
            }
            if (!guidedAutoplayPlan.IsDue(Stopwatch.GetTimestamp())) return false;
            command = guidedAutoplayPlan.Command;
            return true;
        }

        private void TickGuidedAutoplay()
        {
            if (!guidedAutoplay || guidedAutoplayExecuting) return;
            if (!GuidedGame || IsDisposed) { StopGuidedAutoplay(null); return; }
            if (game.IsOver) { StopGuidedAutoplay("The story has ended. Autoplay is off."); return; }
            if (commands.Count >= MaximumCommands) { StopGuidedAutoplay("Autoplay stopped: the story record is full. Save this story, then begin another."); return; }
            if (GuidedAutoplayWaiting) return;
            if (guidedAutoplayTurn != game.Turn)
            { guidedAutoplayTurn = game.Turn; guidedAutoplayActions = 0; guidedAutoplayMoved = false; }
            if (BattleOverlayActive)
            {
                if (DateTime.UtcNow < guidedAutoplayNext) return;
                RunGuidedAutoplayBattle(); return;
            }
            string command;
            if (!TryGetGuidedAutoplayDecisionCommand(out command))
            {
                if (GuidedDecisionPending && guidedAutoplayPlan == null && !guidedInspectingDecision)
                { StopGuidedAutoplay("Autoplay cannot answer this decision. Choose a response; autoplay is off."); return; }
                // Keep the visible seconds moving while the world waits.
                if (guidedAutoplayPlan != null) Invalidate();
                return;
            }
            if (command.Length == 0)
            {
                if (DateTime.UtcNow < guidedAutoplayNext) return;
                command = GuidedAutoplayPolicy.NextCommand(game, guidedPlaystyle,
                    guidedAutoplayActions, guidedAutoplayMoved, guidedAutoplayLastMove, guidedAutoplayPreviousRegion);
            }
            if (command.Length == 0) { StopGuidedAutoplay("Autoplay has no order to give. You have control."); return; }
            int beforeCount = commands.Count;
            // A newly queued decision gets its own full preview, even if its id
            // repeats. RunGuidedCommand synchronizes that preview immediately.
            if (command.StartsWith("guided-choice:", StringComparison.Ordinal)) guidedAutoplayPlan = null;
            guidedAutoplayExecuting = true;
            try { RunGuidedCommand(command); }
            finally { guidedAutoplayExecuting = false; }
            if (commands.Count == beforeCount)
            {
                // The world refused the order. Try again shortly; three refusals
                // in a row mean the policy is stuck and the player should look.
                guidedAutoplayNext = DateTime.UtcNow.AddSeconds(AutoplayOrderSeconds);
                if (++guidedAutoplayRefusals >= 3) StopGuidedAutoplay("Autoplay's order was refused: " + guidedResult + " You have control.");
                return;
            }
            guidedAutoplayRefusals = 0;
            if (game.PendingGuidedDecision == null) guidedAutoplayPlan = null;
            guidedAutoplayNext = DateTime.UtcNow.AddSeconds(command == "end" ? AutoplayTurnSeconds : AutoplayOrderSeconds);
            if (game.IsOver) StopGuidedAutoplay("The story has ended. Autoplay is off.");
        }

        private void RunGuidedAutoplayBattle()
        {
            string command = GuidedAutoplayPolicy.BattleCommand(game, guidedPlaystyle);
            if (command.Length == 0) return;
            int beforeCount = commands.Count;
            guidedAutoplayExecuting = true;
            try { RunBattleCommand(command, true); }
            catch (Exception error) { StopGuidedAutoplay("Autoplay stopped at the battle: " + error.Message); return; }
            finally { guidedAutoplayExecuting = false; }
            if (commands.Count == beforeCount)
            {
                if (++guidedAutoplayRefusals >= 3) StopGuidedAutoplay("Autoplay could not resolve this battle. You have control.");
                guidedAutoplayNext = DateTime.UtcNow.AddSeconds(AutoplayOrderSeconds); return;
            }
            guidedAutoplayRefusals = 0;
            guidedAutoplayNext = DateTime.UtcNow.AddSeconds(command == "battle-close" ? AutoplayOrderSeconds : AutoplayTurnSeconds);
        }

        private static bool IsGuidedTravelCommand(string command)
        { return command.StartsWith("guided-move:", StringComparison.Ordinal) || command.StartsWith("guided-journey:", StringComparison.Ordinal); }

        // Every recorded order counts, whoever gave it, so the computer never
        // repeats a journey the watcher has just ordered by hand. An order
        // counts against the turn it was given in; End turn must not use up
        // the next turn's budget.
        private void RecordGuidedAutoplayCommand(string command, int beforeTurn, int beforeRegion, int beforeCell)
        {
            if (guidedAutoplayTurn != beforeTurn)
            { guidedAutoplayTurn = beforeTurn; guidedAutoplayActions = 0; guidedAutoplayMoved = false; }
            guidedAutoplayActions++;
            if (IsGuidedTravelCommand(command) && (game.Player.CellId != beforeCell || game.GuidedTravelPlan != null))
            { guidedAutoplayMoved = true; guidedAutoplayLastMove = beforeTurn; guidedAutoplayPreviousRegion = beforeRegion; }
            if (!guidedAutoplayExecuting) DeferGuidedAutoplay();
        }

        private void DrawGuidedAutoplayControl(Graphics g)
        {
            if (game.IsOver) return;
            string name = GuidedAutoplayPolicy.Name(guidedPlaystyle);
            string tip = guidedAutoplay ? "Autoplay is on: the computer gathers, travels, answers events, fights and ends turns for you. Click to take control. [P]" :
                "Let the computer play while you watch. It makes every decision until you turn autoplay off. Open a panel or drag the map and it waits for you. [P]";
            GuidedButton(g, guidedAutoplay ? "Autoplay on" : "Autoplay", GuidedAutoplayButtonBounds, ToggleGuidedAutoplay, tip, true, null, guidedAutoplay);
            GuidedButton(g, "▾", GuidedPlaystyleBounds, ToggleGuidedPlaystyleMenu,
                "Choose how the computer plays. Now: " + name + ". " + GuidedAutoplayPolicy.Description(guidedPlaystyle) + " A new style takes effect at the next order.",
                true, null, guidedAutoplayStyleOpen);
            Typography.Line(g, name + (guidedAutoplay ? " plays / P stops" : " style / P"), new RectangleF(1176, 934, 205, 18), 10, MapPaper.MutedInk, TypeRole.Utility, false, StringAlignment.Center);
        }

        // Drawn after every other sheet so the open list sits above the report
        // stack and its rows take clicks before anything beneath them.
        private void DrawGuidedPlaystyleMenu(Graphics g)
        {
            if (!guidedAutoplayStyleOpen || game.IsOver) return;
            GuidedPlaystyle[] styles = GuidedAutoplayPolicy.Styles;
            float rowHeight = 36, height = 30 + styles.Length * rowHeight;
            RectangleF sheet = new RectangleF(GuidedAutoplayButtonBounds.X, GuidedAutoplayButtonBounds.Y - height - 6, GuidedPlaystyleBounds.Right - GuidedAutoplayButtonBounds.X, height);
            GuidedSheet(g, sheet, false);
            Typography.Label(g, "Playstyle", new RectangleF(sheet.X + 12, sheet.Y + 6, sheet.Width - 24, 18), 10, MapPaper.Russet);
            for (int i = 0; i < styles.Length; i++)
            {
                GuidedPlaystyle style = styles[i];
                RectangleF row = new RectangleF(sheet.X + 10, sheet.Y + 26 + i * rowHeight, sheet.Width - 20, rowHeight - 4);
                GuidedButton(g, GuidedAutoplayPolicy.Name(style), row, delegate { SelectGuidedPlaystyle(style); },
                    GuidedAutoplayPolicy.Description(style), true, null, style == guidedPlaystyle);
            }
        }

        private void DrawGuidedAutoplayDecisionControl(Graphics g)
        {
            if (!guidedAutoplay) return;
            GuidedButton(g, "Stop autoplay  [P]", new RectangleF(1392, 22, 183, 46),
                delegate { StopGuidedAutoplay("You have control. This decision is yours."); },
                "Turn autoplay off and choose a response yourself. Clicking a card while autoplay runs chooses it and lets the computer continue.");
        }

        private bool IsGuidedAutoplayPlannedOption(string decisionId, string optionId)
        {
            return guidedAutoplay && guidedAutoplayPlan != null &&
                guidedAutoplayPlan.DecisionId == decisionId && guidedAutoplayPlan.OptionId == optionId;
        }

        private string GuidedAutoplayDecisionCaption()
        {
            if (!guidedAutoplay || guidedAutoplayPlan == null) return "";
            return GuidedAutoplayPolicy.Name(guidedPlaystyle) + " autoplay chooses option " + guidedAutoplayPlan.OptionNumber +
                " in " + guidedAutoplayPlan.SecondsRemaining(Stopwatch.GetTimestamp()) +
                "s / Click another card to choose it yourself / P stops autoplay";
        }

        private void DrawGuidedTravelNote(Graphics g)
        {
            GuidedTravelPlan plan = game.GuidedTravelPlan;
            if (plan == null || guidedMenu || guidedPeople || game.Turn < 3 || game.IsOver) return;
            RectangleF bounds = new RectangleF(24, 250, 440, 52);
            GuidedSheet(g, bounds, false);
            Art.Icon(g, "move", bounds.X + 14, bounds.Y + 13, 24, MapPaper.Russet);
            Typography.Line(g, "Travelling toward " + plan.Title, new RectangleF(bounds.X + 50, bounds.Y + 6, 376, 24), 17, MapPaper.Ink, TypeRole.Heading, true);
            Typography.Line(g, plan.StepsRemaining + (plan.StepsRemaining == 1 ? " hex remains" : " hexes remain") + " / " +
                (game.MovementPointsFor(game.Player.Id) == 1 ? "one hex" : game.MovementPointsFor(game.Player.Id) + " hexes") + " each turn",
                new RectangleF(bounds.X + 50, bounds.Y + 29, 376, 20), 13, MapPaper.MutedInk, TypeRole.Body, true);
            int destination = plan.DestinationCellId;
            buttons.Add(new UiButton(bounds, delegate { map.Focus(game.World.Cells[destination]); Invalidate(); })
            { Tip = "Your people walk one hex per movement point at the start of each turn until they arrive. A new Move order redirects them. Click to look at the destination; no influence is spent." });
        }
    }
}

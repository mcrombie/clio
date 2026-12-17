using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private readonly HashSet<Keys> guidedChoiceKeysHeld = new HashSet<Keys>();

        private void InitializeGuidedChoiceKeys()
        {
            KeyUp += delegate(object sender, KeyEventArgs e) { guidedChoiceKeysHeld.Remove(e.KeyCode); };
            Deactivate += delegate { guidedChoiceKeysHeld.Clear(); };
        }

        private bool TryGuidedChoiceKey(KeyEventArgs e)
        {
            if (guidedChoiceKeysHeld.Contains(e.KeyCode)) return true;
            if (e.Modifiers != Keys.None || game.IsOver) return false;
            int number = e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9 ? (int)e.KeyCode - (int)Keys.D0 :
                e.KeyCode >= Keys.NumPad1 && e.KeyCode <= Keys.NumPad9 ? (int)e.KeyCode - (int)Keys.NumPad0 : 0;
            bool enter = e.KeyCode == Keys.Enter;
            if (number == 0 && !(enter && guidedTravel)) return false;
            // A held key must not answer another event that appears immediately
            // after a choice. Require release before accepting the next press.
            guidedChoiceKeysHeld.Add(e.KeyCode);
            if (GuidedArcModal && number > 0)
            {
                var decision = game.PendingGuidedDecision;
                var options = decision.Options.Take(4).ToArray();
                if (number <= options.Length && options[number - 1].Enabled)
                    RunGuidedCommand("guided-choice:" + decision.Id + ":" + options[number - 1].Id);
                return true;
            }
            if (!guidedTravel || GuidedDecisionPending) return number > 0;
            if (GuidedJourneyTravelActive)
            {
                int journey = enter ? Array.FindIndex(guidedJourneys, route => route.Id == guidedPreviewJourney) : guidedJourneyPage * 4 + number - 1;
                if ((enter || number <= 4) && journey >= 0 && journey < guidedJourneys.Length) ChooseGuidedJourney(guidedJourneys[journey].Id);
                return true;
            }
            int index = enter ? Array.FindIndex(guidedTravelRoutes, route => route.CellId == guidedPreviewCell) : number - 1;
            if (index >= 0 && index < guidedTravelRoutes.Length)
                ChooseGuidedTravelCell(guidedTravelRoutes[index].CellId);
            return true;
        }

        private bool TryGuidedRoutePreviewKey(KeyEventArgs e)
        {
            if (!guidedTravel || GuidedDecisionPending || e.Modifiers != Keys.None) return false;
            if (game.GuidedJourneysEnabled && e.KeyCode == Keys.Tab) { SetGuidedJourneyTab(!guidedJourneyTab); return true; }
            if (game.GuidedJourneysEnabled && (e.KeyCode == Keys.PageUp || e.KeyCode == Keys.PageDown))
            {
                int pageStep = e.KeyCode == Keys.PageUp ? -1 : 1;
                if (GuidedJourneyTravelActive) ChangeGuidedJourneyPage(pageStep);
                else
                {
                    int pages = Math.Max(1, (guidedTravelRoutes.Length + 3) / 4);
                    if (guidedRoutePage + pageStep >= 0 && guidedRoutePage + pageStep < pages) ChangeGuidedTravelPage(pageStep);
                    buttons.Clear(); Invalidate();
                }
                return true;
            }
            int step = e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.Down ? 1 : 0;
            if (step == 0) return false;
            if (GuidedJourneyTravelActive) { PreviewGuidedJourneyStep(step); return true; }
            if (guidedTravelRoutes.Length > 0)
            {
                int current = Array.FindIndex(guidedTravelRoutes, route => route.CellId == guidedPreviewCell);
                int index = Math.Max(0, Math.Min(guidedTravelRoutes.Length - 1, current + step));
                guidedPreviewCell = guidedTravelRoutes[index].CellId; guidedRoutePage = index / 4;
                HideGuidedMapTooltip(); buttons.Clear(); Invalidate();
            }
            return true;
        }
    }
}

using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private FirstAdviserVoice firstAdviserVoice;

        private FirstAdviserVoice AdviserVoice
        {
            get
            {
                if (firstAdviserVoice == null)
                {
                    string preference = String.IsNullOrEmpty(adviserPreferencePath) ? null :
                        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(adviserPreferencePath)), "voice-muted.txt");
                    firstAdviserVoice = new FirstAdviserVoice(preference);
                }
                return firstAdviserVoice;
            }
        }

        private void StopFirstAdviserVoice()
        { if (firstAdviserVoice != null) firstAdviserVoice.Stop(); }

        private void SpeakGuidedAdviser()
        {
            if (!Visible || !IsHandleCreated || !GuidedGame || guidedTravel || guidedMenu || guidedSupplies || guidedPeople) return;
            if (AdviserVoice.Muted) return;
            string headline = GuidedAutoHeadline();
            if (headline.Length > 0) AdviserVoice.Speak(headline);
        }

        // Only headline-sized requests reach the asynchronous voice worker.
        // Routine receipts and the full explanation stay on paper.
        private string GuidedAutoHeadline()
        {
            if (GuidedArcModal) return ShortVoiceHeadline(game.PendingGuidedDecision.Title);
            if (!guidedReport || GuidedDecisionPending) return "";
            if (game.IsOver) return "The hearth has gone cold. Your people's journey ends.";
            if (game.Turn == 1) return "Welcome, chief. Let morning find us ready.";
            if (game.Turn == 2) return "Your word carries weight. One influence each turn.";
            if (!guidedKeyReport) return "";
            if (guidedReportIntent == GuidedReportIntent.PopulationLoss) return "We have lost people. Let us care for those who remain.";
            string concernKey; GuidedConcern(out concernKey);
            if (concernKey == "food-critical") return "Our food will not last through the next turn.";
            if (concernKey == "food-low") return "Our food reserves are running low.";
            if (concernKey == "wood-low") return "Our firewood is running low.";
            if (concernKey.StartsWith("salt", StringComparison.Ordinal)) return "Our salt reserve is running low.";
            if (guidedReportIntent == GuidedReportIntent.Opportunity)
            {
                var opportunity = game.GuidedOpportunities.FirstOrDefault(o => o.Id == game.GuidedOpportunityReportId);
                if (opportunity != null) return ShortVoiceHeadline(opportunity.Title);
            }
            if (guidedReportIntent == GuidedReportIntent.Recovery) return "Our immediate supplies are secure again.";
            string title; GuidedSituationAdvice(out title); return ShortVoiceHeadline(title);
        }

        private static string ShortVoiceHeadline(string headline)
        {
            headline = (headline ?? "").Trim();
            if (headline.Length <= 120) return headline;
            int end = headline.LastIndexOf(' ', 116);
            return headline.Substring(0, end > 40 ? end : 116) + ".";
        }

        private void ToggleFirstAdviserVoice()
        {
            AdviserVoice.SetMuted(!AdviserVoice.Muted);
            if (!AdviserVoice.Muted) SpeakGuidedAdviser();
            Invalidate();
        }

        private void DrawFirstAdviserVoiceControl(Graphics g)
        {
            string problem = AdviserVoice.Problem;
            string tip = AdviserVoice.Muted ? "Voice is muted. Click to hear short headlines for key events. [V]" :
                "Only key-event headlines are read aloud. Click to mute immediately. This preference is remembered. [V]";
            if (!String.IsNullOrEmpty(problem)) tip += " " + problem;
            GuidedButton(g, AdviserVoice.Muted ? "Voice muted" : "Voice on", new RectangleF(1044, 22, 174, 46),
                ToggleFirstAdviserVoice, tip);
        }
    }
}

using System;
using System.Diagnostics;
using Clio.Simulation;

namespace Clio.Desktop
{
    // The choice autoplay is about to make, shown for a few seconds so the
    // watcher can read the event. Painting only reads this snapshot.
    internal sealed class GuidedAutoplayDecisionPlan
    {
        public const int PreviewSeconds = 3;
        public readonly string DecisionId, OptionId, OptionTitle, Command;
        public readonly int OptionNumber;
        public readonly long Deadline;
        private readonly string description, effect;

        private GuidedAutoplayDecisionPlan(GuidedDecision decision, GuidedDecisionOption option, int number, long now)
        {
            DecisionId = decision.Id; OptionId = option.Id; OptionTitle = option.Title;
            OptionNumber = number; description = option.Description; effect = option.Effect;
            Command = "guided-choice:" + DecisionId + ":" + OptionId;
            Deadline = now + Stopwatch.Frequency * (long)PreviewSeconds;
        }

        public static GuidedAutoplayDecisionPlan Create(Game game, GuidedPlaystyle style, GuidedDecision decision, long now)
        {
            if (decision == null) return null;
            GuidedDecisionOption option = GuidedAutoplayPolicy.ChooseDecision(game, style, decision);
            // Only offer a choice that the decision sheet can actually display.
            for (int i = 0; i < Math.Min(4, decision.Options.Length); i++)
                if (option != null && decision.Options[i].Id == option.Id && option.Enabled)
                    return new GuidedAutoplayDecisionPlan(decision, option, i + 1, now);
            return null;
        }

        public bool IsValid(GuidedDecision decision)
        {
            if (decision == null || decision.Id != DecisionId || decision.Options.Length < OptionNumber) return false;
            GuidedDecisionOption option = decision.Options[OptionNumber - 1];
            return option.Enabled && option.Id == OptionId && option.Title == OptionTitle &&
                option.Description == description && option.Effect == effect;
        }

        public int SecondsRemaining(long now)
        { return Math.Max(0, Math.Min(PreviewSeconds, (int)Math.Ceiling((Deadline - now) / (double)Stopwatch.Frequency))); }

        public bool IsDue(long now) { return now >= Deadline; }
    }
}

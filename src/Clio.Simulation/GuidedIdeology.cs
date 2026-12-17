using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Clio.Simulation
{
    // Immutable values: UI inspection cannot write into the simulation's axes.
    public sealed class GuidedIdeologyValues
    {
        public readonly int Consent, Exploration, Generosity;
        internal GuidedIdeologyValues(int consent, int exploration, int generosity)
        { Consent = consent; Exploration = exploration; Generosity = generosity; }
        public int ValueAt(int index)
        { if (index == 0) return Consent; if (index == 1) return Exploration; if (index == 2) return Generosity; throw new ArgumentOutOfRangeException("index"); }
        internal GuidedIdeologyValues Add(GuidedIdeologyValues change)
        { return new GuidedIdeologyValues(Clamp(Consent + change.Consent), Clamp(Exploration + change.Exploration), Clamp(Generosity + change.Generosity)); }
        internal GuidedIdeologyValues Difference(GuidedIdeologyValues before)
        { return new GuidedIdeologyValues(Consent - before.Consent, Exploration - before.Exploration, Generosity - before.Generosity); }
        private static int Clamp(int value) { return Math.Max(-100, Math.Min(100, value)); }
    }

    public sealed class GuidedIdeologyPreview
    {
        public readonly GuidedIdeologyValues Before, After, Change;
        public readonly bool Available;
        internal GuidedIdeologyPreview(GuidedIdeologyValues before, GuidedIdeologyValues change, bool available)
        { Before = before; After = before.Add(change); Change = After.Difference(before); Available = available; }
        public bool ChangesCulture { get { return Change.Consent != 0 || Change.Exploration != 0 || Change.Generosity != 0; } }
        public string Summary
        {
            get
            {
                var parts = new List<string>();
                if (Change.Consent != 0) parts.Add("Consent " + Signed(Change.Consent));
                if (Change.Exploration != 0) parts.Add("Exploration " + Signed(Change.Exploration));
                if (Change.Generosity != 0) parts.Add("Sharing " + Signed(Change.Generosity));
                return parts.Count == 0 ? "No cultural shift" : String.Join(" / ", parts.ToArray());
            }
        }
        private static string Signed(int value) { return (value > 0 ? "+" : "") + value.ToString(CultureInfo.InvariantCulture); }
    }

    public sealed partial class Game
    {
        public GuidedIdeologyValues GuidedIdeologyState
        { get { return new GuidedIdeologyValues(guidedIdeology[0], guidedIdeology[1], guidedIdeology[2]); } }

        // The preview only reads a current decision. It never consumes RNG,
        // resources, influence or a choice, and includes saturation at +/-100.
        public GuidedIdeologyPreview PreviewGuidedIdeology(string decisionId, string optionId)
        {
            GuidedDecision pending = PendingGuidedDecision;
            GuidedDecisionOption option = pending != null && pending.Id == decisionId ? pending.Options.FirstOrDefault(o => o.Id == optionId) : null;
            GuidedIdeologyValues before = GuidedIdeologyState;
            return new GuidedIdeologyPreview(before, option == null ? new GuidedIdeologyValues(0, 0, 0) : GuidedIdeologyEffect(decisionId, optionId),
                option != null && option.Enabled);
        }

        private static GuidedIdeologyValues GuidedIdeologyEffect(string decisionId, string optionId)
        {
            if (decisionId.StartsWith("fantasy:", StringComparison.Ordinal)) return FantasyStoryIdeologyEffect(optionId);
            if (decisionId.StartsWith("harvest-legacy:", StringComparison.Ordinal)) return GuidedHarvestLegacyIdeologyEffect(optionId);
            if (decisionId == "agriculture-intro")
            {
                if (optionId == "tending") return new GuidedIdeologyValues(2, -3, 2);
                if (optionId == "mixed") return new GuidedIdeologyValues(1, 3, 0);
                if (optionId == "fields") return new GuidedIdeologyValues(-2, -9, -3);
                if (optionId == "defer") return new GuidedIdeologyValues(0, 3, 0);
            }
            if (decisionId == "leadership")
            {
                if (optionId == "council") return new GuidedIdeologyValues(18, 0, 4);
                if (optionId == "ancestral") return new GuidedIdeologyValues(-8, -18, 2);
                if (optionId == "provider") return new GuidedIdeologyValues(-4, 0, 18);
            }
            else if (decisionId == "contact")
            {
                if (optionId == "share" || optionId == "gift" || optionId == "hospitality") return new GuidedIdeologyValues(5, 0, 10);
                if (optionId == "routes") return new GuidedIdeologyValues(6, 6, 2);
                if (optionId == "exclude") return new GuidedIdeologyValues(-10, 0, -12);
            }
            else if (decisionId == "surplus" || decisionId.StartsWith("surplus:", StringComparison.Ordinal))
            {
                if (optionId == "smoke" || optionId == "cure") return new GuidedIdeologyValues(0, -1, -3);
                if (optionId == "share") return new GuidedIdeologyValues(4, 0, 10);
                if (optionId == "fresh") return new GuidedIdeologyValues(0, 2, -2);
            }
            else if ((decisionId == "households" || decisionId.StartsWith("households:", StringComparison.Ordinal)) && optionId == "split")
                return new GuidedIdeologyValues(6, 5, 3);
            // Adviser selection, declining a split, and hunt choices do not
            // currently change these axes. Their other effects still apply.
            return new GuidedIdeologyValues(0, 0, 0);
        }

        private void ApplyGuidedIdeologyEffect(string decisionId, string optionId)
        {
            GuidedIdeologyValues change = GuidedIdeologyEffect(decisionId, optionId);
            GuidedShift(change.Consent, change.Exploration, change.Generosity);
        }
    }
}

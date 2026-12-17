using System;
using System.Drawing;
using System.Globalization;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private static readonly string[] GuidedAxisLeft = { "Authority", "Continuity", "Reserves" };
        private static readonly string[] GuidedAxisRight = { "Consent", "Exploration", "Sharing" };

        private static RectangleF GuidedDecisionCardBounds(int count, int index)
        {
            int columns = count == 3 ? 3 : 2;
            float width = (1140 - 16 * (columns - 1)) / columns;
            float height = count == 4 ? 158 : 292;
            return new RectangleF(230 + (index % columns) * (width + 16),
                (count == 4 ? 477 : 492) + (index / columns) * (height + 12), width, height);
        }

        private void DrawGuidedDecisionIdeology(Graphics g, GuidedDecision decision, int count)
        {
            GuidedIdeologyPreview preview = null;
            for (int i = 0; i < count; i++)
                if (decision.Options[i].Enabled && GuidedDecisionCardBounds(count, i).Contains(hoverPoint))
                    preview = game.PreviewGuidedIdeology(decision.Id, decision.Options[i].Id);
            Typography.Label(g, preview == null ? "Your people's customs / hover a choice to see its effect" :
                "Your people's customs / solid: now / outlined: after this choice",
                new RectangleF(230, 378, 1140, 23), 12, MapPaper.Russet);
            DrawGuidedIdeologyAxes(g, new RectangleF(231, 409, 1138, 65), game.GuidedIdeologyState, preview, false);
        }

        private void DrawGuidedIdeologyAxes(Graphics g, RectangleF bounds, GuidedIdeologyValues current,
            GuidedIdeologyPreview preview, bool vertical)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = vertical ? bounds.X : bounds.X + i * (bounds.Width + 22) / 3;
                float y = vertical ? bounds.Y + i * bounds.Height / 3 : bounds.Y;
                float width = vertical ? bounds.Width : (bounds.Width - 44) / 3;
                float railLeft = x + 6, railRight = x + width - 6, railY = y + 27;
                Typography.Line(g, GuidedAxisLeft[i], new RectangleF(x, y - 3, width * .49f, 22),
                    15, MapPaper.MutedInk, TypeRole.Body, true);
                Typography.Line(g, GuidedAxisRight[i], new RectangleF(x + width * .50f, y - 3, width * .5f, 22),
                    15, MapPaper.MutedInk, TypeRole.Body, true, StringAlignment.Far);
                Art.Line(g, MapPaper.Rule, 1.2f, railLeft, railY, railRight, railY);
                for (int tick = 0; tick < 5; tick++)
                {
                    float tx = railLeft + (railRight - railLeft) * tick / 4;
                    Art.Line(g, MapPaper.Rule, .8f, tx, railY - (tick == 2 ? 4 : 2), tx, railY + (tick == 2 ? 4 : 2));
                }
                int before = current.ValueAt(i), after = preview == null ? before : preview.After.ValueAt(i);
                float px = railLeft + (railRight - railLeft) * (before + 100) / 200f;
                float nextX = railLeft + (railRight - railLeft) * (after + 100) / 200f;
                if (preview != null && after != before)
                {
                    Art.Line(g, MapPaper.Russet, 2.3f, px, railY, nextX, railY);
                    using (var wash = new SolidBrush(MapPaper.Paper)) g.FillEllipse(wash, nextX - 6, railY - 6, 12, 12);
                    using (var outline = new Pen(MapPaper.Russet, 1.5f)) g.DrawEllipse(outline, nextX - 6, railY - 6, 12, 12);
                }
                using (var ink = new SolidBrush(MapPaper.Ink)) g.FillEllipse(ink, px - 4, railY - 4, 8, 8);
                if (!vertical)
                {
                    string value = GuidedAxisValue(before) + (preview != null && after != before ? "  \u2192  " + GuidedAxisValue(after) : "");
                    Typography.Line(g, value, new RectangleF(x, y + 36, width, 22), 15,
                        preview != null && after != before ? MapPaper.Russet : MapPaper.MutedInk, TypeRole.Body, true, StringAlignment.Center);
                }
            }
        }

        private static string GuidedAxisValue(int value)
        { return (value > 0 ? "+" : "") + value.ToString(CultureInfo.InvariantCulture); }

        private void DrawGuidedIdeologyChoiceEffect(Graphics g, RectangleF card, GuidedIdeologyPreview preview, bool compact)
        {
            GuidedFittedText(g, preview.Summary, new RectangleF(card.X + 20, card.Bottom - (compact ? 22 : 43), card.Width - 40, compact ? 19 : 35),
                compact ? 14 : 16, 13, preview.Available ? MapPaper.Russet : MapPaper.DisabledInk, TypeRole.Body);
        }
    }
}

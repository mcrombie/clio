using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private readonly HashSet<int> guidedDismissedReports = new HashSet<int>();
        private readonly System.Windows.Forms.Timer guidedReportStackTimer = new System.Windows.Forms.Timer { Interval = 100 };
        private int guidedFreshReport = -1;
        private long guidedFreshReportStarted;
        private bool guidedStackTimerBound;
        private int guidedExpandedReport = -1;
        private UiButton guidedReportClickTarget;
        private PointF guidedReportClickPoint;

        private void ResetGuidedReportStack()
        {
            guidedDismissedReports.Clear(); guidedFreshReport = -1; guidedReportStackTimer.Stop();
            guidedExpandedReport = -1; ClearGuidedReportClick();
            if (!guidedStackTimerBound)
            {
                guidedStackTimerBound = true;
                guidedReportStackTimer.Tick += delegate
                {
                    if (GuidedStackHighlight <= 0) guidedReportStackTimer.Stop();
                    if (GuidedGame && !guidedArchiveOpen) Invalidate();
                };
                Disposed += delegate { guidedReportStackTimer.Dispose(); };
            }
        }

        private void QueueGuidedReportStack(GuidedArchiveReport report)
        {
            ClearGuidedReportClick();
            guidedFreshReport = report.Id; guidedFreshReportStarted = Stopwatch.GetTimestamp(); guidedReportStackTimer.Start();
        }

        private void ClearGuidedReportClick() { guidedReportClickTarget = null; }

        private void RememberGuidedReportClick(UiButton button, PointF point)
        {
            guidedReportClickTarget = button != null && button.DoubleClick != null ? button : null;
            guidedReportClickPoint = point;
        }

        private bool TryGuidedReportDoubleClick(PointF point, int clicks)
        {
            UiButton first = guidedReportClickTarget;
            if (clicks < 2 || first == null) { ClearGuidedReportClick(); return false; }
            ClearGuidedReportClick();
            // Windows already applies its double-click interval. Respect its
            // click count even if a map repaint delayed message delivery.
            // A second click must never select a card exposed by reflow.
            if (!GuidedReportStackVisible || !first.Bounds.Contains(point)) return false;
            float scale = GameViewport.Width / 1600f;
            Size slop = System.Windows.Forms.SystemInformation.DoubleClickSize;
            if (Math.Abs(point.X - guidedReportClickPoint.X) * scale > slop.Width ||
                Math.Abs(point.Y - guidedReportClickPoint.Y) * scale > slop.Height) return false;
            first.DoubleClick(); buttons.Clear(); Invalidate(); return true;
        }

        private bool GuidedReportStackVisible
        {
            get { return guidedReportArchive != null && !guidedArchiveOpen && !guidedReport && !guidedMenu && !guidedSupplies && !guidedPeople &&
                !guidedTravel && !GuidedArcModal && guidedAnimalCell < 0 && guidedInspectedNeighbor < 0 && game.Turn >= 3 && !game.IsOver; }
        }

        private void ToggleGuidedStackSummary(GuidedArchiveReport report)
        {
            StopFirstAdviserVoice(); HideGuidedMapTooltip();
            guidedExpandedReport = guidedExpandedReport == report.Id ? -1 : report.Id;
            buttons.Clear(); Invalidate();
        }

        private static string GuidedReportExcerpt(string text, int limit)
        {
            text = (text ?? "").Replace("\r", "").Replace("\n", " ").Trim();
            if (text.Length <= limit) return text;
            int end = text.LastIndexOf(' ', limit - 1, limit);
            return text.Substring(0, end > limit / 2 ? end : limit).TrimEnd(',', ';', ':', ' ') + "\u2026";
        }

        private static string GuidedReportDelta(double before, double after)
        {
            double delta = Math.Round(after - before, 1);
            return (delta > 0 ? "+" : "") + GuidedAmount(delta);
        }

        private void DrawGuidedStackSummary(Graphics g, GuidedArchiveReport report, RectangleF bounds)
        {
            float x = bounds.X + 17, y = bounds.Y + 76;
            Art.Line(g, MapPaper.Rule, .6f, x, y - 8, bounds.Right - 17, y - 8);
            string[] labels = { "Food", "Wood", "Salt" };
            double[] before = { report.Before.Food, report.Before.Wood, report.Before.Salt };
            double[] after = { report.After.Food, report.After.Wood, report.After.Salt };
            for (int i = 0; i < labels.Length; i++)
            {
                Typography.Label(g, labels[i], new RectangleF(x + i * 113, y, 108, 19), 10, MapPaper.MutedInk);
                Typography.Line(g, GuidedReportDelta(before[i], after[i]), new RectangleF(x + i * 113, y + 20, 108, 27),
                    21, after[i] < before[i] ? MapPaper.Russet : MapPaper.Ink, TypeRole.Number, true);
            }
            string people = report.After.People + " people" + (report.After.People == report.Before.People ? "" : " (" + GuidedReportDelta(report.Before.People, report.After.People) + ")");
            Typography.Line(g, people + "  \u00b7  " + report.After.Influence + " influence",
                new RectangleF(x, y + 51, 336, 27), 17, MapPaper.Ink, TypeRole.Body, true);
            string[] paragraphs = (report.Text ?? "").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
            string summary = String.Join("\n\n", paragraphs.Where(p => !p.StartsWith("Turn ", StringComparison.Ordinal))
                .Take(2).Select(p => GuidedReportExcerpt(p, 165)).ToArray());
            if (summary.Length == 0) summary = GuidedReportExcerpt(report.Text, 265);
            // Keep the inline summary bounded; the complete receipt is a double-click away.
            RectangleF textBounds = new RectangleF(x, y + 91, 335, 141);
            using (StringFormat format = new StringFormat { Trimming = StringTrimming.EllipsisWord, FormatFlags = StringFormatFlags.LineLimit })
            using (Brush ink = new SolidBrush(MapPaper.Ink))
                g.DrawString(summary, Typography.Font(TypeRole.Body, 17), ink, textBounds, format);
            Typography.Line(g, "Click to collapse \u00b7 Double-click for full report",
                new RectangleF(x, bounds.Bottom - 31, 335, 23), 13, MapPaper.MutedInk, TypeRole.Annotation, true);
        }

        private float GuidedStackHighlight
        {
            get
            {
                if (guidedFreshReport < 0) return 0;
                double elapsed = (Stopwatch.GetTimestamp() - guidedFreshReportStarted) / (double)Stopwatch.Frequency;
                return (float)Math.Max(0, Math.Min(1, 1 - (elapsed - 3) / 2));
            }
        }

        private void DrawGuidedReportStack(Graphics g)
        {
            if (!GuidedReportStackVisible) return;
            var visible = guidedReportArchive.Reports.Reverse().Where(r => !guidedDismissedReports.Contains(r.Id)).Take(4).ToArray();
            RectangleF header = new RectangleF(1206, 96, 370, 43);
            GuidedButton(g, "Reports  ·  " + guidedReportArchive.Reports.Count, header, OpenGuidedReportArchive,
                "Read the latest turn summary and the complete turn archive.", true, "history");
            float nextY = 147;
            for (int i = 0; i < visible.Length; i++)
            {
                GuidedArchiveReport report = visible[i];
                bool expanded = guidedExpandedReport == report.Id;
                RectangleF bounds = new RectangleF(1206, nextY, 370, expanded ? 354 : 68);
                nextY = bounds.Bottom + 8;
                GuidedSheet(g, bounds, false);
                if (report.Id == guidedFreshReport && GuidedStackHighlight > 0)
                    using (Brush highlight = new SolidBrush(Color.FromArgb((int)(70 * GuidedStackHighlight), MapPaper.Russet))) g.FillRectangle(highlight, bounds);
                string icon = report.Category == "Gathering" ? "leaf" : report.Category == "Journey" ? "move" : "history";
                Art.Icon(g, icon, bounds.X + 13, bounds.Y + 19, 25, MapPaper.Russet);
                Typography.Label(g, "Turn " + report.Turn + " / " + report.Category, new RectangleF(bounds.X + 51, bounds.Y + 8, 263, 17), 10, MapPaper.MutedInk);
                Typography.Line(g, report.Title, new RectangleF(bounds.X + 50, bounds.Y + 28, 249, 31), 21, MapPaper.Ink, TypeRole.Heading, true);
                Typography.Line(g, expanded ? "\u2212" : "+", new RectangleF(bounds.Right - 63, bounds.Y + 28, 20, 27),
                    17, MapPaper.MutedInk, TypeRole.Utility, false, StringAlignment.Center);
                if (expanded) DrawGuidedStackSummary(g, report, bounds);
                RectangleF read = new RectangleF(bounds.X, bounds.Y, bounds.Width - 43, bounds.Height);
                buttons.Add(new UiButton(read, delegate { ToggleGuidedStackSummary(report); })
                {
                    DoubleClick = delegate { OpenGuidedArchiveReport(report); }, HideTip = true,
                    Tip = "Click to expand a summary here. Double-click to open the complete report."
                });
                GuidedButton(g, "×", new RectangleF(bounds.Right - 35, bounds.Y + 20, 27, 28),
                    delegate { guidedDismissedReports.Add(report.Id); if (guidedExpandedReport == report.Id) guidedExpandedReport = -1; ClearGuidedReportClick(); buttons.Clear(); Invalidate(); }, "Dismiss this card. The report stays in the archive.");
            }
        }
    }
}

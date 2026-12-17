using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private GuidedReportArchive guidedReportArchive;
        private bool guidedArchiveOpen;
        private bool guidedArchiveAllReports;
        private GuidedArchiveReport guidedArchiveSelected;
        private int guidedArchivePage, guidedArchiveTextPage;
        private GuidedArchiveReport guidedArchivePaginatedReport;
        private string[] guidedArchiveTextPages;
        private const int GuidedArchivePageSize = 8;

        private void ResetGuidedReportArchive()
        {
            if (guidedReportArchive == null || !guidedReportArchive.BelongsTo(game)) guidedReportArchive = new GuidedReportArchive(game);
            guidedArchiveOpen = guidedArchiveAllReports = false; guidedArchivePage = guidedArchiveTextPage = 0; guidedArchiveSelected = null;
            guidedArchivePaginatedReport = null; guidedArchiveTextPages = null;
            ResetGuidedReportStack();
        }

        private void RecordGuidedArchive(GuidedArchiveObservation before, string command, string result)
        {
            if (guidedReportArchive == null || !guidedReportArchive.BelongsTo(game)) return;
            GuidedArchiveReport report = guidedReportArchive.Record(game, before, command, result);
            if (report == null) return;
            QueueGuidedReportStack(report);
            // Routine bookkeeping now enters the small report stack. Lessons,
            // urgent warnings and new developments keep the adviser's explanation.
            if (game.Turn >= 3 && !game.IsOver && !guidedKeyReport && !GuidedArcModal &&
                !(game.Turn == 3 && command == "end"))
            { guidedReport = false; PinGuidedReport(); }
        }

        private void OpenGuidedReportArchive()
        {
            if (guidedReportArchive == null) ResetGuidedReportArchive();
            OpenGuidedArchiveReport(guidedReportArchive.Turns.LastOrDefault());
        }

        private void OpenGuidedArchiveReport(GuidedArchiveReport report)
        {
            CloseGuidedPlaystyleMenu();
            StopFirstAdviserVoice(); HideGuidedMapTooltip(); PinGuidedReport();
            if (guidedTravel) EndGuidedTravelPreview(false);
            guidedTravel = guidedReport = guidedMenu = guidedPeople = guidedSupplies = false;
            guidedAnimalCell = -1; ResetGuidedNeighborCard();
            guidedArchiveOpen = true; guidedArchiveSelected = report; guidedArchiveTextPage = 0;
            guidedArchiveAllReports = report != null && !report.TurnSummary;
            if (report != null && guidedReportArchive != null)
            {
                int index = GuidedArchiveRows().ToList().FindIndex(r => Object.ReferenceEquals(r, report));
                guidedArchivePage = Math.Max(0, index) / GuidedArchivePageSize;
            }
            buttons.Clear(); Invalidate();
        }

        private void CloseGuidedReportArchive()
        { guidedArchiveOpen = false; buttons.Clear(); Invalidate(); }

        private GuidedArchiveReport[] GuidedArchiveRows()
        { return (guidedArchiveAllReports ? guidedReportArchive.Reports : guidedReportArchive.Turns).Reverse().ToArray(); }

        private void SetGuidedArchiveList(bool allReports)
        {
            guidedArchiveAllReports = allReports; guidedArchivePage = guidedArchiveTextPage = 0;
            guidedArchiveSelected = GuidedArchiveRows().FirstOrDefault(); buttons.Clear(); Invalidate();
        }

        private bool HandleGuidedArchiveKey(Keys key)
        {
            if (!guidedArchiveOpen) return false;
            if (key == Keys.Escape) CloseGuidedReportArchive();
            else if (key == Keys.PageDown || key == Keys.PageUp || key == Keys.Home || key == Keys.End)
            {
                int count = Math.Max(1, (GuidedArchiveRows().Length + GuidedArchivePageSize - 1) / GuidedArchivePageSize);
                guidedArchivePage = key == Keys.Home ? 0 : key == Keys.End ? count - 1 : Math.Max(0, Math.Min(count - 1, guidedArchivePage + (key == Keys.PageDown ? 1 : -1)));
                buttons.Clear(); Invalidate();
            }
            return true;
        }

        private void DrawGuidedReportArchive(Graphics g)
        {
            GuidedDimMap(g, false); GuidedSheet(g, new RectangleF(110, 106, 1380, 746));
            Typography.Line(g, "Reports", new RectangleF(145, 121, 810, 62), 42, MapPaper.Ink, TypeRole.Display);
            Typography.Line(g, "Read a turn's summary or revisit a report from the map.", new RectangleF(147, 183, 1014, 32), 19, MapPaper.MutedInk, TypeRole.Body);
            GuidedButton(g, "Back to map  [Esc]", new RectangleF(1220, 137, 234, 48), CloseGuidedReportArchive, "Close reports without advancing time. [Escape]");
            var turns = GuidedArchiveRows();
            int pageCount = Math.Max(1, (turns.Length + GuidedArchivePageSize - 1) / GuidedArchivePageSize);
            guidedArchivePage = Math.Max(0, Math.Min(guidedArchivePage, pageCount - 1));
            GuidedButton(g, "Turns", new RectangleF(145, 228, 132, 31), delegate { SetGuidedArchiveList(false); }, "One summary for each completed turn.", true, null, !guidedArchiveAllReports);
            GuidedButton(g, "All reports", new RectangleF(286, 228, 139, 31), delegate { SetGuidedArchiveList(true); }, "Every journey, gathering and decision, including this turn.", true, null, guidedArchiveAllReports);
            for (int i = 0; i < GuidedArchivePageSize; i++)
            {
                int at = guidedArchivePage * GuidedArchivePageSize + i; if (at >= turns.Length) break;
                GuidedArchiveReport row = turns[at]; RectangleF bounds = new RectangleF(145, 267 + i * 59, 280, 51);
                bool selectedReport = Object.ReferenceEquals(guidedArchiveSelected, row);
                GuidedButton(g, "Turn " + row.Turn + (guidedArchiveAllReports ? " · " + row.Category : at == 0 ? "  ·  Latest" : ""), bounds,
                    delegate { guidedArchiveSelected = row; guidedArchiveTextPage = 0; buttons.Clear(); Invalidate(); },
                    "Read the completed report for turn " + row.Turn + ".", true, null, selectedReport);
            }
            GuidedButton(g, "Newer", new RectangleF(145, 769, 108, 41), delegate { guidedArchivePage--; buttons.Clear(); Invalidate(); }, "Newer turn reports.", guidedArchivePage > 0);
            GuidedButton(g, "Older", new RectangleF(317, 769, 108, 41), delegate { guidedArchivePage++; buttons.Clear(); Invalidate(); }, "Older turn reports.", guidedArchivePage + 1 < pageCount);
            Typography.Line(g, (guidedArchivePage + 1) + "/" + pageCount, new RectangleF(253, 769, 64, 41), 14, MapPaper.MutedInk, TypeRole.Utility, false, StringAlignment.Center);
            Art.Line(g, MapPaper.Rule, .8f, 449, 231, 449, 817);
            GuidedArchiveReport active = guidedArchiveSelected ?? turns.FirstOrDefault();
            if (active == null) return;
            Typography.Label(g, active.Category + " / Turn " + active.Turn, new RectangleF(479, 228, 900, 29), 13, MapPaper.Russet);
            Typography.Line(g, active.Title, new RectangleF(477, 264, 945, 53), 33, MapPaper.Ink, TypeRole.Heading, true);
            DrawGuidedArchiveMetric(g, "People", active.Before.People, active.After.People, 481);
            DrawGuidedArchiveMetric(g, "Food", active.Before.Food, active.After.Food, 666);
            DrawGuidedArchiveMetric(g, "Salt", active.Before.Salt, active.After.Salt, 851);
            DrawGuidedArchiveMetric(g, "Wood", active.Before.Wood, active.After.Wood, 1036);
            DrawGuidedArchiveMetric(g, "Influence", active.Before.Influence, active.After.Influence, 1221);
            Art.Line(g, MapPaper.Rule, .8f, 480, 402, 1421, 402);
            if (!Object.ReferenceEquals(active, guidedArchivePaginatedReport))
            { guidedArchivePaginatedReport = active; guidedArchiveTextPages = PaginateGuidedReport(g, active.Text, 939, 323); }
            string[] pages = guidedArchiveTextPages;
            guidedArchiveTextPage = Math.Max(0, Math.Min(guidedArchiveTextPage, pages.Length - 1));
            Typography.Draw(g, pages[guidedArchiveTextPage], new RectangleF(480, 425, 939, 328), 20, MapPaper.Ink, TypeRole.Body);
            Typography.Line(g, active.After.Place, new RectangleF(480, 774, 531, 32), 17, MapPaper.MutedInk, TypeRole.Annotation, true);
            if (pages.Length > 1)
            {
                GuidedButton(g, "Previous", new RectangleF(1040, 766, 132, 43), delegate { guidedArchiveTextPage--; buttons.Clear(); Invalidate(); }, "Previous page of this report.", guidedArchiveTextPage > 0);
                Typography.Line(g, (guidedArchiveTextPage + 1) + "/" + pages.Length, new RectangleF(1172, 768, 103, 39), 15, MapPaper.MutedInk, TypeRole.Utility, false, StringAlignment.Center);
                GuidedButton(g, "Read on", new RectangleF(1275, 766, 145, 43), delegate { guidedArchiveTextPage++; buttons.Clear(); Invalidate(); }, "Continue reading this report.", guidedArchiveTextPage + 1 < pages.Length);
            }
        }

        private void DrawGuidedArchiveMetric(Graphics g, string name, double before, double after, float x)
        {
            Typography.Label(g, name, new RectangleF(x, 330, 174, 20), 11, MapPaper.MutedInk);
            Typography.Line(g, GuidedAmount(before) + " → " + GuidedAmount(after), new RectangleF(x, 356, 174, 34), 23, MapPaper.Ink, TypeRole.Number, true);
        }

        private static string[] PaginateGuidedReport(Graphics g, string text, float width, float height)
        {
            List<string> pages = new List<string>(); string remaining = text ?? "";
            using (StringFormat format = new StringFormat { FormatFlags = StringFormatFlags.LineLimit })
            {
                while (remaining.Length > 0)
                {
                    int characters, lines;
                    g.MeasureString(remaining, Typography.Font(TypeRole.Body, 20), new SizeF(width, height), format, out characters, out lines);
                    if (characters < 1) characters = Math.Min(remaining.Length, 80);
                    pages.Add(remaining.Substring(0, characters)); remaining = remaining.Substring(characters).TrimStart();
                }
            }
            if (pages.Count == 0) pages.Add("No new developments were recorded.");
            return pages.ToArray();
        }
    }
}

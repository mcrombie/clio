using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private readonly Timer guidedReportTimer = new Timer { Interval = 80 };
        private const double GuidedReportHoldSeconds = 3, GuidedReportFadeSeconds = 2;
        private bool guidedRoutineTurnReport;
        private long guidedReportReadStarted;
        private float guidedReportOpacity = 1;
        private RectangleF guidedAdviserBounds;
        private Bitmap guidedReportLayer;

        private bool GuidedReportIsVisible
        {
            get { return GuidedGame && guidedReport && game.Turn >= 3 && !game.IsOver && !GuidedArcModal &&
                !guidedTravel && !guidedMenu && !guidedSupplies && !guidedPeople; }
        }

        private void StopGuidedReportFade()
        {
            guidedReportTimer.Stop(); guidedReportOpacity = 1;
            if (guidedReportLayer != null) { guidedReportLayer.Dispose(); guidedReportLayer = null; }
        }

        private void PinGuidedReport()
        { guidedRoutineTurnReport = false; StopGuidedReportFade(); }

        private void ScheduleGuidedReportFade()
        {
            StopGuidedReportFade();
            if (!guidedRoutineTurnReport || !GuidedReportIsVisible || guidedDetails) return;
            guidedReportReadStarted = Stopwatch.GetTimestamp(); guidedReportTimer.Start();
        }

        private void TickGuidedReportFade()
        {
            if (!guidedRoutineTurnReport || !GuidedReportIsVisible || guidedDetails)
            { StopGuidedReportFade(); return; }
            long now = Stopwatch.GetTimestamp();
            // Give the player time to read after hovering, dragging or returning
            // to the game. The timer never advances the simulation.
            if (!Visible || !ContainsFocus || dragging || guidedAdviserBounds.Contains(hoverPoint))
            {
                guidedReportReadStarted = now;
                if (guidedReportOpacity < 1) { guidedReportOpacity = 1; Invalidate(); }
                return;
            }
            double elapsed = (now - guidedReportReadStarted) / (double)Stopwatch.Frequency;
            if (elapsed <= GuidedReportHoldSeconds) return;
            float opacity = (float)Math.Max(0, 1 - (elapsed - GuidedReportHoldSeconds) / GuidedReportFadeSeconds);
            if (opacity <= 0)
            {
                guidedReport = false; PinGuidedReport(); StopFirstAdviserVoice();
                buttons.Clear(); Invalidate(); return;
            }
            guidedReportOpacity = opacity; Invalidate();
        }

        private void DrawGuidedAdviserWithFade(Graphics g)
        {
            if (guidedReportOpacity >= 1) { DrawGuidedAdviser(g); return; }
            // Allocate only while fading, reuse the small overlay, and continue
            // registering its ordinary controls so hovering can restore it.
            Rectangle layerBounds = new Rectangle(1128, 90, 460, 786);
            if (guidedReportLayer == null)
                guidedReportLayer = new Bitmap(layerBounds.Width, layerBounds.Height, PixelFormat.Format32bppPArgb);
            using (Graphics layer = Graphics.FromImage(guidedReportLayer))
            {
                layer.Clear(Color.Transparent); layer.SmoothingMode = g.SmoothingMode;
                layer.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                layer.TranslateTransform(-layerBounds.X, -layerBounds.Y);
                DrawGuidedAdviser(layer);
            }
            using (ImageAttributes opacity = new ImageAttributes())
            {
                ColorMatrix matrix = new ColorMatrix(); matrix.Matrix33 = guidedReportOpacity;
                opacity.SetColorMatrix(matrix);
                g.DrawImage(guidedReportLayer, layerBounds, 0, 0, layerBounds.Width, layerBounds.Height, GraphicsUnit.Pixel, opacity);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    internal sealed partial class MapRenderer
    {
        private readonly List<Tuple<RectangleF, GuidedOpportunity>> guidedOpportunityTargets = new List<Tuple<RectangleF, GuidedOpportunity>>();
        public IEnumerable<Tuple<RectangleF, GuidedOpportunity>> GuidedOpportunityTargets { get { return guidedOpportunityTargets; } }
        public GuidedOpportunity PickGuidedOpportunity(PointF point)
        {
            for (int i = guidedOpportunityTargets.Count - 1; i >= 0; i--)
                if (guidedOpportunityTargets[i].Item1.Contains(point)) return guidedOpportunityTargets[i].Item2;
            return null;
        }

        public void FitGuidedOpportunity(Game game, int cellId, RectangleF freeArea)
        {
            if (cellId < 0 || cellId >= game.World.Cells.Length) return;
            Vec3[] locations = { game.World.Cells[game.Player.CellId].Center, game.World.Cells[cellId].Center };
            Vec3 center = (locations[0] + locations[1]).Normalized();
            Longitude = Math.Atan2(center.X, center.Z); Latitude = Math.Asin(center.Y);
            RectangleF target = RectangleF.Inflate(freeArea, -90, -110);
            for (int iteration = 0; iteration < 12; iteration++)
            {
                PrepareGuidedTravelProjection();
                PointF[] points = locations.Select(Project).ToArray();
                float left = points.Min(p => p.X), rightmost = points.Max(p => p.X);
                float top = points.Min(p => p.Y), bottom = points.Max(p => p.Y);
                double fit = Math.Min(target.Width / Math.Max(1, rightmost - left), target.Height / Math.Max(1, bottom - top));
                if (fit < 1) { Zoom = Math.Max(.82, Zoom * fit * .92); continue; }
                float dx = target.X + target.Width / 2 - (left + rightmost) / 2;
                float dy = target.Y + target.Height / 2 - (top + bottom) / 2;
                if (Math.Abs(dx) < 2 && Math.Abs(dy) < 2) break;
                Longitude -= dx / (radius * Math.Max(.2, Math.Cos(Latitude)));
                Latitude = Math.Max(-1.45, Math.Min(1.45, Latitude + dy / (radius * RegionalVerticalScale)));
            }
            PrepareGuidedTravelProjection(); InvalidateTerrain();
        }

        public bool GuidedOpportunityScreenPoint(Game game, int cellId, RectangleF freeArea, out PointF point)
        {
            PrepareGuidedTravelProjection();
            Vec3 position = game.World.Cells[cellId].Center;
            PointF ground = Project(position);
            point = new PointF(ground.X, ground.Y - 43);
            if (game.Bands.Any(b => b.Population > 0 && b.CellId == cellId)) point.X += 65;
            return Vec3.Dot(position, forward) > .04 && RectangleF.Inflate(freeArea, -48, -55).Contains(point);
        }

        public void DrawGuidedOpportunityPointer(Graphics g, Game game, GuidedOpportunity opportunity,
            PointF source, RectangleF freeArea, bool previewRoute)
        {
            PointF destination;
            bool onScreen = GuidedOpportunityScreenPoint(game, opportunity.CellId, freeArea, out destination);
            if (previewRoute)
            {
                GraphicsState routeState = g.Save(); g.SetClip(freeArea);
                // Existing travel preview only traces remembered land and a
                // dashed rumor segment. It reveals no hidden occupants/resources.
                DrawGuidedTravelPath(g, game, opportunity.CellId);
                g.Restore(routeState);
            }
            PointF target = destination;
            if (!onScreen)
            {
                PointF middle = new PointF(freeArea.X + freeArea.Width / 2, freeArea.Y + freeArea.Height / 2);
                float dx = destination.X - middle.X, dy = destination.Y - middle.Y;
                if (Math.Abs(dx) + Math.Abs(dy) < 1) dx = 1;
                float factor = Math.Min((freeArea.Width / 2 - 32) / Math.Max(1, Math.Abs(dx)),
                    (freeArea.Height / 2 - 40) / Math.Max(1, Math.Abs(dy)));
                target = new PointF(middle.X + dx * factor, middle.Y + dy * factor);
            }
            Color ink = MapPaper.Russet;
            using (Pen casing = new Pen(Color.FromArgb(205, MapPaper.Paper), 5.3f))
            using (Pen line = new Pen(Color.FromArgb(215, ink), 1.6f) { DashPattern = new[] { 5f, 4f } })
            using (Pen ring = new Pen(ink, 1.8f))
            using (Brush paper = new SolidBrush(Color.FromArgb(223, MapPaper.Paper)))
            {
                PointF end = new PointF(target.X + (source.X >= target.X ? 32 : -32), target.Y);
                PointF curveA = new PointF(source.X - 60, source.Y + 8);
                PointF curveB = new PointF(end.X + 85, end.Y - 22);
                g.DrawBezier(casing, source, curveA, curveB, end); g.DrawBezier(line, source, curveA, curveB, end);
                if (onScreen)
                {
                    g.DrawEllipse(casing, target.X - 30, target.Y - 30, 60, 60);
                    g.DrawEllipse(ring, target.X - 30, target.Y - 30, 60, 60);
                    g.DrawArc(ring, target.X - 35, target.Y - 35, 70, 70, 15, 110);
                }
                else
                {
                    g.FillEllipse(paper, target.X - 22, target.Y - 22, 44, 44);
                    g.DrawEllipse(ring, target.X - 22, target.Y - 22, 44, 44);
                    float dx = destination.X - target.X, dy = destination.Y - target.Y;
                    float length = (float)Math.Sqrt(dx * dx + dy * dy); if (length < 1) { dx = 1; dy = 0; length = 1; }
                    dx /= length; dy /= length;
                    PointF tip = new PointF(target.X + dx * 14, target.Y + dy * 14);
                    g.DrawLine(ring, target.X - dx * 12, target.Y - dy * 12, tip.X, tip.Y);
                    g.DrawLines(ring, new[] { new PointF(tip.X - dx * 10 - dy * 7, tip.Y - dy * 10 + dx * 7), tip,
                        new PointF(tip.X - dx * 10 + dy * 7, tip.Y - dy * 10 - dx * 7) });
                }
                float x = Math.Max(freeArea.Left + 4, Math.Min(freeArea.Right - 304, target.X - 150));
                float y = target.Y + 42;
                if (y + 59 > freeArea.Bottom) y = target.Y - 105;
                RectangleF label = new RectangleF(x, Math.Max(freeArea.Top, y), 300, 59);
                g.FillRectangle(paper, label);
                Typography.Line(g, opportunity.Title, new RectangleF(label.X + 8, label.Y + 5, 284, 25), 18, ink, TypeRole.Heading, true);
                Typography.Line(g, "Turns " + opportunity.StartTurn + "\u2013" + opportunity.EndTurn +
                    (onScreen ? (opportunity.IsRumor ? "  /  Local report" : "  /  Confirmed") : "  /  Off map"),
                    new RectangleF(label.X + 8, label.Y + 32, 284, 21), 15, MapPaper.MutedInk, TypeRole.Annotation, true);
            }
        }

        private void DrawGuidedOpportunities(Graphics g, Game game)
        {
            guidedOpportunityTargets.Clear();
            if (!GuidedPresentation || IntroPresentation || !game.GuidedLandscapeEnabled) return;
            // Only the bounded, reported list is drawn. A rumor marks a reported
            // destination; it does not expose the area's hidden terrain or units.
            foreach (GuidedOpportunity opportunity in game.GuidedOpportunities.Take(4))
            {
                Vec3 position = game.World.Cells[opportunity.CellId].Center;
                if (Vec3.Dot(position, forward) < .04) continue;
                PointF ground = Project(position);
                RectangleF badge = new RectangleF(ground.X - 22, ground.Y - 65, 44, 44);
                if (!RectangleF.Inflate(Bounds, -32, -36).Contains(new PointF(badge.X + 22, badge.Y + 22))) continue;
                // Keep the resource mark to the side of the arriving band.
                if (game.Bands.Any(b => b.Population > 0 && b.CellId == opportunity.CellId)) badge.Offset(65, 0);
                Color ink = opportunity.IsRumor ? MapPaper.MutedInk : MapPaper.Russet;
                using (Brush paper = new SolidBrush(Color.FromArgb(235, MapPaper.Paper)))
                using (Pen outline = new Pen(ink, 1.1f))
                {
                    outline.DashStyle = opportunity.IsRumor ? DashStyle.Dash : DashStyle.Solid;
                    g.FillEllipse(paper, badge); g.DrawEllipse(outline, badge);
                    g.DrawLine(outline, badge.X + 22, badge.Bottom, ground.X, ground.Y);
                    g.DrawEllipse(outline, ground.X - 13, ground.Y - 4, 26, 8);
                }
                Art.Icon(g, "leaf", badge.X + 10, badge.Y + 10, 24, ink);
                RectangleF caption = new RectangleF(badge.X - 8, badge.Y - 22, 60, 20);
                using (Brush paper = new SolidBrush(Color.FromArgb(224, MapPaper.Paper))) g.FillRectangle(paper, caption);
                Typography.Line(g, opportunity.StartTurn + "–" + opportunity.EndTurn, caption, 13, ink, TypeRole.Number, false, StringAlignment.Center);
                guidedOpportunityTargets.Add(Tuple.Create(RectangleF.Union(badge, caption), opportunity));
            }
        }
    }
}

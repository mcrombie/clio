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
        private sealed class KnownRegionLabel
        {
            internal string Name;
            internal RectangleF Bounds;
            internal float Size;
        }

        private void DrawKnownRegionNames(Graphics g, Game game)
        {
            foreach (KnownRegionLabel label in LayoutKnownRegionNames(g, game))
            {
                // A fine paper halo keeps the manuscript legible over terrain
                // without turning the region name into another interface card.
                foreach (PointF offset in new[] { new PointF(-2, 0), new PointF(2, 0), new PointF(0, -2), new PointF(0, 2),
                    new PointF(-1.5f, -1.5f), new PointF(1.5f, -1.5f), new PointF(-1.5f, 1.5f), new PointF(1.5f, 1.5f) })
                {
                    RectangleF halo = label.Bounds; halo.Offset(offset);
                    Typography.Line(g, label.Name, halo, label.Size, Color.FromArgb(235, MapPaper.Paper), TypeRole.Annotation, false, StringAlignment.Center);
                }
                Typography.Line(g, label.Name, label.Bounds, label.Size, MapPaper.Ink, TypeRole.Annotation, false, StringAlignment.Center);
            }
        }

        private List<KnownRegionLabel> LayoutKnownRegionNames(Graphics g, Game game)
        {
            List<KnownRegionLabel> labels = new List<KnownRegionLabel>();
            if (!game.GuidedLandscapeEnabled || IntroPresentation || IsNavigating) return labels;
            RectangleF free = RectangleF.FromLTRB(Bounds.Left + 22, Math.Max(106, Bounds.Top + 28),
                Bounds.Right - 22, Math.Min(846, Bounds.Bottom - 28));
            if (free.Width <= 0 || free.Height <= 0) return labels;
            List<RectangleF> occupied = new List<RectangleF>();
            foreach (Tuple<RectangleF, int> target in animalTargets.Concat(bandTargets).Concat(unitStackTargets))
                occupied.Add(RectangleF.Inflate(target.Item1, 10, 10));
            foreach (RectangleF label in unitLabelBounds) occupied.Add(RectangleF.Inflate(label, 10, 10));
            foreach (Tuple<RectangleF, GuidedOpportunity> target in guidedOpportunityTargets)
                occupied.Add(RectangleF.Inflate(target.Item1, 10, 10));
            // The guided report/adviser column and the action bars have fixed
            // manuscript coordinates, even when a wider window adds more land.
            occupied.Add(new RectangleF(1194, 90, 406, 765));

            // Explored is deliberately checked directly: turning off the terrain
            // fog must never supply names for places the people have not seen.
            var regions = Visible.Where(p => p.Cell.IsLand && p.Cell.Terrain != Terrain.Ice &&
                game.Explored.Contains(p.Cell.Id) && p.Depth > .2 && p.Radius > 12 && Bounds.Contains(p.Center))
                .GroupBy(p => p.Cell.RegionId).OrderByDescending(group => group.Count()).ThenBy(group => group.Key);
            foreach (var region in regions)
            {
                string name = game.GuidedRegionDisplayName(region.Key);
                if (String.IsNullOrWhiteSpace(name) || name == "Uncharted region" || name == "Region of Uncharted place") continue;
                float size = (float)(15 + Math.Min(3, Math.Max(0, (Zoom - 3) / 5)));
                float width;
                using (StringFormat format = new StringFormat { FormatFlags = StringFormatFlags.NoWrap })
                {
                    width = g.MeasureString(name, Typography.Font(TypeRole.Annotation, size), new SizeF(10000, 10000), format).Width + 12;
                    while (width > 250 && size > 14)
                    {
                        size = Math.Max(14, size - .5f);
                        width = g.MeasureString(name, Typography.Font(TypeRole.Annotation, size), new SizeF(10000, 10000), format).Width + 12;
                    }
                }
                width = Math.Min(250, width);
                float height = size + 10;
                PointF center = new PointF(region.Average(p => p.Center.X), region.Average(p => p.Center.Y));
                List<PointF> anchors = new List<PointF> { center };
                using (GraphicsPath observed = new GraphicsPath(FillMode.Winding))
                {
                    foreach (ProjectedCell cell in region)
                    {
                        observed.AddPolygon(cell.Polygon);
                        float step = Math.Min(60, cell.Radius * .55f);
                        anchors.Add(cell.Center);
                        anchors.Add(new PointF(cell.Center.X, cell.Center.Y - step));
                        anchors.Add(new PointF(cell.Center.X, cell.Center.Y + step));
                        anchors.Add(new PointF(cell.Center.X - step, cell.Center.Y));
                        anchors.Add(new PointF(cell.Center.X + step, cell.Center.Y));
                    }
                    using (Region knownRegion = new Region(observed))
                    foreach (PointF anchor in anchors.OrderBy(p => (p.X - center.X) * (p.X - center.X) + (p.Y - center.Y) * (p.Y - center.Y)))
                    {
                        RectangleF box = new RectangleF(anchor.X - width / 2, anchor.Y - height / 2, width, height);
                        if (!free.Contains(box) || occupied.Any(r => r.IntersectsWith(box))) continue;
                        // Keep even the halo within observed ground belonging to
                        // this region; a name must not imply an extent into fog.
                        using (Region outside = new Region(RectangleF.Inflate(box, 2, 2)))
                        { outside.Exclude(knownRegion); if (!outside.IsEmpty(g)) continue; }
                        labels.Add(new KnownRegionLabel { Name = name, Bounds = box, Size = size });
                        occupied.Add(RectangleF.Inflate(box, 28, 22));
                        break;
                    }
                }
            }
            return labels;
        }
    }
}

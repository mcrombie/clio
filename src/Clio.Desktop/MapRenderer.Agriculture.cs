using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    internal sealed partial class MapRenderer
    {
        private readonly List<Tuple<RectangleF, int>> agricultureTargets = new List<Tuple<RectangleF, int>>();
        public int PickAgriculture(PointF point)
        {
            if (!Bounds.Contains(point)) return -1;
            for (int i = agricultureTargets.Count - 1; i >= 0; i--)
                if (agricultureTargets[i].Item1.Contains(point)) return agricultureTargets[i].Item2;
            return -1;
        }

        private void DrawAgriculture(Graphics g, Game game)
        {
            agricultureTargets.Clear();
            if (!GuidedPresentation || IntroPresentation || !game.GuidedAgricultureEnabled) return;
            foreach (AgricultureSiteInfo site in game.GuidedAgricultureSites)
            {
                ProjectedCell cell;
                if (!game.Explored.Contains(site.CellId) || !projected.TryGetValue(site.CellId, out cell)) continue;
                RectangleF marker = RectangleF.Empty;
                PointF[] offsets = { new PointF(61, 42), new PointF(-139, 42), new PointF(61, -78), new PointF(-139, -78) };
                foreach (PointF offset in offsets)
                {
                    RectangleF trial = new RectangleF(cell.Center.X + offset.X, cell.Center.Y + offset.Y, 78, 33);
                    if (!Bounds.Contains(trial) || bandTargets.Any(t => t.Item1.IntersectsWith(trial)) ||
                        animalTargets.Any(t => t.Item1.IntersectsWith(trial)) || unitLabelBounds.Any(b => b.IntersectsWith(trial)) ||
                        agricultureTargets.Any(t => t.Item1.IntersectsWith(trial))) continue;
                    marker = trial; break;
                }
                if (marker.IsEmpty) continue; // The ledger remains available in crowded areas.
                using (Pen rule = new Pen(Color.FromArgb(100, MapPaper.Russet), .8f))
                    g.DrawLine(rule, cell.Center.X, cell.Center.Y + 10, marker.X + 12, marker.Y + 15);
                MapPaper.Surface(g, marker, false);
                Color ink = site.FoodStored > 0 ? MapPaper.Green : MapPaper.Russet;
                // Small furrows and shoots, drawn in ink rather than another unit badge.
                using (Pen pen = new Pen(ink, 1.1f))
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float x = marker.X + 8 + i * 6;
                        g.DrawLine(pen, x, marker.Y + 23, x + 6, marker.Y + 18);
                        g.DrawLine(pen, x + 2, marker.Y + 18, x + 2, marker.Y + 9);
                        g.DrawLine(pen, x + 2, marker.Y + 14, x - 1, marker.Y + 11);
                    }
                }
                string caption = site.FoodStored > 0 ? "Ready" : site.Growing ? "T" + site.ReadyTurn : site.Running ? "Rest" : "Idle";
                Typography.Line(g, caption, new RectangleF(marker.X + 31, marker.Y + 5, 44, 23), 14, ink, TypeRole.Body, true);
                agricultureTargets.Add(Tuple.Create(marker, site.Id));
            }
        }
    }
}

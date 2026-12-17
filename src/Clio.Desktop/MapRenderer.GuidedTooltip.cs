using System;
using System.Drawing;
using Clio.Simulation;

namespace Clio.Desktop
{
    internal sealed partial class MapRenderer
    {
        // Match the same observed edges used by DrawGuidedRegionBoundary. This
        // runs once after hover settles and never reads an unseen neighbor's region.
        internal int GuidedTooltipBoundary(Game game, PointF point)
        {
            int currentRegion = game.World.Cells[game.Player.CellId].RegionId;
            foreach (ProjectedCell cell in Visible)
            {
                if (!game.Explored.Contains(cell.Cell.Id) || !cell.Cell.IsLand ||
                    cell.Cell.RegionId != currentRegion || cell.Depth < .08) continue;
                for (int edge = 0; edge < cell.Polygon.Length; edge++)
                {
                    int next = (edge + 1) % cell.Polygon.Length;
                    PointF a = cell.Polygon[edge], b = cell.Polygon[next];
                    float dx = b.X - a.X, dy = b.Y - a.Y;
                    float length = dx * dx + dy * dy;
                    float t = length == 0 ? 0 : Math.Max(0, Math.Min(1, ((point.X - a.X) * dx + (point.Y - a.Y) * dy) / length));
                    float px = point.X - a.X - t * dx, py = point.Y - a.Y - t * dy;
                    if (px * px + py * py > 49) continue;
                    int other = SharedCell(cell.Cell.Corners[edge], cell.Cell.Corners[next], cell.Cell.Id);
                    bool remembered = other >= 0 && game.Explored.Contains(other);
                    if (remembered && game.World.Cells[other].IsLand && game.World.Cells[other].RegionId == currentRegion) continue;
                    return remembered ? 1 : 2;
                }
            }
            return 0;
        }
    }
}

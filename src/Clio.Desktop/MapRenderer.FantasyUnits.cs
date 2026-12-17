using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    internal sealed partial class MapRenderer
    {
        private sealed class FantasyClusterLayout
        {
            internal int Displayed;
            internal float AnimalY, BadgeY;
        }
        private readonly Dictionary<int, FantasyClusterLayout> fantasyClusters = new Dictionary<int, FantasyClusterLayout>();

        // Input is the already observed, living bands in this visible hex.
        // Keep the roster compact, but a different people must have its own
        // counter instead of inheriting the representative human's standard.
        private bool TryAddFantasyCluster(Game game, ProjectedCell cell, List<Band> people, bool hasAnimals,
            List<UnitMark> marks, HashSet<int> live, long now)
        {
            if (!game.FantasyPeoplesEnabled || people.Count < 2 || !people.Any(b => game.PeopleOf(b) != FantasyPeople.Human)) return false;
            Band first = people.FirstOrDefault(b => b.Id == CommandedBandId) ?? people.FirstOrDefault(b => b.Id == SelectedBandId) ??
                people.FirstOrDefault(b => game.CanControlBand(b.Id)) ?? people[0];
            List<Band> representatives = new List<Band> { first };
            foreach (IGrouping<FantasyPeople, Band> group in people.GroupBy(b => game.PeopleOf(b)).OrderBy(partition => partition.Key))
            {
                if (group.Key == game.PeopleOf(first)) continue;
                representatives.Add(group.FirstOrDefault(b => b.Id == SelectedBandId) ?? group.First());
            }
            if (GuidedPresentation && game.GuidedCloseContactEnabled)
            {
                Band other = people.FirstOrDefault(b => game.TribeOf(b.Id) != game.TribeOf(first.Id));
                if (other != null && !representatives.Contains(other)) representatives.Add(other);
            }
            int columns = representatives.Count > 3 ? 2 : representatives.Count;
            int rows = (representatives.Count + columns - 1) / columns;
            bool detailed = representatives.Count == 2 && Zoom >= 1.7 && cell.Radius >= 90;
            float stepX = detailed ? 144 : 80, stepY = detailed ? 96 : 63;
            float baseY = hasAnimals ? -9 : 8;
            float lastY = baseY + (rows - 1) * stepY / 2;
            bool drawsAnimal = hasAnimals && cell.Radius >= 37;
            fantasyClusters[cell.Cell.Id] = new FantasyClusterLayout {
                Displayed = representatives.Count + (drawsAnimal ? 1 : 0),
                AnimalY = lastY + 32,
                BadgeY = cell.Center.Y + lastY + (drawsAnimal ? 55 : 15)
            };
            for (int i = 0; i < representatives.Count; i++)
            {
                int row = i / columns, inRow = Math.Min(columns, representatives.Count - row * columns);
                PointF offset = new PointF((i % columns - (inRow - 1) * .5f) * stepX,
                    baseY + (row - (rows - 1) * .5f) * stepY);
                bool moving;
                PointF position = UnitPosition(game, representatives[i].Id, cell.Cell.Id, offset, bandMotion, now, out moving);
                live.Add(representatives[i].Id);
                marks.Add(new UnitMark { Band = representatives[i], Cell = cell, Position = position,
                    Detailed = detailed, Moving = moving, CompactPolity = true, CompactPeople = true });
            }
            return true;
        }

        private float FantasyClusterAnimalY(int cellId, float ordinary)
        {
            FantasyClusterLayout layout;
            return fantasyClusters.TryGetValue(cellId, out layout) ? layout.AnimalY : ordinary;
        }

        // Called by the ordinary roster badge after it calculates its bounds.
        // The badge still opens the complete stack; only its placement changes.
        private bool AdjustFantasyStackBadge(ProjectedCell cell, int groups, ref RectangleF badge, ref string label)
        {
            FantasyClusterLayout layout;
            if (!fantasyClusters.TryGetValue(cell.Cell.Id, out layout)) return true;
            if (groups <= layout.Displayed) return false;
            badge.X = cell.Center.X - badge.Width / 2;
            badge.Y = layout.BadgeY;
            if (cell.Radius < 70) label = "+" + (groups - layout.Displayed);
            return true;
        }

        private void DrawFantasyBandLabel(Graphics g, UnitMark mark, FantasyPeople people, Color color, bool commanded)
        {
            bool compact = mark.CompactPeople || Zoom <= 2.6;
            string species = UnitArt.PeopleLabel(people);
            string name = people == FantasyPeople.Human ? mark.Band.Name : species;
            if (!compact && people != FantasyPeople.Human)
                name = mark.Band.Name.IndexOf(species, StringComparison.OrdinalIgnoreCase) >= 0 ? mark.Band.Name : species + " - " + mark.Band.Name;
            float width = compact ? 76 : 192, height = compact ? 19 : 24;
            RectangleF label = new RectangleF(mark.Position.X - width / 2,
                mark.Position.Y - (mark.Detailed ? 82 : 49), width, height);
            // Sparse species names remain readable when neighboring discovered
            // units approach; labels never create targets for an unobserved band.
            if (!commanded)
                for (int attempt = 0; attempt < 5 && unitLabelBounds.Any(b => b.IntersectsWith(label)); attempt++)
                    label.Y -= height + 2;
            unitLabelBounds.Add(label);
            using (Brush paper = new SolidBrush(Color.FromArgb(242, UnitArt.MapPaper))) g.FillRectangle(paper, label);
            using (Pen rule = new Pen(Color.FromArgb(145, color), .8f))
                g.DrawLine(rule, label.X + 6, label.Bottom - 1, label.Right - 6, label.Bottom - 1);
            Typography.Line(g, name, new RectangleF(label.X + 3, label.Y, label.Width - 6, label.Height),
                compact ? 12 : 15, color, TypeRole.Heading, true, StringAlignment.Center);
            AddTarget(bandTargets, label, mark.Band.Id);
        }
    }
}

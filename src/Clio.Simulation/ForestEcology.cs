using System;

namespace Clio.Simulation
{
    /// <summary>Stable woodland abundance shared by map symbols and wood gathering.</summary>
    public static class ForestEcology
    {
        public static double Density(World world, Cell cell)
        { return world == null ? 0 : Density(world.Seed, cell); }

        public static double Density(int seed, Cell cell)
        {
            if (cell == null || cell.Terrain != Terrain.Forest) return 0;
            // Sample the sphere in all three dimensions: no seam at the date
            // line and no mirrored north/south forests. Only immutable ecology
            // enters this value; previews never consume simulation randomness.
            Vec3 location = cell.Center * 6.4 + new Vec3(17.3, 29.7, 11.1);
            double patch = Noise(location, seed) * .74 + Noise(location * 2.13, unchecked(seed + 4099)) * .26;
            double abundance = Clamp(.5 + (patch - .5) * 2.75 + (cell.Moisture - .62) * .65 - Math.Max(0, .38 - cell.Temperature) * .55);
            return Math.Min(.95, .15 + .80 * abundance * abundance * (3 - 2 * abundance));
        }

        public static string Label(double density)
        { return density < .32 ? "Sparse woodland" : density < .52 ? "Open woodland" : density < .73 ? "Forest" : "Dense forest"; }

        public static string Description(double density)
        {
            return density < .32 ? "Scattered trees leave broad clearings. Wood is harder to collect here." :
                density < .52 ? "Loose stands of trees offer a modest supply of wood." :
                density < .73 ? "Well-grown woodland offers a good supply of wood." :
                "Closely spaced trees offer abundant wood for gathering.";
        }

        public static double WoodYieldScale(double density)
        { return .50 + Clamp((density - .15) / .80) * 1.25; }

        private static double Clamp(double value) { return Math.Max(0, Math.Min(1, value)); }
        private static double Mix(double first, double second, double amount) { return first + (second - first) * amount; }
        private static double Smooth(double value) { return value * value * (3 - 2 * value); }
        private static double Noise(Vec3 point, int seed)
        {
            int x = (int)Math.Floor(point.X), y = (int)Math.Floor(point.Y), z = (int)Math.Floor(point.Z);
            double u = Smooth(point.X - x), v = Smooth(point.Y - y), w = Smooth(point.Z - z);
            return Mix(Mix(Mix(Hash(x, y, z, seed), Hash(x + 1, y, z, seed), u),
                Mix(Hash(x, y + 1, z, seed), Hash(x + 1, y + 1, z, seed), u), v),
                Mix(Mix(Hash(x, y, z + 1, seed), Hash(x + 1, y, z + 1, seed), u),
                Mix(Hash(x, y + 1, z + 1, seed), Hash(x + 1, y + 1, z + 1, seed), u), v), w);
        }
        private static double Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint value = (uint)seed ^ (uint)x * 374761393u ^ (uint)y * 668265263u ^ (uint)z * 2246822519u;
                value = (value ^ (value >> 13)) * 1274126177u;
                return (value ^ (value >> 16)) / (double)uint.MaxValue;
            }
        }
    }

    public sealed partial class Game
    {
        public bool ForestDensityEnabled { get; private set; }

        // An explicit replay command keeps the yields of older stories intact.
        public string EnableForestDensity()
        {
            if (ForestDensityEnabled) return "Woodland abundance already shapes this story.";
            ForestDensityEnabled = true;
            return "Woodland ranges from scattered trees to dense forest. More trees provide more wood when gathering.";
        }
    }
}

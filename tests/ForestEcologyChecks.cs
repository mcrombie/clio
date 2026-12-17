using System;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    internal static class ForestEcologyChecks
    {
        private static int checks;
        public static int Run()
        {
            checks = 0;
            Game game = new Game(new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                Rules = SimulationRules.MobileUnits, SaltEnabled = true, TribesEnabled = true, GuidedOpening = true });
            Cell[] forest = game.World.Cells.Where(c => c.Terrain == Terrain.Forest).ToArray();
            double[] density = forest.Select(c => ForestEcology.Density(game.World, c)).ToArray();
            Check(forest.Length > 20 && density.All(d => d >= .15 && d <= .95), "Every forest has bounded abundance.");
            Check(density.Min() < .25 && density.Max() > .85, "One ordinary world contains sparse woodland and dense forest.");
            Check(game.World.Cells.Where(c => c.Terrain != Terrain.Forest).All(c => ForestEcology.Density(game.World, c) == 0), "Other terrain is not labeled as forest.");
            World replayWorld = World.Generate(713, 4);
            Check(forest.All(c => ForestEcology.Density(game.World, c) == ForestEcology.Density(replayWorld, replayWorld.Cells[c.Id])), "Regeneration reproduces the density without a saved per-cell field.");
            Check(forest.Any(c => Math.Abs(ForestEcology.Density(714, c) - ForestEcology.Density(713, c)) > .1), "The world seed changes woodland patches.");
            Cell specimen = new Cell { Terrain = Terrain.Forest, Center = new Vec3(.37, .43, .82).Normalized(), Moisture = .55, Temperature = .6 };
            double first = ForestEcology.Density(game.World, specimen);
            specimen.Center = (specimen.Center + new Vec3(.00001, 0, 0)).Normalized();
            Check(Math.Abs(ForestEcology.Density(game.World, specimen) - first) < .001, "Density varies smoothly over nearby locations.");
            double drier = ForestEcology.Density(game.World, specimen); specimen.Moisture = .9;
            Check(ForestEcology.Density(game.World, specimen) >= drier, "More moisture cannot reduce abundance at the same location.");

            Cell sparse = forest.OrderBy(c => ForestEcology.Density(game.World, c)).First();
            Cell dense = forest.OrderByDescending(c => ForestEcology.Density(game.World, c)).First();
            Check(!game.ForestDensityEnabled && WoodEconomy.GatherYield(game, game.Player, sparse.Id) == 18 &&
                WoodEconomy.GatherYield(game, game.Player, dense.Id) == 18, "Older stories retain their flat forest wood yield.");
            double startingWood = game.Player.Wood; int influence = game.Influence;
            game.EnableForestDensity(); game.EnableForestDensity();
            Check(game.ForestDensityEnabled && startingWood == game.Player.Wood && influence == game.Influence, "Enabling is idempotent and does not spend or grant resources.");
            double sparseYield = WoodEconomy.GatherYield(game, game.Player, sparse.Id), denseYield = WoodEconomy.GatherYield(game, game.Player, dense.Id);
            Check(denseYield >= sparseYield * 2.5, "The visually densest forest supplies substantially more wood.");
            Cell grass = game.World.Cells.First(c => c.Terrain == Terrain.Grassland);
            Check(WoodEconomy.GatherYield(game, game.Player, grass.Id) == 6, "The density upgrade preserves nonforest gathering.");
            double previous = 0;
            foreach (Cell cell in forest.OrderBy(c => ForestEcology.Density(game.World, c)))
            {
                double wood = WoodEconomy.GatherYield(game, game.Player, cell.Id);
                Check(wood >= previous, "Denser forest never yields less wood for an equal population."); previous = wood;
            }
            int region = game.World.Cells[game.Player.CellId].RegionId;
            Cell[] regionCells = game.World.Cells.Where(c => c.RegionId == region && c.IsLand && c.Terrain != Terrain.Ice).ToArray();
            double expected = Math.Round(regionCells.Average(c => WoodEconomy.GatherYield(game, game.Player, c.Id)), 1);
            Check(game.GuidedGatherForecast().Wood == expected, "Guided regional gathering includes the density of every woodland cell.");
            uint ecology = RandomState(game, "ecologyRandom"), actions = RandomState(game, "actionRandom");
            int logs = game.Chronicle.Count;
            foreach (Cell cell in forest) { ForestEcology.Description(ForestEcology.Density(game.World, cell)); WoodEconomy.GatherYield(game, game.Player, cell.Id); }
            game.GuidedGatherForecast();
            Check(ecology == RandomState(game, "ecologyRandom") && actions == RandomState(game, "actionRandom") &&
                logs == game.Chronicle.Count && startingWood == game.Player.Wood, "Rendering and gathering previews leave story state and randomness intact.");
            game.Depletion[sparse.Id] = .9;
            Check(ForestEcology.Density(game.World, sparse) == density[Array.IndexOf(forest, sparse)], "Seasonal gathering depletion does not redraw mature trees.");
            Check(ForestEcology.Label(.2) == "Sparse woodland" && ForestEcology.Label(.9) == "Dense forest", "Visible labels communicate both extremes.");
            return checks;
        }
        private static uint RandomState(Game game, string name)
        { return (uint)typeof(Game).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game); }
        private static void Check(bool condition, string message)
        { checks++; if (!condition) throw new Exception("Forest ecology: " + message); }
    }
}

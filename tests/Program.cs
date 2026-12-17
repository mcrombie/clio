using System;
using System.Diagnostics;

namespace Clio.Tests
{
    internal static class Program
    {
        private static int assertions, failures;

        private static int Main(string[] args)
        {
            Stopwatch timer = Stopwatch.StartNew();
            bool guidedOnly = args.Length == 1 && args[0] == "--guided";
            bool journeysOnly = args.Length == 1 && args[0] == "--journeys";
            bool agricultureOnly = args.Length == 1 && args[0] == "--agriculture";
            bool harvestOnly = args.Length == 1 && args[0] == "--harvest-legacy";
            if (args.Length > 0 && !guidedOnly && !journeysOnly && !agricultureOnly && !harvestOnly) { Console.Error.WriteLine("Usage: Clio.Tests.exe [--guided|--journeys|--agriculture|--harvest-legacy]"); return 2; }
            // Each suite runs in isolation so one failure cannot hide the results of the suites after it.
            if (!guidedOnly && !journeysOnly && !agricultureOnly && !harvestOnly)
            {
                Suite("world", WorldChecks.Run, null);
                Suite("language", LanguageChecks.Run, null);
                Suite("simulation", SimulationChecks.Run, null);
                Suite("autoplay", AutoplayChecks.Run, () => AutoplayChecks.PacingReport);
                Suite("historical cultures", HistoricalCultureChecks.Run, null);
                Suite("Zhol language", ZholLanguageChecks.Run, null);
                Suite("cultural place names", PlaceNameChecks.Run, null);
                Suite("historical time", HistoryTimeChecks.Run, null);
                Suite("domestic effects", DomesticEffectsChecks.Run, null);
                Suite("mobile encounters", UnitEncounterChecks.Run, () => UnitEncounterChecks.PacingReport);
                Suite("salt economy", SaltEconomyChecks.Run, () => SaltEconomyChecks.PacingReport);
                Suite("tribes", TribeChecks.Run, () => TribeChecks.PacingReport);
                Suite("terrain travel", TerrainTravelChecks.Run, () => TerrainTravelChecks.PacingReport);
                Suite("band personalities", BandPersonalityChecks.Run, () => BandPersonalityChecks.PacingReport);
                Suite("gatherings", GatheringChecks.Run, () => GatheringChecks.PacingReport);
                Suite("movement points", MovementPointChecks.Run, () => MovementPointChecks.CoverageReport);
            }
            if (!journeysOnly && !agricultureOnly && !harvestOnly)
            {
                Suite("guided landscape and economy", GuidedLandscapeChecks.Run, () => GuidedLandscapeChecks.PacingReport);
                Suite("guided society", GuidedSocietyChecks.Run, () => GuidedSocietyChecks.PacingReport);
                Suite("guided ideology previews", GuidedIdeologyChecks.Run, null);
                Suite("guided storage", GuidedStorageChecks.Run, null);
                Suite("guided close contact", GuidedContactChecks.Run, null);
                Suite("forest ecology", ForestEcologyChecks.Run, null);
                Suite("fantasy peoples", GuidedFantasyChecks.Run, null);
                Suite("fantasy relationships", FantasyRelationsChecks.Run, null);
                Suite("fantasy story arcs", FantasyStoryChecks.Run, null);
            }
            if (!agricultureOnly && !harvestOnly)
            {
                Suite("guided journeys", GuidedJourneyChecks.Run, null);
                Suite("fantasy promises", FantasyCommitmentChecks.Run, null);
            }
            if (!journeysOnly && !harvestOnly) Suite("guided agriculture", GuidedAgricultureChecks.Run, null);
            if (harvestOnly || !journeysOnly && !agricultureOnly) Suite("guided harvest legacy", GuidedHarvestLegacyChecks.Run, null);
            string elapsed = timer.Elapsed.TotalSeconds.ToString("0.00");
            if (failures == 0) { Console.WriteLine("PASS total: " + assertions + " assertions in " + elapsed + "s"); return 0; }
            Console.WriteLine("FAIL total: " + failures + (failures == 1 ? " suite" : " suites") + " failed; " + assertions + " assertions passed in " + elapsed + "s");
            return 1;
        }

        private static void Suite(string name, Func<int> run, Func<string> report)
        {
            try
            {
                int count = run();
                assertions += count;
                Console.WriteLine("PASS " + name + ": " + count + " assertions");
                if (report != null) Console.WriteLine(report());
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("FAIL " + name + ": " + ex.Message);
                Console.Error.WriteLine(ex);
            }
        }
    }
}

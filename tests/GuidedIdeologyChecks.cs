using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    public static class GuidedIdeologyChecks
    {
        private static int assertions;
        public static int Run()
        {
            assertions = 0;
            string[][] choices = {
                new[] { "leadership", "council", "ancestral", "provider" },
                new[] { "contact", "share", "routes", "exclude" },
                new[] { "second-adviser", "stores", "paths", "peace" },
                new[] { "surplus:1", "smoke", "cure", "share", "fresh" },
                new[] { "households:14", "split", "together" },
                new[] { "hunt:0", "hunt", "leave" }
            };
            int[][] starts = { new[] { 0, 0, 0 }, new[] { 99, -99, 99 }, new[] { -99, 99, -99 } };
            foreach (string[] choicesForEvent in choices)
                foreach (string choice in choicesForEvent.Skip(1))
                    foreach (int[] start in starts)
                    {
                        Game game = AtDecision(choicesForEvent[0]);
                        var raw = (int[])Get(game, "guidedIdeology"); Array.Copy(start, raw, 3);
                        string state = Snapshot(game);
                        GuidedIdeologyPreview preview = null;
                        for (int i = 0; i < 25; i++) preview = game.PreviewGuidedIdeology(choicesForEvent[0], choice);
                        Check(preview != null && preview.Available, "Available choice previews: " + choicesForEvent[0] + "/" + choice);
                        Check(Snapshot(game) == state, "Repeated hovering cannot mutate state or either random stream.");
                        for (int axis = 0; axis < 3; axis++)
                        {
                            Check(preview.Before.ValueAt(axis) == start[axis], "Preview captures the current culture.");
                            Check(preview.After.ValueAt(axis) >= -100 && preview.After.ValueAt(axis) <= 100, "A preview respects axis limits.");
                            Check(preview.Change.ValueAt(axis) == preview.After.ValueAt(axis) - start[axis], "Displayed changes include saturation.");
                        }
                        game.ResolveGuidedDecision(choicesForEvent[0], choice);
                        GuidedIdeologyValues actual = game.GuidedIdeologyState;
                        for (int axis = 0; axis < 3; axis++)
                        {
                            Check(actual.ValueAt(axis) == preview.After.ValueAt(axis), "Choosing exactly matches its displayed cultural result: " + choicesForEvent[0] + "/" + choice);
                            Check(preview.Before.ValueAt(axis) == start[axis], "An old immutable snapshot is not changed by later play.");
                        }
                    }
            Game disabled = AtDecision("leadership"); disabled.Player.Food = 0;
            var blocked = disabled.PreviewGuidedIdeology("leadership", "provider");
            Check(!blocked.Available, "An unaffordable choice is marked unavailable.");
            string before = Snapshot(disabled); disabled.ResolveGuidedDecision("leadership", "provider");
            Check(before == Snapshot(disabled), "An unavailable choice cannot apply a previewed cultural change.");
            var invalid = disabled.PreviewGuidedIdeology("old-event", "provider");
            Check(!invalid.Available && !invalid.ChangesCulture && invalid.Summary == "No cultural shift", "Stale event previews do not invent consequences.");
            var unknown = disabled.PreviewGuidedIdeology("leadership", "unknown");
            Check(!unknown.Available && !unknown.ChangesCulture, "Unknown option previews have no effect.");
            Game adviser = AtDecision("second-adviser");
            Check(adviser.PreviewGuidedIdeology("second-adviser", "stores").Summary == "No cultural shift", "Adviser selection explicitly states that it does not change culture.");
            return assertions;
        }

        private static Game AtDecision(string id)
        {
            Game game = new Game(new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy();
            game.Turn = 5; game.Player.Food = 500; game.Player.Wood = 100; game.Player.Salt = 100;
            typeof(Game).GetMethod("SetGuidedInfluence", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, new object[] { 6 });
            if (id == "leadership") return game;
            Set(game, "guidedLeadership", "council");
            if (id == "contact" || id.StartsWith("surplus:", StringComparison.Ordinal))
            {
                Set(game, "<GuidedContactMade>k__BackingField", true);
                game.Bands[game.GuidedNeighborBandId].CellId = game.Player.CellId;
                game.Bands[game.GuidedNeighborBandId].Food = 0;
            }
            if (id == "contact") return game;
            Set(game, "guidedContactChosen", true);
            if (id == "second-adviser") { game.Turn = 10; return game; }
            Set(game, "guidedSecondAdviser", "stores");
            if (id.StartsWith("surplus:", StringComparison.Ordinal))
            { Set(game, "guidedSurplusFood", 100.0); Set(game, "guidedSurplusSerial", 1); return game; }
            if (id.StartsWith("households:", StringComparison.Ordinal))
            { game.Turn = 14; game.Player.Population = 60; return game; }
            game.Turn = 12;
            game.Beasts.Clear();
            game.Beasts.Add(new Beast { Id = 0, CellId = game.Player.CellId, Kind = BeastKind.Aurochs, Count = 20 });
            return game;
        }

        private static string Snapshot(Game game)
        {
            return game.Turn + "|" + game.Influence + "|" + game.GuidedTrust + "|" + game.GuidedIdeologySummary + "|" +
                game.GuidedRelationshipSummary + "|" + game.GuidedSecondAdviserTitle + "|" + Get(game, "actionRandom") + "|" + Get(game, "ecologyRandom") + "|" +
                String.Join(";", game.Bands.Select(b => b.Id + ":" + b.CellId + ":" + b.Population + ":" + b.Food.ToString("R", CultureInfo.InvariantCulture) + ":" +
                    b.Wood.ToString("R", CultureInfo.InvariantCulture) + ":" + b.Salt.ToString("R", CultureInfo.InvariantCulture))) + "|" +
                String.Join(";", game.Beasts.Select(b => b.Id + ":" + b.CellId + ":" + b.Count));
        }
        private static object Get(Game game, string field) { return typeof(Game).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game); }
        private static void Set(Game game, string field, object value) { typeof(Game).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(game, value); }
        private static void Check(bool condition, string message) { assertions++; if (!condition) throw new InvalidOperationException(message); }
    }
}

using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    internal static class GuidedStorageChecks
    {
        private static int assertions;
        public static int Run()
        {
            assertions = 0;
            UpgradeAndGather(); KnowledgeAndPopulation(); GiftsAndHouseholds(); HuntsAndProduction(); ForecastAndClose();
            return assertions;
        }
        private static Game Create(bool storage)
        {
            Game game = new Game(new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, GuidedOpening = true });
            game.EnableGuidedForagerEconomy(); if (storage) game.EnableGuidedStorage(); return game;
        }
        private static void Check(bool condition, string message)
        { assertions++; if (!condition) throw new Exception("Guided storage: " + message); }
        private static void Near(double actual, double expected, string message)
        { Check(Math.Abs(actual - expected) < .000001, message + " (" + actual + " / " + expected + ")"); }
        private static object Call(Game game, string name, params object[] args)
        { return typeof(Game).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, args); }
        private static void Capped(Game game, Band band, string message)
        {
            GuidedStorageLimit cap = game.GuidedStorageCapacity(band.Id);
            Check(band.Food >= 0 && band.Food <= cap.Food + .000001 && band.Salt >= 0 && band.Salt <= cap.Salt + .000001 &&
                band.Wood >= 0 && band.Wood <= cap.Wood + .000001, message);
        }
        private static void UpgradeAndGather()
        {
            Game game = Create(false);
            Check(!game.GuidedStorageEnabled && Double.IsPositiveInfinity(game.GuidedStorageCapacity(game.Player.Id).Food), "Old guided stories retain unlimited capacity until the command.");
            game.EndTurn(); game.Player.Food = 10000;
            double before = game.Player.Food, yield = game.GuidedGatherForecast().Food;
            game.GuidedGather(); Near(game.Player.Food, before + yield, "Old gathering replay is unchanged");
            int influence = game.Influence; before = game.Player.Food;
            game.EnableGuidedStorage(); Near(game.Player.Food, before, "Enabling preserves loaded excess until a close");
            Check(game.Influence == influence, "Influence is not a material or modified by enabling.");
            game.EnableGuidedStorage(); Near(game.Player.Food, before, "Upgrade is idempotent");
            Near(game.GuidedGatherStorageForecast().Food, 0, "Overfull legacy stores accept no extra food");
            Game fresh = Create(true); GuidedStorageLimit cap = fresh.GuidedStorageCapacity(fresh.Player.Id);
            Near(cap.Food, 400, "Fifty people carry 400 food"); Near(cap.Salt, 50, "Fifty people carry 50 salt"); Near(cap.Wood, 60, "Fifty people carry 60 wood");
            fresh.EndTurn(); fresh.Player.Food = 399; fresh.Player.Salt = 49; fresh.Player.Wood = 59;
            GuidedResourceYield raw = fresh.GuidedGatherForecast(); GuidedStorageGain accepted = fresh.GuidedGatherStorageForecast();
            Near(accepted.Food, Math.Min(raw.Food, 1), "Food forecast exposes usable gain");
            Near(accepted.Salt, Math.Min(raw.Salt, 1), "Salt forecast exposes usable gain");
            Near(accepted.Wood, Math.Min(raw.Wood, 1), "Wood forecast exposes usable gain");
            string report = fresh.GuidedGather(); Capped(fresh, fresh.Player, "Gathering cannot overfill any resource.");
            Check(report.Contains("No storage room") && fresh.LastGuidedStorageLoss.Any, "Gathering reports real supplies left behind.");
            Near((double)typeof(Game).GetField("guidedSurplusFood", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fresh), 0, "Rejected bounty does not create a phantom preservation event");
            GuidedStorageGain invalid = fresh.GuidedStorageForecast(fresh.Player.Id, Double.NaN, -10, Double.PositiveInfinity);
            Check(invalid.Food == 0 && invalid.Salt == 0 && !Double.IsInfinity(invalid.Wood) && !Double.IsNaN(invalid.Wood), "Invalid incoming material cannot poison stored quantities.");
        }
        private static void KnowledgeAndPopulation()
        {
            Game game = Create(true); Band player = game.Player;
            game.Knowledge.Single(k => k.Id == "stores").Known = true;
            GuidedStorageLimit cap = game.GuidedStorageCapacity(player.Id);
            Near(cap.Food, 600, "Food keeping expands actual food capacity"); Near(cap.Salt, 62.5, "Food keeping expands salt capacity"); Near(cap.Wood, 75, "Food keeping expands wood capacity");
            game.Knowledge.Single(k => k.Id == "routes").Known = true;
            cap = game.GuidedStorageCapacity(player.Id);
            Near(cap.Food, 700, "Learned routes add portable food capacity"); Near(cap.Salt, 75, "Learned routes add salt carrying capacity"); Near(cap.Wood, 90, "Learned routes add wood carrying capacity");
            Check(cap.KnowledgeSummary.Contains("Food keeping") && cap.KnowledgeSummary.Contains("Remembered paths"), "Capacity explanation names real knowledge.");
            player.Food = 350; player.Salt = 100; player.Wood = 100; Call(game, "GuidedPreserveFood", 60.0);
            player.Population = 10; Call(game, "NormalizeGuidedStorage", player);
            Capped(game, player, "Population loss immediately contracts the carrying allowance when reconciled."); Near(game.GuidedPreservedFood, 60, "Fresh food is discarded before preserved food");
            player.Population = 2; Call(game, "NormalizeGuidedStorage", player);
            Near(game.GuidedPreservedFood, player.Food, "Protected food never exceeds the remaining total");
            Check(game.LastGuidedStorageLoss.Any, "Population contraction reports discarded material.");
            int logs = game.Chronicle.Count; double food = player.Food;
            for (int i = 0; i < 20; i++) { game.GuidedStorageCapacity(player.Id); game.GuidedGatherStorageForecast(); }
            Check(logs == game.Chronicle.Count && food == player.Food, "Forecasts are read-only.");
        }
        private static void GiftsAndHouseholds()
        {
            Game game = Create(true); Band other = game.Bands[game.GuidedNeighborBandId];
            other.Food = game.GuidedStorageCapacity(other.Id).Food - 5; double donorBefore = game.Player.Food;
            double accepted = (double)Call(game, "TransferGuidedFood", game.Player, other, 20.0);
            Near(accepted, 5, "A gift transfers only receiver capacity"); Near(game.Player.Food, donorBefore - 5, "Unaccepted gift stays with donor"); Capped(game, other, "Gift never overfills recipient.");
            donorBefore = game.Player.Food; accepted = (double)Call(game, "TransferGuidedFood", game.Player, other, 20.0);
            Near(accepted, 0, "Full recipient accepts no gift"); Near(game.Player.Food, donorBefore, "Rejected gift is not destroyed");
            string relation = game.GuidedRelationshipSummary;
            string refusal = (string)Call(game, "GuidedResolveNeighborChoice", "gift", false);
            Check(refusal.Contains("no room") && relation == game.GuidedRelationshipSummary, "Zero-capacity gifts grant no goodwill or remembered aid.");
            game.Knowledge.Single(k => k.Id == "stores").Known = true;
            game.Player.Population = 80; game.Player.Food = 700; game.Player.Salt = 70; game.Player.Wood = 90;
            double totalFood = game.Bands.Sum(b => b.Food), totalSalt = game.Bands.Sum(b => b.Salt), totalWood = game.Bands.Sum(b => b.Wood);
            Call(game, "GuidedCreateHousehold"); Band daughter = game.Bands.Last();
            Capped(game, game.Player, "Parent remains inside its smaller allowance."); Capped(game, daughter, "Daughter receives its own bounded supplies.");
            Near(game.Bands.Sum(b => b.Food), totalFood, "Splitting conserves food"); Near(game.Bands.Sum(b => b.Salt), totalSalt, "Splitting conserves salt"); Near(game.Bands.Sum(b => b.Wood), totalWood, "Splitting conserves wood");
            Near(game.GuidedStorageCapacity(daughter.Id).Food, daughter.Population * 12, "Daughter inherits food-keeping knowledge");
            IDictionary memberships = (IDictionary)typeof(Game).GetField("tribeMembers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);
            object member = memberships[daughter.Id];
            member.GetType().GetField("TribeId", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(member, daughter.Id);
            Check(!game.CanControlBand(daughter.Id), "Detached household fixture really is independent.");
            game.Knowledge.Single(k => k.Id == "stores").Known = false;
            Near(game.GuidedStorageCapacity(daughter.Id).Food, daughter.Population * 12, "Inherited carrying knowledge does not disappear with the parent's table");
            Near(game.GuidedStorageCapacity(other.Id).Food, other.Population * 8, "Unrelated neighbors do not borrow the player's carrying knowledge");
            for (int i = 0; i < 12; i++) { daughter.Food = 0; Call(game, "GuidedAutonomousForage", daughter); Capped(game, daughter, "Autonomous gathering respects all three caps."); }
        }
        private static void HuntsAndProduction()
        {
            Game game = Create(true); game.Turn = 3; Call(game, "SetGuidedInfluence", 50);
            game.Player.Food = 400; game.Player.Salt = 50; game.Player.Wood = 60;
            game.Beasts.Clear(); Beast deer = new Beast { Id = 5000, Kind = BeastKind.Deer, Count = 200, CellId = game.Player.CellId };
            game.Beasts.Add(deer); bool hunted = false, failed = false;
            for (int i = 0; i < 20 && (!hunted || !failed); i++)
            {
                string result = game.GuidedHunt(deer.Id); hunted |= result.Contains("hunt brings"); failed |= result.Contains("hunt fails");
                Capped(game, game.Player, "Hunt gains and failed-hunt population losses respect capacity.");
            }
            Check(hunted && failed, "Actual hunting covers successful meat and unsuccessful losses.");
            Check(deer.Count < 200, "Rejected meat still came from real hunted animals.");
            Game production = Create(true); production.Turn = 2; production.Player.Food = 399; production.Player.Salt = 50; production.Player.Wood = 60;
            production.Player.Settled = true;
            EconomyForecast forecast = BandEconomy.Forecast(production, production.Player);
            Check(forecast.StorageFoodLoss > 0, "Passive camp output is capped before entering the reserve.");
            production.EndTurn(); Near(production.Player.Food, forecast.EndingFood, "Passive production forecast matches the actual close");
        }
        private static void ForecastAndClose()
        {
            Game firstNight = Create(false); firstNight.Player.Food = 900; firstNight.Player.Salt = 90; firstNight.Player.Wood = 100;
            firstNight.EnableGuidedStorage(); EconomyForecast first = BandEconomy.Forecast(firstNight, firstNight.Player);
            firstNight.EndTurn(); Near(firstNight.Player.Food, first.EndingFood, "First-night migration cap matches its special no-upkeep forecast");
            Check(first.Spoilage == 0 && firstNight.LastGuidedStorageLoss.Any, "First-night overstock is storage loss, not eating or spoilage.");
            Game game = Create(true); game.EndTurn(); game.Player.Food = 900; game.Player.Salt = 100; game.Player.Wood = 150;
            Call(game, "GuidedPreserveFood", 300.0);
            EconomyForecast forecast = BandEconomy.Forecast(game, game.Player); game.EndTurn();
            Near(game.Player.Food, forecast.EndingFood, "Overstock food close matches forecast"); Near(game.Player.Salt, forecast.EndingSalt, "Overstock salt close matches forecast"); Near(game.Player.Wood, forecast.EndingWood, "Overstock wood close matches forecast");
            Near(game.GuidedPreservedFood, 297, "Preserved food spoils once, without double accounting");
            Capped(game, game.Player, "All surviving main-band resources are capped after close.");
            foreach (Band band in game.Bands) Capped(game, band, "Each independent band also obeys storage limits.");
            Check(game.LastGuidedStorageLoss.Any && game.GuidedStorageLossSummary().Contains("left behind"), "Close reports excess without confusing it with consumption.");
        }
    }
}

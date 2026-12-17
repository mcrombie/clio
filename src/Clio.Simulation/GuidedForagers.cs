using System;
using System.Globalization;
using System.Linq;

namespace Clio.Simulation
{
    public sealed partial class Game
    {
        // Explicit command upgrade: replay previous stories before adding these rules.
        public bool GuidedForagerEconomy { get; private set; }
        private double guidedPreservedFood;
        public double GuidedPreservedFood
        {
            get { return Math.Min(Math.Max(0, Player.Food), guidedPreservedFood); }
            private set { guidedPreservedFood = Math.Max(0, Math.Min(Player.Food, value)); }
        }
        internal int guidedMainBandId;

        public string EnableGuidedForagerEconomy()
        {
            if (!GuidedOpening) return "This story keeps its original economy.";
            if (GuidedForagerEconomy) return "The foraging economy is already active.";
            GuidedForagerEconomy = true;
            if (!CulturalPlaceNames) EnableCulturalPlaceNames();
            if (!GuidedWildlifeEnabled) EnableGuidedWildlife();
            foreach (Band band in Bands) band.SaltShortageTurns = 0;
            InitializeGuidedLandscape();
            InitializeGuidedSociety();
            return "The land now holds remembered places and passing opportunities. Collected salt is kept for preservation and exchange.";
        }

        // Preservation reclassifies existing food, never creates more food.
        internal void GuidedPreserveFood(double amount)
        {
            GuidedPreservedFood = Math.Min(Math.Max(0, Player.Food),
                GuidedPreservedFood + Math.Max(0, amount));
        }

        internal double GuidedFoodAfterSpoilage(Band band, double foodAfterMeals)
        {
            double protectedFood = band.Id == Player.Id ? Math.Min(GuidedPreservedFood, foodAfterMeals) : 0;
            return Math.Max(0, foodAfterMeals - protectedFood) * (Known("stores") && IsPlayerTribe(band.Id) ? .98 : .95) + protectedFood * .99;
        }

        private void ApplyGuidedFoodAccounting(EconomyForecast balance)
        {
            // Meals and gifts consume fresh food first. Preserved stores still slowly spoil.
            GuidedPreservedFood = Math.Max(0, Math.Min(Math.Min(guidedPreservedFood,
                balance.FoodBeforeSpoilage) * .99, Player.Food));
        }

        public string GuidedHunt(int animalId)
        {
            if (BattleLocked) return "Finish the battle before directing a hunt.";
            if (!GuidedForagerEconomy || IsOver || Turn < 3 || Influence < 1)
                return "A hunt needs one influence and a living band.";
            if (PendingGuidedDecision != null)
                return "Your people await a decision. Choose a course before directing a hunt.";
            Beast animal = Beasts.FirstOrDefault(b => b.Id == animalId && b.Count > 0 && !b.Domestic);
            if (animal == null || !Explored.Contains(animal.CellId) ||
                World.Cells[animal.CellId].RegionId != World.Cells[Player.CellId].RegionId ||
                animal.Kind == BeastKind.Wolves || animal.Kind == BeastKind.Dragon)
                return "There is no observed game herd within this region to hunt.";
            ResetGuidedStorageReport();
            SetGuidedInfluence(Influence - 1);
            double chance = Math.Min(.92, (animal.Kind == BeastKind.Mammoths ? .52 : .72) +
                GuidedLandscapeBonus() * .3 + (Known("tracking") ? .1 : 0) + BandEconomy.DomesticEffects(this, Player).HuntingBonus);
            string result;
            if (Next(ref actionRandom) < chance)
            {
                int killed = Math.Min(animal.Count, animal.Kind == BeastKind.Mammoths ? 1 : 2 + (int)(Next(ref actionRandom) * 3));
                animal.Count -= killed;
                double meat = killed * (animal.Kind == BeastKind.Mammoths ? 260 : animal.Kind == BeastKind.Aurochs ? 65 : animal.Kind == BeastKind.Goats ? 20 : 30);
                GuidedStorageGain kept = StoreGuidedResources(Player, meat, 0, 0); hunts++; LearnGuidedGathering(); UpdateKnowledge();
                result = "The hunt brings back " + kept.Food.ToString("0", CultureInfo.InvariantCulture) + " food. " + killed + " animals were taken from the herd.";
                if (GuidedStorageEnabled && LastGuidedStorageLoss.Any) result += " " + GuidedStorageLossSummary();
                Log(result); QueueGuidedSurplus(kept.Food);
            }
            else
            {
                int losses = Math.Min(Player.Population, animal.Kind == BeastKind.Mammoths ? 1 + (int)(Next(ref actionRandom) * 3) : (int)(Next(ref actionRandom) * 2));
                Player.Population -= losses;
                NormalizeGuidedStorage(Player);
                result = "The hunt fails. " + (losses > 0 ? losses + " people are lost; the herd escapes." : "The hunters return empty-handed.");
                if (GuidedStorageEnabled && LastGuidedStorageLoss.Any) result += " " + GuidedStorageLossSummary();
                Log(result);
            }
            RecordGuidedSocietyAction("hunt");
            PromoteGuidedSurvivor();
            return result;
        }
    }
}

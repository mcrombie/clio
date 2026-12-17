using System;
using System.Collections.Generic;
using System.Linq;

namespace Clio.Simulation
{
    public sealed class GuidedStorageLimit
    {
        public readonly double Food, Salt, Wood;
        public readonly string KnowledgeSummary;
        internal GuidedStorageLimit(double food, double salt, double wood, string knowledge)
        { Food = food; Salt = salt; Wood = wood; KnowledgeSummary = knowledge; }
    }

    public sealed class GuidedStorageGain
    {
        public readonly double Food, Salt, Wood, OfferedFood, OfferedSalt, OfferedWood;
        public double RejectedFood { get { return Math.Max(0, OfferedFood - Food); } }
        public double RejectedSalt { get { return Math.Max(0, OfferedSalt - Salt); } }
        public double RejectedWood { get { return Math.Max(0, OfferedWood - Wood); } }
        internal GuidedStorageGain(double food, double salt, double wood, double offeredFood, double offeredSalt, double offeredWood)
        { Food = food; Salt = salt; Wood = wood; OfferedFood = offeredFood; OfferedSalt = offeredSalt; OfferedWood = offeredWood; }
    }

    public sealed class GuidedStorageLoss
    {
        public readonly double Food, Salt, Wood;
        public bool Any { get { return Food > .00001 || Salt > .00001 || Wood > .00001; } }
        internal GuidedStorageLoss(double food, double salt, double wood) { Food = food; Salt = salt; Wood = wood; }
    }

    public sealed partial class Game
    {
        public bool GuidedStorageEnabled { get; private set; }
        // Carrying practices are remembered by households after separation.
        // These two bits refer to real existing knowledge, never equipment items.
        private readonly Dictionary<int, int> guidedStorageKnowledge = new Dictionary<int, int>();
        public GuidedStorageLoss LastGuidedStorageLoss { get; private set; }

        public string EnableGuidedStorage()
        {
            if (!GuidedOpening || !GuidedForagerEconomy) return "Storage limits belong to the guided foraging economy.";
            if (GuidedStorageEnabled) return "Household storage limits are already active.";
            GuidedStorageEnabled = true; ResetGuidedStorageReport();
            foreach (Band band in Bands) RememberGuidedStorageKnowledge(band);
            // Replay upgrades never retroactively erase the supplies just loaded.
            // An overfull household cannot receive more; its next close reconciles
            // the surplus after meals, births and newly learned practices.
            return "Food, salt and wood now have household storage limits that grow with population and knowledge. Existing excess is reconciled at the next turn's close.";
        }

        public GuidedStorageLimit GuidedStorageCapacity(int bandId)
        {
            Band band = Bands.FirstOrDefault(b => b.Id == bandId);
            if (band == null) return new GuidedStorageLimit(0, 0, 0, "No living household.");
            return GuidedStorageCapacityForPopulation(band, band.Population);
        }

        internal GuidedStorageLimit GuidedStorageCapacityForPopulation(Band band, int population)
        {
            if (!GuidedStorageEnabled) return new GuidedStorageLimit(Double.PositiveInfinity, Double.PositiveInfinity,
                Double.PositiveInfinity, "This story uses its original unlimited stores.");
            int knowledge = GuidedCarryingKnowledge(band);
            double people = Math.Max(0, population), food = 8, salt = 1, wood = 1.2;
            List<string> names = new List<string>();
            if ((knowledge & 1) != 0)
            { food += 4; salt += .25; wood += .3; names.Add("Food keeping: +50% food and +25% salt/wood capacity"); }
            if ((knowledge & 2) != 0)
            { food += 2; salt += .25; wood += .3; names.Add("Remembered paths: +25% carrying capacity"); }
            return new GuidedStorageLimit(people * food, people * salt, people * wood,
                names.Count == 0 ? "Household size sets the limit. Food keeping and Remembered paths expand it." : String.Join(". ", names.ToArray()) + ".");
        }

        public GuidedStorageGain GuidedStorageForecast(int bandId, double food, double salt, double wood)
        {
            Band band = Bands.FirstOrDefault(b => b.Id == bandId);
            if (band == null) return new GuidedStorageGain(0, 0, 0, CleanGuidedMaterial(food), CleanGuidedMaterial(salt), CleanGuidedMaterial(wood));
            if (!GuidedStorageEnabled) return new GuidedStorageGain(food, salt, wood, food, salt, wood);
            GuidedStorageLimit capacity = GuidedStorageCapacityForPopulation(band, band.Population);
            food = CleanGuidedMaterial(food); salt = CleanGuidedMaterial(salt); wood = CleanGuidedMaterial(wood);
            return new GuidedStorageGain(KeptGuidedMaterial(band.Food, food, capacity.Food),
                KeptGuidedMaterial(band.Salt, salt, capacity.Salt), KeptGuidedMaterial(band.Wood, wood, capacity.Wood), food, salt, wood);
        }

        public GuidedStorageGain GuidedGatherStorageForecast()
        {
            GuidedResourceYield yield = GuidedGatherForecast();
            return GuidedStorageForecast(Player.Id, yield.Food, yield.Salt, yield.Wood);
        }

        internal GuidedStorageGain StoreGuidedResources(Band band, double food, double salt, double wood)
        {
            if (GuidedStorageEnabled)
            { band.Food = CleanGuidedMaterial(band.Food); band.Salt = CleanGuidedMaterial(band.Salt); band.Wood = CleanGuidedMaterial(band.Wood); }
            GuidedStorageGain kept = GuidedStorageForecast(band.Id, food, salt, wood);
            band.Food += kept.Food; band.Salt += kept.Salt; band.Wood += kept.Wood;
            if (GuidedStorageEnabled && band.Id == Player.Id)
                RecordGuidedStorageLoss(kept.RejectedFood, kept.RejectedSalt, kept.RejectedWood);
            return kept;
        }

        internal double GuidedStoredPassiveFood(Band band, double currentFood, double offered)
        { return !GuidedStorageEnabled ? offered : KeptGuidedMaterial(currentFood, CleanGuidedMaterial(offered), GuidedStorageCapacity(band.Id).Food); }

        private static double CleanGuidedMaterial(double amount)
        { return Double.IsNaN(amount) || amount < 0 ? 0 : Double.IsPositiveInfinity(amount) ? Double.MaxValue : amount; }

        private static double KeptGuidedMaterial(double current, double offered, double capacity)
        { return Math.Min(offered, Math.Max(0, capacity - CleanGuidedMaterial(current))); }

        private int GuidedCarryingKnowledge(Band band)
        {
            int remembered; guidedStorageKnowledge.TryGetValue(band.Id, out remembered);
            if (IsPlayerTribe(band.Id)) remembered |= (Known("stores") ? 1 : 0) | (Known("routes") ? 2 : 0);
            return remembered;
        }

        internal void RememberGuidedStorageKnowledge(Band band)
        { if (GuidedStorageEnabled) guidedStorageKnowledge[band.Id] = GuidedCarryingKnowledge(band); }

        internal void InheritGuidedStorageKnowledge(Band parent, Band daughter)
        { if (GuidedStorageEnabled) guidedStorageKnowledge[daughter.Id] = GuidedCarryingKnowledge(parent); }

        internal void ResetGuidedStorageReport()
        { if (GuidedStorageEnabled) LastGuidedStorageLoss = new GuidedStorageLoss(0, 0, 0); }

        internal void RecordGuidedStorageLoss(double food, double salt, double wood)
        {
            if (!GuidedStorageEnabled) return;
            GuidedStorageLoss previous = LastGuidedStorageLoss;
            LastGuidedStorageLoss = new GuidedStorageLoss(AddGuidedLoss(previous == null ? 0 : previous.Food, food),
                AddGuidedLoss(previous == null ? 0 : previous.Salt, salt), AddGuidedLoss(previous == null ? 0 : previous.Wood, wood));
        }

        private static double AddGuidedLoss(double current, double loss)
        { loss = CleanGuidedMaterial(loss); return current > Double.MaxValue - loss ? Double.MaxValue : current + loss; }

        internal void NormalizeGuidedStorage(Band band)
        {
            if (!GuidedStorageEnabled) return;
            RememberGuidedStorageKnowledge(band);
            GuidedStorageLimit capacity = GuidedStorageCapacityForPopulation(band, band.Population);
            double food = Math.Min(CleanGuidedMaterial(band.Food), capacity.Food),
                salt = Math.Min(CleanGuidedMaterial(band.Salt), capacity.Salt), wood = Math.Min(CleanGuidedMaterial(band.Wood), capacity.Wood);
            if (band.Id == Player.Id) RecordGuidedStorageLoss(Math.Max(0, band.Food - food), Math.Max(0, band.Salt - salt), Math.Max(0, band.Wood - wood));
            band.Food = food; band.Salt = salt; band.Wood = wood;
            // Fresh stores are discarded first. Protected food is a subset of
            // remaining total food, not a second unbounded container.
            if (band.Id == Player.Id)
            { GuidedPreservedFood = Math.Min(GuidedPreservedFood, food); guidedSurplusFood = Math.Min(guidedSurplusFood, Math.Max(0, food - GuidedPreservedFood)); }
        }

        private void CloseGuidedStorage()
        {
            if (!GuidedStorageEnabled) return;
            foreach (Band band in Bands) NormalizeGuidedStorage(band);
            if (LastGuidedStorageLoss != null && LastGuidedStorageLoss.Any) Log(GuidedStorageLossSummary());
        }

        public string GuidedStorageLossSummary()
        {
            GuidedStorageLoss loss = LastGuidedStorageLoss;
            if (!GuidedStorageEnabled || loss == null || !loss.Any) return "";
            List<string> portions = new List<string>();
            if (loss.Food > .00001) portions.Add(GuidedNumber(loss.Food) + " food");
            if (loss.Salt > .00001) portions.Add(GuidedNumber(loss.Salt) + " salt");
            if (loss.Wood > .00001) portions.Add(GuidedNumber(loss.Wood) + " wood");
            return "No storage room for " + String.Join(", ", portions.ToArray()) + "; these supplies were left behind.";
        }

        private double GuidedGiftAccepted(Band recipient, double offered)
        { return !GuidedStorageEnabled ? offered : GuidedStorageForecast(recipient.Id, offered, 0, 0).Food; }

        private double TransferGuidedFood(Band donor, Band recipient, double offered)
        {
            double amount = GuidedStorageEnabled ? GuidedGiftAccepted(recipient, Math.Min(CleanGuidedMaterial(offered), CleanGuidedMaterial(donor.Food))) : offered;
            donor.Food -= amount; recipient.Food += amount;
            if (GuidedStorageEnabled && donor.Id == Player.Id) GuidedPreservedFood = Math.Min(GuidedPreservedFood, donor.Food);
            return amount;
        }
    }
}

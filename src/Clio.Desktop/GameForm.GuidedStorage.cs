using System;
using System.Drawing;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private string GuidedStorageGatherTip()
        {
            GuidedStorageGain gain = game.GuidedGatherStorageForecast();
            return "Gather for 1 influence. Keep +" + GuidedAmount(gain.Food) + " food, +" + GuidedAmount(gain.Salt) +
                " salt and +" + GuidedAmount(gain.Wood) + " wood within this band's storage limits. " +
                "The land offers " + GuidedAmount(gain.OfferedFood) + " food, " + GuidedAmount(gain.OfferedSalt) + " salt and " +
                GuidedAmount(gain.OfferedWood) + " wood. Anything beyond capacity stays behind. [F]";
        }

        private void DrawGuidedStorageSupplies(Graphics g)
        {
            GuidedStorageLimit capacity = game.GuidedStorageCapacity(game.Player.Id);
            GuidedStorageGain gain = game.GuidedGatherStorageForecast();
            EconomyForecast forecast = BandEconomy.Forecast(game, game.Player);
            GuidedSheet(g, new RectangleF(956, 96, 620, 682));
            Typography.Line(g, "The tribe's supplies", new RectangleF(984, 116, 505, 43), 30, MapPaper.Ink, TypeRole.Heading);
            GuidedButton(g, "\u00d7", new RectangleF(1531, 108, 31, 29), delegate { guidedSupplies = false; }, "Close supplies. [Esc]");
            Typography.Line(g, game.Player.Population + " people / capacity grows with people and knowledge",
                new RectangleF(985, 175, 558, 28), 17, MapPaper.MutedInk, TypeRole.Body, true);
            Typography.Label(g, "Held / limit", new RectangleF(1117, 211, 216, 22), 11, MapPaper.MutedInk);
            Typography.Label(g, "Each turn", new RectangleF(1370, 211, 165, 22), 11, MapPaper.MutedInk);
            DrawGuidedStorageRow(g, "Food", "leaf", 240, game.Player.Food, capacity.Food, "-" + GuidedAmount(forecast.Upkeep));
            DrawGuidedStorageRow(g, "Salt", "salt", 307, game.Player.Salt, capacity.Salt, "For preserving");
            DrawGuidedStorageRow(g, "Wood", "wood", 374, game.Player.Wood, capacity.Wood, "-" + GuidedAmount(WoodEconomy.FuelNeed(game.Player)));
            Art.Line(g, MapPaper.Rule, .8f, 983, 440, 1543, 440);
            Typography.Line(g, "Next gathering: what we can keep", new RectangleF(985, 455, 556, 34), 23, MapPaper.Ink, TypeRole.Heading);
            Typography.Draw(g, "+" + GuidedAmount(gain.Food) + " food   +" + GuidedAmount(gain.Salt) + " salt   +" + GuidedAmount(gain.Wood) + " wood",
                new RectangleF(985, 500, 550, 36), 21, MapPaper.Russet, TypeRole.Body);
            bool excess = gain.RejectedFood + gain.RejectedSalt + gain.RejectedWood > .00001;
            string limits = excess ? "At the limit: " + GuidedAmount(gain.RejectedFood) + " food, " + GuidedAmount(gain.RejectedSalt) +
                " salt and " + GuidedAmount(gain.RejectedWood) + " wood would stay behind." : "There is room to carry the full gathering yield.";
            Typography.Draw(g, limits + " " + GuidedAmount(game.GuidedPreservedFood) + " preserved food is included in the food total.",
                new RectangleF(985, 548, 555, 75), 18, MapPaper.MutedInk, TypeRole.Body);
            GuidedFittedText(g, capacity.KnowledgeSummary, new RectangleF(985, 637, 555, 65), 18, 16, MapPaper.MutedInk, TypeRole.Body);
            bool farming = game.GuidedAgricultureEnabled && game.GuidedAgricultureIntroduced;
            GuidedButton(g, "People & land", new RectangleF(984, 723, farming ? 273 : 559, 35), delegate { OpenGuidedPeople(0); },
                "Read the band's knowledge, authority and relationships.");
            if (farming) GuidedButton(g, "Farming", new RectangleF(1268, 723, 275, 35), delegate { OpenGuidedAgriculture(); },
                "Read harvest dates, local stores and the work committed to growing food. Crops stay with their region; carried food is shown above.");
        }

        private void DrawGuidedStorageRow(Graphics g, string name, string icon, float y, double held, double limit, string flow)
        {
            RectangleF glyph = new RectangleF(985, y + 8, 24, 24);
            if (icon == "salt") DrawSaltGlyph(g, glyph, MapPaper.Russet);
            else if (icon == "wood") DrawWoodGlyph(g, glyph, MapPaper.Russet);
            else Art.Icon(g, icon, glyph.X, glyph.Y, 24, MapPaper.Russet);
            Typography.Line(g, name, new RectangleF(1020, y, 95, 40), 23, MapPaper.Ink, TypeRole.Heading);
            Color color = held >= limit ? MapPaper.Russet : MapPaper.Ink;
            Typography.Line(g, GuidedAmount(held) + " / " + GuidedAmount(limit), new RectangleF(1120, y, 245, 40), 22, color, TypeRole.Body, true);
            Typography.Line(g, flow, new RectangleF(1370, y + 7, 169, 31), 17, MapPaper.MutedInk, TypeRole.Body, true);
            double share = limit <= 0 ? 0 : Math.Min(1, Math.Max(0, held / limit));
            Art.Line(g, MapPaper.Rule, 1, 1123, y + 48, 1350, y + 48);
            Art.Line(g, color, 3, 1123, y + 48, 1123 + (float)(227 * share), y + 48);
        }
    }
}

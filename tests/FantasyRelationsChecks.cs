using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    public static class FantasyRelationsChecks
    {
        private static int checks;
        public static int Run()
        {
            checks = 0;
            Game legacy = Create(false);
            Check(!legacy.FantasyRelationsEnabled && legacy.FantasyRelationships.Length == 0, "V19 fantasy stories retain their original rules without the new command.");
            legacy.Turn = 2; legacy.EnableFantasyRelations();
            Check(!legacy.FantasyRelationsEnabled, "The relationship upgrade cannot alter an existing story part way through.");
            Game opening = Create(true);
            Check(opening.FantasyRelationships.Length == 6, "Four peoples have exactly six independent relationships.");
            Check(opening.FantasyRelationship(opening.GuidedDwarfBandId, opening.GuidedElfBandId).Status == "Friendly", "Dwarves and elves begin friendly.");
            Check(opening.FantasyRelationship(opening.Player.Id, opening.GuidedDwarfBandId).Status == "Neutral", "Human newcomers begin neutral to dwarves.");
            Check(opening.FantasyRelationships.Count(r => r.AtWar) == 3, "All three peoples begin with grievances against goblin raiders.");
            opening.EnableFantasyRelations(); Check(opening.FantasyRelationships.Length == 6, "Repeated enabling neither duplicates relationships nor bands.");
            FantasyRelationInfo pair = opening.FantasyRelationship(opening.Player.Id, opening.GuidedElfBandId);
            pair.Memories[0] = "corrupted snapshot";
            Check(!opening.FantasyRelationship(opening.GuidedElfBandId, opening.Player.Id).Memories.Contains("corrupted snapshot"), "Symmetric relationship snapshots cannot mutate the engine.");
            Check(opening.FantasyWorldNews.Length == 0 && opening.FantasyDiplomacyOptions(opening.GuidedElfBandId).Length == 0, "Unmet peoples publish neither world reports nor diplomatic actions.");
            CheckDiplomacy(); CheckNpcRelations(); CheckOpeningBattle(); CheckDeterminism();
            return checks;
        }

        private static void CheckDiplomacy()
        {
            Game game = Ready(); int g = game.GuidedGoblinBandId, d = game.GuidedDwarfBandId;
            Band goblins = game.Bands[g]; goblins.CellId = game.Player.CellId; goblins.Food = 0;
            Check(Option(game, g, "truce").Enabled, "A nearby hostile goblin band can be offered a truce.");
            int influence = game.Influence; double food = game.Player.Food;
            game.FantasyDiplomacyAction(g, "truce");
            FantasyRelationInfo relation = game.FantasyRelationship(game.Player.Id, g);
            Check(!relation.AtWar && relation.TruceUntil == 11 && !EncounterRules.BandsHostile(game, game.Player.Id, g), "A paid truce suppresses the actual combat hostility through its promised turn.");
            Check(game.Influence == influence - 2 && Close(game.Player.Food, food - 15) && Close(goblins.Food, 15), "Truce costs and transferred food are real and exact.");
            Check(!Option(game, g, "gift-food").Enabled, "Only one diplomatic offer per partner per turn is allowed.");
            double after = game.Player.Food; game.FantasyDiplomacyAction(g, "gift-food");
            Check(Close(after, game.Player.Food), "Unavailable repeated offers never spend supplies.");
            for (int i = 0; i < 3; i++) { game.Turn++; goblins.CellId = game.Player.CellId; game.FantasyDiplomacyAction(g, "gift-food"); }
            relation = game.FantasyRelationship(game.Player.Id, g);
            Check(!relation.AtWar && relation.TruceUntil < 0 && relation.Score >= -15, "Repeated generosity can turn a goblin truce into lasting peace.");
            game.Turn = 15; Invoke(game, "BeginFantasyWorldTurn");
            Check(!EncounterRules.BandsHostile(game, game.Player.Id, g), "Expired former truce cannot restore a feud already settled in peace.");
            goblins.CellId = game.Player.CellId; Invoke(game, "AdvanceGuidedFantasyPeoples");
            Check(!game.BattleLocked && !EncounterRules.BandsHostile(game, game.Player.Id, g), "Autonomous goblin movement does not unconditionally re-add the player war.");

            Game expiration = Ready(); int eg = expiration.GuidedGoblinBandId;
            expiration.Bands[eg].CellId = expiration.Player.CellId; expiration.Bands[eg].Food = 0;
            expiration.FantasyDiplomacyAction(eg, "truce"); expiration.Turn = 12; Invoke(expiration, "BeginFantasyWorldTurn");
            Check(expiration.FantasyRelationship(expiration.Player.Id, eg).AtWar && EncounterRules.BandsHostile(expiration, expiration.Player.Id, eg), "An unreconciled feud resumes after its explicit truce expires.");

            Game trade = Ready(); Band dwarves = trade.Bands[d]; dwarves.CellId = trade.Player.CellId; dwarves.Food = 0; dwarves.Wood = 20;
            food = trade.Player.Food; double timber = trade.Player.Wood;
            trade.FantasyDiplomacyAction(d, "exchange-wood");
            Check(Close(trade.Player.Food, food - 12) && Close(dwarves.Food, 12) && Close(dwarves.Wood, 14) && Close(trade.Player.Wood, timber + 6), "Trading transfers existing food and wood without creating supplies.");
            trade.Turn++; Invoke(trade, "ChangeFantasyRelation", trade.Player.Id, d, 40, "Fixture friendship");
            Check(Option(trade, d, "alliance").Enabled, "Established peaceful friends can swear an alliance.");
            trade.FantasyDiplomacyAction(d, "alliance"); Check(trade.FantasyRelationship(trade.Player.Id, d).Status == "Allied", "The alliance is stored separately from friendly sentiment.");
            trade.Turn++; int elf = trade.GuidedElfBandId; int elfScore = trade.FantasyRelationship(trade.Player.Id, elf).Score;
            trade.FantasyDiplomacyAction(d, "declare-war");
            Check(trade.FantasyRelationship(trade.Player.Id, d).AtWar && trade.FantasyRelationship(trade.Player.Id, elf).Score == elfScore - 8, "Breaking a pact produces a real feud and damages trust with other known peoples.");
            int far = FarCell(trade); dwarves.CellId = far; trade.Turn++;
            Check(!Option(trade, d, "attack").Enabled && !Option(trade, d, "truce").Enabled, "Attacks and exchanges cannot reach distant bands.");
            influence = trade.Influence; trade.FantasyDiplomacyAction(d, "attack");
            Check(!trade.BattleLocked && trade.Influence == influence, "An invalid distant attack cannot spend influence or open a battle.");
            dwarves.CellId = trade.Player.CellId; trade.FantasyDiplomacyAction(d, "attack");
            Check(trade.BattleLocked && trade.Battle.PlayerAttacking, "The diplomatic attack order opens the existing tactical battle.");

            Game sync = Ready(); int sd = sync.GuidedDwarfBandId; sync.Bands[sd].CellId = sync.Player.CellId; sync.Bands[sd].Food = 0;
            sync.GuidedSelectNeighbor(sd); int old = sync.FantasyRelationship(sync.Player.Id, sd).Score;
            sync.GuidedNeighborAction("gift");
            Check(sync.FantasyRelationship(sync.Player.Id, sd).Score == old + 12, "Legacy food gift actions synchronize their exact score change into the pair engine.");
            Invoke(sync, "ChangeFantasyRelation", sync.Player.Id, sd, 10, "A new story promise");
            Invoke(sync, "SaveGuidedFantasyRelationship");
            Check(sync.FantasyRelationship(sync.Player.Id, sd).Score == old + 22 && sync.GuidedRelationMemories.Any(m => m.Contains("story promise")), "Saving the legacy selected partner cannot overwrite newer event changes or memories.");

            Game alliance = Ready(); d = alliance.GuidedDwarfBandId; g = alliance.GuidedGoblinBandId;
            alliance.Bands[d].CellId = alliance.Bands[g].CellId = alliance.Player.CellId;
            Invoke(alliance, "ChangeFantasyRelation", alliance.Player.Id, d, 40, "Fixture friendship");
            alliance.FantasyDiplomacyAction(d, "alliance");
            alliance.FantasyDiplomacyAction(g, "attack");
            Check(alliance.BattleLocked && alliance.Battle.Formations.Any(f => f.Side == 0 && f.SourceId == d), "A sworn ally physically beside the player joins a battle against their common enemy.");
            Check(alliance.Battle.Formations.Where(f => f.SourceId == d).Sum(f => f.Count) == alliance.Bands[d].Population, "Allied support uses the existing band population, not invented reinforcements.");
        }

        private static void CheckNpcRelations()
        {
            Game game = Ready(); int d = game.GuidedDwarfBandId, e = game.GuidedElfBandId, g = game.GuidedGoblinBandId;
            Band dwarf = game.Bands[d], elf = game.Bands[e]; int place = FarCell(game);
            dwarf.CellId = elf.CellId = place; game.Bands[g].CellId = game.Player.CellId;
            Invoke(game, "SetFantasyPeace", d, g, "Fixture peace"); Invoke(game, "SetFantasyPeace", e, g, "Fixture peace");
            dwarf.Food = 160; elf.Food = 0; game.Turn = 4;
            double total = dwarf.Food + elf.Food; Invoke(game, "AdvanceFantasyWorldRelations");
            Check(elf.Food > 0 && Close(total, dwarf.Food + elf.Food), "Adjacent NPC friends exchange actual surplus food without creating it.");
            Check(game.FantasyWorldNews.Any(n => n.Contains("brought food")), "Known neighboring exchanges appear as bounded world news.");

            Game hidden = Create(true); d = hidden.GuidedDwarfBandId; e = hidden.GuidedElfBandId;
            Invoke(hidden, "ChangeFantasyRelation", d, e, -80, "A hidden border feud");
            Check(hidden.FantasyWorldNews.Length == 0, "A feud between unseen peoples does not reveal their existence or location in reports.");
            MarkMet(hidden, d); Invoke(hidden, "SetFantasyPeace", d, e, "One side remains hidden");
            Check(hidden.FantasyWorldNews.Length == 0, "Knowing only one participant never reveals the other through world news.");
            for (int i = 0; i < 60; i++) { hidden.Turn++; Invoke(hidden, "ChangeFantasyRelation", d, e, 1, "Remembered exchange " + i); }
            Check(hidden.FantasyRelationship(d, e).Memories.Length == 24, "Pair histories remain bounded.");

            Game war = Ready(); d = war.GuidedDwarfBandId; e = war.GuidedElfBandId; g = war.GuidedGoblinBandId;
            Band weak = war.Bands[d], strong = war.Bands[e]; weak.Population = 2; strong.Population = 40;
            weak.CellId = FarCell(war); strong.CellId = war.Player.CellId;
            Invoke(war, "SetFantasyWar", d, e, "Fixture feud"); object pair = RelationState(war, d, e);
            int population = weak.Population; Invoke(war, "ResolveFantasyNpcClash", weak, strong, pair);
            Check(weak.Population == population, "Even an internal NPC clash refuses non-adjacent targets.");
            weak.CellId = strong.CellId; double allFood = weak.Food + strong.Food;
            Invoke(war, "ResolveFantasyNpcClash", weak, strong, pair); Invoke(war, "RecordFantasyDefeats");
            Check(weak.Population == 0 && strong.Population > 0 && war.FantasyPeopleDefeated(d), "An actual close battle can eliminate one NPC people.");
            Check(weak.Food == 0 && weak.Wood == 0 && weak.Salt == 0 && strong.Food <= allFood &&
                strong.Food <= war.GuidedStorageCapacity(e).Food, "Defeat moves or discards existing supplies within survivor storage limits.");
            Check(!Option(war, d, "gift-food").Enabled && war.FantasyRelationship(war.Player.Id, d).Status == "Dispersed", "Eliminated bands no longer offer diplomacy and their record shows dispersal.");
            war.Bands[g].Population = 0; Invoke(war, "SetFantasyPeace", war.Player.Id, e, "Fixture peace");
            for (int i = 0; i < 4; i++) { war.Turn++; Invoke(war, "AdvanceGuidedFantasyPeoples"); }
            Check(weak.Population == 0, "Autonomous turns never resurrect a dispersed people.");
        }

        private static void CheckOpeningBattle()
        {
            Game game = Create(true);
            while (game.Turn < 12 && !game.BattleLocked)
            {
                ResolveChoices(game);
                if (game.Influence > 0 && game.Player.Food < game.Upkeep(game.Player) * 4) game.GuidedGather();
                ResolveChoices(game); game.EndTurn();
            }
            Check(game.BattleLocked && game.Turn >= 7 && game.Turn <= 10, "The new relationship engine retains the nearby first goblin raid around turns seven through ten.");
            int g = game.GuidedGoblinBandId, initial = game.Bands[g].Population;
            game.BattleAuto();
            Check(game.Battle.Result.WinnerSide == 0 && game.Bands[g].Population > 0 && game.Bands[g].Population < initial,
                "The first raiders can rout alive, giving a later parley a real surviving band without resurrection.");
            Check(game.FantasyBattlesFought(g) == 1 && game.FantasyRelationship(game.Player.Id, g).Memories.Any(m => m.Contains("battle cost")), "Player combat records casualties and a relationship grievance exactly once.");
            int turn = game.Turn; game.BattleClose();
            Check(game.Turn == turn && game.FantasyBattlesFought(g) == 1, "Closing a battle neither resettles the world nor records the grievance twice.");
        }

        private static void CheckDeterminism()
        {
            Game a = Ready(), b = Ready();
            for (int step = 0; step < 9; step++)
            {
                foreach (Game game in new[] { a, b })
                {
                    game.Turn++;
                    int d = game.GuidedDwarfBandId; game.Bands[d].CellId = game.Player.CellId; game.Bands[d].Food = 0;
                    game.FantasyDiplomacyAction(d, step == 0 ? "hospitality" : "gift-food");
                    Invoke(game, "AdvanceGuidedFantasyPeoples");
                    if (game.BattleLocked) { game.BattleAuto(); game.BattleClose(); }
                }
            }
            Check(Snapshot(a) == Snapshot(b), "Identical initial worlds and orders produce identical relationships, units, resources and world reports.");
        }
        private static string Snapshot(Game game)
        {
            return String.Join("|", game.Bands.Select(b => b.Id + ":" + b.CellId + ":" + b.Population + ":" + b.Food + ":" + b.Wood + ":" + b.Salt)) +
                String.Join("|", game.FantasyRelationships.Select(r => r.FirstBandId + ":" + r.SecondBandId + ":" + r.Score + ":" + r.Status + ":" + String.Join(";", r.Memories))) + String.Join("|", game.FantasyWorldNews);
        }
        private static Game Create(bool relations)
        {
            Game game = new Game(new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage(); game.EnableGuidedCloseContact();
            game.EnableForestDensity(); game.EnableGuidedFantasyPeoples(); if (relations) game.EnableFantasyRelations(); return game;
        }
        private static Game Ready()
        {
            Game game = Create(true); game.Turn = 3;
            foreach (int id in game.GuidedFantasyBandIds) MarkMet(game, id);
            Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "stores");
            Set(game, "guidedHouseholdOfferTurn", 9999); Set(game, "guidedNextHuntOfferTurn", 9999);
            Set(game, "fantasyStoryLastTurn", 9999); Set(game, "guidedContactChosen", true);
            typeof(Game).GetProperty("GuidedContactMade").GetSetMethod(true).Invoke(game, new object[] { true });
            Invoke(game, "SetGuidedInfluence", 40); game.Player.Food = 350; game.Player.Wood = 12; return game;
        }
        private static void MarkMet(Game game, int id)
        {
            IDictionary states = (IDictionary)Get(game, "guidedFantasy"); object state = states[id];
            state.GetType().GetField("Met", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(state, true);
            state.GetType().GetField("Chosen", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(state, true);
        }
        private static object RelationState(Game game, int a, int b)
        { return Invoke(game, "FantasyPair", a, b); }
        private static GuidedDecisionOption Option(Game game, int id, string action)
        { return game.FantasyDiplomacyOptions(id).Single(o => o.Id == action); }
        private static int FarCell(Game game)
        { return game.World.Cells.First(c => c.IsLand && c.Terrain != Terrain.Ice && c.Id != game.Player.CellId && !game.World.Cells[game.Player.CellId].Neighbors.Contains(c.Id)).Id; }
        private static void ResolveChoices(Game game)
        {
            for (int i = 0; i < 8 && game.PendingGuidedDecision != null; i++)
            {
                GuidedDecision d = game.PendingGuidedDecision;
                GuidedDecisionOption o = d.Options.FirstOrDefault(v => v.Enabled && new[] { "council", "routes", "fresh", "stores", "together", "leave" }.Contains(v.Id)) ?? d.Options.First(v => v.Enabled);
                game.ResolveGuidedDecision(d.Id, o.Id);
            }
        }
        private static object Invoke(Game game, string name, params object[] args)
        { return typeof(Game).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, args); }
        private static object Get(Game game, string name) { return typeof(Game).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game); }
        private static void Set(Game game, string name, object value) { typeof(Game).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(game, value); }
        private static bool Close(double a, double b) { return Math.Abs(a - b) < .00001; }
        private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    public static class GuidedFantasyChecks
    {
        private static int checks;
        public static int Run()
        {
            checks = 0;
            Game legacy = Create(713, false);
            Check(legacy.Bands.Count == 2 && legacy.Bands[1].Ancestry == Ancestry.Human && !legacy.FantasyPeoplesEnabled,
                "The old guided opt-ins retain their one human neighbor.");
            foreach (int seed in new[] { 713, 714, 715, 73421 })
            {
                Game game = Create(seed, true); int animals = game.Beasts.Count;
                Check(game.Bands.Count(b => b.Population > 0 && b.Id != game.Player.Id) == 3,
                    "A fresh fantasy story contains exactly three other living bands.");
                Check(game.GuidedFantasyBandIds.Select(id => game.PeopleOf(game.Bands[id])).Distinct().Count() == 3,
                    "The three neighbors are distinct fantasy peoples.");
                Band dwarf = game.Bands[game.GuidedDwarfBandId], elf = game.Bands[game.GuidedElfBandId];
                Check(game.World.Cells[dwarf.CellId].Terrain == Terrain.Mountains || game.World.Cells[dwarf.CellId].Terrain == Terrain.Hills,
                    "Dwarves begin on connected high ground.");
                Check(ForestEcology.Density(game.World, game.World.Cells[elf.CellId]) >= .73,
                    "Elves begin in connected dense woods.");
                Check(EncounterRules.BandsHostile(game, game.Player.Id, game.GuidedGoblinBandId), "Goblins begin hostile.");
                Check(!EncounterRules.BandsHostile(game, game.Player.Id, dwarf.Id) && !EncounterRules.BandsHostile(game, game.Player.Id, elf.Id),
                    "Dwarves and elves begin neutral.");
                game.EnableGuidedFantasyPeoples();
                Check(game.Bands.Count == 4 && game.Beasts.Count == animals, "Repeated enabling creates no people or animals.");
                while (game.Turn < 12 && !game.BattleLocked)
                {
                    ResolveChoices(game);
                    if (game.Influence > 0 && game.Player.Food < game.Upkeep(game.Player) * 4) game.GuidedGather();
                    ResolveChoices(game);
                    Dictionary<int, int> before = game.GuidedFantasyBandIds.ToDictionary(id => id, id => game.Bands[id].CellId);
                    game.EndTurn();
                    foreach (int id in game.GuidedFantasyBandIds)
                        Check(before[id] == game.Bands[id].CellId || game.World.Cells[before[id]].Neighbors.Contains(game.Bands[id].CellId),
                            "Every autonomous people takes at most one actual adjacent hex per turn.");
                }
                Check(game.BattleLocked && game.Turn >= 7 && game.Turn <= 10, "The raiders reach a stationary beginner on turns seven through ten.");
                Check(game.Battle.AttackerId == game.GuidedGoblinBandId && game.Battle.DefenderId == game.Player.Id && !game.Battle.PlayerAttacking,
                    "A real incoming goblin battle opens deployment.");
                Check(game.GuidedBandsWithinMeetingDistance(game.Player.Id, game.GuidedGoblinBandId) && game.GuidedHasMetPeople(game.GuidedGoblinBandId),
                    "The attack and meeting require close physical contact.");
                Check(game.Battle.Formations.Where(p => p.Side == 1).Sum(p => p.Count) < game.Player.Population / 2,
                    "The first raiding party is small enough for a beginner defense.");
                Check(game.PendingGuidedDecision == null, "Battle deployment takes precedence over council choices.");
                int turn = game.Turn;
                game.ExecuteBattleCommand("battle-auto");
                Check(game.Battle.Phase == BattlePhase.Finished && game.Battle.Result.PlayerLosses < 12 && game.Player.Population > 0,
                    "Automatic defense uses the real battle rules and leaves the beginner's band alive.");
                game.BattleClose();
                Check(!game.BattleLocked && game.Turn == turn, "Closing the guided battle does not settle the same turn twice.");
            }
            CheckMeetings();
            CheckDistantRaid();
            return checks;
        }

        private static void CheckDistantRaid()
        {
            Game game = Create(715, true); int player = game.Player.CellId;
            HashSet<int> close = new HashSet<int> { player };
            foreach (int one in game.World.Cells[player].Neighbors)
            { close.Add(one); foreach (int two in game.World.Cells[one].Neighbors) close.Add(two); }
            Band goblins = game.Bands[game.GuidedGoblinBandId];
            goblins.CellId = game.World.Cells.First(c => c.IsLand && c.Terrain != Terrain.Ice && !close.Contains(c.Id) &&
                c.RegionId == game.World.Cells[player].RegionId).Id;
            int before = goblins.CellId; game.Turn = 9;
            Invoke(game, "AdvanceGuidedFantasyPeoples");
            Check(!game.BattleLocked && !game.GuidedHasMetPeople(goblins.Id), "Raid timing alone never attacks or meets a distant band.");
            Check(game.World.Cells[before].Neighbors.Contains(goblins.CellId), "A late raider still walks one real hex toward the player.");
        }

        private static void CheckMeetings()
        {
            Game game = Create(713, true); int player = game.Player.CellId;
            int far = game.World.Cells.First(c => c.IsLand && c.RegionId == game.World.Cells[player].RegionId &&
                c.Id != player && !game.World.Cells[player].Neighbors.Contains(c.Id)).Id;
            game.Bands[game.GuidedDwarfBandId].CellId = far;
            Invoke(game, "UpdateGuidedSocialContact");
            Check(!game.GuidedHasMetPeople(game.GuidedDwarfBandId), "Sharing a region at a distance never creates first contact.");
            game.Bands[game.GuidedElfBandId].CellId = player;
            Invoke(game, "UpdateGuidedSocialContact");
            Check(game.GuidedHasMetPeople(game.GuidedElfBandId) && !game.GuidedHasMetPeople(game.GuidedDwarfBandId),
                "Meeting state belongs to the encountered band.");
            Check(game.GuidedNeighborBandId == game.GuidedElfBandId && game.PendingGuidedDecision.Id == "contact",
                "The actual encountered peaceful band receives its first-contact decision.");
            game.ResolveGuidedDecision("contact", "routes");
            string elfMemory = String.Join("|", game.GuidedRelationMemories);
            game.Bands[game.GuidedDwarfBandId].CellId = player;
            Invoke(game, "UpdateGuidedSocialContact");
            Check(game.GuidedNeighborBandId == game.GuidedDwarfBandId && game.PendingGuidedDecision.Id == "contact",
                "A second people gets its own unanswered first-contact decision.");
            game.ResolveGuidedDecision("contact", "exclude");
            game.GuidedSelectNeighbor(game.GuidedElfBandId);
            Check(String.Join("|", game.GuidedRelationMemories) == elfMemory, "Diplomatic memories remain separate for each people.");
            game.Bands[game.GuidedElfBandId].CellId = far;
            Check(!game.GuidedCanMeetNeighbor, "Remembered contact never permits exchanges at a distance.");
        }

        private static Game Create(int seed, bool fantasy)
        {
            Game game = new Game(new GameSettings(seed, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage(); game.EnableGuidedCloseContact();
            if (fantasy) game.EnableGuidedFantasyPeoples();
            return game;
        }

        private static void ResolveChoices(Game game)
        {
            for (int i = 0; i < 8 && game.PendingGuidedDecision != null; i++)
            {
                GuidedDecision decision = game.PendingGuidedDecision;
                GuidedDecisionOption option = decision.Options.FirstOrDefault(o => o.Enabled &&
                    (o.Id == "council" || o.Id == "routes" || o.Id == "fresh" || o.Id == "stores" || o.Id == "together" || o.Id == "leave"));
                if (option == null) option = decision.Options.First(o => o.Enabled);
                game.ResolveGuidedDecision(decision.Id, option.Id);
            }
        }

        private static void Invoke(Game game, string method)
        { typeof(Game).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, null); }
        private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    }
}

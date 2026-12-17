using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Clio.Simulation;

namespace Clio.Tests
{
    public static class FantasyStoryChecks
    {
        private static int checks;
        public static int Run()
        {
            checks = 0;
            CheckPriorityAndLegacy();
            CheckKnowledgeAndReadOnly();
            CheckEveryBranch();
            CheckHistoryAndRepeat();
            return checks;
        }

        private static Game Create(bool enable)
        {
            Game game = new Game(new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Zholhen") {
                FoundingCulture = CultureTemplateId.Zhol, Pace = HistoryPace.Abstract, Rules = SimulationRules.MobileUnits,
                CulturalPlaceNames = true, SaltEnabled = true, TribesEnabled = true, TerrainTravelEnabled = true,
                BandPersonalitiesEnabled = true, GatheringsEnabled = true, GuidedOpening = true });
            game.EnableGuidedWildlife(); game.EnableGuidedForagerEconomy(); game.EnableGuidedStorage(); game.EnableGuidedCloseContact();
            game.EnableGuidedFantasyPeoples();
            if (enable) game.EnableFantasyRelations();
            return game;
        }

        // Explicit fixtures isolate branch contracts. Real travel/first contact
        // and disk replay are checked by the separate integration harness.
        private static Game Fixture(string key)
        {
            Game game = Create(true); game.Turn = 30;
            Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "peace");
            Set(game, "guidedHouseholdOfferTurn", 100); Set(game, "guidedNextHuntOfferTurn", 100);
            IDictionary states = (IDictionary)Get(game, "guidedFantasy");
            foreach (DictionaryEntry entry in states) { Set(entry.Value, "Met", true); Set(entry.Value, "Chosen", true); }
            Set(game, "guidedContactChosen", true);
            game.Player.Food = 300; game.Player.Wood = 45; game.Player.Salt = 40;
            Call(game, "SetGuidedInfluence", 5); Set(game, "guidedFirstRaidTurn", 8);
            int d = game.GuidedDwarfBandId, e = game.GuidedElfBandId, g = game.GuidedGoblinBandId;
            foreach (int id in game.GuidedFantasyBandIds) Score(game, game.Player.Id, id, 40);
            Array catalog = (Array)Call(game, "FantasyStoryCatalog", d, e, g);
            var choices = (Dictionary<string, string>)Get(game, "fantasyStoryChoices");
            var turns = (Dictionary<string, int>)Get(game, "fantasyStoryTurns");
            foreach (object chapter in catalog)
            {
                string otherKey = (string)Get(chapter, "Key");
                if (otherKey == key) continue;
                choices.Add(otherKey, "aid"); turns.Add(otherKey, 1);
            }
            if (key == "dwarf-fall") game.Bands[d].Population = 0;
            else if (key == "elf-fall") game.Bands[e].Population = 0;
            else if (key == "goblin-fall" || key == "quiet-valley") game.Bands[g].Population = 0;
            else if (key == "dwarf-pass") Score(game, game.Player.Id, d, 10);
            else if (key == "elf-distance") Score(game, game.Player.Id, e, 10);
            else if (key == "dwarf-grievance" || key == "dwarf-peace") War(game, game.Player.Id, d);
            else if (key == "elf-boundary" || key == "elf-peace") War(game, game.Player.Id, e);
            else if (key == "goblin-demand") Score(game, game.Player.Id, g, -10);
            else if (key == "goblin-broken") War(game, game.Player.Id, g);
            else if (key == "broken-roads") War(game, d, e);
            if (key == "woodland-quarrel") Score(game, d, e, 10);
            return game;
        }

        private static void CheckEveryBranch()
        {
            Game seed = Create(true);
            string[] keys = ((Array)Call(seed, "FantasyStoryCatalog", seed.GuidedDwarfBandId, seed.GuidedElfBandId, seed.GuidedGoblinBandId))
                .Cast<object>().Select(s => (string)Get(s, "Key")).ToArray();
            Check(keys.Length >= 24 && keys.Distinct().Count() == keys.Length, "The story graph has distinct substantive chapters.");
            foreach (string key in keys)
            {
                for (int index = 0; index < 3; index++)
                {
                    Game game = Fixture(key); GuidedDecision decision = game.PendingGuidedDecision;
                    Check(decision != null && decision.Id == "fantasy:" + key, "Prerequisites expose " + key + ".");
                    Check(decision.Options.Length == 3, "Each chapter offers three distinct choices.");
                    GuidedDecisionOption option = decision.Options[index];
                    Check(option.Enabled, "A supplied household can use " + key + "/" + option.Id + ".");
                    object story = Call(game, "CurrentFantasyStory");
                    object model = ((Array)Get(story, "Options")).GetValue(index);
                    double food = game.Player.Food, wood = game.Player.Wood, salt = game.Player.Salt;
                    int influence = game.Influence, people = game.Player.Population;
                    GuidedIdeologyPreview preview = game.PreviewGuidedIdeology(decision.Id, option.Id);
                    string before = Snapshot(game);
                    game.ResolveGuidedDecision(decision.Id, "not-an-option");
                    Check(before == Snapshot(game), "Invalid choices do not change the world.");
                    game.ResolveGuidedDecision(decision.Id, option.Id);
                    Check(game.Player.Food == food - (int)Get(model, "Food") && game.Player.Wood == wood - (int)Get(model, "Wood") &&
                        game.Player.Salt == salt - (int)Get(model, "Salt") && game.Influence == influence - (int)Get(model, "InfluenceCost"),
                        "Resources match the offered cost for " + key + "/" + option.Id + ".");
                    Check(game.Player.Population == people + (int)Get(model, "People"), "Survivor choices change population exactly once.");
                    Check(game.GuidedIdeologyState.Consent == preview.After.Consent && game.GuidedIdeologyState.Exploration == preview.After.Exploration &&
                        game.GuidedIdeologyState.Generosity == preview.After.Generosity, "The visible ideology preview is the actual outcome.");
                    Check(game.PendingGuidedDecision == null, "A new story choice does not immediately follow another.");
                    string finished = Snapshot(game);
                    game.ResolveGuidedDecision(decision.Id, option.Id);
                    Check(finished == Snapshot(game), "A completed chapter cannot be paid or rewarded twice.");
                    int band = (int)Get(story, "Band"), other = (int)Get(story, "Other");
                    string action = (string)Get(model, "Action"), between = (string)Get(model, "BetweenAction");
                    if (band >= 0 && game.Bands[band].Population > 0)
                    {
                        FantasyRelationInfo relation = game.FantasyRelationship(game.Player.Id, band);
                        if (action == "war") Check(relation.AtWar, "Declaring war changes real hostility.");
                        if (action == "peace" || (int)Get(model, "Truce") > 0) Check(!relation.AtWar, "Peace or a truce halts real hostility.");
                    }
                    if (between == "peace") Check(!game.FantasyRelationship(band, other).AtWar, "Mediation ends the NPC pair's actual war.");
                    if (key.EndsWith("-fall", StringComparison.Ordinal)) Check(game.Bands[band].Population == 0, "Refugee admission never resurrects a defeated polity.");
                }
            }
        }

        private static void CheckPriorityAndLegacy()
        {
            Game legacy = Create(false); legacy.Turn = 12;
            Set(legacy, "guidedLeadership", "council"); Set(legacy, "guidedSecondAdviser", "stores");
            Set(legacy, "guidedHouseholdOfferTurn", 100); Set(legacy, "guidedNextHuntOfferTurn", 100);
            Check(legacy.PendingGuidedDecision == null, "Old fantasy stories never acquire new event rules implicitly.");
            Game game = Fixture("dwarf-fire"); Set(game, "guidedLeadership", "");
            Check(game.PendingGuidedDecision.Id == "leadership", "The leadership lesson precedes fantasy politics.");
            Set(game, "guidedLeadership", "council"); Set(game, "guidedSecondAdviser", "");
            Check(game.PendingGuidedDecision.Id == "second-adviser", "The second adviser cannot be starved by fantasy chapters.");
            Set(game, "guidedSecondAdviser", "peace");
            IDictionary states = (IDictionary)Get(game, "guidedFantasy"); Set(states[game.GuidedDwarfBandId], "Met", false);
            Check(game.PendingGuidedDecision == null, "Unmet peoples never send story invitations.");
            Set(states[game.GuidedDwarfBandId], "Met", true); game.Bands[game.GuidedDwarfBandId].Population = 0;
            Check(game.PendingGuidedDecision == null, "Dead peoples never send ordinary invitations.");
        }

        private static void CheckKnowledgeAndReadOnly()
        {
            Game game = Fixture("dwarf-craft"); string before = Snapshot(game);
            for (int i = 0; i < 15; i++)
            {
                GuidedDecision decision = game.PendingGuidedDecision;
                game.PreviewGuidedIdeology(decision.Id, "craft"); game.FantasyStorySummary(game.GuidedDwarfBandId);
            }
            Check(before == Snapshot(game), "Repeated event display, summaries and hover previews are read-only.");
            GuidedStorageLimit capacity = game.GuidedStorageCapacity(game.Player.Id);
            game.ResolveGuidedDecision("fantasy:dwarf-craft", "craft");
            GuidedStorageLimit learned = game.GuidedStorageCapacity(game.Player.Id);
            Check(learned.Food > capacity.Food && learned.Wood > capacity.Wood && learned.Salt > capacity.Salt,
                "Craft teaching has a lasting, real carrying-capacity benefit.");
            Game poor = Fixture("goblin-demand"); poor.Player.Food = 5; poor.Player.Salt = 0; Call(poor, "SetGuidedInfluence", 0);
            GuidedDecision offer = poor.PendingGuidedDecision;
            Check(!offer.Options.First(o => o.Id == "tribute").Enabled && !offer.Options.First(o => o.Id == "parley").Enabled && offer.Options.Any(o => o.Enabled),
                "Unaffordable bargains are disabled while a cost-free path remains.");
            string unchanged = Snapshot(poor); poor.ResolveGuidedDecision(offer.Id, "tribute");
            Check(unchanged == Snapshot(poor), "Trying a disabled bargain cannot spend unavailable supplies.");
        }

        private static void CheckHistoryAndRepeat()
        {
            Game first = Fixture("goblin-parley"), second = Fixture("goblin-parley");
            foreach (Game game in new[] { first, second })
            {
                game.ResolveGuidedDecision("fantasy:goblin-parley", "parley");
                Check(game.FantasyStorySummary(game.GuidedGoblinBandId).Contains("Buy time to talk"), "The people page remembers the chosen branch.");
                game.Turn += 2;
                Check(Call(game, "CurrentFantasyStory") == null, "The three-turn story cooldown is enforced.");
            }
            Check(Snapshot(first) == Snapshot(second), "Identical initial state and recorded choices produce identical story outcomes.");
        }

        private static void Score(Game game, int a, int b, int score)
        {
            Call(game, "SetFantasyPeace", a, b, "fixture peace");
            Call(game, "ChangeFantasyRelation", a, b, score - game.FantasyRelationship(a, b).Score, "fixture relationship");
        }
        private static void War(Game game, int a, int b) { Call(game, "SetFantasyWar", a, b, "fixture war"); }
        private static string Snapshot(Game game)
        {
            return game.Turn + ":" + game.Player.Population + ":" + game.Player.Food.ToString("R", CultureInfo.InvariantCulture) + ":" +
                game.Player.Wood.ToString("R", CultureInfo.InvariantCulture) + ":" + game.Player.Salt.ToString("R", CultureInfo.InvariantCulture) + ":" +
                game.Influence + ":" + game.GuidedTrust + ":" + game.GuidedIdeologySummary + ":" +
                String.Join("|", game.FantasyRelationships.Select(r => r.FirstBandId + "/" + r.SecondBandId + "/" + r.Score + "/" + r.AtWar + "/" +
                    r.TruceUntil + "/" + String.Join("~", r.Memories)).ToArray()) + ":" +
                String.Join("|", ((Dictionary<string, string>)Get(game, "fantasyStoryChoices")).OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value).ToArray());
        }
        private static object Get(object instance, string field)
        { return instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(instance); }
        private static void Set(object instance, string field, object value)
        { instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(instance, value); }
        private static object Call(object instance, string method, params object[] values)
        { return instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(instance, values); }
        private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    }
}

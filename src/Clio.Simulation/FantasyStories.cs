using System;
using System.Collections.Generic;
using System.Linq;

namespace Clio.Simulation
{
    // A bounded, deterministic story graph. Inspecting the current choice builds
    // a view only: no rolls, resources, contacts or completed chapters change.
    public sealed partial class Game
    {
        private sealed class FantasyStoryOption
        {
            internal readonly string Id, Title, Body, Action, BetweenAction;
            internal readonly int Food, Wood, Salt, InfluenceCost, Relation, OtherRelation, Between, Trust, Knowledge, People, Truce;
            internal FantasyStoryOption(string id, string title, string body, int food = 0, int wood = 0,
                int salt = 0, int influence = 0, int relation = 0, int otherRelation = 0, int between = 0,
                int trust = 0, int knowledge = 0, int people = 0, string action = "", int truce = 0, string betweenAction = "")
            { Id = id; Title = title; Body = body; Food = food; Wood = wood; Salt = salt; InfluenceCost = influence;
              Relation = relation; OtherRelation = otherRelation; Between = between; Trust = trust; Knowledge = knowledge;
              People = people; Action = action; Truce = truce; BetweenAction = betweenAction; }
        }

        private sealed class FantasyStory
        {
            internal readonly string Key, Title, Body;
            internal readonly int Band, Other;
            internal readonly FantasyStoryOption[] Options;
            internal FantasyStory(string key, string title, string body, int band, int other, params FantasyStoryOption[] options)
            { Key = key; Title = title; Body = body; Band = band; Other = other; Options = options; }
        }

        private readonly Dictionary<string, string> fantasyStoryChoices = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> fantasyStoryTurns = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<int, List<string>> fantasyStoryMemories = new Dictionary<int, List<string>>();
        private int fantasyStoryLastTurn = -10;

        public string FantasyStorySummary(int bandId)
        {
            if (!FantasyRelationsEnabled || !GuidedHasMetPeople(bandId)) return "";
            List<string> memories;
            if (fantasyStoryMemories.TryGetValue(bandId, out memories) && memories.Count > 0)
                return String.Join("\n", memories.Skip(Math.Max(0, memories.Count - 3)).ToArray());
            return PeopleOf(Bands[bandId]) == FantasyPeople.Dwarf ? "The dwarves value useful work and promises kept. Food, craft and safe passes can bind you; broken oaths can divide you." :
                PeopleOf(Bands[bandId]) == FantasyPeople.Elf ? "The elves watch how visitors treat the woods. Shared knowledge and restraint invite a welcome; taking without asking breeds grievances." :
                "The goblins begin as raiders. Strength can deter them, but a paid truce, a difficult parley or repeated fair dealings can change this relationship.";
        }

        private bool FantasyChapterDone(string key) { return fantasyStoryChoices.ContainsKey(key); }
        private bool FantasyChapterAge(string key, int turns)
        { int when; return fantasyStoryTurns.TryGetValue(key, out when) && Turn - when >= turns; }
        private bool FantasyStoryAlive(int id) { return id >= 0 && id < Bands.Count && Bands[id].Population > 0; }
        private bool FantasyStoryKnown(int id) { return id >= 0 && GuidedHasMetPeople(id); }
        private bool FantasyStoryReady(int id) { return FantasyStoryAlive(id) && FantasyStoryKnown(id); }
        private int FantasyStoryScore(int a, int b)
        { var relation = FantasyRelationship(a, b); return relation == null ? 0 : relation.Score; }
        private bool FantasyStoryWar(int a, int b)
        { var relation = FantasyRelationship(a, b); return relation != null && relation.AtWar; }

        private FantasyStory CurrentFantasyStory()
        {
            if (!FantasyRelationsEnabled || !GuidedSocietyEnabled || IsOver || BattleLocked || Turn < 8 || Turn - fantasyStoryLastTurn < 3) return null;
            int d = GuidedDwarfBandId, e = GuidedElfBandId, g = GuidedGoblinBandId;
            foreach (FantasyStory story in FantasyStoryCatalog(d, e, g))
                if (!FantasyChapterDone(story.Key) && FantasyStoryEligible(story.Key, d, e, g)) return story;
            return null;
        }

        private bool FantasyStoryEligible(string key, int d, int e, int g)
        {
            bool dwarf = FantasyStoryReady(d), elf = FantasyStoryReady(e), goblin = FantasyStoryReady(g);
            int ds = dwarf ? FantasyStoryScore(Player.Id, d) : 0, es = elf ? FantasyStoryScore(Player.Id, e) : 0,
                gs = goblin ? FantasyStoryScore(Player.Id, g) : 0;
            switch (key)
            {
                // A fallen people never sends another invitation. Its survivors
                // are a one-time aftermath, without resurrecting its map band.
                case "dwarf-fall": return FantasyStoryKnown(d) && !FantasyStoryAlive(d);
                case "elf-fall": return FantasyStoryKnown(e) && !FantasyStoryAlive(e);
                case "goblin-fall": return FantasyStoryKnown(g) && !FantasyStoryAlive(g);
                case "broken-roads": return dwarf && elf && FantasyStoryWar(d, e);
                case "dwarf-peace": return dwarf && FantasyStoryWar(Player.Id, d) && FantasyChapterAge("dwarf-grievance", 4);
                case "elf-peace": return elf && FantasyStoryWar(Player.Id, e) && FantasyChapterAge("elf-boundary", 4);
                case "goblin-parley": return goblin && GuidedFirstRaidTurn >= 0 && Turn >= GuidedFirstRaidTurn;
                case "dwarf-fire": return dwarf && !FantasyStoryWar(Player.Id, d);
                case "elf-bough": return elf && !FantasyStoryWar(Player.Id, e);
                case "dwarf-grievance": return dwarf && (ds < -15 || FantasyStoryWar(Player.Id, d));
                case "elf-boundary": return elf && (es < -15 || FantasyStoryWar(Player.Id, e));
                case "goblin-demand": return goblin && FantasyChapterAge("goblin-parley", 4) && gs < 25;
                case "common-watch": return dwarf && elf && goblin && ds >= 0 && es >= 0 && FantasyStoryWar(d, g) && FantasyStoryWar(e, g);
                case "woodland-quarrel": return dwarf && elf && FantasyChapterDone("dwarf-fire") && FantasyChapterDone("elf-bough") && FantasyStoryScore(d, e) < 25;
                case "dwarf-craft": return dwarf && ds >= 0 && !FantasyStoryWar(Player.Id, d) && FantasyChapterAge("dwarf-fire", 3);
                case "elf-memory": return elf && es >= 0 && !FantasyStoryWar(Player.Id, e) && FantasyChapterAge("elf-bough", 3);
                case "goblin-splinter": return goblin && !FantasyStoryWar(Player.Id, g) && FantasyChapterAge("goblin-parley", 3);
                case "dwarf-oath": return dwarf && ds >= 30 && !FantasyStoryWar(Player.Id, d) && FantasyChapterAge("dwarf-craft", 3);
                case "elf-sanctuary": return elf && es >= 30 && !FantasyStoryWar(Player.Id, e) && FantasyChapterAge("elf-memory", 3);
                case "dwarf-pass": return dwarf && ds > -15 && ds < 30 && !FantasyStoryWar(Player.Id, d) && FantasyChapterAge("dwarf-fire", 7);
                case "elf-distance": return elf && es > -15 && es < 30 && !FantasyStoryWar(Player.Id, e) && FantasyChapterAge("elf-bough", 7);
                case "goblin-friend": return goblin && gs >= 15 && !FantasyStoryWar(Player.Id, g) && FantasyChapterAge("goblin-splinter", 3);
                case "goblin-broken": return goblin && FantasyStoryWar(Player.Id, g) && FantasyChapterAge("goblin-demand", 4);
                case "dwarf-siege": return dwarf && goblin && ds >= 20 && FantasyStoryWar(d, g) && FantasyChapterAge("dwarf-oath", 3);
                case "elf-hunt": return elf && goblin && es >= 20 && FantasyStoryWar(e, g) && FantasyChapterAge("elf-sanctuary", 3);
                case "crossroads": return dwarf && elf && ds >= 0 && es >= 0 && !FantasyStoryWar(d, e) && FantasyChapterAge("dwarf-fire", 5) && FantasyChapterAge("elf-bough", 5);
                case "four-fires": return dwarf && elf && goblin && ds >= 25 && es >= 25 && gs >= 25 && !FantasyStoryWar(Player.Id, g) && FantasyChapterAge("goblin-friend", 3);
                case "quiet-valley": return dwarf && elf && !FantasyStoryAlive(g) && !FantasyStoryWar(d, e) && FantasyChapterAge("goblin-fall", 3);
            }
            return false;
        }

        private GuidedDecision PendingFantasyStoryDecision()
        {
            FantasyStory story = CurrentFantasyStory(); if (story == null) return null;
            return new GuidedDecision("fantasy:" + story.Key, story.Title, story.Body,
                story.Options.Select(o => new GuidedDecisionOption(o.Id, o.Title, o.Body, FantasyOptionEffect(story, o), FantasyOptionEnabled(o))).ToArray());
        }

        private bool FantasyOptionEnabled(FantasyStoryOption o)
        { return Player.Food >= o.Food && Player.Wood >= o.Wood && Player.Salt >= o.Salt && Influence >= o.InfluenceCost; }

        private string FantasyOptionEffect(FantasyStory story, FantasyStoryOption o)
        {
            List<string> effects = new List<string>();
            List<string> costs = new List<string>();
            if (o.Food > 0) costs.Add(o.Food + " food");
            if (o.Wood > 0) costs.Add(o.Wood + " wood");
            if (o.Salt > 0) costs.Add(o.Salt + " salt");
            if (o.InfluenceCost > 0) costs.Add(o.InfluenceCost + " influence");
            if (costs.Count > 0) effects.Add("Spend " + String.Join(", ", costs.ToArray()));
            if (o.Relation != 0 && FantasyStoryAlive(story.Band)) effects.Add(FantasyStoryPeopleName(story.Band) + " relations " + GuidedAxis(o.Relation));
            if (o.OtherRelation != 0 && FantasyStoryAlive(story.Other)) effects.Add(FantasyStoryPeopleName(story.Other) + " relations " + GuidedAxis(o.OtherRelation));
            if (o.Between != 0) effects.Add("Their mutual relations " + GuidedAxis(o.Between));
            if (o.Trust != 0) effects.Add("Trust " + GuidedAxis(o.Trust));
            if (o.Knowledge == 1) effects.Add("Learn food-keeping capacity: +4 food, +0.25 salt and +0.3 wood per person; does not stack");
            if (o.Knowledge == 2) effects.Add("Learn route-packing capacity: +2 food, +0.25 salt and +0.3 wood per person; does not stack");
            if (o.People > 0) effects.Add(o.People + " survivors join your household, increasing upkeep and carrying capacity");
            if (o.Action == "war") effects.Add("Declare war on " + FantasyStoryPeopleName(story.Band));
            if (o.Action == "peace") effects.Add("End your war with " + FantasyStoryPeopleName(story.Band));
            if (o.Truce > 0) effects.Add(o.Truce + "-turn truce with " + FantasyStoryPeopleName(story.Band));
            if (o.BetweenAction == "peace") effects.Add("End their war");
            if (o.BetweenAction == "war") effects.Add("Provoke war between them");
            if (o.Action == "maps") effects.Add("Exchange remembered place names");
            if (effects.Count == 0) effects.Add("No immediate resource or relationship change; this chapter closes");
            return String.Join(". ", effects.ToArray()) + ".";
        }

        private string FantasyStoryPeopleName(int id)
        { return id < 0 || id >= Bands.Count ? "other people" : PeopleOf(Bands[id]) == FantasyPeople.Dwarf ? "Dwarf" : PeopleOf(Bands[id]) == FantasyPeople.Elf ? "Elf" : "Goblin"; }

        private string ResolveFantasyStory(string decisionId, string optionId)
        {
            FantasyStory story = CurrentFantasyStory();
            if (story == null || decisionId != "fantasy:" + story.Key) return "That chapter is no longer awaiting an answer.";
            FantasyStoryOption option = story.Options.FirstOrDefault(o => o.Id == optionId);
            if (option == null || !FantasyOptionEnabled(option)) return "Those supplies are no longer available.";
            Player.Food -= option.Food; Player.Wood -= option.Wood; Player.Salt -= option.Salt;
            SetGuidedInfluence(Influence - option.InfluenceCost);
            GuidedTrust = Math.Max(0, Math.Min(100, GuidedTrust + option.Trust));
            if (option.Knowledge != 0) guidedStorageKnowledge[Player.Id] = GuidedCarryingKnowledge(Player) | option.Knowledge;
            Player.Population += option.People;
            string reason = story.Title + ": " + option.Title;
            if (FantasyStoryAlive(story.Band))
            {
                ChangeFantasyRelation(Player.Id, story.Band, option.Relation, reason);
                if (option.Action == "war") SetFantasyWar(Player.Id, story.Band, reason);
                else if (option.Action == "peace") SetFantasyPeace(Player.Id, story.Band, reason);
                if (option.Truce > 0) SetFantasyTruce(Player.Id, story.Band, option.Truce, reason);
                if (option.Action == "maps" && CulturalPlaceNames)
                {
                    AdoptPlaces(Player, story.Band, KnownPlaces(story.Band).ToArray(), PlaceAcquisition.Shared);
                    AdoptPlaces(Bands[story.Band], Player.Id, KnownPlaces(Player.Id).ToArray(), PlaceAcquisition.Shared);
                }
            }
            if (FantasyStoryAlive(story.Other)) ChangeFantasyRelation(Player.Id, story.Other, option.OtherRelation, reason);
            if (FantasyStoryAlive(story.Band) && FantasyStoryAlive(story.Other))
            {
                if (option.Between != 0) ChangeFantasyRelation(story.Band, story.Other, option.Between, reason);
                if (option.BetweenAction == "peace") SetFantasyPeace(story.Band, story.Other, reason);
                if (option.BetweenAction == "war") SetFantasyWar(story.Band, story.Other, reason);
            }
            ApplyGuidedIdeologyEffect(decisionId, optionId);
            if (option.Id == "share" || option.Id == "aid" || option.Id == "mercy" || option.Id == "mediate" || option.Id == "peace") GuidedReact("share");
            else if (option.Id == "war" || option.Id == "seize" || option.Id == "threaten") GuidedReact("exclude");
            else if (option.Id == "routes" || option.Id == "teach") GuidedReact("routes");
            fantasyStoryChoices.Add(story.Key, option.Id); fantasyStoryTurns.Add(story.Key, Turn); fantasyStoryLastTurn = Turn;
            RememberFantasyChapter(story.Band, "Turn " + Turn + ": " + reason + ".");
            if (story.Other >= 0) RememberFantasyChapter(story.Other, "Turn " + Turn + ": " + reason + ".");
            NormalizeGuidedStorage(Player);
            return reason + ". " + FantasyOptionEffect(story, option);
        }

        private void RememberFantasyChapter(int id, string text)
        {
            if (id < 0) return;
            List<string> memories; if (!fantasyStoryMemories.TryGetValue(id, out memories))
            { memories = new List<string>(); fantasyStoryMemories.Add(id, memories); }
            memories.Add(text);
        }

        private static GuidedIdeologyValues FantasyStoryIdeologyEffect(string option)
        {
            if (option == "aid" || option == "share" || option == "mercy") return new GuidedIdeologyValues(4, 0, 8);
            if (option == "mediate" || option == "treaty" || option == "peace") return new GuidedIdeologyValues(8, 0, 4);
            if (option == "routes" || option == "teach") return new GuidedIdeologyValues(3, 8, 2);
            if (option == "craft" || option == "guard") return new GuidedIdeologyValues(0, -4, -3);
            if (option == "parley" || option == "trade") return new GuidedIdeologyValues(2, 4, 2);
            if (option == "tribute") return new GuidedIdeologyValues(-3, 0, -2);
            if (option == "war" || option == "raid" || option == "seize" || option == "threaten") return new GuidedIdeologyValues(-8, 0, -6);
            if (option == "refuse" || option == "neutral") return new GuidedIdeologyValues(0, -2, -3);
            return new GuidedIdeologyValues(0, 0, 0);
        }

        private FantasyStory[] FantasyStoryCatalog(int d, int e, int g)
        {
            return new[] {
                new FantasyStory("dwarf-fall", "The last hearth under the hill", "The dwarf band has been destroyed. A few people who escaped its fall ask for a place at your fire. Their old polity cannot be restored by a promise; their skills and memory need not vanish with it.", d, -1,
                    new FantasyStoryOption("mercy", "Welcome the survivors", "Feed five refugees and learn how they pack provisions for difficult journeys.", food: 35, trust: 7, knowledge: 2, people: 5),
                    new FantasyStoryOption("teach", "Keep their knowledge", "Provision their onward journey in exchange for a lesson in food keeping.", food: 20, knowledge: 1),
                    new FantasyStoryOption("refuse", "Keep our own stores", "Your households cannot offer a welcome. The survivors continue without you.", trust: -4)),
                new FantasyStory("elf-fall", "Songs without a home", "The elf band has been destroyed. Survivors bring the names of springs and sheltered paths, but no safe home. Receiving them changes the size and obligations of your own household.", e, -1,
                    new FantasyStoryOption("mercy", "Make room at the fire", "Welcome four survivors and the woodland knowledge they carry.", food: 30, trust: 7, knowledge: 2, people: 4),
                    new FantasyStoryOption("teach", "Carry their remembered paths", "Give provisions for their onward journey and preserve a lesson in travelling lightly.", food: 15, knowledge: 2),
                    new FantasyStoryOption("refuse", "Let them pass", "Offer no shelter; conserve supplies for your own people.", trust: -4)),
                new FantasyStory("goblin-fall", "After the raiding fire goes out", "The goblin band has been destroyed. Beyond the empty camp, three survivors lay down their weapons. Some households remember the raids; others ask whether children must inherit every feud.", g, -1,
                    new FantasyStoryOption("mercy", "Accept their surrender", "Feed and admit three survivors. Their old raiding band remains gone.", food: 25, trust: 4, people: 3),
                    new FantasyStoryOption("aid", "Give food for the road", "Help them leave without requiring your households to live together.", food: 15, trust: 2),
                    new FantasyStoryOption("refuse", "Close the matter", "Let the survivors go without aid. Keep the stores and the old distance.")),
                new FantasyStory("broken-roads", "The road between two enemies", "Dwarves and elves are at war. Travellers no longer trust the paths between their grounds. Both have heard your people speak; a mediation must cost you something if it is to mean more than convenient words.", d, e,
                    new FantasyStoryOption("mediate", "Host a costly reconciliation", "Supply a gathering and ask both sides to stop fighting. Old distrust remains beneath the peace.", food: 60, influence: 2, relation: 12, otherRelation: 12, between: 30, betweenAction: "peace"),
                    new FantasyStoryOption("aid", "Stand with the dwarves", "Supply their households. Elves will remember who fed their enemies.", food: 35, relation: 25, otherRelation: -25, between: -10),
                    new FantasyStoryOption("neutral", "Keep the roads closed", "Refuse to sponsor either side. Their war continues without your intervention.", relation: -5, otherRelation: -5)),
                new FantasyStory("dwarf-peace", "An oath after broken shields", "War has made every dwarf promise sound like a threat. An elder asks whether food and restitution could secure what another raid would only destroy. Peace will end the fighting, not erase its memory.", d, -1,
                    new FantasyStoryOption("peace", "Pay restitution and end the war", "Supply the families hurt by the fighting and agree to peace.", food: 50, wood: 15, relation: 30, action: "peace", truce: 6),
                    new FantasyStoryOption("parley", "Arrange a short armistice", "Pay the cost of messengers; postpone the conflict while distrust remains.", food: 20, relation: 8, truce: 4),
                    new FantasyStoryOption("war", "Let the feud continue", "Reject compensation and keep fighting.", relation: -15, action: "war")),
                new FantasyStory("elf-peace", "A path back through the woods", "The elves offer to hear a promise of restraint. Your people have grievances too. A settlement requires admitting that both households must be able to live here after the last weapon is lowered.", e, -1,
                    new FantasyStoryOption("peace", "Feed the peace gathering", "Offer provisions and accept an end to the war.", food: 50, influence: 1, relation: 30, action: "peace", truce: 6),
                    new FantasyStoryOption("parley", "Ask for time to speak", "Finance a four-turn pause without pretending the feud is settled.", food: 20, relation: 8, truce: 4),
                    new FantasyStoryOption("war", "Reject their terms", "Continue the struggle for these grounds.", relation: -15, action: "war")),
                new FantasyStory("goblin-parley", "A voice beyond the shields", "After your first clash with the goblins, a messenger asks whether a full basket might open a road that blades could not. The elves and dwarves have good reasons to distrust raiders. Even so, this band is capable of making a bargain, and of breaking one.", g, -1,
                    new FantasyStoryOption("parley", "Buy time to talk", "Send provisions with a message: four turns without raids, then judge deeds rather than promises.", food: 30, relation: 30, truce: 4),
                    new FantasyStoryOption("guard", "Keep a guarded distance", "Invest wood in watchfires and reassurance. No bargain is made with the raiders.", wood: 10, trust: 6),
                    new FantasyStoryOption("threaten", "Answer with a warning", "Promise resistance instead of tribute. They hear a challenge.", relation: -15, trust: 2, action: "war")),
                new FantasyStory("dwarf-fire", "Guests at the stone fire", "Dwarf path-keepers invite a practical first bargain. Their high ground offers shelter and remembered passes; your food could keep their skilled hands at work. They judge guests by what they contribute, not by grand claims of friendship.", d, -1,
                    new FantasyStoryOption("aid", "Bring food for the work", "Make a useful contribution and begin a relationship of mutual obligation.", food: 25, relation: 18, trust: 3),
                    new FantasyStoryOption("routes", "Exchange the safe approaches", "Trade remembered place names, keeping obligations modest.", relation: 8, action: "maps"),
                    new FantasyStoryOption("neutral", "Keep separate fires", "Decline the invitation without insult. Let each people keep its own way.")),
                new FantasyStory("elf-bough", "Beneath the listening branches", "Elf scouts ask how your people intend to live beside the deep wood. Their concern is not that you use trees, but that a hungry season can turn a temporary need into a lasting wound. They offer a welcome with obligations.", e, -1,
                    new FantasyStoryOption("share", "Contribute to the woodland gathering", "Bring food rather than placing every demand on the surrounding forest.", food: 25, relation: 18, trust: 3),
                    new FantasyStoryOption("routes", "Listen to their woodland names", "Exchange remembered places and learn before promising more.", relation: 8, action: "maps"),
                    new FantasyStoryOption("neutral", "Remain passing neighbors", "Keep a respectful distance and make no shared commitment.")),
                new FantasyStory("dwarf-grievance", "The weight of an unpaid promise", "Dwarf speakers recount insults and injuries in careful order. Each side remembers the story differently. You can pay to repair a relationship, agree to stay apart, or turn resentment into an open feud.", d, -1,
                    new FantasyStoryOption("aid", "Offer practical restitution", "Repair damaged stores and show that their complaint has been heard.", food: 30, wood: 12, relation: 35, trust: 3),
                    new FantasyStoryOption("neutral", "Agree to keep apart", "Pay messengers for a brief truce. Neither side claims to be a friend.", food: 10, relation: 5, truce: 5),
                    new FantasyStoryOption("war", "Dispute it by force", "Treat their claim as a threat and declare war.", relation: -25, trust: -3, action: "war")),
                new FantasyStory("elf-boundary", "Branches laid across the path", "Elf watchers have marked a boundary with cut branches. They name losses your households dismiss as necessity. This can become an agreement over limits, a costly reconciliation, or a fight over who has the right to remain.", e, -1,
                    new FantasyStoryOption("aid", "Provision a restoration gathering", "Feed the work and accept that their grievance matters.", food: 35, relation: 35, trust: 3),
                    new FantasyStoryOption("neutral", "Accept a season of distance", "Send messengers to arrange five turns without fighting.", food: 10, relation: 5, truce: 5),
                    new FantasyStoryOption("war", "Force the path open", "Reject their boundary and declare war.", relation: -25, trust: -3, action: "war")),
                new FantasyStory("goblin-demand", "The price of an untroubled road", "The goblin chief asks for another delivery. Some call it trade, others tribute. Paying may prevent a raid and build a habit of bargaining; refusing keeps your stores, but the chief's followers expect an answer they can carry home.", g, -1,
                    new FantasyStoryOption("tribute", "Pay for a longer quiet", "Send food and salt in return for six turns without attacks.", food: 40, salt: 8, relation: 25, trust: -3, truce: 6),
                    new FantasyStoryOption("parley", "Offer terms between equals", "Supply a smaller council gathering and ask for peace instead of recurring payment.", food: 20, influence: 1, relation: 35, action: "peace", truce: 5),
                    new FantasyStoryOption("threaten", "Refuse under arms", "Reject the demand and renew the feud.", relation: -15, trust: 3, action: "war")),
                new FantasyStory("common-watch", "Three fires against the raiders", "The dwarves and elves both face goblin raids. Their old differences have not vanished, but neither wants to fight alone. A shared watch could bind three peoples together, or your households could keep their strength for their own defense.", d, e,
                    new FantasyStoryOption("treaty", "Supply a common watch", "Feed messengers and watch parties. Build trust among all three friendly households.", food: 45, wood: 12, relation: 18, otherRelation: 18, between: 20, trust: 5),
                    new FantasyStoryOption("routes", "Share warning routes", "Give influence to a lighter arrangement: remembered paths and agreed warning signals.", influence: 1, relation: 8, otherRelation: 8, between: 10, action: "maps"),
                    new FantasyStoryOption("neutral", "Keep our own watch", "Avoid outside commitments and preserve your stores.", relation: -5, otherRelation: -5)),
                new FantasyStory("woodland-quarrel", "Timber at the edge of the hills", "Dwarves want sound timber for work on the high ground. Elves say the marked trees belong to a place whose future both peoples will need. Each asks you to support its account. The dispute could bind their economies or become the next feud.", d, e,
                    new FantasyStoryOption("mediate", "Contribute timber and host talks", "Use your own stores to give both sides room to compromise.", wood: 20, influence: 1, relation: 10, otherRelation: 10, between: 30),
                    new FantasyStoryOption("trade", "Back the dwarves' claim", "Offer timber and recognize the dwarves' need. Elves remember your choice.", wood: 10, relation: 20, otherRelation: -15, between: -20),
                    new FantasyStoryOption("guard", "Back the woodland boundary", "Spend influence defending the elves' account of the boundary.", influence: 1, relation: -15, otherRelation: 20, between: -20)),
                new FantasyStory("dwarf-craft", "A pack that survives the pass", "Dwarf craftspeople show how provisions can be packed, dried and protected on a long ascent. Teaching takes time and materials. They offer knowledge that will travel with your household, rather than a stockpile you must carry away today.", d, -1,
                    new FantasyStoryOption("craft", "Sponsor the food keepers", "Provide wood and salt for a lasting lesson in carrying preserved provisions.", wood: 15, salt: 10, relation: 12, knowledge: 1),
                    new FantasyStoryOption("teach", "Exchange packing knowledge", "Feed the teachers while they show ways to carry supplies along remembered routes.", food: 30, relation: 10, knowledge: 2),
                    new FantasyStoryOption("wait", "Keep the present arrangements", "Decline this workshop. Preserve supplies for immediate needs.")),
                new FantasyStory("elf-memory", "The paths that leave little trace", "Elf guides distinguish knowing a place from exhausting it. They offer lessons in packing lightly and remembering routes between reliable grounds. A lesson is useful only if your people devote time to carrying it into practice.", e, -1,
                    new FantasyStoryOption("teach", "Feed a season of teaching", "Bring food for the guides and learn to carry more along familiar paths.", food: 30, relation: 12, knowledge: 2),
                    new FantasyStoryOption("routes", "Exchange place memories", "Keep the exchange simple: names, approaches and remembered ground.", relation: 8, action: "maps"),
                    new FantasyStoryOption("wait", "Learn on our own journeys", "Keep supplies and make no new promise.")),
                new FantasyStory("goblin-splinter", "A bargain the raiders can live with", "The goblin band is divided over the quiet road. Some households prefer predictable dealings to dead hunters; others say a chief who stops raiding has become weak. Your response can strengthen the bargain or leave it dependent on fear.", g, -1,
                    new FantasyStoryOption("trade", "Make peace materially useful", "Provide food and wood for a shared working gathering. Let the peaceful faction show a result.", food: 30, wood: 10, relation: 30, action: "peace", truce: 6),
                    new FantasyStoryOption("parley", "Recognize their council", "Spend influence listening without offering tribute. Peace gains a little legitimacy.", influence: 1, relation: 18, action: "peace", truce: 4),
                    new FantasyStoryOption("refuse", "Let them settle it alone", "Avoid involvement in their internal dispute.", relation: -10)),
                new FantasyStory("dwarf-oath", "A promise cut into stone", "Dwarf elders now call you reliable. They offer to mark a pledge that your peoples will feed one another's peace, not merely trade while it is convenient. An oath carries costs now and expectations when danger returns.", d, -1,
                    new FantasyStoryOption("treaty", "Seal an enduring peace", "Supply the oath gathering and accept a relationship of public obligation.", food: 40, salt: 8, relation: 25, trust: 6, action: "peace", truce: 10),
                    new FantasyStoryOption("trade", "Remain dependable partners", "Make a modest contribution without taking the larger oath.", food: 15, relation: 10),
                    new FantasyStoryOption("neutral", "Do not bind our children", "Keep friendship informal, even if the elders find the answer disappointing.", relation: -10)),
                new FantasyStory("elf-sanctuary", "A place beside the quiet spring", "Elf hosts now offer more than safe passage: a place in the story of their home grounds. Their welcome rests on restraint and shared care. A public pact strengthens friendship; a narrower arrangement leaves both peoples freer.", e, -1,
                    new FantasyStoryOption("treaty", "Join the spring gathering", "Bring food and promise peace before both households.", food: 40, relation: 25, trust: 6, action: "peace", truce: 10),
                    new FantasyStoryOption("routes", "Keep a traveller's friendship", "Renew the exchange of paths without a deeper obligation.", relation: 10, action: "maps"),
                    new FantasyStoryOption("neutral", "Keep our own hearth", "Decline the deeper bond while acknowledging the invitation.", relation: -10)),
                new FantasyStory("dwarf-pass", "The toll without a friendship", "Your people and the dwarves have remained useful strangers. They propose a modest agreement: contribute to the difficult approaches and avoid feuds, without pretending to share a common hearth.", d, -1,
                    new FantasyStoryOption("trade", "Pay into the common work", "Make a limited contribution and secure a six-turn quiet.", food: 20, wood: 5, relation: 15, truce: 6),
                    new FantasyStoryOption("routes", "Agree on separate approaches", "Exchange remembered routes and preserve your independence.", relation: 5, action: "maps"),
                    new FantasyStoryOption("refuse", "Accept no obligation", "Keep your stores; the dwarves consider your distance less friendly.", relation: -10)),
                new FantasyStory("elf-distance", "A welcome with clear limits", "The elves do not call you enemies, but neither do they share every shelter. They propose a narrow agreement between neighbors who may never become kin. Peace need not require affection.", e, -1,
                    new FantasyStoryOption("trade", "Contribute to a limited peace", "Supply a small gathering and agree to six turns of quiet.", food: 20, relation: 15, truce: 6),
                    new FantasyStoryOption("routes", "Keep the paths understood", "Exchange remembered names without making a closer commitment.", relation: 5, action: "maps"),
                    new FantasyStoryOption("refuse", "Remain entirely apart", "Refuse even the narrow agreement.", relation: -10)),
                new FantasyStory("goblin-friend", "When a raider keeps a promise", "Enough dealings have ended without theft that the goblin council asks to be treated as a neighbor. Friendship does not make their history disappear, and the other peoples will judge the bargain by what follows. You can give this fragile peace a public form.", g, -1,
                    new FantasyStoryOption("treaty", "Recognize a lasting neighbor", "Feed a joint gathering and end the inherited feud.", food: 45, influence: 1, relation: 30, trust: 3, action: "peace", truce: 10),
                    new FantasyStoryOption("trade", "Keep it a working bargain", "Offer a smaller exchange. Trust grows through use rather than declarations.", food: 20, relation: 15, truce: 6),
                    new FantasyStoryOption("neutral", "Maintain the guarded border", "Keep peace informal and refuse a declaration of friendship.", relation: -8)),
                new FantasyStory("goblin-broken", "The bargain breaks at dawn", "The goblin feud has returned after an earlier chance to bargain. Your households disagree over whether another payment buys time or simply rewards the next threat. A new settlement will be expensive; continued resistance keeps the danger plain.", g, -1,
                    new FantasyStoryOption("peace", "Make one costly settlement", "Offer enough provisions for the goblin council to defend peace to its own raiders.", food: 65, salt: 10, relation: 40, trust: -2, action: "peace", truce: 8),
                    new FantasyStoryOption("guard", "Strengthen our own watch", "Spend wood and salt equipping watch parties and restoring confidence. The war continues.", wood: 15, salt: 5, trust: 10),
                    new FantasyStoryOption("war", "Name them our enemy", "Reject further payments and maintain the feud.", relation: -15, action: "war")),
                new FantasyStory("dwarf-siege", "The oath comes due", "Goblins still threaten the dwarves. Their speakers remind you that a stone oath must mean something when food is short and guards are tired. Your response will determine whether the earlier promise was friendship or ceremony.", d, g,
                    new FantasyStoryOption("aid", "Supply our pledged friends", "Feed the dwarf defense. Goblins hear whose side you have taken.", food: 45, wood: 10, relation: 25, otherRelation: -15, between: -10, trust: 5),
                    new FantasyStoryOption("mediate", "Pay for an armistice", "Spend influence and provisions arranging an end to their fighting.", food: 60, influence: 2, relation: 8, otherRelation: 15, between: 35, betweenAction: "peace"),
                    new FantasyStoryOption("refuse", "Keep the household safe", "Send no supplies. The dwarves remember the limit of your oath.", relation: -30, trust: -4)),
                new FantasyStory("elf-hunt", "Watchers at the woodland edge", "Elf watchers seek help against goblin raiders. They ask for supplies, not dominion over their woods. Others urge you to sponsor a meeting before another watch party fails to come home.", e, g,
                    new FantasyStoryOption("aid", "Supply the woodland watch", "Feed the elf defenders and reaffirm the spring pact.", food: 40, wood: 10, relation: 25, otherRelation: -15, between: -10, trust: 5),
                    new FantasyStoryOption("mediate", "Sponsor a difficult peace", "Pay the messengers and both gatherings; end their war without making them friends.", food: 55, influence: 2, relation: 8, otherRelation: 15, between: 35, betweenAction: "peace"),
                    new FantasyStoryOption("refuse", "Leave their defense to them", "Decline help. The elves measure the earlier welcome against this answer.", relation: -30, trust: -4)),
                new FantasyStory("crossroads", "A gathering between hill and wood", "There is enough peace for dwarves, elves and your people to meet without shields between the fires. A market could make their different needs complementary. It could also remain a small practical exchange, without a claim to unity.", d, e,
                    new FantasyStoryOption("treaty", "Found a shared gathering", "Provide the first stores and strengthen the peace between all three households.", food: 45, wood: 10, salt: 8, relation: 15, otherRelation: 15, between: 20, trust: 4),
                    new FantasyStoryOption("trade", "Keep the exchange modest", "Supply a smaller meeting with fewer obligations.", food: 20, relation: 7, otherRelation: 7, between: 10),
                    new FantasyStoryOption("neutral", "Let them bargain without us", "Keep your supplies and make no commitment.")),
                new FantasyStory("four-fires", "Four fires, one uncertain peace", "You have made friends where there were raiders and found partners in hill and woodland. Yet dwarves and elves still remember what goblins did. Ask for a wider peace only if you are prepared to pay for a gathering where every accusation will be heard.", d, g,
                    new FantasyStoryOption("mediate", "Begin with the hill feud", "Broker peace between dwarves and goblins; woodland peace will still need its own work.", food: 70, influence: 2, relation: 15, otherRelation: 20, between: 45, betweenAction: "peace"),
                    new FantasyStoryOption("trade", "Keep separate friendships", "Supply a modest meeting but refuse to settle other peoples' feuds for them.", food: 25, relation: 5, otherRelation: 8, between: 5),
                    new FantasyStoryOption("neutral", "Promise no common future", "Keep the relationships you have without making a larger claim.")),
                new FantasyStory("quiet-valley", "When the common enemy is gone", "Without the goblin band, dwarves and elves no longer need one another for the same urgent reason. Your people can invest in a peace with its own purpose, accept a looser neighborhood, or turn their suspicion to your advantage.", d, e,
                    new FantasyStoryOption("treaty", "Give peace work of its own", "Supply a joint gathering so friendship outlives the threat that helped create it.", food: 50, influence: 1, relation: 15, otherRelation: 15, between: 25, trust: 5),
                    new FantasyStoryOption("neutral", "Let each people find its way", "Keep supplies and accept that the alliance may loosen.", between: -10),
                    new FantasyStoryOption("seize", "Trade on their suspicions", "Stoke the rivalry to secure dwarf favor. A new war becomes possible.", relation: 15, otherRelation: -25, between: -40, trust: -5))
            };
        }
    }
}

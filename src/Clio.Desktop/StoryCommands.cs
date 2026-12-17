using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    // The recorded command vocabulary shared by live play and save replay.
    // Dispatch does not depend on a window, timers, narration or presentation.
    internal static class StoryCommands
    {
        internal static string Execute(Game target, string command)
        {
            if (command == "enable-guided-foragers") return target.EnableGuidedForagerEconomy();
            if (command == "enable-guided-storage") return target.EnableGuidedStorage();
            if (command == "enable-guided-contact") return target.EnableGuidedCloseContact();
            if (command == "enable-forest-density") return target.EnableForestDensity();
            if (command == "enable-fantasy-peoples") return target.EnableGuidedFantasyPeoples();
            if (command == "enable-fantasy-relations") return target.EnableFantasyRelations();
            if (command == "enable-guided-journeys") return target.EnableGuidedJourneys();
            if (command == "enable-fantasy-commitments") return target.EnableFantasyCommitments();
            if (command == "enable-guided-agriculture") return target.EnableGuidedAgriculture();
            if (command == "enable-guided-harvest-legacy") return target.EnableGuidedHarvestLegacy();
            if (command == "enable-movement-points") return target.EnableMovementPoints();
            if (command == "guided-harvest-open") return target.OpenGuidedHarvestLegacy();
            if (command == "guided-harvest-postpone") return target.PostponeGuidedHarvestLegacy();
            if (command.StartsWith("guided-agriculture:", StringComparison.Ordinal))
                return target.GuidedAgricultureAction(command.Substring(19));
            if (command.StartsWith("guided-journey:", StringComparison.Ordinal))
            {
                if (!target.GuidedJourneysEnabled || command.Length <= 15) throw new InvalidDataException("Invalid journey.");
                return target.GuidedJourney(command.Substring(15));
            }
            if (command.StartsWith("fantasy-commitment:", StringComparison.Ordinal))
            {
                int split = command.LastIndexOf(':');
                if (!target.FantasyCommitmentsEnabled || split <= 19 || split == command.Length - 1)
                    throw new InvalidDataException("Invalid promise.");
                string action = command.Substring(split + 1);
                if (action != "accept" && action != "fulfil" && action != "peace" && action != "abandon")
                    throw new InvalidDataException("Invalid promise action.");
                return target.FantasyCommitmentAction(command.Substring(19, split - 19), action);
            }
            if (command.StartsWith("fantasy-diplomacy:", StringComparison.Ordinal))
            {
                string[] parts = command.Split(':'); int partner;
                if (!target.FantasyRelationsEnabled || parts.Length != 3 || !Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out partner) ||
                    !target.FantasyDiplomacyOptions(partner).Any(o => o.Id == parts[2]))
                    throw new InvalidDataException("Invalid neighboring-people proposal.");
                return target.FantasyDiplomacyAction(partner, parts[2]);
            }
            if (command.StartsWith("guided-select-neighbor:", StringComparison.Ordinal))
                return target.GuidedSelectNeighbor(Int32.Parse(command.Substring(23), CultureInfo.InvariantCulture));
            if (command.StartsWith("guided-neighbor:", StringComparison.Ordinal))
            {
                string action = command.Substring(16);
                if (!target.GuidedForagerEconomy || (action != "gift" && action != "routes" && action != "hospitality" && action != "exclude"))
                    throw new InvalidDataException("Invalid neighboring-band action.");
                return target.GuidedNeighborAction(action);
            }
            if (command.StartsWith("guided-choice:", StringComparison.Ordinal))
            {
                int split = command.LastIndexOf(':');
                if (!target.GuidedForagerEconomy || split <= 14 || split == command.Length - 1)
                    throw new InvalidDataException("Invalid guided decision.");
                return target.ResolveGuidedDecision(command.Substring(14, split - 14), command.Substring(split + 1));
            }
            if (command.StartsWith("guided-direct:", StringComparison.Ordinal))
            {
                string[] parts = command.Split(':'); int household;
                if (!target.GuidedForagerEconomy || parts.Length != 3 || !Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out household) ||
                    (parts[2] != "gather" && parts[2] != "return" && parts[2] != "roam")) throw new InvalidDataException("Invalid household direction.");
                return target.GuidedDirectBand(household, parts[2]);
            }
            if (command == "enable-guided-wildlife") return target.EnableGuidedWildlife();
            if (command == "guided-gather")
            {
                if (!target.GuidedOpening) throw new InvalidDataException("Influence orders require a guided story.");
                return target.GuidedGather();
            }
            if (command.StartsWith("guided-move:", StringComparison.Ordinal))
            {
                int destination;
                if (!target.GuidedOpening || !Int32.TryParse(command.Substring(12), NumberStyles.None, CultureInfo.InvariantCulture, out destination))
                    throw new InvalidDataException("Invalid guided move.");
                return target.GuidedMove(destination);
            }
            if (command == "enable-tactical-battles") return target.EnableTacticalBattles();
            if (command.StartsWith("battle-", StringComparison.Ordinal)) return target.ExecuteBattleCommand(command);
            int bandId; string order;
            if (TryBandCommand(command, out bandId, out order))
            {
                string verb = order.Split(':')[0];
                if (verb != "forage" && verb != "salt" && verb != "wood" && verb != "camp" && verb != "split" && verb != "hunt" && verb != "tame" && verb != "wait" &&
                    verb != "move" && verb != "slaughter" && verb != "attack-animal" && verb != "befriend-animal" && verb != "attack-band" &&
                    verb != "gather-invite" && verb != "gather-aid" && verb != "gather-return") throw new InvalidDataException("Unknown band order.");
                if (verb.StartsWith("gather-", StringComparison.Ordinal)) GatheringCommands.Validate(order);
                return target.IssueBandCommand(bandId, order);
            }
            if (command == "enable-tribes") return target.EnableTribes();
            if (command == "enable-terrain") return target.EnableTerrainTravel();
            if (command == "enable-personalities") return target.EnableBandPersonalities();
            if (command == "enable-gatherings") return target.EnableGatherings();
            if (command == "enable-wood") return target.EnableWood();
            if (command == "enable-livestock") return target.EnableLivestock();
            if (command.StartsWith("slaughter:", StringComparison.Ordinal)) return target.SlaughterHerd(Int32.Parse(command.Substring(10), CultureInfo.InvariantCulture));
            if (command.StartsWith("attack-animal:", StringComparison.Ordinal)) return target.AttackAnimal(Int32.Parse(command.Substring(14), CultureInfo.InvariantCulture));
            if (command.StartsWith("befriend-animal:", StringComparison.Ordinal)) return target.BefriendAnimal(Int32.Parse(command.Substring(16), CultureInfo.InvariantCulture));
            if (command.StartsWith("attack-band:", StringComparison.Ordinal)) return target.AttackBand(Int32.Parse(command.Substring(12), CultureInfo.InvariantCulture));
            if (command == "enable-encounters") return target.EnableUnitEncounters();
            if (command == "enable-place-names") return target.EnableCulturalPlaceNames();
            if (command == "enable-salt") return target.EnableSaltEconomy();
            if (command == "salt") return target.GatherSalt();
            if (command == "wood") return target.GatherWood();
            if (command.StartsWith("move:", StringComparison.Ordinal)) return target.Move(Int32.Parse(command.Substring(5), CultureInfo.InvariantCulture));
            switch (command) { case "forage": return target.Forage(); case "hunt": return target.Hunt(); case "tame": return target.Tame(); case "camp": return target.Camp(); case "split": return target.Split(); case "end": return target.EndTurn(); default: throw new InvalidDataException("Unknown story command."); }
        }

        internal static bool TryBandCommand(string command, out int bandId, out string order)
        {
            bandId = -1; order = command;
            if (!command.StartsWith("band:", StringComparison.Ordinal)) return false;
            int split = command.IndexOf(':', 5);
            if (split < 6 || !Int32.TryParse(command.Substring(5, split - 5), NumberStyles.None, CultureInfo.InvariantCulture, out bandId) || bandId < 0 || split == command.Length - 1)
                throw new InvalidDataException("Invalid band order.");
            order = command.Substring(split + 1); return true;
        }
    }
}

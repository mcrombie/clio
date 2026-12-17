using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private int guidedFantasyRelationBand = -1;
        private int guidedFantasyDiplomacyPage;

        private void OpenGuidedFantasyRelations(int id)
        {
            if (!game.FantasyPeoplesEnabled || game.BattleLocked || !game.GuidedHasMetPeople(id)) return;
            Band band = game.Bands.FirstOrDefault(b => b.Id == id);
            if (band == null) return;
            if (game.FantasyRelationsEnabled)
            {
                if (guidedFantasyRelationBand != id) guidedFantasyDiplomacyPage = 0;
                guidedFantasyRelationBand = id; ResetGuidedNeighborCard(); OpenGuidedPeople(2); return;
            }
            if (game.PeopleOf(band) != FantasyPeople.Goblin && game.GuidedNeighborBandId != id)
            {
                if (commands.Count >= MaximumCommands) return;
                string command = "guided-select-neighbor:" + id.ToString(CultureInfo.InvariantCulture);
                JournalSnapshot before = StoryJournal.Capture(game);
                status = Execute(game, command); commands.Add(command);
                journal.Record(game, before, command, status);
                if (game.GuidedNeighborBandId != id) { OpenGuidedDecision(); return; }
            }
            guidedFantasyRelationBand = id;
            ResetGuidedNeighborCard();
            if (game.PeopleOf(band) != FantasyPeople.Goblin && game.PendingGuidedDecision != null && game.PendingGuidedDecision.Id == "contact")
                OpenGuidedDecision();
            else OpenGuidedPeople(2);
        }

        private void ShowGuidedFantasyPeople(int id)
        {
            Band band = game.Bands.FirstOrDefault(b => b.Id == id && b.Population > 0 && game.Explored.Contains(b.CellId));
            if (band == null) return;
            guidedInspectedNeighbor = id;
            guidedPeople = guidedSupplies = guidedMenu = guidedReport = false;
            guidedAnimalCell = -1; StopFirstAdviserVoice();
            map.SetBounds(campaignSurface);
            map.FitGuidedOpportunity(game, band.CellId, new RectangleF(440, 130, 1090, 680));
            buttons.Clear(); Invalidate();
        }

        private void DrawGuidedFantasyRelations(Graphics g)
        {
            if (game.FantasyRelationsEnabled) { DrawGuidedFantasyDiplomacy(g); return; }
            int[] known = game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople).ToArray();
            if (known.Length == 0)
            {
                Typography.Line(g, "No other people met", new RectangleF(880, 249, 643, 44), 29, MapPaper.Ink, TypeRole.Heading);
                Typography.Draw(g, "Seeing another band on the map is not a meeting. Your people must be on the same hex or neighboring hexes before a relationship begins.",
                    new RectangleF(881, 320, 642, 180), 23, MapPaper.Ink, TypeRole.Body);
                return;
            }
            if (!known.Contains(guidedFantasyRelationBand))
                guidedFantasyRelationBand = known.Contains(game.GuidedNeighborBandId) ? game.GuidedNeighborBandId : known[0];
            // Peaceful records always refer to the relationship selected in the
            // replayable simulation; inspecting goblins needs no partner change.
            if (game.PeopleOf(game.Bands[guidedFantasyRelationBand]) != FantasyPeople.Goblin && guidedFantasyRelationBand != game.GuidedNeighborBandId)
                guidedFantasyRelationBand = known.Contains(game.GuidedNeighborBandId) ? game.GuidedNeighborBandId : known[0];
            float width = 643f / known.Length;
            for (int i = 0; i < known.Length; i++)
            {
                int id = known[i];
                GuidedButton(g, UnitArt.PeopleLabel(game.PeopleOf(game.Bands[id])), new RectangleF(881 + i * width, 237, width - 9, 41),
                    delegate { OpenGuidedFantasyRelations(id); }, "Read your relationship with these people.", true, null, guidedFantasyRelationBand == id);
            }
            Band other = game.Bands[guidedFantasyRelationBand];
            FantasyPeople people = game.PeopleOf(other);
            bool hostile = people == FantasyPeople.Goblin;
            UnitArt.DrawPeopleEmblem(g, people, game.TribeOf(other.Id), new RectangleF(882, 296, 41, 45), true);
            Typography.Line(g, other.Name, new RectangleF(938, 296, 590, 39), 27, MapPaper.Ink, TypeRole.Heading, true);
            string summary = hostile ? (other.Population > 0 ? "Hostile goblin raiders. They pursue your people and attack at close range." : "This goblin raiding band has been defeated.") : game.GuidedRelationshipSummary;
            GuidedFittedText(g, summary, new RectangleF(882, 350, 642, 73), 21, 18, hostile ? MapPaper.Russet : MapPaper.Ink, TypeRole.Body);
            Art.Line(g, MapPaper.Rule, .8f, 880, 440, 1544, 440);
            Typography.Label(g, hostile ? "Raids and defense" : "What each people remembers", new RectangleF(881, 455, 638, 24), 12, MapPaper.Russet);
            string memory = hostile ? "Goblins roam across different terrain. Keep your people supplied and be ready to defend, retreat or auto-resolve when a battle begins. They do not accept peaceful exchanges." :
                game.GuidedRelationMemories.Length == 0 ? "Your shared history is just beginning." : String.Join("\n\n", game.GuidedRelationMemories.Reverse().Take(2).ToArray());
            GuidedFittedText(g, memory, new RectangleF(882, 492, 642, 109), 20, 17, MapPaper.MutedInk, TypeRole.Body);
            if (!hostile)
            {
                var options = game.GuidedNeighborOptions;
                for (int i = 0; i < Math.Min(4, options.Length); i++)
                {
                    var option = options[i];
                    string command = "guided-neighbor:" + option.Id;
                    GuidedButton(g, option.Title, new RectangleF(881 + (i % 2) * 333, 614 + (i / 2) * 60, 321, 49),
                        delegate { RunGuidedCommand(command); }, option.Description + " " + option.Effect, option.Enabled && !GuidedDecisionPending);
                }
            }
            int inspected = other.Id;
            bool visible = other.Population > 0 && game.Explored.Contains(other.CellId);
            GuidedButton(g, "Show on map", new RectangleF(881, 751, 218, 43), delegate { ShowGuidedFantasyPeople(inspected); },
                visible ? "Locate their actual unit without moving your people." : "Their living unit is not currently on mapped land.", visible);
            Typography.Draw(g, hostile ? "Hostile encounters begin only when the units are close enough on the map." : "Exchanges need one influence and meeting distance. Hover for costs and consequences.",
                new RectangleF(1122, 751, 402, 66), 17, MapPaper.MutedInk, TypeRole.Annotation);
        }

        private void DrawGuidedFantasyDiplomacy(Graphics g)
        {
            int[] known = game.GuidedFantasyBandIds.Where(game.GuidedHasMetPeople).ToArray();
            if (known.Length == 0)
            {
                Typography.Line(g, "No other people met", new RectangleF(880, 249, 643, 44), 29, MapPaper.Ink, TypeRole.Heading);
                Typography.Draw(g, "Relationships begin with a real meeting. Reach the same hex or a neighboring hex to learn another people's name and intentions.",
                    new RectangleF(881, 320, 642, 180), 23, MapPaper.Ink, TypeRole.Body);
                return;
            }
            if (!known.Contains(guidedFantasyRelationBand)) { guidedFantasyRelationBand = known[0]; guidedFantasyDiplomacyPage = 0; }
            float width = 643f / known.Length;
            for (int i = 0; i < known.Length; i++)
            {
                int id = known[i];
                GuidedButton(g, UnitArt.PeopleLabel(game.PeopleOf(game.Bands[id])), new RectangleF(881 + i * width, 237, width - 9, 39),
                    delegate { OpenGuidedFantasyRelations(id); }, "Read this people's relationship and shared history. No influence is spent.", true, null, guidedFantasyRelationBand == id);
            }
            Band other = game.Bands[guidedFantasyRelationBand];
            var relation = game.FantasyRelationship(game.Player.Id, other.Id);
            UnitArt.DrawPeopleEmblem(g, game.PeopleOf(other), game.TribeOf(other.Id), new RectangleF(882, 290, 39, 43), true);
            Typography.Line(g, other.Name, new RectangleF(937, 293, 584, 37), 27, MapPaper.Ink, TypeRole.Heading, true);
            string statusText = GuidedFantasyRelationStatus(other.Id);
            Typography.Line(g, statusText, new RectangleF(883, 337, 642, 28), 19,
                relation != null && relation.AtWar ? MapPaper.Russet : MapPaper.Ink, TypeRole.Body, true);

            string story = game.FantasyStorySummary(other.Id);
            if (String.IsNullOrEmpty(story)) story = game.FantasyPeopleStorySummary(other.Id);
            DrawGuidedFantasyRecordText(g, story, new RectangleF(882, 379, 642, 75), 20, 17, MapPaper.Ink);
            Typography.Label(g, "What your peoples remember", new RectangleF(883, 466, 641, 22), 12, MapPaper.Russet);
            string memories = relation == null || relation.Memories.Length == 0 ? "Your shared history is just beginning." :
                String.Join("\n", relation.Memories.Reverse().Take(2).ToArray());
            DrawGuidedFantasyRecordText(g, memories, new RectangleF(883, 494, 640, 68), 18, 16, MapPaper.MutedInk);

            string[] pairs = game.FantasyRelationships.Where(r => known.Contains(r.FirstBandId) && known.Contains(r.SecondBandId))
                .Select(r => UnitArt.PeopleLabel(game.PeopleOf(game.Bands[r.FirstBandId])) + " / " +
                    UnitArt.PeopleLabel(game.PeopleOf(game.Bands[r.SecondBandId])) + ": " + r.Status +
                    (r.TruceUntil >= game.Turn ? " through turn " + r.TruceUntil : "")).ToArray();
            DrawGuidedFantasyRecordText(g, pairs.Length == 0 ? "Meet more peoples to learn how they relate to one another." : String.Join("\n", pairs),
                new RectangleF(883, 578, 640, 58), 17, 15, MapPaper.MutedInk);

            GuidedDecisionOption[] options = game.FantasyDiplomacyOptions(other.Id);
            int pageCount = Math.Max(1, (options.Length + 3) / 4);
            guidedFantasyDiplomacyPage = Math.Max(0, Math.Min(pageCount - 1, guidedFantasyDiplomacyPage));
            for (int i = 0; i < 4; i++)
            {
                int optionIndex = guidedFantasyDiplomacyPage * 4 + i;
                if (optionIndex >= options.Length) break;
                GuidedDecisionOption option = options[optionIndex];
                string command = "fantasy-diplomacy:" + other.Id.ToString(CultureInfo.InvariantCulture) + ":" + option.Id;
                GuidedButton(g, option.Title, new RectangleF(881 + i % 2 * 333, 649 + i / 2 * 49, 321, 41),
                    delegate { RunGuidedCommand(command); }, option.Description + " " + option.Effect +
                        (GuidedDecisionPending ? " Resolve the current decision first." : ""), option.Enabled && !GuidedDecisionPending && !game.BattleLocked);
            }
            if (pageCount > 1)
            {
                GuidedButton(g, "Previous", new RectangleF(881, 755, 110, 34), delegate { guidedFantasyDiplomacyPage--; }, "Previous diplomatic proposals.", guidedFantasyDiplomacyPage > 0);
                Typography.Line(g, (guidedFantasyDiplomacyPage + 1) + " / " + pageCount, new RectangleF(1000, 756, 62, 31), 18, MapPaper.MutedInk, TypeRole.Body, true, StringAlignment.Center);
                GuidedButton(g, "Next", new RectangleF(1070, 755, 91, 34), delegate { guidedFantasyDiplomacyPage++; }, "More diplomatic proposals, including war and defense.", guidedFantasyDiplomacyPage + 1 < pageCount);
            }
            int inspected = other.Id; bool visible = other.Population > 0 && game.Explored.Contains(other.CellId);
            GuidedButton(g, "Show on map", new RectangleF(1310, 755, 214, 34), delegate { ShowGuidedFantasyPeople(inspected); },
                visible ? "Locate their observed band without moving your people." : "Their living band is not currently on mapped land.", visible);
            if (game.FantasyCommitmentsEnabled && game.Turn >= 8)
            {
                GuidedButton(g, "Promises", new RectangleF(881, 798, 156, 30), delegate { OpenGuidedCommitments(inspected); },
                    "Optional shared goals: read the cost, destination and deadline before making a promise.");
                Typography.Line(g, "Hover proposals for costs and consequences.", new RectangleF(1052, 798, 472, 27), 16, MapPaper.MutedInk, TypeRole.Annotation, true);
            }
            else Typography.Line(g, "Hover over a proposal for its price, consequences and availability.", new RectangleF(883, 798, 641, 27), 16, MapPaper.MutedInk, TypeRole.Annotation, true);
        }

        private string GuidedFantasyRelationStatus(int bandId)
        {
            var relation = game.FantasyRelationship(game.Player.Id, bandId);
            if (relation == null) return "No relationship recorded.";
            return relation.Status + " / regard " + relation.Score.ToString("+0;-0;0", CultureInfo.InvariantCulture) +
                (relation.TruceUntil >= game.Turn ? " / truce through turn " + relation.TruceUntil : "");
        }

        private void DrawGuidedFantasyRecordText(Graphics g, string text, RectangleF bounds, float preferred, float minimum, Color color)
        {
            if (String.IsNullOrEmpty(text)) return;
            GuidedFittedText(g, text, bounds, preferred, minimum, color, TypeRole.Body);
            buttons.Add(new UiButton(bounds, delegate { }) { Tip = text });
        }
    }
}

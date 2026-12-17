using System;
using System.Drawing;
using System.Linq;
using Clio.Simulation;

namespace Clio.Desktop
{
    public sealed partial class GameForm
    {
        private int guidedInspectedNeighbor = -1;
        private void ResetGuidedNeighborCard() { guidedInspectedNeighbor = -1; }
        private bool IsGuidedFantasyBand(int bandId)
        { return game.FantasyPeoplesEnabled && game.GuidedFantasyBandIds.Contains(bandId); }
        private bool GuidedNeighborVisible
        {
            get { return game.GuidedCloseContactEnabled && game.GuidedNeighborBandId >= 0 &&
                game.Bands[game.GuidedNeighborBandId].Population > 0 && game.Explored.Contains(game.Bands[game.GuidedNeighborBandId].CellId); }
        }

        private bool TryGuidedBandClick(PointF point)
        {
            if (!game.GuidedCloseContactEnabled) return false;
            int id = map.PickBand(point.X, point.Y);
            if (id < 0 || (game.FantasyPeoplesEnabled ? !IsGuidedFantasyBand(id) : id != game.GuidedNeighborBandId)) return false;
            Band band = game.Bands.FirstOrDefault(b => b.Id == id && b.Population > 0 && game.Explored.Contains(b.CellId));
            if (band == null) return false;
            guidedInspectedNeighbor = id; guidedReport = guidedSupplies = guidedMenu = guidedPeople = false;
            guidedAnimalCell = -1; StopFirstAdviserVoice(); Invalidate(); return true;
        }

        private void ShowGuidedNeighbor()
        {
            if (!GuidedNeighborVisible) return;
            guidedInspectedNeighbor = game.GuidedNeighborBandId;
            guidedPeople = guidedSupplies = guidedMenu = guidedReport = false;
            guidedAnimalCell = -1; StopFirstAdviserVoice();
            map.SetBounds(campaignSurface);
            map.FitGuidedOpportunity(game, game.Bands[guidedInspectedNeighbor].CellId, new RectangleF(440, 130, 1090, 680));
            buttons.Clear(); Invalidate();
        }

        private void DrawGuidedNeighborCard(Graphics g)
        {
            if (guidedInspectedNeighbor < 0 || guidedReport || guidedPeople || guidedSupplies || guidedMenu || guidedAnimalCell >= 0) return;
            Band other = game.Bands.FirstOrDefault(b => b.Id == guidedInspectedNeighbor && b.Population > 0 && game.Explored.Contains(b.CellId));
            if (other == null) { guidedInspectedNeighbor = -1; return; }
            bool fantasy = IsGuidedFantasyBand(other.Id);
            FantasyPeople people = fantasy ? game.PeopleOf(other) : FantasyPeople.Human;
            bool met = fantasy ? game.GuidedHasMetPeople(other.Id) : other.Id != game.GuidedNeighborBandId || game.GuidedContactMade;
            bool near = game.GuidedBandsWithinMeetingDistance(game.Player.Id, other.Id);
            string text;
            if (fantasy)
            {
                text = (met ? other.Population + " people in this band. " : "") +
                    (game.FantasyRelationsEnabled ? met ? GuidedFantasyRelationStatus(other.Id) + ". " + game.FantasyPeopleStorySummary(other.Id) :
                        "An observed band whose intentions and relationships are not yet known." : game.GuidedFantasyPeopleSummary(other.Id));
                text += near ? "\n\nYour bands are within one hex of each other." : "\n\nThey are more than one hex away.";
            }
            else
            {
                text = met ? other.Population + " people. " : "A moving band with its own paths and needs. ";
                text += near ? "Your bands are within one hex: close enough to meet." : "They are more than one hex away. Seeing their counter does not begin a meeting.";
            }
            float bodySize = fantasy ? 17 : 19;
            float bodyHeight = fantasy ? Math.Max(112, (float)Math.Ceiling(g.MeasureString(text, Typography.Font(TypeRole.Body, bodySize), 343).Height) + 6) : 91;
            float top = fantasy ? 774 - bodyHeight - 78 : 605;
            GuidedSheet(g, new RectangleF(24, top, 388, 853 - top));
            Color ink = UnitArt.MapIdentity(game.TribeOf(other.Id));
            UnitArt.DrawPeopleEmblem(g, people, game.TribeOf(other.Id), new RectangleF(44, top + 20, 35, 40), true);
            string title = fantasy ? UnitArt.PeopleLabel(people) + (met ? " / " + other.Name : "") : met ? other.Name : "Other people";
            Typography.Line(g, title, new RectangleF(91, top + 21, 272, 36), 25, ink, TypeRole.Heading, true);
            GuidedButton(g, "\u00d7", new RectangleF(366, top + 12, 29, 29), ResetGuidedNeighborCard, "Close these people's map details.");
            Typography.Draw(g, text, new RectangleF(45, top + 78, 343, bodyHeight), bodySize, MapPaper.Ink, TypeRole.Body);
            bool meeting = game.PendingGuidedDecision != null && game.PendingGuidedDecision.Id == "contact" &&
                (!fantasy || !game.FantasyRelationsEnabled && other.Id == game.GuidedNeighborBandId);
            GuidedButton(g, fantasy && people == FantasyPeople.Goblin && !game.FantasyRelationsEnabled ? "Hostile relations" : meeting ? "Meet these people" : "Relations",
                new RectangleF(45, 792, 342, 40), delegate { guidedInspectedNeighbor = -1;
                    if (fantasy) OpenGuidedFantasyRelations(other.Id);
                    else if (game.PendingGuidedDecision != null && game.PendingGuidedDecision.Id == "contact") OpenGuidedDecision(); else OpenGuidedPeople(2); },
                fantasy && people == FantasyPeople.Goblin && !game.FantasyRelationsEnabled ? "Read about these hostile raiders. Goblins do not offer peaceful exchanges." :
                    "Read the relationship or return to the pending first meeting. No influence is spent.", met);
        }
    }
}

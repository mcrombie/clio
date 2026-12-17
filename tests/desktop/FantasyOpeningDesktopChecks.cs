using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Offscreen integration fixtures. All saves, preferences and images stay inside
// the supplied artifact directory; no window or audio playback is requested.
internal static class FantasyOpeningDesktopChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static int checks;
    private static string output, preferences;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length != 1) throw new ArgumentException("Supply an artifact directory.");
            output = Path.GetFullPath(args[0]); Directory.CreateDirectory(output);
            preferences = Path.Combine(output, "advisers-fixture.txt");
            File.WriteAllText(preferences, "High"); File.WriteAllText(Path.Combine(output, "voice-muted.txt"), "true");
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (GameForm form = NewForm())
            {
                Game game = GameOf(form);
                Check(game.Turn == 1 && game.ForestDensityEnabled && game.FantasyPeoplesEnabled,
                    "ResetGuidedPresentation enables the new forest and fantasy rules for a new opening.");
                Check(game.Bands.Count(b => b.Population > 0 && b.Id != game.Player.Id) == 3 && game.GuidedFantasyBandIds.Length == 3,
                    "The desktop starts with exactly three other peoples.");
                Check(game.GuidedFantasyBandIds.Select(id => game.PeopleOf(game.Bands[id])).Distinct().Count() == 3,
                    "Dwarves, elves and goblins are distinct desktop world units.");
                Render(form, "01-opening.png");
                string openingPath = Path.Combine(output, "opening-v19.clio"); Call(form, "WriteStory", openingPath);
                CheckLegacyReplay(openingPath);
                while (!game.BattleLocked && game.Turn < 12)
                {
                    ResolveChoices(form);
                    if (game.Influence > 0 && game.Player.Food < game.Upkeep(game.Player) * 4) Run(form, "guided-gather");
                    ResolveChoices(form); int turn = game.Turn; Run(form, "end");
                    Check(game.Turn == turn + 1, "A completed guided end command advances one turn.");
                }
                Check(game.BattleLocked && game.Turn >= 7 && game.Turn <= 10, "The default opening reaches its first incoming battle on turns seven through ten.");
                Check(game.Battle.AttackerId == game.GuidedGoblinBandId && !game.Battle.PlayerAttacking && game.Battle.Phase == BattlePhase.Deployment,
                    "Goblin raiders open the actual tactical deployment screen.");
                Check(game.GuidedBandsWithinMeetingDistance(game.Player.Id, game.GuidedGoblinBandId), "The raiders physically reach meeting distance.");
                Render(form, "06-first-goblin-battle.png");
                Check((bool)Property(form, "BattleOverlayActive") && Field(form, "battleRenderer") != null,
                    "The battle renderer has screen priority over the guided map.");
                Check(Buttons(form).Any(b => ((string)Field(b, "Tip") ?? "").Contains("same tactical rules")),
                    "The rendered battle exposes its automatic-resolution control.");
                string deployment = Snapshot(game); int commandCount = Commands(form).Count;
                Run(form, "guided-gather"); Run(form, "end");
                Check(Snapshot(game) == deployment && Commands(form).Count == commandCount,
                    "The desktop blocks gather and end-turn commands while deployment owns the screen.");
                game.GuidedGather(); game.EndTurn();
                Check(Snapshot(game) == deployment, "Simulation commands cannot bypass the battle lock.");
                RoundTrip(form, "deployment-v19.clio");
                int battleTurn = game.Turn;
                Press(form, Keys.A);
                Check(game.Battle != null && game.Battle.Phase == BattlePhase.Finished && Commands(form).Last() == "battle-auto",
                    "The real A key handler dispatches battle-auto instead of a guided-world action.");
                Check(game.Battle.Result.PlayerLosses < 12 && game.Player.Population > 0,
                    "The beginner can survive automatic defense through the real tactical rules.");
                Render(form, "07-goblin-battle-result.png");
                RoundTrip(form, "battle-result-v19.clio");
                Press(form, Keys.Space);
                Check(!game.BattleLocked && game.Turn == battleTurn && Commands(form).Last() == "battle-close",
                    "Space closes the result without ending another world turn.");
                ResolveChoices(form);
                int influence = game.Influence; Press(form, Keys.F);
                Check(game.Influence == influence - 1 && Commands(form).Last() == "guided-gather",
                    "After battle, F again issues an ordinary guided gathering order.");
                ResolveChoices(form); Press(form, Keys.Space);
                Check(game.Turn == battleTurn + 1 && Commands(form).Last() == "end", "After battle, Space advances the world again.");
                RoundTrip(form, "after-battle-v19.clio");
                Check(!form.Visible, "The integration form never opens a player window.");
            }
            RenderPeopleFixtures();
            Console.WriteLine("PASS fantasy opening desktop: " + checks + " checks; new ecology and peoples, real incoming battle, keyboard routing, V19 replay and V18 isolation.");
            Console.WriteLine("Artifacts: " + output);
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static GameForm NewForm()
    {
        ConstructorInfo constructor = typeof(GameForm).GetConstructor(Members, null, new[] { typeof(string) }, null);
        GameForm form = (GameForm)constructor.Invoke(new object[] { preferences });
        form.ClientSize = new Size(1600, 960); Call(form, "ResetGuidedPresentation");
        Set(Field(form, "map"), "AnimateUnits", false);
        return form;
    }

    private static void CheckLegacyReplay(string openingPath)
    {
        string[] fresh = File.ReadAllLines(openingPath);
        int separator = Array.IndexOf(fresh, "");
        Check(separator > 0 && fresh[0] == "CLIO-STORY-19", "WriteStory emits the V19 header.");
        List<string> legacy = fresh.Take(separator + 1).ToList(); legacy[0] = "CLIO-STORY-18";
        legacy.AddRange(fresh.Skip(separator + 1).Where(c => c != "enable-forest-density" && c != "enable-fantasy-peoples"));
        // Derive the fixture before any gameplay. Its later outcomes must be
        // computed under old rules, never stripped from a new-rule history.
        string path = Path.Combine(output, "legacy-v18.clio"); File.WriteAllLines(path, legacy);
        using (GameForm old = NewForm())
        {
            Call(old, "ReadStory", path); Game game = GameOf(old);
            Check(!game.ForestDensityEnabled && !game.FantasyPeoplesEnabled && game.Bands.Count == 2 && game.Bands[1].Ancestry == Ancestry.Human,
                "Loading V18 preserves its human neighbor and legacy forest rules even at turn one.");
            Call(old, "ResetGuidedPresentation");
            Check(!game.ForestDensityEnabled && !game.FantasyPeoplesEnabled && game.Bands.Count == 2,
                "Resetting a loaded legacy presentation cannot inject the three fantasy neighbors.");
            Run(old, "end"); Run(old, "guided-gather"); Run(old, "end");
            string expected = Snapshot(game);
            Call(old, "WriteStory", path);
            string[] continued = File.ReadAllLines(path); continued[0] = "CLIO-STORY-18"; File.WriteAllLines(path, continued);
            using (GameForm restored = NewForm())
            {
                Call(restored, "ReadStory", path);
                Check(Snapshot(GameOf(restored)) == expected, "V18 gameplay replays exactly with its legacy ecology and band roster.");
                Check(!Commands(restored).Contains("enable-forest-density") && !Commands(restored).Contains("enable-fantasy-peoples"),
                    "Loading an old story does not record either new opt-in.");
            }
        }
    }

    private static void RoundTrip(GameForm form, string file)
    {
        string before = Snapshot(GameOf(form)); string path = Path.Combine(output, file); Call(form, "WriteStory", path);
        Check(File.ReadLines(path).First() == "CLIO-STORY-19", "The fixture saves in V19.");
        using (GameForm restored = NewForm())
        {
            Call(restored, "ReadStory", path);
            Check(before == Snapshot(GameOf(restored)), "V19 reconstructs all people, resources, locations and battle details for " + file + ".");
            Check(Commands(form).SequenceEqual(Commands(restored)), "V19 retains the exact command log.");
        }
    }

    private static void RenderPeopleFixtures()
    {
        using (GameForm form = NewForm())
        {
            Run(form, "end"); Run(form, "guided-gather"); Run(form, "end");
            Game game = GameOf(form); object map = Field(form, "map");
            foreach (int id in new[] { game.GuidedElfBandId, game.GuidedDwarfBandId, game.GuidedGoblinBandId })
            {
                Band band = game.Bands[id];
                // Explicit review fixture: expose this existing band's local
                // ground, leaving its identity and actual position untouched.
                HashSet<int> visible = new HashSet<int> { band.CellId };
                for (int ring = 0; ring < 4; ring++) foreach (int cell in visible.ToArray())
                    foreach (int next in game.World.Cells[cell].Neighbors) visible.Add(next);
                game.Explored.UnionWith(visible);
                Set(form, "guidedReport", false); Set(form, "guidedInspectedNeighbor", -1);
                Set(map, "Zoom", 14d); Call(map, "Focus", game.World.Cells[band.CellId]);
                if (game.PeopleOf(band) == FantasyPeople.Elf) Render(form, "02-dense-forest.png");
                else Render(form, null);
                object target = ((IEnumerable)Field(map, "bandTargets")).Cast<object>().FirstOrDefault(t =>
                    (int)t.GetType().GetProperty("Item2").GetValue(t, null) == id);
                Check(target != null, "An observed " + game.PeopleOf(band) + " counter is selectable.");
                RectangleF bounds = (RectangleF)target.GetType().GetProperty("Item1").GetValue(target, null);
                Check((bool)Call(form, "TryGuidedBandClick", new PointF(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2)),
                    "The " + game.PeopleOf(band) + " counter opens its own card.");
                Check((int)Field(form, "guidedInspectedNeighbor") == id, "The card keeps the selected species identity.");
                string name = game.PeopleOf(band) == FantasyPeople.Elf ? "03-elf-neighbor.png" :
                    game.PeopleOf(band) == FantasyPeople.Dwarf ? "04-dwarf-neighbor.png" : "05-goblin-neighbor.png";
                Render(form, name);
                Check(!game.GuidedHasMetPeople(id), "Remote inspection does not fabricate first contact.");
            }
            Check((bool)Property(Field(form, "firstAdviserVoice"), "Muted"), "Only the fixture's muted voice preference is used.");
        }
    }

    private static void ResolveChoices(GameForm form)
    {
        Game game = GameOf(form);
        for (int guard = 0; guard < 12 && game.PendingGuidedDecision != null; guard++)
        {
            GuidedDecision decision = game.PendingGuidedDecision;
            string preferred = decision.Id == "leadership" ? "council" : decision.Id == "second-adviser" ? "stores" :
                decision.Id.StartsWith("surplus:", StringComparison.Ordinal) ? "fresh" :
                decision.Id.StartsWith("households:", StringComparison.Ordinal) ? "together" :
                decision.Id.StartsWith("hunt:", StringComparison.Ordinal) ? "leave" : "routes";
            GuidedDecisionOption option = decision.Options.FirstOrDefault(o => o.Enabled && o.Id == preferred) ?? decision.Options.First(o => o.Enabled);
            Run(form, "guided-choice:" + decision.Id + ":" + option.Id);
        }
        Check(game.PendingGuidedDecision == null, "All current council decisions accept their recorded choices.");
    }

    private static string Snapshot(Game game)
    {
        StringBuilder text = new StringBuilder();
        text.Append(game.Turn).Append('|').Append(game.Influence).Append('|').Append(game.Player.Id).Append('|')
            .Append(game.ForestDensityEnabled).Append('|').Append(game.FantasyPeoplesEnabled).Append('|').Append(game.TacticalBattlesEnabled).Append('|')
            .Append(game.GuidedFirstRaidTurn).Append('|').Append(game.GuidedNeighborBandId).Append('|').Append(game.GuidedContactMade).Append('|');
        foreach (Band band in game.Bands)
        {
            text.Append(band.Id).Append(':').Append(band.CellId).Append(':').Append(band.Population).Append(':').Append(band.LanguageId).Append(':')
                .Append(band.Ancestry).Append(':').Append(band.Name).Append(':').Append(game.TribeOf(band.Id)).Append(':')
                .Append(game.GuidedHasMetPeople(band.Id)).Append(':').Append(game.GuidedPeopleHomeCell(band.Id)).Append(':');
            AppendNumbers(text, band.Food, band.Wood, band.Salt, band.Cohesion);
        }
        foreach (Beast beast in game.Beasts)
            text.Append(beast.Id).Append(':').Append(beast.CellId).Append(':').Append(beast.Count).Append(':').Append(beast.Kind).Append(';');
        text.Append(String.Join(",", game.Explored.OrderBy(id => id))).Append('|').Append(game.GuidedRelationshipSummary).Append('|')
            .Append(String.Join("~", game.GuidedRelationMemories)).Append('|');
        foreach (ChronicleEntry entry in game.Chronicle) text.Append(entry.Turn).Append(':').Append(entry.Text).Append('|');
        BattleState battle = game.Battle;
        if (battle != null)
        {
            text.Append(battle.Id).Append(':').Append(battle.Turn).Append(':').Append(battle.Phase).Append(':').Append(battle.Round).Append(':')
                .Append(battle.AttackerId).Append(':').Append(battle.DefenderId).Append(':').Append(battle.PlayerAttacking).Append(':')
                .Append(battle.CenterCellId).Append(':').Append(battle.EndTurnPending).Append('|');
            foreach (BattleFormation piece in battle.Formations)
            {
                text.Append(piece.Id).Append(':').Append(piece.Side).Append(':').Append(piece.SourceKind).Append(':').Append(piece.SourceId).Append(':')
                    .Append(piece.CellId).Append(':').Append(piece.StartingCount).Append(':').Append(piece.Count).Append(':').Append(piece.Wounds).Append(':')
                    .Append(piece.Actions).Append(':').Append(piece.Defending).Append(':'); AppendNumbers(text, piece.Strength);
            }
            if (battle.Result != null)
            {
                BattleResult result = battle.Result;
                text.Append(result.Outcome).Append(':').Append(result.Summary).Append(':').Append(result.WinnerSide).Append(':')
                    .Append(result.PlayerLosses).Append(':').Append(result.EnemyLosses).Append(':').Append(result.Rounds).Append(':')
                    .Append(result.Retreated).Append(':').Append(result.EncounterId).Append(':'); AppendNumbers(text, result.FoodRecovered);
            }
        }
        return text.ToString();
    }

    private static void AppendNumbers(StringBuilder text, params double[] numbers)
    { foreach (double number in numbers) text.Append(number.ToString("R", CultureInfo.InvariantCulture)).Append(':'); text.Append('|'); }
    private static Game GameOf(GameForm form) { return (Game)Field(form, "game"); }
    private static List<string> Commands(GameForm form) { return (List<string>)Field(form, "commands"); }
    private static IEnumerable<object> Buttons(GameForm form) { return ((IEnumerable)Field(form, "buttons")).Cast<object>(); }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static object Property(object target, string name) { return target.GetType().GetProperty(name, Members).GetValue(target, null); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Members).SetValue(target, value); }
    private static object Call(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        try { return method.Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static void Run(GameForm form, string command) { Call(form, "RunGuidedCommand", command); }
    private static void Press(GameForm form, Keys key) { Call(form, "OnKey", form, new KeyEventArgs(key)); }
    private static void Render(GameForm form, string file)
    {
        string before = Snapshot(GameOf(form));
        using (Bitmap image = new Bitmap(1600, 960)) using (Graphics graphics = Graphics.FromImage(image))
        { Call(form, "Draw", graphics); if (file != null) image.Save(Path.Combine(output, file)); }
        Check(before == Snapshot(GameOf(form)), "Rendering " + (file ?? "the map") + " leaves simulation state untouched.");
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
}

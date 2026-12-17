using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Clio.Desktop;
using Clio.Simulation;

// File and replay checks compiled with the persistence sources, without Forms.
internal static class StoryPersistenceChecks
{
    private static int checks;
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); checks++; }

    private static void Reject<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new Exception(message);
    }

    private static GameSettings Settings()
    { return new GameSettings(713, LanguageStyle.Flowing, Ancestry.Human, false, "Rivière\n第二行"); }

    private static string Snapshot(Game game)
    {
        return game.Turn + "|" + game.Actions + "|" + game.Player.Population + "|" + game.Player.CellId + "|" +
            game.Player.Food.ToString("R", CultureInfo.InvariantCulture) + "|" +
            String.Join(",", game.Explored.OrderBy(id => id).Select(id => id.ToString(CultureInfo.InvariantCulture))) + "|" +
            String.Join(",", game.Beasts.Select(b => b.Id + ":" + b.CellId + ":" + b.Count));
    }

    private static void RoundTrip(string directory)
    {
        string path = Path.Combine(directory, "roundtrip.clio");
        string[] commands = { "forage", "end", "forage", "end" };
        GameSettings settings = Settings();
        StoryFile.Write(path, settings, "decision-metadata", commands);
        StoryFile story = StoryFile.Read(path);
        Check(story.Header.Settings.BandName == settings.BandName && story.Header.Decisions == "decision-metadata",
            "Unicode and embedded newlines in names round-trip without becoming commands.");
        Check(commands.SequenceEqual(story.Commands), "The file preserves command order and boundaries.");
        Game live = new Game(settings), replay = new Game(story.Header.Settings);
        foreach (string command in commands) StoryCommands.Execute(live, command);
        foreach (string command in story.Commands) StoryCommands.Execute(replay, command);
        Check(Snapshot(live) == Snapshot(replay), "Live commands and file replay produce identical observed state.");
        StoryFile.Write(path, settings, "replacement", new[] { "end" });
        Check(StoryFile.Read(path).Commands.SequenceEqual(new[] { "end" }) && StoryFile.Read(path).Header.Decisions == "replacement",
            "Replacing a save stores the complete new story.");
        Check(Directory.GetFiles(directory, "roundtrip.clio.*.tmp").Length == 0, "Successful saves leave no temporary files.");
    }

    private static void LimitsAndReplacement(string directory)
    {
        string path = Path.Combine(directory, "limits.clio");
        GameSettings settings = Settings();
        StoryFile.Write(path, settings, "metadata", new[] { "end" });
        byte[] original = File.ReadAllBytes(path);
        Reject<InvalidDataException>(() => StoryFile.Write(path, settings, "metadata", Enumerable.Repeat("end", 20001).ToArray()),
            "A writer must reject too many commands.");
        Reject<InvalidDataException>(() => StoryFile.Write(path, settings, "metadata", new[] { new string('界', 700000) }),
            "The size limit counts UTF-8 bytes, not characters.");
        Check(original.SequenceEqual(File.ReadAllBytes(path)), "Validation failures leave the previous save byte-for-byte intact.");
        using (FileStream locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            Reject<IOException>(() => StoryFile.Write(path, settings, "replacement", new[] { "forage" }), "A locked save must not be deleted to replace it.");
        Check(original.SequenceEqual(File.ReadAllBytes(path)) && Directory.GetFiles(directory, "limits.clio.*.tmp").Length == 0,
            "Failed replacement preserves the old save and cleans its temporary file.");
        StoryFile.Write(path, settings, "metadata", Enumerable.Repeat("end", 20000).ToArray());
        Check(StoryFile.Read(path).Commands.Length == 20000, "The exact command limit is accepted by both writer and reader.");
        File.AppendAllText(path, "end\n");
        Reject<InvalidDataException>(() => StoryFile.Read(path), "The reader enforces the command limit too.");
        File.WriteAllBytes(path, new byte[2000001]);
        Reject<InvalidDataException>(() => StoryFile.Read(path), "The reader rejects an oversized file before parsing.");
    }

    private static void HeaderVersions()
    {
        List<string> current = StoryHeader.Write(Settings(), "metadata");
        string[] positional = current.Skip(1).Take(15).Select(line => line.Substring(line.IndexOf('=') + 1)).ToArray();
        for (int version = 1; version <= 23; version++)
        {
            List<string> lines = new List<string> { "CLIO-STORY-" + version };
            if (version < 15) lines.AddRange(positional.Take(Math.Min(version, 11) + 4));
            else lines.AddRange(current.Skip(1).Where(line => version >= 16 || !line.StartsWith("guided=")));
            lines.Add("end");
            StoryHeader header = StoryHeader.Read(lines.ToArray());
            Check(header.Settings.Seed == 713 && header.Settings.BandName == Settings().BandName &&
                !header.Settings.GuidedOpening && lines[header.CommandStart] == "end", "Header version " + version + " keeps its founding settings and command boundary.");
        }
        List<string> duplicate = new List<string>(current); duplicate.Insert(1, "seed=713");
        Reject<InvalidDataException>(() => StoryHeader.Read(duplicate.ToArray()), "Repeated header keys must be rejected.");
        List<string> unknown = new List<string>(current); unknown.Insert(1, "unknown=value");
        Reject<InvalidDataException>(() => StoryHeader.Read(unknown.ToArray()), "Unknown header keys must be rejected.");
        Reject<InvalidDataException>(() => StoryHeader.Read(new[] { "CLIO-STORY-999" }), "Future headers must be rejected.");
    }

    private static void CommandValidation()
    {
        Game game = new Game(Settings());
        string before = Snapshot(game);
        foreach (string command in new[] { "unknown", "band:x:forage", "band:0:unknown", "guided-move:1", "guided-choice:a:b", "fantasy-commitment:a:accept",
            "band:0:gather-aid:1:NaN:0", "band:0:gather-aid:1:1:Infinity" })
            Reject<InvalidDataException>(() => StoryCommands.Execute(game, command), "Malformed or inapplicable command must be rejected: " + command);
        Check(Snapshot(game) == before, "Rejected commands do not change simulation state.");
    }

    private static int Main(string[] args)
    {
        try
        {
            string directory = Path.GetFullPath(args[0]); Directory.CreateDirectory(directory);
            RoundTrip(directory); LimitsAndReplacement(directory); HeaderVersions(); CommandValidation();
            Console.WriteLine("Story persistence: " + checks + " checks passed (files, replacement, limits, V1–V23 headers and replay).");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

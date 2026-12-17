using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Clio.Simulation;

namespace Clio.Desktop
{
    // Reads and atomically writes the story envelope. Parsing and replay can
    // finish before the window replaces its current game or stops its timers.
    internal sealed class StoryFile
    {
        internal const int MaximumCommands = 20000;
        internal const int MaximumBytes = 2000000;
        internal readonly StoryHeader Header;
        internal readonly string[] Commands;

        private StoryFile(StoryHeader header, string[] commands)
        { Header = header; Commands = commands; }

        internal static StoryFile Read(string path)
        {
            List<string> lines = new List<string>();
            // Check the size and read through the same handle. A concurrent
            // writer cannot grow the file after the size check.
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > MaximumBytes) throw new InvalidDataException("Story file is too large for this prototype.");
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null) lines.Add(line);
                }
            }
            StoryHeader header = StoryHeader.Read(lines.ToArray());
            if (lines.Count - header.CommandStart > MaximumCommands) throw new InvalidDataException("Story exceeds prototype limits.");
            return new StoryFile(header, lines.Skip(header.CommandStart).ToArray());
        }

        internal static void Write(string path, GameSettings settings, string decisions, IList<string> commands)
        {
            if (commands.Count > MaximumCommands) throw new InvalidDataException("This prototype supports saving up to 20,000 commands per story.");
            // Founding settings and subsequent opt-ins preserve earlier rules.
            List<string> lines = StoryHeader.Write(settings, decisions);
            lines.AddRange(commands);
            string contents = String.Join(Environment.NewLine, lines) + Environment.NewLine;
            if (Encoding.UTF8.GetByteCount(contents) + Encoding.UTF8.GetPreamble().Length > MaximumBytes)
                throw new InvalidDataException("Story exceeds this prototype's two-megabyte save limit.");
            string destination = Path.GetFullPath(path);
            string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, contents, Encoding.UTF8);
                if (File.Exists(destination)) Replace(temporary, destination); else File.Move(temporary, destination);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private static void Replace(string temporary, string path)
        {
            // Retry only Windows failures that leave both filenames intact.
            // Never delete the previous save to work around a failed replace.
            int[] delays = { 35, 80, 160 };
            for (int attempt = 0; ; attempt++)
            {
                try { File.Replace(temporary, path, null, true); return; }
                catch (IOException error)
                {
                    int code = System.Runtime.InteropServices.Marshal.GetHRForException(error) & 65535;
                    if (attempt >= delays.Length || (code != 32 && code != 33 && code != 1175) || !File.Exists(temporary) || !File.Exists(path)) throw;
                    System.Threading.Thread.Sleep(delays[attempt]);
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;
using Clio.Desktop;
using Clio.Simulation;

// Isolated UI facts and two offscreen adviser panels. No audio synthesis,
// application windows, preferences or player saves are touched.
internal static class CounselAudioArtChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int assertions;
    private static readonly Assembly Desktop = typeof(GameForm).Assembly;
    [STAThread]
    private static int Main()
    {
        try
        {
            Stopwatch timer = Stopwatch.StartNew();
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            CheckAtlases(); CheckOpeningAndHeadlines(); CheckMutedWorker();
            Console.WriteLine("PASS counsel art and audio: " + assertions + " checks in " + timer.Elapsed.TotalSeconds.ToString("0.00") +
                "s; 45 embedded distinct cached frames, two opening portrait panels, concise headline routing, muted queue; no synthesis.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private static void CheckAtlases()
    {
        Type type = Desktop.GetType("Clio.Desktop.AdviserExpressionArt", true);
        MethodInfo portrait = type.GetMethod("Portrait", BindingFlags.Static | BindingFlags.NonPublic);
        HashSet<string> hashes = new HashSet<string>(StringComparer.Ordinal);
        foreach (string key in new[] { "first-adviser", "sula", "tavo", "yara", "lian" })
        {
            Check(Desktop.GetManifestResourceNames().Contains("Clio.Advisers.Expressions." + key + ".png"), key + " atlas is embedded in the executable.");
            foreach (AdviserExpression expression in Enum.GetValues(typeof(AdviserExpression)))
            {
                Bitmap first = (Bitmap)portrait.Invoke(null, new object[] { key, expression });
                Bitmap repeated = (Bitmap)portrait.Invoke(null, new object[] { key, expression });
                Check(first != null && first.Width == 320 && first.Height == 320, key + "/" + expression + " has a decoded 320px frame.");
                Check(Object.ReferenceEquals(first, repeated), key + "/" + expression + " reuses its cached bitmap.");
                Check(hashes.Add(Hash(first)), key + "/" + expression + " is distinct from every other embedded portrait.");
            }
            object serious = portrait.Invoke(null, new object[] { key, AdviserExpression.Serious });
            object fallback = portrait.Invoke(null, new object[] { key, (AdviserExpression)999 });
            Check(Object.ReferenceEquals(serious, fallback), "Invalid " + key + " expression falls back to the cached serious frame.");
        }
        Check(hashes.Count == 45, "All five advisers have nine distinct usable expressions.");
    }

    private static void CheckOpeningAndHeadlines()
    {
        using (GameForm form = new GameForm())
        {
            form.ClientSize = new Size(1600, 960); Invoke(form, "ResetGuidedPresentation");
            Game game = (Game)Field(form, "game");
            Check(game.Turn == 1, "Actual desktop begins on the first evening.");
            Check(Headline(form).Contains("Welcome"), "First automatic narration is a short welcome.");
            CheckPortraitPanel(form, "DrawGuidedOpening", new RectangleF(281, 244, 251, 251), AdviserExpression.Welcoming);
            Invoke(form, "RunGuidedCommand", "end");
            Check(game.Turn == 2 && Headline(form).Contains("influence"), "Actual second-turn headline introduces influence.");
            CheckPortraitPanel(form, "DrawGuidedInfluenceLesson", new RectangleF(274, 241, 206, 206), AdviserExpression.Serious);
            game.Turn = 3; game.Player.Food = 1000; game.Player.Wood = 100; game.Player.Salt = 100;
            Set(form, "guidedDecisionOpen", false); Set(form, "guidedReport", true);
            Set(form, "guidedReportIntent", GuidedReportIntent.Gathering); Set(form, "guidedKeyReport", false);
            Set(form, "guidedBriefText", "A detailed receipt which must remain written and never be automatically spoken.");
            Check(Headline(form) == "", "Routine gathering receipt is silent.");
            Set(form, "guidedKeyReport", true); Set(form, "guidedReportIntent", GuidedReportIntent.LandMemory);
            string title = String.Join(" ", Enumerable.Repeat("A remembered path", 15).ToArray());
            Set(form, "guidedBriefTitle", title);
            string headline = Headline(form);
            Check(headline.Length <= 120 && headline.Length > 0, "Key-event titles are capped at 120 characters.");
            Check(!headline.Contains("detailed receipt"), "Automatic speech never includes the report body.");
            MethodInfo shortHeadline = typeof(GameForm).GetMethod("ShortVoiceHeadline", BindingFlags.Static | BindingFlags.NonPublic);
            Check(((string)shortHeadline.Invoke(null, new object[] { new string('x', 8000) })).Length <= 120, "An unbroken oversized title is also bounded.");
            Check((string)shortHeadline.Invoke(null, new object[] { null }) == "", "Absent title is silent.");
            Set(form, "guidedReportIntent", GuidedReportIntent.PopulationLoss);
            Check(Headline(form).Contains("lost people"), "Loss has a concise caring headline.");
            Set(form, "guidedReportIntent", GuidedReportIntent.Recovery);
            Check(Headline(form).Contains("secure again"), "Recovery has its own concise headline.");
            game.Player.Food = 0;
            Check(Headline(form).Contains("will not last"), "Critical food warning supersedes a recovery headline.");
            game.Player.Food = 1000; Set(form, "guidedReport", false);
            Check(Headline(form) == "", "Dismissed report is silent.");
            game.Turn = 5; Set(form, "guidedDecisionOpen", true);
            Check(game.PendingGuidedDecision != null && Headline(form) == game.PendingGuidedDecision.Title, "Decision narration speaks its title, not its full scenario.");
            Set(form, "guidedDecisionOpen", false); Set(form, "guidedReport", true);
            Check(Headline(form) == "", "Inspecting the map with a pending decision does not read stale counsel.");
            Check(Field(form, "firstAdviserVoice") == null, "Offscreen panel and headline checks never initialize audio.");
        }
    }

    private static void CheckPortraitPanel(GameForm form, string drawMethod, RectangleF bounds, AdviserExpression expected)
    {
        using (Bitmap actual = new Bitmap(1600, 960, PixelFormat.Format32bppPArgb))
        using (Bitmap reference = new Bitmap(1600, 960, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(actual)) Invoke(form, drawMethod, g);
            using (Graphics g = Graphics.FromImage(reference))
                Desktop.GetType("Clio.Desktop.FirstAdviserArt", true).GetMethod("Draw", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { g, bounds, expected });
            Rectangle interior = Rectangle.Round(RectangleF.Inflate(bounds, -13, -13));
            using (Bitmap actualCrop = actual.Clone(interior, PixelFormat.Format32bppPArgb))
            using (Bitmap referenceCrop = reference.Clone(interior, PixelFormat.Format32bppPArgb))
                Check(Hash(actualCrop) == Hash(referenceCrop), drawMethod + " actually paints " + expected + " artwork.");
        }
    }

    private static void CheckMutedWorker()
    {
        Type type = Desktop.GetType("Clio.Desktop.FirstAdviserVoice", true);
        object voice = type.GetConstructor(Private, null, new[] { typeof(string) }, null).Invoke(new object[] { null });
        try
        {
            Invoke(voice, "SetMuted", true); int generation = (int)Field(voice, "generation");
            Invoke(voice, "Speak", "This test must never synthesize or play audio.", null);
            Check((bool)type.GetProperty("Muted", Private).GetValue(voice, null), "Mute takes effect immediately.");
            Check(Field(voice, "pending") == null && (int)Field(voice, "generation") == generation, "Muted Speak does not enqueue or synthesize.");
            Type requestType = type.GetNestedType("Request", BindingFlags.NonPublic);
            object request = Activator.CreateInstance(requestType, true);
            Set(voice, "pending", request);
            Invoke(voice, "SetMuted", true);
            Check(Field(voice, "pending") == null && (int)Field(voice, "generation") > generation, "Mute invalidates and removes an already pending request.");
            Check(Field(voice, "activeProcess") == null && Field(voice, "activePlayer") == null && Field(voice, "activeSpeech") == null,
                "Muted testing launches no inference process or audio object.");
            Invoke(voice, "SetMuted", false);
            Check(!(bool)type.GetProperty("Muted", Private).GetValue(voice, null), "Voice can be unmuted without automatically speaking.");
        }
        finally { ((IDisposable)voice).Dispose(); }
    }

    private static string Headline(GameForm form) { return (string)Invoke(form, "GuidedAutoHeadline"); }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Private).GetValue(target); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Private).SetValue(target, value); }
    private static object Invoke(object target, string name, params object[] args)
    {
        try { return target.GetType().GetMethods(Private).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args); }
        catch (TargetInvocationException error) { throw new Exception(name + ": " + error.InnerException.Message, error.InnerException); }
    }
    private static string Hash(Bitmap bitmap)
    {
        BitmapData bits = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            byte[] bytes = new byte[Math.Abs(bits.Stride) * bits.Height]; Marshal.Copy(bits.Scan0, bytes, 0, bytes.Length);
            using (SHA256 hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(bytes));
        }
        finally { bitmap.UnlockBits(bits); }
    }
    private static void Check(bool condition, string message) { assertions++; if (!condition) throw new Exception(message); }
}

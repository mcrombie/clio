using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using Clio.Desktop;

// No synthesis, playback, child process, preference file, or user audio is used.
internal static class AdviserVoiceConcurrencyChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static int checks;
    private static int Main()
    {
        object voice = null;
        try
        {
            Type type = typeof(GameForm).Assembly.GetType("Clio.Desktop.FirstAdviserVoice");
            voice = Activator.CreateInstance(type, Members, null, new object[] { null }, null);
            object gate = Field(voice, "gate"), playbackGate = Field(voice, "playbackGate");
            Type requestType = type.GetNestedType("Request", BindingFlags.NonPublic);
            object request = Activator.CreateInstance(requestType, true);
            Set(request, "Generation", (int)Field(voice, "generation"));
            Check((bool)Invoke(voice, "Current", request), "A current unmuted request is eligible.");
            using (Process unstarted = new Process())
            using (ManualResetEvent locked = new ManualResetEvent(false))
            using (ManualResetEvent release = new ManualResetEvent(false))
            {
                // Emulate an arbitrarily slow audio driver on a background
                // thread. UI-facing methods must not wait for this operation.
                Thread slowDriver = new Thread(delegate()
                { lock (playbackGate) { locked.Set(); release.WaitOne(); } }) { IsBackground = true };
                slowDriver.Start(); Check(locked.WaitOne(2000), "Fixture holds the background playback-operation lock.");
                try
                {
                    Stopwatch elapsed = Stopwatch.StartNew();
                    lock (gate)
                    {
                        Set(voice, "activeProcess", unstarted);
                        Invoke(voice, "Speak", "This request must be superseded before the worker can read it.", null);
                        Invoke(voice, "SetMuted", true);
                        Check((bool)type.GetProperty("Muted", Members).GetValue(voice, null), "Mute state takes effect immediately.");
                        Check(Field(voice, "pending") == null, "Mute discards the pending request before synthesis begins.");
                        Check(!(bool)Invoke(voice, "Current", request), "Superseded generations are ineligible after mute.");
                        Invoke(voice, "Speak", "Muted text cannot enqueue work.", null);
                        Check(Field(voice, "pending") == null, "Speaking while muted cannot enqueue delayed audio.");
                        Invoke(voice, "Stop");
                        Set(voice, "activeProcess", null);
                    }
                    Check(elapsed.ElapsedMilliseconds < 1000, "Speak, mute and stop return while the audio-operation lock remains blocked.");
                    elapsed.Restart(); ((IDisposable)voice).Dispose();
                    Check(elapsed.ElapsedMilliseconds < 1000, "Disposal never joins the blocked background audio operation.");
                    Check(!(bool)Invoke(voice, "Current", request), "Disposed voices reject every old request.");
                }
                finally { release.Set(); slowDriver.Join(2000); }
            }
            Console.WriteLine("PASS adviser voice concurrency: " + checks + " checks; immediate mute state, stale requests, nonblocking startup/cancellation ownership, no audio generated.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { if (voice != null) ((IDisposable)voice).Dispose(); }
    }
    private static object Field(object target, string name) { return target.GetType().GetField(name, Members).GetValue(target); }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name, Members).SetValue(target, value); }
    private static object Invoke(object target, string name, params object[] args)
    { return target.GetType().GetMethod(name, Members).Invoke(target, args); }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
}

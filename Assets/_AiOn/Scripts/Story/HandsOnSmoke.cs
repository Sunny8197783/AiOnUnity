using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AiOn.UI;
using AiOn.UI.HandsOn;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.Story
{
    /// <summary>
    /// What the player-build smoke tests share: the "-aion-smoke &lt;name&gt;" flag (one name runs one test; a bare flag is
    /// the extinguisher test, as it always was), the material check (a stripped shader froze a build once; an error
    /// shader draws pink) and where a screenshot goes (next to Player.log).
    /// </summary>
    public static class SmokeKit
    {
        public const string Flag = "-aion-smoke";

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(System.IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern System.IntPtr GetActiveWindow();
#endif

        /// <summary>
        /// Brings the player's window to the front (Windows player only): the smoke tests type with queued key events, and
        /// while another window has the focus the real keyboard's state can overwrite them. Returns Application.isFocused.
        /// </summary>
        public static bool TakeFocus()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                var h = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
                if (h == System.IntPtr.Zero) h = GetActiveWindow();
                if (h != System.IntPtr.Zero) SetForegroundWindow(h);
            }
            catch (System.Exception) { }
#endif
            return Application.isFocused;
        }
        public const string Extinguisher = "extinguisher", HandsOn = "handson";

        /// <summary>
        /// The test the command line asks for, or null: the word after the flag; the bare flag (at the end, or followed by
        /// another option such as -logFile) is the extinguisher.
        /// </summary>
        public static string Mode(IReadOnlyList<string> args)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Count; i++)
            {
                if (args[i] != Flag) continue;
                var next = i + 1 < args.Count ? args[i + 1] : null;
                return string.IsNullOrEmpty(next) || next.StartsWith("-", StringComparison.Ordinal) ? Extinguisher : next;
            }
            return null;
        }

        /// <summary>This player was started for the named test (never in the Editor).</summary>
        public static bool Asked(string name) => !Application.isEditor && Mode(Environment.GetCommandLineArgs()) == name;

        /// <summary>
        /// Counts the materials under root whose shader is missing, unsupported or the error shader (a note each); a
        /// particle renderer's unused trail slot is not a material.
        /// </summary>
        public static int BadMaterials(Transform root, List<string> notes, string where, out int checkedCount)
        {
            int bad = 0;
            checkedCount = 0;
            if (!root) return 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    var m = mats[k];
                    if (!m && k > 0 && r is ParticleSystemRenderer) continue;
                    checkedCount++;
                    if (!m || !m.shader || !m.shader.isSupported || m.shader.name.Contains("Error"))
                    {
                        bad++;
                        notes?.Add($"{where}: bad material on {r.name}: {(m ? m.name + " / " + (m.shader ? m.shader.name : "no shader") : "missing")}");
                    }
                }
            }
            return bad;
        }

        /// <summary>Saves a screenshot next to Player.log (the data folder when there is no log path).</summary>
        public static void Shot(string file, List<string> notes)
        {
            try
            {
                var dir = Path.GetDirectoryName(Application.consoleLogPath);
                if (string.IsNullOrEmpty(dir)) dir = Application.persistentDataPath;
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, file));
            }
            catch (Exception e) { notes?.Add("no screenshot " + file + ": " + e.Message); }
        }

        /// <summary>Waits (unscaled) until the condition holds or the seconds run out; a throwing condition counts as false.</summary>
        public static IEnumerator Until(Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                bool d;
                try { d = done(); } catch { d = false; }
                if (d) yield break;
                yield return null;
            }
        }

        public static Button FindButton(string label)
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (b.isActiveAndEnabled && b.GetComponentsInChildren<Text>().Any(t => t.text.Contains(label))) return b;
            return null;
        }

        /// <summary>
        /// One bench on the open HandsOnScreen, as a player build must show it: the model comes up, every material has a
        /// working shader, the scripted solve finishes it within the timeout, and the screen closes. Calls report(ok,
        /// note) once. shot: a screenshot file name, or null.
        /// </summary>
        public static IEnumerator Bench(List<string> notes, string shot, float solveTimeout, Action<bool, string> report)
        {
            var screen = HandsOnScreen.Current;
            if (!screen) { report(false, "no bench screen"); yield break; }
            yield return Until(() => !HandsOnScreen.Current || HandsOnScreen.Current.Logic != null, 8);
            screen = HandsOnScreen.Current;
            if (!screen || screen.Logic == null || screen.Bench == null || screen.Bench.Studio == null)
            {
                report(false, "the bench was not built (it skipped itself)");
                yield return Until(() => !HandsOnScreen.Current, 6);
                yield break;
            }
            var bench = screen.Bench;
            var logic = screen.Logic;
            string id = logic.Id;
            yield return new WaitForSecondsRealtime(1.2f); // the model, its reveal and the first frames
            int bad = BadMaterials(bench.Studio.transform, notes, id, out int mats);
            if (shot != null) Shot(shot, notes);
            yield return new WaitForSecondsRealtime(0.3f);
            if (!HandsOnScreen.Current) { report(false, $"{id}: closed by itself"); yield break; }
            bool auto = HandsOnScreen.Current.RunAuto() != null;
            if (!auto) notes.Add($"{id}: the scripted solve did not start, skipping the bench");
            if (!auto) HandsOnScreen.Current.Skip();
            float until = Time.realtimeSinceStartup + solveTimeout;
            while (HandsOnScreen.Current && Time.realtimeSinceStartup < until) yield return null;
            bool timedOut = HandsOnScreen.Current;
            if (timedOut) { HandsOnScreen.Current.Skip(); yield return Until(() => !HandsOnScreen.Current, 6); }
            int done = logic.Steps.Count(s => s.Done);
            string note = $"{id}: {done}/{logic.Steps.Count} steps, {mats} materials{(bad > 0 ? $", {bad} bad" : "")}, mistakes {logic.Mistakes.Count}{(timedOut ? ", timed out" : "")}";
            bool ok = bad == 0 && auto && !timedOut && logic.Done && !HandsOnScreen.Current;
            report(ok, note);
        }
    }

    /// <summary>
    /// A player-build smoke test of 손으로 익히기. It runs only when the player is started with <c>-aion-smoke handson</c>:
    /// from the title it clicks 손으로 익히기, and for every bench of the catalogue opens it from the gallery, waits for
    /// the model, checks every renderer's material for a missing, unsupported or error shader, plays the bench's scripted
    /// solve (with a timeout), saves smoke_handson_&lt;id&gt;.png next to Player.log, and closes it; then it writes one
    /// "[smoke] handson PASS|FAIL ..." line with a note per bench and quits. Without the flag it does nothing.
    /// </summary>
    public sealed class HandsOnSmoke : MonoBehaviour
    {
        /// <summary>Seconds a bench's scripted solve may take here before the bench fails.</summary>
        public const float SolveTimeout = 75f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!SmokeKit.Asked(SmokeKit.HandsOn)) return;
            var go = new GameObject("HandsOnSmoke");
            DontDestroyOnLoad(go);
            go.AddComponent<HandsOnSmoke>();
        }

        int _errors;
        string _firstError;
        readonly List<string> _notes = new();

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;

        /// <summary>Warnings that mean a tile shows an icon or a stale picture instead of its object, or a bench did not build.</summary>
        static readonly string[] PictureWarnings =
        {
            "[HandsOn] the bench could not be built", "[HandsOn] no gallery picture", "[HandsOn] no turning picture",
            "[HandsOn] the gallery picture was not copied",
        };

        void OnLog(string message, string stack, LogType type)
        {
            if (message.StartsWith("[smoke]", StringComparison.Ordinal)) return;
            if (type == LogType.Exception || type == LogType.Error || PictureWarnings.Any(message.Contains))
            {
                _errors++;
                _firstError ??= message.Length > 300 ? message.Substring(0, 300) : message;
            }
        }

        IEnumerator Start()
        {
            // clicks and keys queued by this test must reach the game even if another window takes the focus meanwhile
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            SmokeKit.TakeFocus();
            Application.runInBackground = true; // frames keep coming when another window has the focus (the waits are in real time)
            Debug.Log("[smoke] handson: started");
            bool ok = true;
            string fail = null;
            void Fail(string why) { if (ok) { ok = false; fail = why; } }

            // the title, then 손으로 익히기
            yield return SmokeKit.Until(() => SmokeKit.FindButton(HandsOnGalleryLogic.Heading) != null, 90);
            var entry = SmokeKit.FindButton(HandsOnGalleryLogic.Heading);
            if (!entry) { Finish(false, "no 손으로 익히기 on the title"); yield break; }
            yield return new WaitForSecondsRealtime(1f);
            // each gallery picture's set is checked as it is built (the gallery copies the picture and drops the set)
            HandsOnGalleryScreen.CheckPicture = (root, id) => SmokeKit.BadMaterials(root, _notes, "gallery picture " + id, out _);
            entry.onClick.Invoke();
            yield return SmokeKit.Until(() => HandsOnGalleryScreen.Current, 8);
            var gallery = HandsOnGalleryScreen.Current;
            if (!gallery) { Finish(false, "the gallery did not open"); yield break; }
            var ids = gallery.Ids.ToList();
            int catalogue = HandsOnCatalog.All.Count;
            _notes.Add($"{ids.Count} tiles, {catalogue} benches");
            if (ids.Count != catalogue) Fail($"{ids.Count} tiles for {catalogue} benches");
            if (catalogue == 0) Fail("no bench is registered");
            yield return SmokeKit.Until(() => !HandsOnGalleryScreen.Current || HandsOnGalleryScreen.Current.PicturesDone, 30);
            if (HandsOnGalleryScreen.Current)
            {
                var g = HandsOnGalleryScreen.Current;
                if (!g.PicturesDone) Fail("the gallery pictures were not done in 30 s");
                _notes.Add($"{g.PictureCount}/{g.TileCount} pictures");
                if (g.PictureCount < g.TileCount) Fail($"{g.TileCount - g.PictureCount} tile(s) show an icon instead of a picture");
                if (g.BadPictureMaterials > 0) Fail($"{g.BadPictureMaterials} bad materials in the gallery pictures");
                // the title's own canvases must not draw over the gallery (its front is hidden while the gallery is up)
                foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.name == "Front" && c.isActiveAndEnabled && c.GetComponentInParent<LandingScreen>()) { Fail("the title's front canvas is still shown over the gallery"); break; }
                yield return new WaitForSecondsRealtime(1.2f); // the highlighted tile starts to turn
                SmokeKit.Shot("smoke_handson_gallery.png", _notes);
                yield return new WaitForSecondsRealtime(0.5f);
            }

            foreach (var id in ids)
            {
                gallery = HandsOnGalleryScreen.Current;
                if (!gallery) { Fail("the gallery closed during the run"); break; }
                if (!gallery.OpenBench(id)) { Fail($"{id}: the tile did not open"); continue; }
                yield return SmokeKit.Until(() => HandsOnScreen.Current, 8);
                if (!HandsOnScreen.Current) { Fail($"{id}: no bench screen"); continue; }
                bool benchOk = false;
                string note = null;
                yield return SmokeKit.Bench(_notes, $"smoke_handson_{id}.png", SolveTimeout, (o, n) => { benchOk = o; note = n; });
                _notes.Add(note ?? id + ": no report");
                if (!benchOk) Fail(note ?? id);
                // back on the gallery: the tile's done mark, and input there again
                yield return SmokeKit.Until(() => HandsOnGalleryScreen.Current && !HandsOnGalleryScreen.Current.Busy, 6);
                yield return new WaitForSecondsRealtime(0.6f);
            }

            gallery = HandsOnGalleryScreen.Current;
            if (gallery)
            {
                // Esc closes the gallery and the title answers again
                SmokeKit.TakeFocus();
                yield return Tap(Key.Escape, 0.15f);
                yield return SmokeKit.Until(() => !HandsOnGalleryScreen.Current, 4);
                if (HandsOnGalleryScreen.Current) Fail("Esc did not close the gallery");
                yield return new WaitForSecondsRealtime(0.5f);
                if (!FindFirstObjectByType<LandingScreen>()) Fail("the title was gone after the gallery closed");
                else if (!SmokeKit.FindButton(HandsOnGalleryLogic.Heading)) Fail("the title's buttons did not come back after the gallery closed");
                SmokeKit.Shot("smoke_handson_title.png", _notes);
                yield return new WaitForSecondsRealtime(0.3f);
            }
            if (_errors > 0) Fail($"{_errors} error(s) logged, first: {_firstError}");
            Finish(ok, fail);
        }

        static IEnumerator Tap(Key key, float seconds)
        {
            var kb = Keyboard.current;
            if (kb == null) yield break;
            // sent again every frame, as in ExtinguisherSmoke: with another window focused a single queued press can be
            // overwritten by the real keyboard's state before the game reads it
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
                yield return null;
            }
            InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null;
        }

        void Finish(bool ok, string why)
        {
            HandsOnGalleryScreen.CheckPicture = null;
            Debug.Log($"[smoke] handson {(ok ? "PASS" : "FAIL: " + why)} | {string.Join(" | ", _notes)} | errors {_errors}");
            StartCoroutine(Quit());
        }

        static IEnumerator Quit()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }
    }
}

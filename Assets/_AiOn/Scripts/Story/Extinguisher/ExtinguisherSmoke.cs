using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using AiOn.Interaction;
using AiOn.Player;
using AiOn.UI;
using AiOn.UI.HandsOn;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace AiOn.Story
{
    /// <summary>
    /// A player-build smoke test of the hand-held extinguisher, the scene where a build once froze every key (a shader the
    /// build had stripped). It runs only when the player is started with <c>-aion-smoke extinguisher</c>, plays the real
    /// path with real Input System key events (장면 바로가기 → 소화기 쓰기 → E on the extinguisher → the hands-on bench
    /// (손으로 익히기: its materials checked, its scripted solve played, screenshot smoke_extinguisher_bench.png) → T, hold
    /// R for the pin, hold Space at the fire, Q twice, the recap card, then Esc must open the pause menu), checks the 3D
    /// view's materials for stripped or error shaders, writes one "[smoke] extinguisher PASS|FAIL ..." line to
    /// Player.log, saves a screenshot of the spray next to the log, and quits. Without the flag it does nothing. The flag
    /// is read by SmokeKit (Story/HandsOnSmoke.cs): "-aion-smoke extinguisher" (or the bare flag) runs this test only.
    /// </summary>
    public sealed class ExtinguisherSmoke : MonoBehaviour
    {
        /// <summary>Seconds the bench's scripted solve may take before the test fails.</summary>
        const float BenchTimeout = 75f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!SmokeKit.Asked(SmokeKit.Extinguisher)) return;
            var go = new GameObject("ExtinguisherSmoke");
            DontDestroyOnLoad(go);
            go.AddComponent<ExtinguisherSmoke>();
        }

        int _errors;
        string _firstError;
        readonly System.Collections.Generic.List<string> _notes = new();

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;

        void OnLog(string message, string stack, LogType type)
        {
            if (message.StartsWith("[smoke]", StringComparison.Ordinal)) return;
            if (type == LogType.Exception || type == LogType.Error || message.Contains("[Extinguisher] the 3D view failed") || message.Contains("[HandsOn] the bench could not be built"))
            {
                _errors++;
                _firstError ??= message.Length > 300 ? message.Substring(0, 300) : message;
            }
        }

        IEnumerator Start()
        {
            // keys queued by this test must reach the game even if another window takes the focus meanwhile
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            SmokeKit.TakeFocus();
            Application.runInBackground = true; // frames keep coming when another window has the focus (the waits are in real time)
            Debug.Log("[smoke] extinguisher: started");
            bool ok = true;
            string fail = null;
            void Fail(string why) { if (ok) { ok = false; fail = why; } }

            // the title, then 장면 바로가기, then the moment
            yield return Until(() => FindButton("장면 바로가기") != null, 90);
            Click(FindButton("장면 바로가기"));
            yield return new WaitForSecondsRealtime(2f);
            var moment = FindObjectsByType<UiScreen>(FindObjectsSortMode.None).Where(s => s.GetType().Name == "SceneSelectScreen")
                .SelectMany(s => s.GetComponentsInChildren<Button>()).FirstOrDefault(b => b.GetComponentsInChildren<Text>().Any(t => t.text == "소화기 쓰기"));
            if (!moment) { Finish(false, "no 소화기 쓰기 moment in 장면 바로가기"); yield break; }
            Click(moment);

            // playable: the chapter's roam is running (the level alone is not enough: the story may still be setting up)
            yield return Until(() => Point("extinguisher") != null && FindFirstObjectByType<PlayerController>() && !InputGate.Blocked && Roaming(), 90);
            yield return new WaitForSecondsRealtime(3f);
            var player = FindFirstObjectByType<PlayerController>();
            var interactor = FindFirstObjectByType<PlayerInteractor>();
            if (!player || !interactor || Point("extinguisher") == null) { Finish(false, "the corridor never became playable"); yield break; }

            // E on the extinguisher point; the hands-on bench (손으로 익히기) comes first the first time a save meets it
            HeldExtinguisher held = null;
            bool benched = false;
            for (int attempt = 0; attempt < 3 && !held; attempt++)
            {
                var point = Point("extinguisher");
                if (point != null && !HandsOnScreen.Current)
                {
                    GoTo(player, point, 0.9f);
                    yield return null;
                    yield return null;
                    _notes.Add($"E #{attempt + 1}: roaming {Roaming()}, gate {InputGate.Holds}, picked {(interactor.Refresh() is { } c ? c.id : "none")}");
                    Use(interactor, point);
                }
                yield return Until(() => HandsOnScreen.Current || FindFirstObjectByType<HeldExtinguisher>(), 8);
                if (!benched && HandsOnScreen.Current)
                {
                    benched = true;
                    bool benchOk = false;
                    string note = null;
                    yield return SmokeKit.Bench(_notes, "smoke_extinguisher_bench.png", BenchTimeout, (o, n) => { benchOk = o; note = n; });
                    _notes.Add("bench " + (note ?? "no report"));
                    if (!benchOk) Fail("the hands-on bench: " + (note ?? "no report"));
                }
                // the first-person view's wait starts once the bench has closed
                yield return Until(() => FindFirstObjectByType<HeldExtinguisher>(), 6);
                held = FindFirstObjectByType<HeldExtinguisher>();
                // a card or a choice may come first: confirm it the way a player would
                if (!held && !HandsOnScreen.Current) { var b = FindButton("확인"); if (b) Click(b); yield return new WaitForSecondsRealtime(2f); }
            }
            // the prepared save of 소화기 쓰기 has never met the bench: it must come up on E (only a run that turned the
            // benches off on purpose goes without one)
            if (!benched && AiOn.Story.HandsOn.Enabled) Fail("the hands-on bench did not open after E");
            else if (!benched) _notes.Add("no hands-on bench (benches turned off)");
            if (!held || held.Logic == null)
            {
                var open = string.Join(",", FindObjectsByType<UiScreen>(FindObjectsSortMode.None).Select(x => x.GetType().Name));
                Finish(false, $"the 3D extinguisher view did not come up (screens: {open})");
                yield break;
            }
            yield return new WaitForSecondsRealtime(1.5f);

            // every material of the view must have a shader the build kept (a stripped one is the old freeze, an error
            // shader shows pink)
            int bad = SmokeKit.BadMaterials(held.transform, _notes, "held view", out int mats);
            _notes.Add($"{mats} materials checked");
            if (bad > 0) Fail($"{bad} of {mats} materials have no working shader");

            // to the fire: shout, pull the pin, squeeze
            var fire = Point("hallFire");
            if (fire != null) GoTo(player, fire, 2.6f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Tap(Key.T, 0.2f);
            SmokeKit.TakeFocus(); // just before the keys that must be held
            _notes.Add($"before R: gate {InputGate.Holds}, timeScale {Time.timeScale:0.##}, focus {Application.isFocused}, cursor {Cursor.lockState}");
            yield return Tap(Key.R, 2.5f);
            _notes.Add($"after R: pin {held.Logic.PinProgress:0.00} out {held.Logic.PinOut}, gate {InputGate.Holds}, lmb {(Mouse.current != null && Mouse.current.leftButton.isPressed)}");
            if (!held.Logic.PinOut) Fail("holding R did not pull the pin");
            double before = held.Logic.Powder;
            yield return Tap(Key.Space, 1.6f, keep: true);
            Shot();
            yield return Tap(Key.Space, 0.6f);
            if (!(held.Logic.Powder < before)) Fail("holding Space did not spray");
            _notes.Add($"powder {before:0.0} -> {held.Logic.Powder:0.0}");

            // Q twice: retreat (or the fire may already be out), then the recap card
            yield return Tap(Key.Q, 0.12f);
            yield return new WaitForSecondsRealtime(0.15f);
            yield return Tap(Key.Q, 0.12f);
            yield return Until(() => FindButton("확인") != null, 10);
            if (!FindButton("확인")) Fail("no recap card after Q twice");
            // the recap, then whatever the chapter shows next (a notice card): confirm each, as a player would
            int cards = 0;
            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && (FindFirstObjectByType<HeldExtinguisher>() || InputGate.Blocked))
            {
                var b = FindButton("확인");
                if (!b) b = FindButton("계속");
                if (b) { Click(b); cards++; yield return new WaitForSecondsRealtime(1.5f); }
                else yield return new WaitForSecondsRealtime(0.5f);
            }
            _notes.Add($"cards confirmed {cards}, screens after: {Screens()}");
            if (FindFirstObjectByType<HeldExtinguisher>()) Fail("the extinguisher stayed in the hands");
            if (InputGate.Blocked) Fail($"the control gate stayed held ({InputGate.Holds}; screens {Screens()})");
            yield return new WaitForSecondsRealtime(1f);

            // the old bug: after the extinguisher no key answered. Esc must open the pause menu.
            yield return Tap(Key.Escape, 0.15f);
            yield return Until(() => FindObjectsByType<UiScreen>(FindObjectsSortMode.None).Any(s => s.GetType().Name == "PauseScreen"), 4);
            if (!FindObjectsByType<UiScreen>(FindObjectsSortMode.None).Any(s => s.GetType().Name == "PauseScreen")) Fail("Esc did not open the menu after the extinguisher");

            if (_errors > 0) Fail($"{_errors} error(s) logged, first: {_firstError}");
            Finish(ok, fail);
        }

        void Finish(bool ok, string why)
        {
            Debug.Log($"[smoke] extinguisher {(ok ? "PASS" : "FAIL: " + why)} | {string.Join(" | ", _notes)} | errors {_errors}");
            StartCoroutine(Quit());
        }

        static IEnumerator Quit()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        void Shot() => SmokeKit.Shot("smoke_extinguisher.png", _notes);

        static IEnumerator Until(Func<bool> done, float seconds)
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

        static void Press(params Key[] keys)
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            InputSystem.QueueStateEvent(kb, new KeyboardState(keys));
        }

        // The key is sent again every frame: while the window is not focused (another window took it during the run) the
        // real keyboard's state updates can overwrite a single queued press, and "held" would drop out after a frame.
        static IEnumerator Tap(Key key, float seconds, bool keep = false)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) { Press(key); yield return null; }
            if (keep) yield break; // still held: the caller goes on holding it
            Press();
            yield return null;
        }

        static Button FindButton(string label) =>
            FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.isActiveAndEnabled && b.GetComponentsInChildren<Text>().Any(t => t.text.Contains(label)));

        static void Click(Button b) { if (b) b.onClick.Invoke(); }

        static string Screens() => string.Join(",", FindObjectsByType<UiScreen>(FindObjectsSortMode.None).Select(x => x.GetType().Name));

        static bool Roaming()
        {
            var r = FindFirstObjectByType<StoryRunner>();
            return r && r.Director != null && r.Director.Ctx != null && r.Director.Ctx.Roaming;
        }

        static InteractionPoint Point(string id) => InteractionPoint.All.FirstOrDefault(p => p && p.id == id && p.Enabled);

        static void GoTo(PlayerController player, InteractionPoint p, float back)
        {
            var d = p.Position - player.transform.position;
            d.y = 0;
            if (d.magnitude < 0.01f) d = Vector3.forward;
            var pos = p.Position - d.normalized * back;
            pos.y = player.transform.position.y;
            if (Physics.Raycast(new Vector3(pos.x, p.Position.y + 1.5f, pos.z), Vector3.down, out var hit, 6f)) pos.y = hit.point.y;
            player.Teleport(pos, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        }

        static void Use(PlayerInteractor it, InteractionPoint p)
        {
            var c = it.Refresh();
            if (c == p) { it.Interact(); return; }
            // the picker chose another point by a hair: hand this one to the story directly, as E would
            var f = typeof(PlayerInteractor).GetField("Interacted", BindingFlags.Instance | BindingFlags.NonPublic);
            (f?.GetValue(it) as Action<InteractionPoint>)?.Invoke(p);
        }
    }
}

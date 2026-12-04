// 손으로 익히기 (hands-on benches): the Unity half of a bench. A Bench builds one object on the HandsOnStudio turntable,
// registers its parts (what can be picked, labelled, glowed), and turns the screen's pointer and key events into calls on
// its pure BenchLogic; every frame it draws what the logic says (a pin sliding, a lever going down, powder).
// HandsOnScreen owns the window, the orbit, the step rail and the feedback lines: a bench never builds UI.
//
// Writing one: see README.md beside this file (the extinguisher is the worked example).
using System;
using System.Collections;
using System.Collections.Generic;
using AiOn.Game;
using AiOn.Game.HandsOn;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    /// <summary>How the bench was opened: the mode, the player's accessibility settings, the caller's own extras.</summary>
    public sealed class BenchOptions
    {
        /// <summary>BenchLogic.Learn, Recall or FreeMode.</summary>
        public string Mode = BenchLogic.Learn;
        /// <summary>none | mobility | wheelchair | lowvision | deaf | guardian.</summary>
        public string Profile = "";
        public bool ReduceMotion;
        /// <summary>The option object as it was passed (a bench reads its own keys from it, for example "low").</summary>
        public JObject Raw = new();
        /// <summary>The verified fact for an id (text and source), or null: benches never write safety sentences themselves.</summary>
        public Func<string, FactCitation> Cite;

        /// <summary>Profiles for which nothing may need a drag or a held button: clicks and on/off toggles instead.</summary>
        public static readonly string[] ToggleProfiles = { "mobility", "wheelchair", "guardian" };

        public bool Toggle => Array.IndexOf(ToggleProfiles, Profile ?? "") >= 0;
        public bool LowVision => Profile == "lowvision";
        public bool Deaf => Profile == "deaf";

        public static BenchOptions From(JObject o, Func<string, FactCitation> cite)
        {
            o ??= new JObject();
            return new BenchOptions
            {
                Mode = BenchLogic.NormalMode(o["mode"]?.Type == JTokenType.String ? (string)o["mode"] : null),
                Profile = o["profile"]?.Type == JTokenType.String ? (string)o["profile"] : "",
                ReduceMotion = o["reduceMotion"]?.Type == JTokenType.Boolean && (bool)o["reduceMotion"],
                Raw = o,
                Cite = cite,
            };
        }

        /// <summary>True when the caller's option is the boolean true.</summary>
        public bool Flag(string key) => Raw?[key]?.Type == JTokenType.Boolean && (bool)Raw[key];
    }

    /// <summary>
    /// A keyboard / no-drag way to do the current step: the screen shows it as a key cap with a short label and a
    /// clickable button, and calls Bench.OnAction with its id.
    /// </summary>
    public sealed class BenchAction
    {
        /// <summary>The keys the screen can bind: E (also Enter), R, F, Space. Axis: A and D (and the left stick), sent through OnAxis.</summary>
        public const string KeyE = "E", KeyR = "R", KeyF = "F", KeySpace = "Space", Axis = "A D";

        public string Id, Label, Key;
        /// <summary>The key is held (OnAction(id, true) on the press, (id, false) on the release); otherwise only the press is sent.</summary>
        public bool Hold;

        public BenchAction(string id, string label, string key, bool hold = false) { Id = id; Label = label; Key = key; Hold = hold; }
    }

    public abstract class Bench
    {
        public HandsOnStudio Studio { get; private set; }
        public BenchOptions Options { get; private set; }

        /// <summary>The bench's rules (created in Build, or before it).</summary>
        public abstract BenchLogic Logic { get; }

        /// <summary>The screen's entry: remembers the studio and the options, then builds.</summary>
        public void Begin(HandsOnStudio studio, BenchOptions options)
        {
            Studio = studio;
            Options = options ?? new BenchOptions();
            Build(studio, Options);
        }

        /// <summary>
        /// Builds the object under studio.Table (metres, the floor at y = 0), frames it (studio.Frame), registers its
        /// parts (studio.AddPart) and creates the Logic for o.Mode.
        /// </summary>
        public abstract void Build(HandsOnStudio s, BenchOptions o);

        // ------------------------------------------------------------------ pointer

        /// <summary>The part answers the pointer now (it glows under it and takes the press).</summary>
        public virtual bool Operable(string partId) => false;

        /// <summary>
        /// A press on the part starts a drag of the part itself (true), or the part is only clicked (false): a drag that
        /// starts on a clicked-only part turns the view instead, so the object can be turned by grabbing it anywhere.
        /// </summary>
        public virtual bool Grabs(string partId) => false;

        /// <summary>What the pointer will do on this part, for the cursor hint ("끌어서 뽑기"). Null: no hint.</summary>
        public virtual string HoverHint(string partId) => null;

        /// <summary>
        /// The part's travel in the world (from rest to fully moved): the screen projects it and gives OnDrag the share
        /// of that travel the pointer covered. False: the part has no axis (alongAxis is then 0).
        /// </summary>
        public virtual bool DragAxis(string partId, out Vector3 worldFrom, out Vector3 worldTo)
        {
            worldFrom = worldTo = default;
            return false;
        }

        public virtual void OnGrab(string partId) { }
        /// <summary>screenDelta: this frame's pointer movement in canvas units (1080-high reference, y up). alongAxis: its share of the DragAxis travel (signed).</summary>
        public virtual void OnDrag(string partId, Vector2 screenDelta, float alongAxis) { }
        public virtual void OnRelease(string partId) { }
        /// <summary>A press and release without a drag.</summary>
        public virtual void OnClick(string partId) { }
        /// <summary>The pointer went down on the part (held true) or came up again (false): for parts that are held, like a lever.</summary>
        public virtual void OnPress(string partId, bool held) { }
        /// <summary>Where the free pointer is over the picture (0..1 from the lower left), every frame.</summary>
        public virtual void OnPointer(Vector2 viewport, bool inside) { }

        // ------------------------------------------------------------------ keys and the no-drag path

        static readonly BenchAction[] NoActions = new BenchAction[0];

        /// <summary>The current step's key actions (every step needs at least one way that is not a drag).</summary>
        public virtual IReadOnlyList<BenchAction> Actions() => NoActions;

        /// <summary>An action's key or button went down (true) or, for a Hold action, came up (false).</summary>
        public virtual void OnAction(string actionId, bool down) { }

        /// <summary>The left-right axis (A and D, the left stick), -1..1, every frame it is not zero.</summary>
        public virtual void OnAxis(float x, float dt) { }

        // ------------------------------------------------------------------ frame, end

        /// <summary>One frame (unscaled seconds): tick the logic, then move the model to what it says.</summary>
        public virtual void Tick(float dt) { }

        /// <summary>One short status for the rail's foot ("손 위치: 몸통"), or null.</summary>
        public virtual string Status => null;
        /// <summary>The status is a slip in the making (drawn amber); otherwise it is plain text. Amber is for slips only.</summary>
        public virtual bool StatusWarn => false;

        /// <summary>The finish button once every step is done, and the "지금" line beside it.</summary>
        public virtual string FinishLabel => "마치기";
        public virtual string DoneLine => "순서를 모두 해 봤다.";
        /// <summary>The recall mode's prominent way out (an emergency is running: the player may go straight to the real thing).</summary>
        public virtual string QuickLabel => "바로 한다";

        /// <summary>
        /// The scripted solve (the player smoke test, the reviewer's demo): drives OnGrab / OnDrag / OnRelease / OnClick /
        /// OnPress the way the pointer does, until Logic.Done.
        /// </summary>
        public abstract IEnumerator AutoSolve();

        /// <summary>
        /// The hand-over when the bench is finished: the camera settles behind the object as if it were picked up. The
        /// default eases to the front view, a little closer; nothing moves with reduce motion.
        /// </summary>
        public virtual IEnumerator HandOver()
        {
            if (Studio == null || Options.ReduceMotion) yield break;
            var o = Studio.Orbit;
            o.Go(8, 20, Math.Max(o.MinDistance, Studio.HomeDistance * 0.7), o.CenterX, o.CenterY, o.CenterZ, 0.6);
            float t = 0;
            while (t < 0.65f) { t += Time.unscaledDeltaTime; yield return null; }
        }

        /// <summary>What lives outside the studio's hierarchy goes here (the studio itself goes with the screen).</summary>
        public virtual void Dispose() { }

        // ------------------------------------------------------------------ helpers for AutoSolve

        /// <summary>Waits unscaled seconds.</summary>
        protected static IEnumerator Wait(float seconds)
        {
            float t = 0;
            while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        }

        /// <summary>Waits until the condition holds, or for at most seconds.</summary>
        protected static IEnumerator Until(Func<bool> done, float seconds)
        {
            float t = 0;
            while (t < seconds && !done()) { t += Time.unscaledDeltaTime; yield return null; }
        }
    }
}

// Staging, part 3 (pure): the facade scene code calls to stage a choice inside the moment: a held camera on the people
// and the place, letterbox, a spoken line as a subtitle, the choice drawn in the world, a short reaction to the pick.
//
//   // once, in the scene's class (a static field is enough: StageShots.Discover and the QA runner find it):
//   static readonly StageShot Door = new StageShot("evac.memo.door", "apartment")
//       .From(StageRef.Of("seoyeonDoor").World(-1.9, 1.5, -0.85)).Look(StageRef.Of("seoyeonDoor").Up(1.4)).Lens(34)
//       .Pushed(dolly: 0.3, seconds: 8).Need("seoyeonDoor", "open").Shows("303's open door, 서연 in it, the memo board to her left");
//   static readonly StageShot Stairs = new StageShot("evac.memo.stairs", "apartment").From(StageRef.At(7.6, 7.1, -1.5)).Look("stairs3F").Lens(46);
//
//   using (Stage.Moment(ctx, Door, new StagePresent("night", StageRef.Of("seoyeonDoor").Up(1.2), "right")))
//   {
//       Stage.StandAt(ctx, StageRef.Of("seoyeonDoor").World(-1.4, 0, 0.3), 0);   // first: where the fiction has 정민 (speakers turn to him)
//       var seoyeon = Stage.Npc(ctx, "seoyeon").Show().Anim("talk").LookAt("player"); // "player" alone = his eyes
//       Stage.Light(ctx, StageRef.Of("seoyeonDoor").Up(2.1), 3, "#ffd27a", 5);
//       await Stage.Line(ctx, "오서연", "잠깐만요.");                               // a subtitle, never ctx.Caption
//       var pick = await ctx.Say(...);                                            // the story's own call, untouched
//       await Stage.React(ctx, pick, new StageReactions
//       {
//           ["help"] = b => b.Nod(seoyeon).Push(0.3).For(1.0),
//           ["*"]    = b => b.Cut(Stairs).Face(seoyeon, "stairs3F"),
//       });
//   }                                                // camera, HUD, controls, people, lights, states: all as they were
//
// The other half of this class (bodies, the line, lights, focus, the presentation, Beat) is Stage.Dressing.cs.
//
// THE RULE THAT MAKES THIS SAFE: every member does nothing and returns a harmless dummy unless the host draws stages
// (an IStageFx: the Unity host only). Under FakeStoryHost no engine, HUD or UI member is called, no frame is waited and
// every Task is already complete, so a scene may call Stage unconditionally and no golden log changes (StagingFacadeTests).
//
// Modes: Off (no host fx), Lines (저시력: no camera work, no world-anchored choices; lines are shown and read aloud),
// Cuts (움직임 줄이기: plain cuts, no push, no drift, no blends), Full.
// All or nothing per moment: when a Hold or Moment cannot be staged (its shot is for another level, or one of its refs is
// not in the level), everything asked for until it is disposed is skipped too (actors, lights, lines, the presentation),
// so the moment plays as the plain talk it was, never as bodies and chips without their camera. The same holds for the
// rest of a moment after the host dropped it (a ctx.Goto inside the using).
// The story wins: what the end of a hold puts back (a borrowed NPC's place, animation and visibility, the player's place
// after StandAt, a shot's level states) goes back only where the stage changed it and the story has not changed it since.
// A level state the story recorded (ctx.SetLevelState) goes back to the story's record.
// What a hold does on the host: the camera is overridden every frame (TalkFacing never takes an overridden camera), the
// letterbox is on and the HUD hidden, the controls are held by the stage's own hold (ctx.Modal switching controls back on
// in its finally does not free the player), the player's body is hidden. StoryCine's skip keys only act while a
// StoryCine.Play runs; a hold never runs one, so Space / Enter on a choice cannot skip anything. A Play started inside a
// hold takes the camera for its length and the held shot comes back after it; code inside a hold that samples
// Engine.ControlsEnabled reads false, and when the hold began with the player free its end frees them again.
// Space / Enter / a click finishes a staged line early (not in its first 0.22 s, not while a talk or screen has the keys).
// The end of a hold eases back to the player's view, or cuts when the held eye is over 2.5 m away or behind a wall.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace AiOn.Story
{
    public static partial class Stage
    {
        // ------------------------------------------------------------------ seams (set by the Unity side; null in tests)

        /// <summary>The host's stage effects for a context (UnityStageFx installs this); an engine that is an IStageFx needs none.</summary>
        public static Func<StoryContext, IStageFx> Provider;

        /// <summary>
        /// The readable UI's hint (AiOn.UI.StagePresentation, written by StagePresentLink): on or off, the skin (null is
        /// the plain slate), the anchor in the story frame (null = none), the side. Off clears it.
        /// </summary>
        public static Action<bool, string, double[], string> PresentSink;

        /// <summary>Where problems go (the Unity side logs a warning). Staging is cosmetic: a problem never stops the story.</summary>
        public static Action<string, Exception> Log;

        /// <summary>The last problems, newest last (at most 40), for checks.</summary>
        public static readonly List<string> Problems = new List<string>();

        static ConditionalWeakTable<StoryContext, State> States = new ConditionalWeakTable<StoryContext, State>();
        static readonly HashSet<string> Warned = new HashSet<string>();

        /// <summary>Play mode started (domain reload may be off): no hold, problem or warning of the last session is left.</summary>
        public static void ResetStatics()
        {
            States = new ConditionalWeakTable<StoryContext, State>();
            lock (Problems) Problems.Clear();
            lock (Warned) Warned.Clear();
            StageShots.ResetRuntime();
        }

        internal static void Report(string what, Exception e)
        {
            lock (Problems) { if (Problems.Count >= 40) Problems.RemoveAt(0); Problems.Add(what + (e != null ? ": " + e.Message : "")); }
            try { Log?.Invoke("[stage] " + what, e); } catch (Exception) { /* a log must not throw */ }
        }

        static void Warn(string message)
        {
            lock (Warned) { if (Warned.Count > 200 || !Warned.Add(message)) return; }
            Report(message, null);
        }

        // ------------------------------------------------------------------ state

        sealed class Nothing : IDisposable { public void Dispose() { } }
        static readonly IDisposable None = new Nothing();

        internal sealed class State
        {
            public IStageFx Fx;
            public int Epoch;
            public readonly List<HoldHandle> Holds = new List<HoldHandle>();
            public readonly List<StageActor> Loose = new List<StageActor>();
            public readonly Dictionary<string, StageActor> Keys = new Dictionary<string, StageActor>();
            public StagePresent Present;
            public double[] PresentAt;
            public HoldHandle PresentOwner;
            /// <summary>Moments open now that could not be staged: while any is, nothing is staged.</summary>
            public int Blind;
            /// <summary>How often the host dropped everything: a handle from before a drop is dead.</summary>
            public int Drops;

            public void Forget(StageActor a)
            {
                Loose.Remove(a);
                foreach (var h in Holds) h.Actors.Remove(a);
                if (a.Key != null && Keys.TryGetValue(a.Key, out var k) && ReferenceEquals(k, a)) Keys.Remove(a.Key);
            }

            /// <summary>
            /// The host dropped everything itself (level change, teardown): the handles are dead, nothing is called. Each
            /// hold still open becomes a blind moment until it is disposed, so the rest of a using that a ctx.Goto cut
            /// through plays plain (no presentation, light or body without its camera).
            /// </summary>
            public void Drop()
            {
                Drops++; Blind = 0;
                foreach (var h in Holds) { h.Dead = true; h.DeadAt = Drops; Blind++; foreach (var a in h.Actors) a.Gone = true; }
                Holds.Clear();
                foreach (var a in Loose) a.Gone = true;
                Loose.Clear(); Keys.Clear();
                PresentOwner = null;
                if (Present != null) { Present = null; PresentAt = null; Sink(false, null, null, null); }
            }
        }

        internal sealed class HoldHandle : IDisposable
        {
            public readonly StoryContext Ctx;
            public readonly State St;
            public StageShot Shot;
            public StageCam Cam;
            public readonly List<StageActor> Actors = new List<StageActor>();
            public readonly HashSet<string> StateKeys = new HashSet<string>();
            public bool Dead;
            /// <summary>The drop that killed it: its Dispose ends the blind moment that drop opened for it.</summary>
            public int DeadAt = -1;
            bool _done;

            public HoldHandle(StoryContext ctx, State st, StageShot shot) { Ctx = ctx; St = st; Shot = shot; }

            public void Dispose()
            {
                if (_done) return;
                _done = true;
                try { Close(); } catch (Exception e) { Report("hold end", e); }
            }

            void Close()
            {
                var fx = St.Fx;
                if (!Dead && fx != null && SafeEpoch(fx) != St.Epoch) { St.Drop(); St.Epoch = SafeEpoch(fx); }
                if (Dead)
                {
                    if (DeadAt == St.Drops && St.Blind > 0) St.Blind--;
                    return;
                }
                if (fx == null) return;
                int i = St.Holds.IndexOf(this);
                if (i < 0) return;
                // holds opened inside this one and never closed end with it
                while (St.Holds.Count > i + 1) St.Holds[St.Holds.Count - 1].Dispose();
                for (int k = Actors.Count - 1; k >= 0; k--)
                {
                    var a = Actors[k];
                    if (a.Kept) { St.Loose.Add(a); continue; }
                    a.Remove();
                }
                Actors.Clear();
                St.Holds.Remove(this);
                // a key a hold around this one still needs stays drawn (drawn again for that shot below)
                List<string> shared = null;
                foreach (var key in StateKeys)
                {
                    bool kept = false;
                    foreach (var other in St.Holds) if (other.StateKeys.Contains(key)) { kept = true; break; }
                    if (kept) { (shared ??= new List<string>()).Add(key); continue; }
                    var truth = StoryTruth(Ctx, key);
                    Try("state back", () => fx.StateBack(key, truth));
                }
                StateKeys.Clear();
                if (ReferenceEquals(St.PresentOwner, this)) ClearPresent(St);
                if (St.Holds.Count == 0)
                {
                    ClearPresent(St);
                    Try("end", fx.End);
                    return;
                }
                // back to the shot of the hold around this one, on its last framing (its push is long over)
                var outer = St.Holds[St.Holds.Count - 1];
                if (shared != null) Needs(fx, outer, outer.Shot, shared); // what this one drew over the outer shot's needs goes back to them
                if (TryCam(outer.Ctx, St, outer.Shot, true, out var cam, out _))
                {
                    outer.Cam = cam;
                    Try("outer shot", () => { fx.HidePlayer(!outer.Shot.ShowPlayer); fx.Camera(cam, 0, "inout"); });
                }
            }
        }

        /// <summary>The story's own record of a level state for the level on now (StoryContext.LevelStates), or null.</summary>
        static JToken StoryTruth(StoryContext ctx, string key)
        {
            try
            {
                string level = ctx?.Engine?.LevelId;
                if (level == null || ctx.LevelStates == null || !ctx.LevelStates.TryGetValue(level, out var table) || table == null) return null;
                return table.TryGetValue(key, out var v) ? v : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>A moment that could not be staged: until it is disposed nothing else is staged either.</summary>
        sealed class BlindHandle : IDisposable
        {
            readonly State _st;
            readonly int _drops;
            bool _done;
            public BlindHandle(State st) { _st = st; _drops = st.Drops; st.Blind++; }
            public void Dispose()
            {
                if (_done) return;
                _done = true;
                if (_st.Drops == _drops && _st.Blind > 0) _st.Blind--;
            }
        }

        /// <summary>The live state when a camera may be staged for this context now (Cuts or Full, and no blind moment is open).</summary>
        static bool On(StoryContext ctx, out State st)
        {
            st = null;
            if (Mode(ctx) < StageMode.Cuts) return false;
            st = Live(ctx);
            return st != null && st.Blind == 0;
        }

        static void Try(string what, Action a) { try { a(); } catch (Exception e) { Report(what, e); } }
        static int SafeEpoch(IStageFx fx) { try { return fx.Epoch; } catch (Exception) { return -1; } }

        static IStageFx FxOf(StoryContext ctx)
        {
            if (ctx == null) return null;
            IStageFx fx = ctx.Engine as IStageFx;
            if (fx == null)
            {
                var p = Provider;
                if (p == null) return null;
                try { fx = p(ctx); } catch (Exception) { fx = null; }
            }
            if (fx == null) return null;
            try { return fx.Ready ? fx : null; } catch (Exception) { return null; }
        }

        /// <summary>The live state for a context, or null when the host draws no stages. A host that dropped its holds resets it.</summary>
        static State Live(StoryContext ctx)
        {
            var fx = FxOf(ctx);
            if (fx == null) return null;
            var st = States.GetValue(ctx, _ => new State());
            int epoch = SafeEpoch(fx);
            if (!ReferenceEquals(st.Fx, fx) || st.Epoch != epoch) { st.Drop(); st.Fx = fx; st.Epoch = epoch; }
            return st;
        }

        internal static bool Reduce(StoryContext ctx)
        {
            if (ctx == null) return false;
            if (ctx.Settings != null && ctx.Settings.ReduceMotion) return true;
            try { return ctx.Engine != null && ctx.Engine.ReduceMotion; } catch (Exception) { return false; }
        }

        static Func<string, StageFrame?> Finder(StoryContext ctx, State st) => id =>
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id.StartsWith("actor:", StringComparison.Ordinal))
                return st.Keys.TryGetValue(id.Substring(6), out var named) ? named.FrameNow : null;
            try { if (st.Fx != null && st.Fx.TryResolve(id, out var f)) return f; } catch (Exception e) { Report("resolve " + id, e); }
            if (id.StartsWith("obj:", StringComparison.Ordinal)) return null;
            if (st.Keys.TryGetValue(id, out var a) && a.Real) return a.FrameNow;
            return StageMath.Find(ctx.Engine, id);
        };

        internal static bool TryPoint(StoryContext ctx, State st, StageRef r, out double[] p)
        {
            p = null;
            if (r == null || st == null) return false;
            return StageMath.TryResolve(r, Finder(ctx, st), out p);
        }

        static bool TryCam(StoryContext ctx, State st, StageShot shot, bool settled, out StageCam cam, out string why)
        {
            cam = null;
            var find = Finder(ctx, st);
            if (!StageMath.TryPose(shot, find, out var pose, out why)) return false;
            cam = new StageCam { Id = shot.Id, Base = pose, Push = shot.Push, Hand = shot.Hand, Settled = settled };
            if (shot.Track && shot.Target != null && shot.Target.Id != null)
            {
                var t = shot.Target;
                cam.LiveTarget = () => StageMath.TryResolve(t, find, out var p) ? p : null;
            }
            return true;
        }

        static void Sink(bool on, string skin, double[] at, string side) { try { PresentSink?.Invoke(on, skin, at, side); } catch (Exception e) { Report("present", e); } }

        static void ClearPresent(State st)
        {
            st.PresentOwner = null;
            if (st.Present == null) return;
            st.Present = null; st.PresentAt = null;
            Sink(false, null, null, null);
        }

        // ------------------------------------------------------------------ what scene code asks

        /// <summary>Off, Lines (저시력), Cuts (움직임 줄이기) or Full for this context right now.</summary>
        public static StageMode Mode(StoryContext ctx)
        {
            if (FxOf(ctx) == null) return StageMode.Off;
            if (ctx.Settings != null && ctx.Settings.Profile == "lowvision") return StageMode.Lines;
            return Reduce(ctx) ? StageMode.Cuts : StageMode.Full;
        }

        /// <summary>The host can hold a camera for this context (false under FakeStoryHost and for 저시력).</summary>
        public static bool Available(StoryContext ctx) => Mode(ctx) >= StageMode.Cuts;

        /// <summary>
        /// Something asked for now would really be staged: Available, and not inside a moment that could not be staged.
        /// For scene code that must do its own work only when the moment is on screen (most code never needs to ask).
        /// </summary>
        public static bool Staged(StoryContext ctx)
        {
            try { return On(ctx, out _); } catch (Exception) { return false; }
        }

        /// <summary>A hold is on.</summary>
        public static bool Active(StoryContext ctx)
        {
            if (ctx == null || !States.TryGetValue(ctx, out var st) || st.Fx == null) return false;
            if (SafeEpoch(st.Fx) != st.Epoch) return false;
            return st.Holds.Count > 0;
        }

        /// <summary>
        /// Holds the camera on a shot until the result is disposed (put it in a using): letterbox, no HUD, controls held,
        /// the player's body hidden, the shot's Needs drawn. blend > 0 eases in from the view on screen; default is a cut.
        /// Holds nest: the inner one's end puts the outer shot back. Returns a dummy (and changes nothing) when staging is
        /// off, the shot is for another level, or one of its refs cannot be found.
        /// </summary>
        public static IDisposable Hold(StoryContext ctx, StageShot shot, double blend = 0)
        {
            try { return (IDisposable)HoldCore(ctx, shot, blend, out var blind) ?? blind ?? None; }
            catch (Exception e) { Report("hold", e); return None; }
        }

        static HoldHandle HoldCore(StoryContext ctx, StageShot shot, double blend, out IDisposable blind)
        {
            blind = null;
            if (!On(ctx, out var st)) return null;
            if (shot == null) { blind = GoBlind(st); return null; }
            if (!string.IsNullOrEmpty(shot.Id) && StageShots.Find(shot.Id) == null) StageShots.Register(shot); // QA sees shots made on the fly too
            if (!LevelFits(ctx, shot)) { blind = GoBlind(st); return null; }
            if (!TryCam(ctx, st, shot, false, out var cam, out var why)) { Warn($"shot {shot.Id ?? "(unnamed)"}: {why}"); blind = GoBlind(st); return null; }
            var fx = st.Fx;
            var h = new HoldHandle(ctx, st, shot) { Cam = cam };
            if (st.Holds.Count == 0)
            {
                var cine = ctx.Cine;
                try { fx.Begin(new StageBegin { HidePlayer = !shot.ShowPlayer, Busy = () => cine != null && cine.Busy, Held = () => cine != null && cine.Held }); }
                catch (Exception e) { Report("begin", e); Try("end", fx.End); blind = GoBlind(st); return null; }
                // bodies placed just before the first hold belong to it
                foreach (var a in st.Loose) if (!a.Kept) h.Actors.Add(a);
                st.Loose.RemoveAll(a => !a.Kept);
            }
            st.Holds.Add(h);
            Needs(fx, h, shot);
            Try("camera", () => { fx.HidePlayer(!shot.ShowPlayer); fx.Camera(cam, Reduce(ctx) ? 0 : Math.Max(0, blend), "inout"); });
            return h;
        }

        /// <summary>
        /// The moment cannot be staged. Bodies placed for it just before (they would have joined its first hold) go too:
        /// a stand-in without its shot would stand in the player's own view.
        /// </summary>
        static IDisposable GoBlind(State st)
        {
            if (st.Holds.Count == 0)
                foreach (var a in st.Loose.ToArray()) if (!a.Kept) a.Remove();
            return new BlindHandle(st);
        }

        static bool LevelFits(StoryContext ctx, StageShot shot)
        {
            if (shot.Level == null) return true;
            string level = ctx.Engine.LevelId;
            if (level == shot.Level) return true;
            Warn($"shot {shot.Id ?? "(unnamed)"} is for '{shot.Level}', the level is '{level ?? "-"}'");
            return false;
        }

        static void Needs(IStageFx fx, HoldHandle h, StageShot shot, List<string> only = null)
        {
            if (shot?.Needs == null) return;
            foreach (var kv in shot.Needs)
            {
                var key = kv.Key; var value = kv.Value;
                if (key == null || value == null) continue;
                if (only != null && !only.Contains(key)) continue;
                h.StateKeys.Add(key);
                Try("state " + key, () => fx.State(key, value));
            }
        }

        /// <summary>
        /// The hold that is on moves to another shot: a cut, or a blend over seconds (a cut under reduce motion). Nothing
        /// without a hold. Not awaited: wait with Stage.Beat if the story should pause for the move.
        /// </summary>
        public static void Cut(StoryContext ctx, StageShot shot, double seconds = 0)
        {
            try
            {
                if (shot == null || !On(ctx, out var st) || st.Holds.Count == 0) return;
                if (!LevelFits(ctx, shot)) return;
                if (!string.IsNullOrEmpty(shot.Id) && StageShots.Find(shot.Id) == null) StageShots.Register(shot);
                if (!TryCam(ctx, st, shot, false, out var cam, out var why)) { Warn($"shot {shot.Id ?? "(unnamed)"}: {why}"); return; }
                var h = st.Holds[st.Holds.Count - 1];
                h.Shot = shot; h.Cam = cam;
                Needs(st.Fx, h, shot);
                st.Fx.HidePlayer(!shot.ShowPlayer);
                st.Fx.Camera(cam, Reduce(ctx) ? 0 : Math.Max(0, seconds), "inout");
            }
            catch (Exception e) { Report("cut", e); }
        }

        /// <summary>A small dolly on the shot that is held, toward (or away from) its target. Nothing under reduce motion.</summary>
        public static void Nudge(StoryContext ctx, double dolly = 0.35, double seconds = 1.2)
        {
            try
            {
                if (!On(ctx, out var st) || Reduce(ctx) || st.Holds.Count == 0) return;
                var now = st.Fx.Now;
                if (now == null) return;
                var h = st.Holds[st.Holds.Count - 1];
                var cam = new StageCam
                {
                    Id = h.Cam?.Id, Base = now.Clone(), Hand = h.Cam?.Hand ?? 0, LiveTarget = h.Cam?.LiveTarget,
                    Push = new StagePush { Dolly = dolly, Seconds = Math.Max(0.1, seconds), Ease = "out" },
                };
                h.Cam = cam;
                st.Fx.Camera(cam, 0, "inout");
            }
            catch (Exception e) { Report("nudge", e); }
        }

        /// <summary>
        /// A choice staged inside the moment: holds the shot and sets how the talks, choices and cards inside are drawn.
        /// Dispose (a using) ends both. A dummy when staging is off.
        /// </summary>
        public static IDisposable Moment(StoryContext ctx, StageShot shot, StagePresent present = null, double blend = 0)
        {
            try
            {
                var h = HoldCore(ctx, shot, blend, out var blind);
                if (h == null) return blind ?? None;
                if (present != null)
                {
                    Present(ctx, present.Skin, present.Anchor, present.Side);
                    if (h.St.Present != null) h.St.PresentOwner = h;
                }
                return h;
            }
            catch (Exception e) { Report("moment", e); return None; }
        }

        /// <summary>
        /// The reaction to a pick: runs the entry for choiceId (else "*"), then waits its length (0.6 to 1.5 s) so the
        /// answer is seen before the story goes on. Already complete, and no lambda is called, when staging is off.
        /// </summary>
        public static Task React(StoryContext ctx, string choiceId, StageReactions reactions)
        {
            if (reactions == null || !Reacts(ctx)) return Task.CompletedTask;
            Action<StageBeat> beat = null;
            if (choiceId != null) reactions.TryGetValue(choiceId, out beat);
            if (beat == null) reactions.TryGetValue("*", out beat);
            return beat == null ? Task.CompletedTask : React(ctx, beat);
        }

        /// <summary>
        /// One reaction, whatever was picked. 저시력 (Lines): only the lines in it play (every other member is a no-op
        /// there, Do is skipped), and the reaction lasts as long as they do.
        /// </summary>
        public static Task React(StoryContext ctx, Action<StageBeat> beat)
        {
            try
            {
                if (beat == null) return Task.CompletedTask;
                if (On(ctx, out var st))
                {
                    var b = new StageBeat(ctx);
                    try { beat(b); } catch (Exception e) { Report("react", e); }
                    return st.Fx.Wait(StageMath.ReactSeconds(b.Seconds, Reduce(ctx))) ?? Task.CompletedTask;
                }
                if (!LinesOnly(ctx)) return Task.CompletedTask;
                var lines = new StageBeat(ctx, linesOnly: true);
                try { beat(lines); } catch (Exception e) { Report("react", e); }
                return lines.Spoken.Count == 0 ? Task.CompletedTask : Task.WhenAll(lines.Spoken);
            }
            catch (Exception e) { Report("react", e); return Task.CompletedTask; }
        }

        /// <summary>A reaction plays: staged (Cuts, Full), or its lines alone for 저시력.</summary>
        static bool Reacts(StoryContext ctx)
        {
            try { return On(ctx, out _) || LinesOnly(ctx); } catch (Exception) { return false; }
        }

        /// <summary>저시력, with no blind moment open: lines are shown and read aloud, nothing else is staged.</summary>
        static bool LinesOnly(StoryContext ctx)
        {
            if (Mode(ctx) != StageMode.Lines) return false;
            var st = Live(ctx);
            return st != null && st.Blind == 0;
        }

        /// <summary>
        /// Ends everything staged for this context now: every hold, every body (kept ones too), lights, line, focus, the
        /// presentation. For a scene's own finally when it cannot use a using, and for whoever resets a run.
        /// </summary>
        public static void Clear(StoryContext ctx)
        {
            try
            {
                if (ctx == null || !States.TryGetValue(ctx, out var st) || st.Fx == null) return;
                var fx = st.Fx;
                if (SafeEpoch(fx) != st.Epoch) { st.Drop(); st.Epoch = SafeEpoch(fx); return; }
                if (st.Holds.Count > 0) st.Holds[0].Dispose();
                foreach (var a in st.Loose.ToArray()) a.Remove();
                st.Loose.Clear(); st.Keys.Clear();
                st.Blind = 0; st.Drops++; // blind moments still open are over too
                ClearPresent(st);
                Try("end", fx.End);
            }
            catch (Exception e) { Report("clear", e); }
        }
    }
}

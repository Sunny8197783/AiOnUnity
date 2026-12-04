// Staging, part 3b (pure): the small types scene code holds while a moment is staged. All of them are safe to use when
// nothing is staged: StageActor.None does nothing, a StageBeat is only ever built while the stage is on.
//   StageMode       Off, Lines, Cuts, Full
//   StagePresent    how the talks, choices and cards of a moment are drawn (skin, anchor, side)
//   StageReactions  choice id -> what plays for it
//   StageActor      a body in the frame: a stand-in the stage spawned, or an NPC of the level it borrowed
//   StageBeat       what a reaction to a pick does (a cut, a nod, a light), built inside Stage.React
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AiOn.Story
{
    public enum StageMode { Off, Lines, Cuts, Full }

    /// <summary>How the next talk, choice or card is drawn: the readable UI's skin, beside a place in the world.</summary>
    public sealed class StagePresent
    {
        /// <summary>
        /// The overlay's skin (AiOn.UI.StagePresentation.Skin), passed through as it is: null (the HUD's slate), "phone",
        /// "intercom", "desk", "night", "paper".
        /// </summary>
        public string Skin;
        /// <summary>The place the choice sits beside (null = the skin's own default).</summary>
        public StageRef Anchor;
        /// <summary>Which side of the anchor (AiOn.UI.StagePresentation.Side), passed through as it is.</summary>
        public string Side;
        public StagePresent() { }
        public StagePresent(string skin, StageRef anchor = null, string side = null) { Skin = skin; Anchor = anchor; Side = side; }
    }

    /// <summary>choice id -> what plays for it; "*" is any other pick.</summary>
    public sealed class StageReactions : Dictionary<string, Action<StageBeat>> { }

    /// <summary>
    /// A body in a staged moment. Always safe to call: when staging is off this is StageActor.None and every call does
    /// nothing. Removed with the hold it was made for, unless Keep(). One placed while no hold is on stays until Remove
    /// (or Dispose: it can sit in a using), the next hold's end, Stage.Clear or the level's end.
    /// </summary>
    public sealed class StageActor : IDisposable
    {
        public static readonly StageActor None = new StageActor(null, null, null, false, null);

        readonly StoryContext _ctx;
        readonly Stage.State _st;
        readonly IStageActorFx _fx;
        internal readonly bool Spawned;
        internal bool Kept, Gone;
        /// <summary>The key a shot can name it by: StageRef.Of("actor:" + Key).</summary>
        public readonly string Key;

        internal StageActor(StoryContext ctx, Stage.State st, IStageActorFx fx, bool spawned, string key) { _ctx = ctx; _st = st; _fx = fx; Spawned = spawned; Key = key; }

        /// <summary>A body is really there (false for the dummy and after Remove).</summary>
        public bool Real => _fx != null && !Gone && Alive();
        bool Alive() { try { return _fx.Alive; } catch (Exception) { return false; } }
        /// <summary>The story's handle on the body (null for the dummy).</summary>
        public IStoryPerson Person => Real ? _fx.Person : null;
        /// <summary>A ref that follows this actor (for a tracking shot or a light); null for the dummy.</summary>
        public StageRef Ref => Real && Key != null ? StageRef.Of("actor:" + Key) : null;
        /// <summary>A fixed point taken now in the actor's own frame: to its right, up, in front (null for the dummy).</summary>
        public StageRef At(double right, double up, double forward)
        {
            if (!Real) return null;
            try { var f = _fx.Frame; return StageRef.At(StageMath.Offset(f.Point, f.Yaw, right, up, forward)); }
            catch (Exception e) { Stage.Report("actor.At", e); return null; }
        }
        /// <summary>The actor's head, taken now.</summary>
        public StageRef Head => At(0, 1.5, 0);
        /// <summary>Where it stands and faces now (null for the dummy).</summary>
        internal StageFrame? FrameNow
        {
            get
            {
                if (!Real) return null;
                try { return _fx.Frame; } catch (Exception) { return null; }
            }
        }

        StageActor Do(string what, Action<IStageActorFx> a)
        {
            if (!Real) return this;
            try { a(_fx); } catch (Exception e) { Stage.Report("actor." + what, e); }
            return this;
        }

        /// <summary>idle, walk, talk, phone, wave, point, sit, sitChair, crouch, carry... (IStoryPerson.SetAnim).</summary>
        public StageActor Anim(string anim, double? speed = null) => Do("Anim", f => f.Anim(anim, speed));
        /// <summary>One-shot clips: pickup, throw, hurt... (IStoryPerson.Play).</summary>
        public StageActor Clip(string clip) => Do("Clip", f => f.Clip(clip));
        /// <summary>Head and eyes toward a place; null looks ahead again. A bare "player" means the player's eyes (1.55 m up), not their feet.</summary>
        public StageActor LookAt(StageRef at) => Do("LookAt", f =>
        {
            var r = EyesIfBarePlayer(at);
            f.LookAt(r != null && Stage.TryPoint(_ctx, _st, r, out var p) ? p : null);
        });

        /// <summary>The eye height a bare StageRef.Of("player") gets in LookAt.</summary>
        public const double PlayerEyes = 1.55;

        internal static StageRef EyesIfBarePlayer(StageRef at) =>
            at != null && at.Id == "player" && at.Space == StageSpace.World && at.A == 0 && at.B == 0 && at.C == 0 ? at.Up(PlayerEyes) : at;
        /// <summary>The body turns toward a place.</summary>
        public StageActor Face(StageRef toward, double seconds = 0.4) => Do("Face", f =>
        {
            if (toward == null || !Stage.TryPoint(_ctx, _st, toward, out var p)) return;
            var fr = f.Frame;
            f.Face(StageMath.YawToward(fr.X, fr.Z, p[0], p[2]), Stage.Reduce(_ctx) ? 0 : seconds);
        });
        /// <summary>The body turns to a yaw (radians, 0 north, positive left).</summary>
        public StageActor Turn(double yaw, double seconds = 0.4) => Do("Turn", f => f.Face(yaw, Stage.Reduce(_ctx) ? 0 : seconds));
        /// <summary>backpack, waterJug, walker, flashlight, phone, baton, basket, cart (IStoryPerson.SetProp).</summary>
        public StageActor Prop(string prop, bool on = true) => Do("Prop", f => f.Prop(prop, on));
        /// <summary>Shown or hidden for the hold (a borrowed NPC goes back to how it was).</summary>
        public StageActor Show(bool visible = true) => Do("Show", f => f.Show(visible));
        /// <summary>The mouth moves for this long (a staged line of theirs).</summary>
        public StageActor Speak(double seconds = 2) => Do("Speak", f => f.Speak(seconds));
        public StageActor Nod() => Do("Nod", f => f.Nod());
        public StageActor MoveTo(StageRef at, double yaw) => Do("MoveTo", f => { if (Stage.TryPoint(_ctx, _st, at, out var p)) f.Place(p[0], p[1], p[2], yaw); });
        /// <summary>Stays when its hold ends (it walks off after the cut): Remove it yourself, or it goes with the level.</summary>
        public StageActor Keep() { if (Real) Kept = true; return this; }

        /// <summary>Walks through the places at speed (m/s) and stands; complete at once for the dummy.</summary>
        public Task WalkTo(double speed, params StageRef[] path)
        {
            if (!Real || path == null || path.Length == 0) return Task.CompletedTask;
            try
            {
                var pts = new List<(double x, double z)>(path.Length);
                foreach (var r in path) if (Stage.TryPoint(_ctx, _st, r, out var p)) pts.Add((p[0], p[2]));
                return pts.Count == 0 ? Task.CompletedTask : _fx.Walk(pts, speed > 0 ? speed : 1.3) ?? Task.CompletedTask;
            }
            catch (Exception e) { Stage.Report("actor.WalkTo", e); return Task.CompletedTask; }
        }
        public Task WalkTo(params StageRef[] path) => WalkTo(1.3, path);

        /// <summary>Now (a spawned body is destroyed; a borrowed NPC goes back to how it was). Safe to call twice.</summary>
        public void Remove()
        {
            if (_fx == null || Gone) return;
            Gone = true;
            try { _fx.Remove(); } catch (Exception e) { Stage.Report("actor.Remove", e); }
            _st?.Forget(this);
        }

        /// <summary>Remove: an actor placed without a hold can sit in a using.</summary>
        public void Dispose() => Remove();
    }

    /// <summary>
    /// A reaction to a pick: a few small things at once, then a short wait (0.6 to 1.5 s) before the story goes on.
    /// Built inside Stage.React, which calls the lambda only when staging is on.
    /// </summary>
    public sealed class StageBeat
    {
        readonly StoryContext _ctx;
        readonly bool _linesOnly;
        internal double Seconds = StageMath.ReactDefault;
        /// <summary>The lines this reaction said (a 저시력 reaction lasts as long as they do).</summary>
        internal readonly List<Task> Spoken = new List<Task>();
        internal StageBeat(StoryContext ctx, bool linesOnly = false) { _ctx = ctx; _linesOnly = linesOnly; }

        public StageBeat Cut(StageShot shot, double seconds = 0) { Stage.Cut(_ctx, shot, seconds); return this; }
        /// <summary>A small push in on the shot that is held (nothing under reduce motion).</summary>
        public StageBeat Push(double dolly = 0.35, double seconds = 1.2) { Stage.Nudge(_ctx, dolly, seconds); return this; }
        public StageBeat Anim(StageActor who, string anim, double? speed = null) { who?.Anim(anim, speed); return this; }
        public StageBeat Clip(StageActor who, string clip) { who?.Clip(clip); return this; }
        public StageBeat Nod(StageActor who) { who?.Nod(); return this; }
        public StageBeat Face(StageActor who, StageRef toward) { who?.Face(toward); return this; }
        public StageBeat LookAt(StageActor who, StageRef at) { who?.LookAt(at); return this; }
        public StageBeat Speak(StageActor who, double seconds = 1.2) { who?.Speak(seconds); return this; }
        public StageBeat Light(StageRef at, double intensity = 3, string color = null, double range = 6, int slot = 0) { Stage.Light(_ctx, at, intensity, color, range, slot); return this; }
        public StageBeat LightOff(int slot = 0) { Stage.LightOff(_ctx, slot); return this; }
        /// <summary>A staged line (the only member that plays for 저시력, where the reaction waits for it).</summary>
        public StageBeat Line(string speaker, string text, int? ms = null)
        {
            var t = Stage.Line(_ctx, speaker, text, ms);
            if (t != null && !t.IsCompleted) Spoken.Add(t);
            return this;
        }
        public StageBeat Focus(StageRef at, double aperture = 2.8) { Stage.Focus(_ctx, at, aperture); return this; }
        /// <summary>Anything else that should happen only when the moment is staged (skipped for 저시력, where nothing is staged).</summary>
        public StageBeat Do(Action action)
        {
            if (_linesOnly) return this;
            try { action?.Invoke(); } catch (Exception e) { Stage.Report("beat.Do", e); }
            return this;
        }
        /// <summary>How long the reaction is held: kept within 0.6 to 1.5 s.</summary>
        public StageBeat For(double seconds) { Seconds = seconds; return this; }
    }
}

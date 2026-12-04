// Staging, part 3 continued (pure): what stands and sounds inside a staged moment. The other half of the Stage facade
// (Stage.cs holds the camera: Hold, Cut, Moment, React, Clear): bodies, the spoken line, lights, the focus pull, how the
// talks and choices are drawn, and the unrecorded wait. Every member is a no-op with a harmless dummy when staging is off.
using System;
using System.Threading.Tasks;

namespace AiOn.Story
{
    public static partial class Stage
    {
        /// <summary>
        /// A stand-in body by preset (jeongmin, seoyeon, manager, clerk, guide, coworker, elder, patient, crowd, crowd1..20;
        /// the crowd presets are cast so faces differ), standing at a place on the floor, facing yaw (radians, 0 north,
        /// positive left), in an animation. It belongs to the hold that is on (or to the next one begun) and is removed when
        /// that hold ends, unless Keep(). key names it for shots ("actor:key"; the preset when null). The body is named
        /// Spawned_<preset>, so TalkFacing takes it as the speaker's body (their mouth moves on their lines).
        /// </summary>
        public static StageActor Actor(StoryContext ctx, string preset, StageRef at, double yaw = 0, string anim = "idle", string key = null)
        {
            try
            {
                if (string.IsNullOrEmpty(preset) || !On(ctx, out var st)) return StageActor.None;
                if (!TryPoint(ctx, st, at, out var p)) { Warn($"actor {preset}: place not found: {at}"); return StageActor.None; }
                var body = st.Fx.Spawn(preset, p[0], p[1], p[2], yaw);
                if (body == null) { Warn($"actor {preset}: the host could not make it"); return StageActor.None; }
                var a = new StageActor(ctx, st, body, true, key ?? preset);
                Own(st, a);
                a.Anim(anim ?? "idle");
                return a;
            }
            catch (Exception e) { Report("actor", e); return StageActor.None; }
        }

        /// <summary>Stage.Actor, turned toward a place instead of a yaw.</summary>
        public static StageActor ActorFacing(StoryContext ctx, string preset, StageRef at, StageRef toward, string anim = "idle", string key = null)
        {
            try
            {
                if (!On(ctx, out var st)) return StageActor.None;
                double yaw = 0;
                if (TryPoint(ctx, st, at, out var p) && TryPoint(ctx, st, toward, out var q)) yaw = StageMath.YawToward(p[0], p[2], q[0], q[2]);
                return Actor(ctx, preset, at, yaw, anim, key);
            }
            catch (Exception e) { Report("actor", e); return StageActor.None; }
        }

        /// <summary>
        /// An NPC of the level, borrowed for the moment: pose it, show it, turn its head. When its hold ends it goes back to
        /// where and how it was (place, facing, animation, shown or hidden), each only where the stage changed it and the
        /// story has not changed it since (the story wins). Keep() hands it to the story as it is. The dummy when the
        /// level has none.
        /// </summary>
        public static StageActor Npc(StoryContext ctx, string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name) || !On(ctx, out var st)) return StageActor.None;
                if (st.Keys.TryGetValue(name, out var had) && had.Real && !had.Spawned) return had;
                var body = st.Fx.Npc(name);
                if (body == null) { Warn($"npc {name}: not in this level"); return StageActor.None; }
                var a = new StageActor(ctx, st, body, false, name);
                Own(st, a);
                return a;
            }
            catch (Exception e) { Report("npc", e); return StageActor.None; }
        }

        /// <summary>정민 as a body in the frame (the player's own is hidden while a camera is held): where the player stands, facing as they face.</summary>
        public static StageActor Double(StoryContext ctx, string anim = "idle", string key = "self")
        {
            try { return On(ctx, out _) ? Actor(ctx, "jeongmin", StageRef.Of("player"), ctx.Engine.PlayerYaw, anim, key) : StageActor.None; }
            catch (Exception e) { Report("double", e); return StageActor.None; }
        }

        static void Own(State st, StageActor a)
        {
            if (st.Holds.Count > 0) st.Holds[st.Holds.Count - 1].Actors.Add(a); else st.Loose.Add(a);
            if (a.Key != null) st.Keys[a.Key] = a;
        }

        /// <summary>
        /// Puts the (unseen) player somewhere for the hold, on the floor under the place: TalkFacing turns a speaker toward
        /// the player and looks for a speaker's body near the player, so 정민 should stand where the fiction has him. Call it
        /// before anyone looks at "player". Put back when the hold ends, unless the story moved the player meanwhile.
        /// </summary>
        public static void StandAt(StoryContext ctx, StageRef at, double yaw)
        {
            try
            {
                if (!On(ctx, out var st) || st.Holds.Count == 0) return;
                if (TryPoint(ctx, st, at, out var p)) st.Fx.PlacePlayer(p[0], p[1], p[2], yaw);
            }
            catch (Exception e) { Report("standAt", e); }
        }

        /// <summary>
        /// A short spoken line as a subtitle (speaker may be null). NOT ctx.Caption: nothing is recorded. Completes when it
        /// has been shown (ms, else reading time), or sooner when the player presses Space / Enter / clicks (not in its
        /// first 0.22 s); already complete when staging is off. Always drawn: it is dialogue with no sound behind it, so
        /// the captions setting does not hide it. 저시력: read aloud, and it holds at least as long as the reading takes
        /// (StageMath.SpokenSeconds); await it there, since the next talk's own reading cuts the speech off.
        /// Fire and go on with "_ = Stage.Line(...)" only for a line nothing is said right after.
        /// </summary>
        public static Task Line(StoryContext ctx, string speaker, string text, int? ms = null)
        {
            try
            {
                if (string.IsNullOrEmpty(text) || Mode(ctx) == StageMode.Off) return Task.CompletedTask;
                var st = Live(ctx);
                if (st == null || st.Blind > 0) return Task.CompletedTask;
                bool aloud = ctx.Settings != null && ctx.Settings.Profile == "lowvision";
                double seconds = StageMath.LineWaitSeconds(speaker, text, ms, aloud);
                st.Fx.Line(speaker, text, seconds);
                return st.Fx.WaitLine(seconds) ?? Task.CompletedTask;
            }
            catch (Exception e) { Report("line", e); return Task.CompletedTask; }
        }

        /// <summary>Takes the staged line off now.</summary>
        public static void ClearLine(StoryContext ctx)
        {
            try { if (Mode(ctx) != StageMode.Off) Live(ctx)?.Fx.Line(null, null, 0); }
            catch (Exception e) { Report("clearLine", e); }
        }

        /// <summary>
        /// A soft fill light (no shadows) at a place, in slot 0..2: intensity on StoryCine's scale (3 is a gentle key, 6 a
        /// strong one), colour '#rrggbb', range in metres. It fades in; every light goes when the last hold ends.
        /// </summary>
        public static void Light(StoryContext ctx, StageRef at, double intensity = 3, string color = null, double range = 6, int slot = 0, double seconds = 0.4)
        {
            try
            {
                if (!On(ctx, out var st) || !TryPoint(ctx, st, at, out var p)) return;
                st.Fx.Light(slot, p[0], p[1], p[2], Math.Max(0, intensity), color, range, Math.Max(0, seconds));
            }
            catch (Exception e) { Report("light", e); }
        }

        public static void LightOff(StoryContext ctx, int slot = 0, double seconds = 0.3)
        {
            try { if (On(ctx, out var st)) st.Fx.Light(slot, 0, -500, 0, 0, null, 1, Math.Max(0, seconds)); }
            catch (Exception e) { Report("lightOff", e); }
        }

        /// <summary>Depth of field pulled onto a place (it follows a ref that moves); null turns it off. Off again when the last hold ends.</summary>
        public static void Focus(StoryContext ctx, StageRef at, double aperture = 2.8, double seconds = 0.6)
        {
            try
            {
                if (!On(ctx, out var st)) return;
                if (at == null) { st.Fx.Focus(null, aperture, 0); return; }
                var find = Finder(ctx, st);
                if (!StageMath.TryResolve(at, find, out var first)) return;
                Func<double[]> read = at.Id == null ? () => first : (Func<double[]>)(() => StageMath.TryResolve(at, find, out var p) ? p : first);
                st.Fx.Focus(read, aperture, Reduce(ctx) ? 0 : Math.Max(0, seconds));
            }
            catch (Exception e) { Report("focus", e); }
        }

        /// <summary>
        /// How the next talk, choice or card is drawn: the readable UI's skin (null, "phone", "intercom", "desk", "night",
        /// "paper") beside a place, on a side ("left", "right", null = the side with more room); all three are passed
        /// through to AiOn.UI.StagePresentation, the anchor resolved to a point. Stays until EndPresent or the end of the
        /// last hold: outside a hold pair it with EndPresent in a finally, or use Presenting. Nothing when staging is off,
        /// so the plain talk box and card are drawn.
        /// </summary>
        public static void Present(StoryContext ctx, string skin, StageRef anchor = null, string side = null)
        {
            try
            {
                if (!On(ctx, out var st)) return;
                double[] p = null;
                if (anchor != null && !TryPoint(ctx, st, anchor, out p)) Warn($"present {skin}: anchor not found: {anchor}");
                st.Present = new StagePresent(skin, anchor, side);
                st.PresentAt = p;
                Sink(true, skin, p, side);
            }
            catch (Exception e) { Report("present", e); }
        }

        sealed class PresentScope : IDisposable
        {
            readonly StoryContext _ctx;
            readonly StagePresent _before;
            readonly HoldHandle _owner;
            bool _done;
            public PresentScope(StoryContext ctx, StagePresent before, HoldHandle owner) { _ctx = ctx; _before = before; _owner = owner; }
            public void Dispose()
            {
                if (_done) return;
                _done = true;
                if (_before == null || !Active(_ctx)) { EndPresent(_ctx); return; }
                // inside a moment that had its own presentation: that one is back
                Present(_ctx, _before.Skin, _before.Anchor, _before.Side);
                if (States.TryGetValue(_ctx, out var st) && st.Present != null && st.Holds.Contains(_owner)) st.PresentOwner = _owner;
            }
        }

        /// <summary>
        /// Present for the length of a using. Outside a hold the choice sits beside a place in the player's own view;
        /// inside a moment it replaces the moment's presentation until it is disposed. A dummy when staging is off.
        /// </summary>
        public static IDisposable Presenting(StoryContext ctx, string skin, StageRef anchor = null, string side = null)
        {
            try
            {
                if (!On(ctx, out var st)) return None;
                var before = st.Present; var owner = st.PresentOwner;
                Present(ctx, skin, anchor, side);
                return new PresentScope(ctx, before, owner);
            }
            catch (Exception e) { Report("presenting", e); return None; }
        }

        /// <summary>Back to the plain talk box and cards.</summary>
        public static void EndPresent(StoryContext ctx)
        {
            if (ctx == null || !States.TryGetValue(ctx, out var st)) return;
            ClearPresent(st);
        }

        /// <summary>What Present set for this context (null = plain), and where its anchor resolved to (story frame, or null).</summary>
        public static StagePresent Presentation(StoryContext ctx) => ctx != null && States.TryGetValue(ctx, out var st) ? st.Present : null;
        public static double[] PresentationAnchor(StoryContext ctx) => ctx != null && States.TryGetValue(ctx, out var st) ? st.PresentAt : null;

        /// <summary>
        /// A wait of real seconds that nothing records and no test sees (already complete when no camera is staged):
        /// time for a cut to land or a gesture to play. At most StageMath.BeatMax (5 s): the player cannot skip it, so a
        /// longer pause belongs in a StoryCine.Play, which can be skipped.
        /// </summary>
        public static Task Beat(StoryContext ctx, double seconds)
        {
            try
            {
                if (seconds <= 0 || double.IsNaN(seconds) || !On(ctx, out var st)) return Task.CompletedTask;
                return st.Fx.Wait(Math.Min(seconds, StageMath.BeatMax)) ?? Task.CompletedTask;
            }
            catch (Exception e) { Report("beat", e); return Task.CompletedTask; }
        }
    }
}

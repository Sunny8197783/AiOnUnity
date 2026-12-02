// The ending epilogue (competition upgrade, the judges' "wow" moment): after the last-day path, a 45-90 second real-time
// film of where 정민 is now, one per path, varied by the world ending a town path reached and by whom the player helped,
// closing on a quiet title card before the ending document.
//   EpilogueRun.Play(ctx, plan, ripples)
//     1. the score fades in and the 2.39:1 bars ease in
//     2. the ripple crane ("그날의 선택들": what the early choices led to), at most two rows, if the run has any
//     3. the path's reels (EpilogueReels): each enters its level and plays its shots; the cutscene holds its black between
//     4. the title card over black (IEpilogueFx.Card, or a caption without the effect), while the score ends
// Hold Space / Esc / Enter (a pad's B or Start) for a second to skip it all (StoryCine.HoldToSkip: a press alone does not).
// Reduce motion and low vision get still frames that dissolve slowly into each other, and no rack focus.
// Presentation only: it records nothing and changes no run state, and whatever it throws, Evac.Ending goes on.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AiOn.Game;

namespace AiOn.Story.Epilogue
{
    /// <summary>Everything one epilogue's reels share: the story context, the plan, the effects and the current cast.</summary>
    public sealed class EpilogueSet
    {
        public StoryContext Ctx;
        public EpiloguePlan Plan;
        /// <summary>The host's epilogue effects (null without them).</summary>
        public IEpilogueFx Fx;
        /// <summary>Depth of field: the effects, or null on still frames.</summary>
        public IEpilogueFx Lens;
        /// <summary>Reduce motion or low vision: still frames with dissolves.</summary>
        public bool Still;
        public EpilogueCast Cast;
    }

    /// <summary>One place of an epilogue: the level it plays in, its light and sound, and its shots.</summary>
    public sealed class EpilogueReel
    {
        public string Name, Level, Spawn, Env, Ambience;
        /// <summary>The grid at this place (the south has power; 연무동 may not yet). null leaves it.</summary>
        public bool? Power;
        public List<(string key, object value)> States = new();
        /// <summary>
        /// The framing the level fades in on when the reel changes level (the host's load fades from black to whatever the
        /// camera shows): the reel's first shot then starts without a second fade. null: the default spawn view.
        /// </summary>
        public CameraShot First;
        /// <summary>Runs once the level is in (hide a standing NPC, ...).</summary>
        public Action<StoryContext> Before;
        /// <summary>Builds the shots once the level is in: spawn the opening cast, cue the rest on the shots.</summary>
        public Func<EpilogueSet, List<CineShot>> Shots;
    }

    public static class EpilogueRun
    {
        /// <summary>Seconds a skip key must be held (a stray press does not end a moving scene).</summary>
        public const double HoldSeconds = 1.0;
        /// <summary>Scope: the bars of a film.</summary>
        public const double Aspect = 2.39;
        /// <summary>At most this many ripple rows open the epilogue (the rest are in the debrief).</summary>
        public const int RippleRows = 2;
        /// <summary>
        /// The 저시력 profile's id as the settings store it (SettingsForm.Profiles, StoryDirector's profile table,
        /// HostSettings.LowVision). Not StorySettings' doc comment's "low-vision": no setting ever holds that.
        /// </summary>
        public const string LowVisionProfile = "lowvision";

        /// <summary>Held still frames with a slow dissolve instead of camera motion and rack focus: reduce motion, or low vision.</summary>
        public static bool StillFrames(StoryContext ctx) => ctx.Engine.ReduceMotion || ctx.Settings?.Profile == LowVisionProfile;

        /// <summary>Evac.Ending stops waiting after this many seconds whatever happens (a fail-safe, not a pacing).</summary>
        public const double WatchdogSeconds = 240;
        /// <summary>The title card's hold and fade.</summary>
        public const double CardSeconds = 7.0, CardFade = 1.6;

        /// <summary>What a run of the epilogue did (the tests and the fallback read it).</summary>
        public sealed class Report
        {
            public bool Started;
            public string Result;
            public List<string> Reels = new();
            public int Shots;
            public double Seconds;
            public bool Card;
            public EpilogueCast LastCast;
            public readonly List<string> CastLog = new();
        }

        /// <summary>
        /// Plays the epilogue of a plan. Completes with "done", "skipped", "busy" (a cutscene is playing) or "none" (no
        /// cutscene player). report (optional) is filled as it goes.
        /// </summary>
        public static async Task<string> Play(StoryContext ctx, EpiloguePlan plan, IReadOnlyList<RippleRow> ripples = null, Report report = null)
        {
            var cine = ctx?.Cine;
            report ??= new Report();
            if (cine == null || plan == null) return report.Result = "none";
            if (cine.Busy) return report.Result = "busy";
            var fx = cine.Fx as IEpilogueFx;
            bool still = StillFrames(ctx);
            var set = new EpilogueSet { Ctx = ctx, Plan = plan, Fx = fx, Lens = still ? null : fx, Still = still };
            var reels = EpilogueReels.For(set);
            report.Started = true;
            var skip = new HoldSkip(ctx, cine, fx);
            string res = "done";
            double t0 = 0;
            Action<double> clock = dt => t0 += dt;
            ctx.Engine.Frame += clock;
            cine.HoldToSkip = true;
            try
            {
                fx?.Music(plan.Music, 0.9, 3.0);
                fx?.Letterbox(Aspect, 2.4);
                var rows = (ripples ?? Array.Empty<RippleRow>()).Take(RippleRows).ToList();
                if (rows.Count > 0)
                {
                    cine.HoldOnExit = true;
                    res = await Cutscenes.RippleCrane(ctx, rows, fadeOut: true);
                    report.Reels.Add("ripples");
                }
                foreach (var reel in reels)
                {
                    if (res != "done" || skip.Skipped) break;
                    res = await PlayReel(set, reel, report);
                }
                if (skip.Skipped) res = "skipped";
                if (res == "done") { report.Card = true; await Card(set, skip); }
                if (skip.Skipped) res = "skipped";
            }
            finally
            {
                ctx.Engine.Frame -= clock;
                cine.HoldToSkip = false;
                skip.Dispose();
                if (res != "done") ctx.Hud.ClearCaption();
                try
                {
                    if (fx != null)
                    {
                        fx.Focus(null, 0, 0);
                        for (int i = 0; i < 3; i++) fx.Practical(i, 0, -500, 0, 0, null, 1);
                        fx.Letterbox(0, res == "done" ? 1.0 : 0.4);
                        fx.Music(null, 0, res == "done" ? 2.5 : 0.9);
                        fx.Card(null, null, 0.5);
                        fx.SkipProgress(0);
                    }
                }
                catch (Exception) { /* the effects are cosmetic: never in the way of the ending */ }
                report.Seconds = t0;
                UnityEngine.Debug.Log($"[epilogue] {plan.Path}: {res}, reels {string.Join(",", report.Reels)}, {report.Shots} shots, {t0:0.0} s");
            }
            return report.Result = res;
        }

        static async Task<string> PlayReel(EpilogueSet set, EpilogueReel reel, Report report)
        {
            var ctx = set.Ctx;
            report.Reels.Add(reel.Name);
            bool going = reel.Level != null && ctx.Engine.LevelId != reel.Level;
            if (going)
            {
                // From gameplay: to black first. Then the new level fades in on the reel's own first framing (never on the
                // spawn's player camera), the player's body hidden, and the first shot takes over without a second fade.
                if (!ctx.Cine.Held) await ctx.Engine.FadeTo(1, 0.5);
                ctx.Engine.SetModelHidden(true);
                if (reel.First != null) ctx.Engine.SetCameraOverride(reel.First);
                await ctx.Goto(reel.Level, reel.Spawn, reel.Env);
            }
            else if (reel.Env != null) ctx.Engine.SetEnv(reel.Env, 0);
            if (reel.Power.HasValue) ctx.Engine.SetPower(reel.Power.Value);
            var level = reel.Level ?? ctx.Engine.LevelId;
            foreach (var (k, v) in reel.States) ctx.SetLevelState(level, k, Newtonsoft.Json.Linq.JToken.FromObject(v));
            reel.Before?.Invoke(ctx);
            if (reel.Ambience != null) ctx.Audio.Ambience(reel.Ambience, 2.0);
            using var cast = new EpilogueCast(ctx);
            set.Cast = cast;
            report.LastCast = cast;
            var shots = reel.Shots(set);
            if (shots.Count == 0) return "done";
            if (going && reel.First != null) { shots[0] = shots[0].Copy(); shots[0].Fade = false; } // the level's own fade-in was it
            if (set.Still) shots = EpilogueShots.Stills(shots, set.Fx);
            report.Shots += shots.Count;
            ctx.Cine.HoldOnExit = true; // between places (and before the card) the black this reel fades to stays
            try { return await ctx.Cine.Play(shots); }
            finally { report.CastLog.AddRange(cast.Log); set.Fx?.Focus(null, 0, 0); }
        }

        /// <summary>The title card over the held black; the score's tail plays out under it.</summary>
        static async Task Card(EpilogueSet set, HoldSkip skip)
        {
            var ctx = set.Ctx;
            var plan = set.Plan;
            _ = ctx.Engine.FadeTo(1, 0.3); // the last shot faded already; a skipped fade lands here
            if (set.Fx != null)
            {
                set.Fx.Focus(null, 0, 0);
                set.Fx.Card(plan.Card, plan.Footer, CardFade);
                set.Fx.Music(null, 0, CardSeconds + CardFade); // the score ends with the card
                await WaitOrSkip(ctx, skip, CardSeconds);
                set.Fx.Card(null, null, CardFade * 0.8);
                await WaitOrSkip(ctx, skip, CardFade);
            }
            else await ctx.Caption(string.Join("\n", plan.Card), null, (int)(CardSeconds * 1000));
        }

        static Task WaitOrSkip(StoryContext ctx, HoldSkip skip, double seconds)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            double left = seconds;
            Action<double> tick = null;
            tick = dt =>
            {
                double scale = ctx.Engine.TimeScale > 0 ? ctx.Engine.TimeScale : 1;
                left -= Math.Min(0.25, dt / scale);
                if (left > 0 && !skip.Skipped) return;
                ctx.Engine.Frame -= tick;
                tcs.TrySetResult(true);
            };
            ctx.Engine.Frame += tick;
            return tcs.Task;
        }

        /// <summary>Hold a skip key for <see cref="HoldSeconds"/> (the ring fills; letting go drains it) to skip the rest.</summary>
        public sealed class HoldSkip : IDisposable
        {
            readonly StoryContext _ctx;
            readonly StoryCine _cine;
            readonly IEpilogueFx _fx;
            double _held;
            double _shown = -1;
            public bool Skipped { get; private set; }

            public HoldSkip(StoryContext ctx, StoryCine cine, IEpilogueFx fx)
            {
                _ctx = ctx; _cine = cine; _fx = fx;
                _ctx.Engine.Frame += Tick;
            }

            /// <summary>Progress 0..1 of the hold (for the ring).</summary>
            public double Progress => Math.Min(1, _held / HoldSeconds);

            void Tick(double dt)
            {
                if (Skipped || _fx == null) return;
                double scale = _ctx.Engine.TimeScale > 0 ? _ctx.Engine.TimeScale : 1;
                double real = Math.Min(0.25, dt / scale);
                _held = _fx.SkipHeld ? _held + real : Math.Max(0, _held - real * 3);
                double k = Progress;
                if (Math.Abs(k - _shown) > 0.01) { _shown = k; _fx.SkipProgress(k); }
                if (_held >= HoldSeconds) { Skipped = true; _cine.Skip(); _fx.SkipProgress(0); }
            }

            public void Dispose() => _ctx.Engine.Frame -= Tick;
        }
    }
}

// 2장 대피소 · 할아버지가 쓰러지는 순간 (final playtest: "할아버지 쓰러지는것도 컷씬으로"). Before the "cpr" screen, a short
// skippable cutscene over the live shelter: the grandfather on the next mat, sitting up and talking to his neighbours;
// a close push as his words stop and (in the caption) he clutches his chest, then starts to tip back; a cut on the fall
// to him lying flat, the neighbours and 정민 turning to him; then a push-in that lands exactly on the CPR screen's framing.
//   Can(ctx)                    whether the host draws cutscenes (ICineFx); false on FakeStoryHost, so its log is unchanged
//   Spot.Of(engine)             the scene's geometry, shared with CprScene (where he lies, the CPR framing)
//   Shots(spot, man, cine, rm)  the four shots (pure apart from the actors their Setup spawns)
//   Play(ctx, man, spot)        plays them; whatever happens (end, skip, error) he is left lying where the screen expects
// No line here repeats CprText.CollapseLine, which the story's Say still shows right after.
// The Rocketbox set has no fall clip: the fall is a cut on action, with UnityPerson's "collapse" tip just before it
// (left out under reduced motion, where every shot is a still framing). 저시력: the captions are read aloud by the
// director, and each shot runs a little longer so the speech can finish.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Game;

namespace AiOn.Story
{
    public static class CprCollapseCine
    {
        /// <summary>UnityPerson.Collapse: hold the pose and start tipping back (a plain string, so Story code stays engine-free).</summary>
        public const string CollapseAnim = "collapse";
        /// <summary>Seconds into the close shot (2.2 s) when he starts to tip back: the tip (0.55 s) is over before the cut.</summary>
        public const double TipAt = 1.4;
        /// <summary>How much longer each shot runs for 저시력 (the captions are spoken).</summary>
        public const double LowVisionScale = 1.25;

        /// <summary>The geometry of the scene in the original frame, from where 정민 sits (CprScene and the cutscene share it).</summary>
        public readonly struct Spot
        {
            /// <summary>정민: position and yaw.</summary>
            public readonly double X, Y, Z, Yaw;
            /// <summary>정민's forward (toward the grandfather).</summary>
            public readonly double Fx, Fz;
            /// <summary>The middle of the grandfather's body (and where he sits before he falls).</summary>
            public readonly double Mx, Mz;
            /// <summary>His yaw lying down, and the body's axis (feet one way, head the other).</summary>
            public readonly double LieYaw, Px, Pz;

            public Spot(double x, double y, double z, double yaw)
            {
                X = x; Y = y; Z = z; Yaw = yaw;
                Fx = -Math.Sin(yaw); Fz = -Math.Cos(yaw);
                Mx = x + Fx * CprScene.ManAhead; Mz = z + Fz * CprScene.ManAhead;
                LieYaw = yaw + Math.PI * 0.5; Px = -Math.Sin(LieYaw); Pz = -Math.Cos(LieYaw);
            }

            public static Spot Of(IStoryEngine e) => new Spot(e.PlayerX, e.PlayerY, e.PlayerZ, e.PlayerYaw);

            /// <summary>His origin (the feet) when lying: the body runs back from it to his middle.</summary>
            public double FeetX => Mx + Px * CprScene.HalfBody;
            public double FeetZ => Mz + Pz * CprScene.HalfBody;

            /// <summary>A point a metres along 정민's forward and b along the body's axis from his middle.</summary>
            public (double x, double z) FromMan(double a, double b) => (Mx + Fx * a + Px * b, Mz + Fz * a + Pz * b);
            public (double x, double z) FromPlayer(double a, double b) => (X + Fx * a + Px * b, Z + Fz * a + Pz * b);
        }

        /// <summary>The CPR screen's framing: from where 정민 sits, a little above, looking at him (the cutscene ends on it).</summary>
        public static CameraShot Handover(Spot s) => new CameraShot
        {
            X = s.X - s.Fx * 0.4, Y = s.Y + 1.6, Z = s.Z - s.Fz * 0.4,
            TargetX = s.Mx, TargetY = s.Y + 0.25, TargetZ = s.Mz, Fov = 55,
        };

        /// <summary>The host draws cutscenes (letterbox, skip hint) and none is playing. False on FakeStoryHost and in tests without an ICineFx.</summary>
        public static bool Can(StoryContext ctx) => ctx != null && ctx.Cine != null && ctx.Cine.Fx != null && !ctx.Cine.Busy;

        /// <summary>The yaw that faces from (x, z) toward (tx, tz) in the original frame (forward = (-sin, -cos)).</summary>
        public static double Facing(double x, double z, double tx, double tz) => Math.Atan2(-(tx - x), -(tz - z));

        /// <summary>Puts him where and how the CPR screen expects him: lying across the view, feet one way.</summary>
        public static void LayDown(IStoryPerson man, Spot s)
        {
            if (man == null) return;
            man.SetPosition(s.FeetX, s.Y, s.FeetZ, s.LieYaw);
            man.SetAnim("lie");
        }

        static double[] V(double x, double y, double z) => new[] { x, y, z };
        static double[] V((double x, double z) p, double y) => new[] { p.x, y, p.z };

        /// <summary>
        /// The four shots (about 9.5 s). <paramref name="cine"/> spawns the extras (정민's double, two neighbours) in the
        /// first shot's Setup; it may be null (then only the camera and the grandfather's own cues). <paramref name="rm"/>
        /// (reduced motion) leaves out the tip before the cut.
        /// </summary>
        public static List<CineShot> Shots(Spot s, IStoryPerson man, StoryCine cine, bool rm)
        {
            double y = s.Y;
            IStoryPerson jm = null, n1 = null, n2 = null;
            var mid = (x: (s.X + s.Mx) / 2, z: (s.Z + s.Mz) / 2);
            // the neighbours on the far side of the body axis, one by 정민, one by the grandfather's head
            var a1 = s.FromPlayer(0.3, -1.7);
            var a2 = s.FromMan(-0.2, -1.8);

            void TurnToMan()
            {
                foreach (var p in new[] { jm, n1, n2 }) if (p != null) p.LookAt(s.Mx, s.Mz);
            }

            var shots = new List<CineShot>
            {
                // a) the shelter: a wide over the mats, the grandfather sitting up and talking
                new CineShot
                {
                    Dur = 3.0, Fade = true,
                    Setup = () =>
                    {
                        if (man != null)
                        {
                            man.SetPosition(s.Mx, y, s.Mz, Facing(s.Mx, s.Mz, s.X, s.Z));
                            man.SetAnim("sit");
                            man.LookAt(a1.x, a1.z);
                        }
                        if (cine != null)
                        {
                            jm = cine.Actor("jeongmin", new ActorOptions { At = (s.X, s.Z), Yaw = s.Yaw, Anim = "sit" });
                            n1 = cine.Actor("crowd", new ActorOptions { At = a1, Yaw = Facing(a1.x, a1.z, s.Mx, s.Mz), Anim = "sit" });
                            n2 = cine.Actor("crowd", new ActorOptions { At = a2, Yaw = Facing(a2.x, a2.z, s.Mx, s.Mz), Anim = "sit" });
                        }
                        return null;
                    },
                    Cam = new CineCam
                    {
                        P = new List<double[]> { V(Off(mid, 0, 3.4), y + 1.95), V(Off(mid, 0.1, 2.8), y + 1.75) },
                        T = new List<double[]> { V(mid, y + 0.6), V(mid.x + s.Fx * 0.25, y + 0.65, mid.z + s.Fz * 0.25) },
                        Fov = new[] { 52.0, 48 }, Hand = 0.03,
                    },
                    Lines = { new CineLine(0.4, CprText.CineChat, CprText.CineChatSpeaker, 2400) },
                },
                // b) close on him, a slow push: the words stop, a hand to the chest, and he starts to go back
                new CineShot
                {
                    Dur = 2.2,
                    Cam = new CineCam
                    {
                        P = new List<double[]> { V(s.FromMan(-1.25, 0.85), y + 0.72), V(s.FromMan(-1.0, 0.65), y + 0.78) },
                        T = new List<double[]> { V(s.Mx, y + 0.8, s.Mz), V(s.Mx, y + 0.78, s.Mz) },
                        Fov = new[] { 40.0, 36 }, Hand = 0.02,
                    },
                    Lines = { new CineLine(0.8, CprText.CineClutch, null, 2200) },
                    At =
                    {
                        // his eyes leave the neighbour as the words stop; he stays in the sitting take ("hurt" is a
                        // standing take and would stand him up from the mat), the caption says what his hand does
                        (0.9, () => { if (man != null) man.LookAt(null, null); }),
                    },
                },
                // c) the cut on the fall: he is down, the others turn to him, 정민 starts up
                new CineShot
                {
                    Dur = 1.8,
                    Setup = () => { LayDown(man, s); TurnToMan(); return null; },
                    Cam = new CineCam
                    {
                        P = new List<double[]> { V(s.FromMan(1.3, 0.45), y + 1.05), V(s.FromMan(1.15, 0.4), y + 1.0) },
                        T = new List<double[]> { V(s.X, y + 0.75, s.Z), V(s.X, y + 0.8, s.Z) },
                        Fov = new[] { 46.0, 44 }, Hand = 0.03,
                    },
                    Lines = { new CineLine(0.2, CprText.CineJeongmin, "정민", 1600) },
                    At =
                    {
                        (0.3, () => { if (n1 != null) n1.SetAnim("crouch"); }),
                        (0.5, () => { if (jm != null) jm.SetAnim("crouch"); }),
                    },
                },
            };
            if (!rm) shots[1].At.Add((TipAt, () => { if (man != null) man.SetAnim(CollapseAnim); }));

            // d) the push-in onto him lying on the mat, ending exactly on the CPR framing
            var h = Handover(s);
            shots.Add(new CineShot
            {
                Dur = 2.5,
                Cam = new CineCam
                {
                    P = new List<double[]> { V(h.X - s.Fx * 1.4, h.Y + 0.35, h.Z - s.Fz * 1.4), V(h.X, h.Y, h.Z) },
                    T = new List<double[]> { V(s.Mx, y + 0.5, s.Mz), V(h.TargetX, h.TargetY, h.TargetZ) },
                    Fov = new[] { 62.0, h.Fov }, Ease = "out", Hand = 0,
                },
            });
            return shots;

            (double x, double z) Off((double x, double z) p, double a, double b) => (p.x + s.Fx * a + s.Px * b, p.z + s.Fz * a + s.Pz * b);
        }

        /// <summary>Total seconds of a shot list.</summary>
        public static double Duration(IEnumerable<CineShot> shots)
        {
            double t = 0;
            foreach (var x in shots) t += x.Dur;
            return t;
        }

        /// <summary>
        /// The shots as this player gets them: still framings under reduced motion, a little longer for 저시력.
        /// </summary>
        public static List<CineShot> For(StoryContext ctx, Spot s, IStoryPerson man)
        {
            bool rm = ctx.Engine.ReduceMotion || ctx.Settings.ReduceMotion;
            var shots = Shots(s, man, ctx.Cine, rm);
            if (rm) shots = StillShots(shots);
            if (ctx.Settings.Profile == "lowvision")
                foreach (var x in shots) x.Dur *= LowVisionScale;
            return shots;
        }

        /// <summary>Cutscenes.Still without its engine check (the caller decided): each shot holds its last framing, no sway.</summary>
        public static List<CineShot> StillShots(List<CineShot> list)
        {
            var r = new List<CineShot>(list.Count);
            foreach (var s in list)
            {
                if (s.Cam == null || s.CamFn != null) { r.Add(s); continue; }
                var c = s.Cam.Clone();
                c.P = new List<double[]> { c.P[c.P.Count - 1] };
                c.T = new List<double[]> { c.T[c.T.Count - 1] };
                c.Fov = c.Fov != null ? new[] { c.Fov[1], c.Fov[1] } : null;
                c.Hand = 0;
                var x = s.Copy(); x.Cam = c;
                r.Add(x);
            }
            return r;
        }

        /// <summary>
        /// Plays the cutscene. On the way out (done, skipped with Space / Enter / Esc, or an error) he is lying where the
        /// CPR screen expects him and the camera is on its framing; the extras are gone (StoryCine removes its actors).
        /// </summary>
        public static async Task<string> Play(StoryContext ctx, IStoryPerson man, Spot s)
        {
            if (!Can(ctx)) { LayDown(man, s); return "none"; }
            string res = "none";
            try { res = await ctx.Cine.Play(For(ctx, s, man)); }
            catch (Exception e) { res = "failed"; UnityEngine.Debug.LogWarning("[cpr] the collapse cutscene failed: " + e); } // the story goes on: the CPR screen still opens on its framing
            finally
            {
                LayDown(man, s);
                ctx.Engine.SetCameraOverride(Handover(s));
            }
            return res;
        }
    }
}

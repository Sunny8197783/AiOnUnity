// Staging tools for the ending epilogue: a cast of named actors that can sit, stand, walk a path, turn and gesture on cue
// (StoryCine.Actor only walks one path from the start of a cutscene), and the shot builders the reels use (eased camera
// moves, follow and over-the-shoulder framings, depth of field that racks onto a face, a soft dissolve between stills).
// Coordinates are the original frame (x east, y up, z south; yaw 0 faces north, positive turns left), like every cutscene.
using System;
using System.Collections.Generic;
using System.Linq;

namespace AiOn.Story.Epilogue
{
    /// <summary>The named people of one reel. Spawned through StoryCine (removed with the cutscene); moved here.</summary>
    public sealed class EpilogueCast : IDisposable
    {
        /// <summary>Standing eye height and the head of someone seated on a chair-high ledge (metres above their feet / seat root).</summary>
        public const double Eye = 1.58, SeatedHead = 1.12, Chest = 1.25, Hands = 0.98, CrouchHands = 0.5;

        public sealed class Member
        {
            public string Name, Preset;
            public IStoryPerson P;
            public double X, Y, Z, Yaw;
            /// <summary>idle, sitChair, crouch, walk...: where the head is depends on it.</summary>
            public string Pose = "idle";
            public bool Visible = true;
        }

        readonly StoryContext _ctx;
        readonly StoryCine _cine;
        readonly Dictionary<string, Member> _by = new();
        readonly Dictionary<string, Action<double>> _movers = new(); // one walk per member: a new Move replaces it
        bool _disposed;

        /// <summary>What was asked of the cast, in order ("spawn jm jeongmin", "move jm", "anim jm phone"...): the tests read it.</summary>
        public readonly List<string> Log = new();

        public EpilogueCast(StoryContext ctx)
        {
            _ctx = ctx;
            _cine = ctx.Cine;
        }

        public Member this[string name] => name != null && _by.TryGetValue(name, out var m) ? m : null;
        public bool Has(string name) => this[name] != null;
        public IEnumerable<Member> All => _by.Values;

        /// <summary>The yaw that faces from (x, z) toward (tx, tz).</summary>
        public static double Facing(double x, double z, double tx, double tz) => Math.Atan2(-(tx - x), -(tz - z));

        /// <summary>Someone in the reel: at (x, z) facing yaw, in a pose; y = null stands them on the level's ground there.</summary>
        public Member Spawn(string name, string preset, double x, double z, double yaw, string anim = "idle", double? y = null, params string[] props)
        {
            if (_cine == null) return null;
            if (_by.TryGetValue(name, out var old)) Hide(name); // a re-spawn replaces (the old one leaves with the cutscene)
            preset = DistinctFace(name, preset);
            var p = _cine.Actor(preset, new ActorOptions { At = (x, z), Yaw = yaw, Anim = anim, Props = props ?? Array.Empty<string>() });
            if (p == null) return null;
            double gy = y ?? _cine.GroundY(x, z);
            p.SetPosition(x, gy, z, yaw);
            var m = new Member { Name = name, Preset = preset, P = p, X = x, Y = gy, Z = z, Yaw = yaw, Pose = anim };
            _by[name] = m;
            Log.Add($"spawn {name} {preset}");
            return m;
        }

        /// <summary>
        /// The preset to spawn so that no face repeats within one reel (the same-face complaint from the demo): a crowd
        /// extra whose preset someone else in the reel already wears (shown now or later: a world beat's people wait hidden)
        /// gets the next free crowd preset of the same sex from the casting table (RocketboxCast.Crowd: crowd1..6, then
        /// wave 2's crowd7..20). Named people (heroes) keep theirs; a re-spawn under the same name may keep its own.
        /// </summary>
        public string DistinctFace(string name, string preset)
        {
            var row = AiOn.People.RocketboxCast.ForPreset(preset);
            if (row == null || row.Tier != AiOn.People.RocketboxCast.Tier.Crowd) return preset;
            var used = new HashSet<string>(_by.Values.Where(m => m.Name != name).Select(m => m.Preset));
            if (!used.Contains(preset)) return preset;
            var free = AiOn.People.RocketboxCast.Crowd.Where(e => !used.Contains(e.Preset)).ToList();
            return (free.FirstOrDefault(e => e.Female == row.Female) ?? free.FirstOrDefault())?.Preset ?? preset;
        }

        public void Anim(string name, string anim, double? speed = null)
        {
            var m = this[name];
            if (m?.P == null) return;
            m.P.SetAnim(anim, speed);
            m.Pose = anim;
            Log.Add($"anim {name} {anim}");
        }

        /// <summary>A one-shot clip (pickup, ...): the pose stays.</summary>
        public void Clip(string name, string clip) { var m = this[name]; m?.P?.Play(clip); if (m != null) Log.Add($"clip {name} {clip}"); }

        public void Prop(string name, string prop, bool on) { var m = this[name]; m?.P?.SetProp(prop, on); }

        /// <summary>Turns the head toward another member (null clears).</summary>
        public void Look(string name, string at)
        {
            var m = this[name]; var o = this[at];
            if (m?.P == null) return;
            if (o == null) m.P.LookAt(null, null); else m.P.LookAt(o.X, o.Z);
        }

        public void Face(string name, double yaw)
        {
            var m = this[name];
            if (m?.P == null) return;
            m.Yaw = yaw;
            m.P.SetPosition(m.X, m.Y, m.Z, yaw);
        }

        public void FaceTo(string name, string other) { var m = this[name]; var o = this[other]; if (m != null && o != null) Face(name, Facing(m.X, m.Z, o.X, o.Z)); }

        /// <summary>Puts someone somewhere at once (stand up from a ledge: the same spot on the ground).</summary>
        public void Place(string name, double x, double z, double? y = null, double? yaw = null)
        {
            var m = this[name];
            if (m?.P == null) return;
            m.X = x; m.Z = z; m.Y = y ?? _cine.GroundY(x, z);
            if (yaw.HasValue) m.Yaw = yaw.Value;
            m.P.SetPosition(m.X, m.Y, m.Z, m.Yaw);
        }

        /// <summary>Brings back someone hidden (a world beat's people, kept out of the reel's earlier shots).</summary>
        public void Show(string name)
        {
            var m = this[name];
            if (m?.P == null || m.Visible) return;
            m.P.Visible = true;
            m.Visible = true;
            Log.Add($"show {name}");
        }

        public void Hide(string name)
        {
            var m = this[name];
            if (m?.P == null) return;
            m.P.Visible = false;
            m.Visible = false;
            Log.Add($"hide {name}");
        }

        /// <summary>
        /// Walks a path at speed (m/s) after delay seconds, turning smoothly; on arrival takes endAnim and, if given, endYaw.
        /// The ground follows the level (a pavilion's floor, the sidewalk's kerb) unless y is given.
        /// </summary>
        public void Move(string name, IReadOnlyList<(double x, double z)> path, double speed = 1.2, string endAnim = "idle", double? endYaw = null,
            double delay = 0, string gait = "walk", double? y = null)
        {
            var m = this[name];
            if (m?.P == null || path == null || path.Count == 0) return;
            Log.Add($"move {name} {path.Count}");
            StopMover(name);
            int i = 0;
            double wait = delay;
            bool walking = false, done = false;
            Action<double> step = null;
            step = dt =>
            {
                if (done || _disposed) return;
                if ((wait -= dt) > 0) return;
                var (tx, tz) = path[i];
                double dx = tx - m.X, dz = tz - m.Z, d = Math.Sqrt(dx * dx + dz * dz);
                if (d < 0.08)
                {
                    if (++i < path.Count) return;
                    done = true;
                    if (endYaw.HasValue) m.Yaw = endYaw.Value;
                    m.P.SetPosition(m.X, m.Y, m.Z, m.Yaw);
                    m.P.SetAnim(endAnim, null);
                    m.Pose = endAnim;
                    return;
                }
                double st = Math.Min(d, speed * dt);
                m.X += dx / d * st; m.Z += dz / d * st;
                double want = Math.Atan2(-dx, -dz);
                m.Yaw += Math.Atan2(Math.Sin(want - m.Yaw), Math.Cos(want - m.Yaw)) * Math.Min(1, dt * 7);
                m.Y = y ?? _cine.GroundY(m.X, m.Z);
                m.P.SetPosition(m.X, m.Y, m.Z, m.Yaw);
                if (!walking) { m.P.SetAnim(gait, speed); m.Pose = gait; walking = true; }
            };
            _movers[name] = step;
            _ctx.Engine.Frame += step;
        }

        void StopMover(string name)
        {
            if (!_movers.TryGetValue(name, out var old)) return;
            _ctx.Engine.Frame -= old;
            _movers.Remove(name);
        }

        /// <summary>Stops a walk where they are (and takes this pose): a talk on the roadside, a halt at a door.</summary>
        public void Stop(string name, string anim = "idle")
        {
            if (_movers.ContainsKey(name)) Log.Add($"stop {name}");
            StopMover(name);
            Anim(name, anim);
        }

        // ---- where to look: points on a member (original frame) ----

        public double[] Head(string name)
        {
            var m = this[name];
            if (m == null) return new double[] { 0, 1.5, 0 };
            double h = m.Pose == "sitChair" ? SeatedHead : m.Pose == "crouch" ? 0.95 : m.Pose == "sit" ? 0.8 : m.Preset == "elder" ? Eye - 0.12 : Eye;
            return new[] { m.X, m.Y + h, m.Z };
        }

        public double[] HandsOf(string name)
        {
            var m = this[name];
            if (m == null) return new double[] { 0, 1, 0 };
            double h = m.Pose == "sitChair" ? 0.7 : m.Pose == "crouch" ? CrouchHands : Hands;
            // a little in front of the body, where the hands work
            return new[] { m.X - Math.Sin(m.Yaw) * 0.3, m.Y + h, m.Z - Math.Cos(m.Yaw) * 0.3 };
        }

        /// <summary>The point between two members' heads (a two-shot's target).</summary>
        public double[] Between(string a, string b, double k = 0.5, double dy = 0)
        {
            var A = Head(a); var B = Head(b);
            return new[] { A[0] + (B[0] - A[0]) * k, A[1] + (B[1] - A[1]) * k + dy, A[2] + (B[2] - A[2]) * k };
        }

        public void Dispose()
        {
            _disposed = true;
            foreach (var s in _movers.Values) _ctx.Engine.Frame -= s;
            _movers.Clear();
        }
    }

    /// <summary>Shot builders for the reels.</summary>
    public static class EpilogueShots
    {
        public static double[] V(double x, double y, double z) => new[] { x, y, z };

        /// <summary>An eased camera move: from p0 to p1 looking from t0 to t1, fov from f0 to f1.</summary>
        public static CineCam Move(double[] p0, double[] p1, double[] t0, double[] t1, double f0, double f1, double hand = 0.025, string ease = "inout") =>
            new CineCam { P = new List<double[]> { p0, p1 }, T = new List<double[]> { t0, t1 }, Fov = new[] { f0, f1 }, Hand = hand, Ease = ease };

        /// <summary>A crane: three positions and three targets on one smooth curve.</summary>
        public static CineCam Crane(double[] p0, double[] p1, double[] p2, double[] t0, double[] t1, double[] t2, double f0, double f1, double hand = 0.03) =>
            new CineCam { P = new List<double[]> { p0, p1, p2 }, T = new List<double[]> { t0, t1, t2 }, Fov = new[] { f0, f1 }, Hand = hand, Ease = "inout" };

        public static CineShot Shot(double dur, CineCam cam, bool fade = false, double exposure = 0) =>
            new CineShot { Dur = dur, Cam = cam, Fade = fade, Exposure = exposure };

        /// <summary>
        /// A camera that keeps a moving subject framed: at(k, s) gives the subject point; the camera sits at that point plus
        /// offset(k) (dx, dy, dz) and looks at it plus aim (dx, dy, dz), with the field of view eased from f0 to f1.
        /// </summary>
        public static Func<double, double, CinePose> Follow(Func<double[]> at, Func<double, double[]> offset, double[] aim, double f0, double f1)
        {
            double[] last = null;
            return (k, s) =>
            {
                var a = at() ?? last ?? new double[] { 0, 1.5, 0 };
                last = a;
                var o = offset(k);
                double e = k * k * (3 - 2 * k);
                return new CinePose(V(a[0] + o[0], a[1] + o[1], a[2] + o[2]), V(a[0] + aim[0], a[1] + aim[1], a[2] + aim[2]), f0 + (f1 - f0) * e);
            };
        }

        /// <summary>
        /// Over the shoulder of <paramref name="near"/> onto <paramref name="far"/>'s face: back from the near shoulder by
        /// `back`, out to its right by `side` (negative: left), at the near one's eye height plus lift.
        /// </summary>
        public static CineCam Shoulder(EpilogueCast cast, string near, string far, double back = 0.95, double side = 0.42, double lift = 0.08,
            double fov0 = 34, double fov1 = 31, double push = 0.15)
        {
            var a = cast.Head(near); var b = cast.Head(far);
            double dx = b[0] - a[0], dz = b[2] - a[2], d = Math.Sqrt(dx * dx + dz * dz);
            if (d < 1e-3) { dx = 0; dz = -1; d = 1; }
            double ux = dx / d, uz = dz / d, rx = -uz, rz = ux; // toward the far one, and the near one's right (as seen from behind)
            double[] P(double bk) => V(a[0] - ux * bk + rx * side, a[1] + lift, a[2] - uz * bk + rz * side);
            return Move(P(back), P(back - push), b, V(b[0], b[1] - 0.02, b[2]), fov0, fov1, 0.012);
        }

        /// <summary>
        /// A camera move framed when the shot starts playing, not when the reel is built: <paramref name="frame"/> reads where
        /// the cast stands by then (someone who walked across the set in an earlier shot). The framing is made once, on the
        /// shot's first frame, and eased like any CineCam. Cam is set too, only to carry the move's hand-held amount (the
        /// player reads it from Cam; CamFn wins for the pose).
        /// </summary>
        public static CineShot Framed(this CineShot shot, Func<CineCam> frame)
        {
            CineCam cam = null;
            var probe = new CineShot();
            shot.CamFn = (k, sec) =>
            {
                if (cam == null) { cam = frame() ?? Move(V(0, 1.6, 0), V(0, 1.6, 0), V(0, 1.5, -1), V(0, 1.5, -1), 40, 40); probe.Cam = cam; }
                return StoryCine.Pose(probe, k, sec);
            };
            shot.Cam = HandOnly(0.01);
            return shot;
        }

        /// <summary>A CineCam that only carries the hand-held amount of a shot whose pose comes from its CamFn.</summary>
        public static CineCam HandOnly(double hand) => new CineCam { P = { V(0, 0, 0) }, T = { V(0, 0, -1) }, Hand = hand };

        /// <summary>Adds a set-up step to a shot (keeps the shot's own).</summary>
        public static CineShot With(this CineShot shot, Action setup)
        {
            var prev = shot.Setup;
            shot.Setup = () => { var undo = prev?.Invoke(); setup?.Invoke(); return undo; };
            return shot;
        }

        public static CineShot Line(this CineShot shot, double at, string text, string speaker = null, int? ms = null)
        {
            if (!string.IsNullOrEmpty(text)) shot.Lines.Add(new CineLine(at, text, speaker, ms ?? Math.Min(7000, 2200 + text.Length * 55)));
            return shot;
        }

        public static CineShot Do(this CineShot shot, double at, Action fn) { shot.At.Add((at, fn)); return shot; }

        /// <summary>
        /// Depth of field on a point for this shot (racked onto it over `rack` seconds). lens is null on still frames (low
        /// vision brings its own blur; a rack is motion) and on a host without the effect: then nothing.
        /// </summary>
        public static CineShot Focus(this CineShot shot, IEpilogueFx lens, Func<double[]> at, double aperture, double rack = 0.6)
        {
            if (lens == null) return shot;
            return shot.With(() => lens.Focus(at, aperture, rack));
        }

        /// <summary>The last seconds of the shot fade to black (the reel's end, before the next place or the title card).</summary>
        public static CineShot FadeOut(this CineShot shot, StoryContext ctx, double seconds = 1.6) =>
            shot.Do(Math.Max(0, shot.Dur - seconds), () => { _ = ctx.Engine.FadeTo(1, seconds - 0.1); });

        /// <summary>
        /// Still frames (reduce motion, low vision): every shot holds one framing (its last for a camera move, its first for a
        /// follow camera), no handheld sway, and opens on a slow dissolve from the frame before instead of a cut.
        /// </summary>
        public static List<CineShot> Stills(IEnumerable<CineShot> shots, IEpilogueFx fx, double dissolve = 1.8)
        {
            var list = new List<CineShot>();
            bool first = true;
            foreach (var s in shots)
            {
                var r = s.Copy();
                if (s.Cam != null && s.CamFn == null)
                {
                    var c = s.Cam.Clone();
                    c.P = new List<double[]> { c.P[^1] };
                    c.T = new List<double[]> { c.T[^1] };
                    c.Fov = c.Fov != null ? new[] { c.Fov[1], c.Fov[1] } : null;
                    c.Hand = 0;
                    r.Cam = c;
                }
                else if (s.CamFn != null)
                {
                    var fn = s.CamFn;
                    CinePose held = null;
                    r.CamFn = (k, sec) => held ??= fn(0, 0);
                    r.Cam = HandOnly(0); // a held frame does not sway either (low vision keeps motion on otherwise)
                }
                // copy the lists so the original shot (and its tests) keep theirs
                r.Lines = new List<CineLine>(s.Lines);
                r.At = new List<(double, Action)>(s.At);
                if (!first && !s.Fade && fx != null) r = r.With(() => fx.Dissolve(dissolve));
                first = false;
                list.Add(r);
            }
            return list;
        }
    }
}

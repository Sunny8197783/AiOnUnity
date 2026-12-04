// Staging, part 1 (pure: no UnityEngine): where the camera stands while a choice is staged inside the moment.
//   StageRef    a place: absolute, or relative to a level point / NPC / spawn / actor / the player, so a shot survives a level edit
//   StageShot   a named shot: eye, target, field of view, an optional slow push, the level states it needs
//   StageShots  the catalogue the QA runner enumerates (Scripts/Editor/StageQa.cs)
//   StageMath   resolving refs, the camera pose at time t (push, handheld drift), the blend between two shots
// The story frame throughout (StoryContract.cs): x east, y up, z south, metres; yaw in radians, 0 faces north, positive turns
// left. The host converts to Unity space. Nothing here touches a host, so every rule is EditMode-tested (StagingShotTests).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;

namespace AiOn.Story
{
    /// <summary>Where something stands and which way it faces (story frame).</summary>
    public readonly struct StageFrame
    {
        public readonly double X, Y, Z, Yaw;
        public StageFrame(double x, double y, double z, double yaw = 0) { X = x; Y = y; Z = z; Yaw = yaw; }
        public double[] Point => new[] { X, Y, Z };
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##}, {2:0.##}) yaw {3:0.##}", X, Y, Z, Yaw);
    }

    public enum StageSpace
    {
        /// <summary>A fixed point of the level.</summary>
        Absolute,
        /// <summary>An object's position plus an offset along the story axes (east, up, south).</summary>
        World,
        /// <summary>An object's position plus an offset in its own frame (to its right, up, in front of it).</summary>
        Local,
    }

    /// <summary>
    /// A place for the camera, its target, an actor or a light. Immutable; every method returns a new one.
    ///   StageRef.At(x, y, z)                              a fixed point
    ///   StageRef.Of("homeRadio")                          a level point, an NPC, a spawn (searched in that order), or "player"
    ///   StageRef.Of("npc:seoyeon").Local(0.4, 1.5, 1.8)   0.4 m to her right, 1.5 m up, 1.8 m in front of her
    ///   StageRef.Of("point:homeBag").World(0, 1.1, 0)     1.1 m above the point
    ///   StageRef.Of("homeWindow").Faced(Math.PI).Local(0, 1.4, 2)   a point has no facing of its own: give it one
    /// Prefixes: point:, npc:, spawn:, actor: (a Stage.Actor key), obj: (a scene object by name; Unity host only).
    /// A string converts to Of(id), a (x, y, z) tuple to At(x, y, z).
    /// </summary>
    public sealed class StageRef
    {
        public readonly string Id;
        public readonly StageSpace Space;
        /// <summary>Absolute: the point. World: east, up, south. Local: right, up, forward.</summary>
        public readonly double A, B, C;
        /// <summary>The yaw a Local offset is taken in, instead of the object's own.</summary>
        public readonly double? Facing;
        /// <summary>Local only: an offset along the story axes (east, up, south) applied to the object's position before
        /// the local one, so Of(id).World(..).Local(..) keeps both offsets.</summary>
        public readonly double PreEast, PreUp, PreSouth;

        StageRef(string id, StageSpace space, double a, double b, double c, double? facing, double preEast = 0, double preUp = 0, double preSouth = 0)
        { Id = id; Space = space; A = a; B = b; C = c; Facing = facing; PreEast = preEast; PreUp = preUp; PreSouth = preSouth; }

        public static StageRef At(double x, double y, double z) => new StageRef(null, StageSpace.Absolute, x, y, z, null);
        public static StageRef At(double[] p) => p == null || p.Length < 3 ? null : At(p[0], p[1], p[2]);
        public static StageRef Of(string id) => string.IsNullOrEmpty(id) ? null : new StageRef(id, StageSpace.World, 0, 0, 0, null);

        /// <summary>Offset along the story axes: east, up, south.</summary>
        public StageRef World(double east, double up, double south) =>
            Id == null ? new StageRef(null, StageSpace.Absolute, A + east, B + up, C + south, Facing)
            : Space == StageSpace.Local ? new StageRef(Id, StageSpace.Local, A, B, C, Facing, PreEast + east, PreUp + up, PreSouth + south)
            : new StageRef(Id, StageSpace.World, A + east, B + up, C + south, Facing);

        /// <summary>Offset in the object's own frame: to its right, up, in front of it (a fixed point uses Faced, else yaw 0).</summary>
        public StageRef Local(double right, double up, double forward)
        {
            if (Id != null)
                return Space == StageSpace.Local
                    ? new StageRef(Id, StageSpace.Local, A + right, B + up, C + forward, Facing, PreEast, PreUp, PreSouth)
                    : new StageRef(Id, StageSpace.Local, right, up, forward, Facing, A, B, C);
            var p = StageMath.Offset(new[] { A, B, C }, Facing ?? 0, right, up, forward);
            return new StageRef(null, StageSpace.Absolute, p[0], p[1], p[2], Facing);
        }

        /// <summary>Straight up from here.</summary>
        public StageRef Up(double metres) => Id == null ? World(0, metres, 0) : new StageRef(Id, Space, A, B + metres, C, Facing, PreEast, PreUp, PreSouth);

        /// <summary>The yaw Local offsets are taken in (a level point has none of its own).</summary>
        public StageRef Faced(double yaw) => new StageRef(Id, Space, A, B, C, yaw, PreEast, PreUp, PreSouth);

        public static implicit operator StageRef(string id) => Of(id);
        public static implicit operator StageRef((double x, double y, double z) p) => At(p.x, p.y, p.z);

        public override string ToString()
        {
            var c = CultureInfo.InvariantCulture;
            if (Id == null) return string.Format(c, "({0:0.##}, {1:0.##}, {2:0.##})", A, B, C);
            if (A == 0 && B == 0 && C == 0) return Id;
            string pre = PreEast == 0 && PreUp == 0 && PreSouth == 0 ? "" : string.Format(c, " world({0:0.##}, {1:0.##}, {2:0.##})", PreEast, PreUp, PreSouth);
            return string.Format(c, "{0}{5} {1}({2:0.##}, {3:0.##}, {4:0.##})", Id, Space == StageSpace.Local ? "local" : "world", A, B, C, pre);
        }
    }

    /// <summary>A slow move over a held shot: it starts when the shot does and holds its last framing.</summary>
    public sealed class StagePush
    {
        /// <summary>Metres toward the target (negative pulls back).</summary>
        public double Dolly;
        /// <summary>Metres to the camera's right; the target moves with it.</summary>
        public double Truck;
        /// <summary>Metres up; the target moves with it.</summary>
        public double Rise;
        /// <summary>The field of view at the end (null keeps the shot's).</summary>
        public double? FovTo;
        public double Seconds = 6;
        /// <summary>'out' (default: arrives gently), 'inout', 'linear', 'in' (StoryCine.Eases).</summary>
        public string Ease = "out";
    }

    /// <summary>A camera placement for one moment: eye, look-at target, vertical field of view (story frame).</summary>
    public sealed class StagePose
    {
        public double[] Eye, Target;
        public double Fov = 40;
        public StagePose() { }
        public StagePose(double[] eye, double[] target, double fov) { Eye = eye; Target = target; Fov = fov; }
        public StagePose Clone() => new StagePose((double[])Eye.Clone(), (double[])Target.Clone(), Fov);
        public CameraShot ToCameraShot() => new CameraShot { X = Eye[0], Y = Eye[1], Z = Eye[2], TargetX = Target[0], TargetY = Target[1], TargetZ = Target[2], Fov = Fov };
    }

    /// <summary>A shot resolved against the level as it is now: what the host animates.</summary>
    public sealed class StageCam
    {
        public string Id;
        public StagePose Base;
        public StagePush Push;
        /// <summary>Handheld drift on the target in metres (0 = locked off).</summary>
        public double Hand;
        /// <summary>Read every frame when set (the shot follows someone who walks); null keeps Base.Target.</summary>
        public Func<double[]> LiveTarget;
        /// <summary>The push is over: the shot sits on its last framing (an outer shot put back after an inner one).</summary>
        public bool Settled;
    }

    /// <summary>
    /// A named shot of one level. Declare shots as static readonly fields and register them, so QA can list them:
    ///   static readonly StageShot Hall = StageShots.Register(new StageShot("dday.hall304", "apartment") { Eye = ..., Target = ..., Fov = 30 });
    /// </summary>
    public sealed class StageShot
    {
        /// <summary>Unique: "chapter.moment" (also the QA screenshot's file name).</summary>
        public string Id;
        /// <summary>The level it is for (apartment, office, store, mart, town, shelter); null = any.</summary>
        public string Level;
        public StageRef Eye, Target;
        /// <summary>Vertical field of view in degrees: 28-34 a face, 36-44 two people, 46-55 a room.</summary>
        public double Fov = 40;
        public StagePush Push;
        /// <summary>Handheld drift on the target in metres (0 = tripod). Never applied under reduce motion.</summary>
        public double Hand = 0.012;
        /// <summary>The target is read again every frame (it follows an actor who walks). Off under reduce motion.</summary>
        public bool Track;
        /// <summary>Level states drawn while the shot holds and put back after (host only: the story's own states are untouched).</summary>
        public Dictionary<string, JToken> Needs;
        /// <summary>The player's own third-person body stays in the frame (default: hidden; use Stage.Double for a posed one).</summary>
        public bool ShowPlayer;
        /// <summary>What the shot must show, for whoever checks the QA screenshot.</summary>
        public string Note;

        public StageShot() { }
        public StageShot(string id, string level = null) { Id = id; Level = level; }

        public StageShot From(StageRef eye) { Eye = eye; return this; }
        public StageShot Look(StageRef target) { Target = target; return this; }
        public StageShot Lens(double fov) { Fov = fov; return this; }
        public StageShot Pushed(double dolly = 0, double truck = 0, double rise = 0, double? fovTo = null, double seconds = 6, string ease = "out")
        { Push = new StagePush { Dolly = dolly, Truck = truck, Rise = rise, FovTo = fovTo, Seconds = seconds, Ease = ease }; return this; }
        public StageShot Tripod() { Hand = 0; return this; }
        public StageShot Tracking() { Track = true; return this; }
        public StageShot Need(string key, JToken value) { (Needs ??= new Dictionary<string, JToken>())[key] = value; return this; }
        public StageShot Shows(string note) { Note = note; return this; }

        public override string ToString() => $"{Id ?? "(unnamed)"}{(Level != null ? " @" + Level : "")}: {Eye} -> {Target} fov {Fov.ToString("0.#", CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Every registered shot, by id. Register is idempotent (the same id replaces), so static initialisers may run again.
    /// The catalogue is NOT emptied when play mode starts: with domain reload off the static fields that registered the
    /// shots are not initialised a second time, and an emptied catalogue would hide them from QA. Only what Discover has
    /// already walked is forgotten (ResetRuntime, called at SubsystemRegistration by Stage), so it walks again.
    /// </summary>
    public static class StageShots
    {
        static readonly Dictionary<string, StageShot> ById = new Dictionary<string, StageShot>(StringComparer.Ordinal);
        static readonly HashSet<string> Walked = new HashSet<string>();
        static readonly HashSet<string> Clashed = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The levels a shot can be for (StageShot.Level; null is any).</summary>
        public static readonly string[] Levels = { "apartment", "office", "store", "mart", "town", "shelter" };

        public static StageShot Register(StageShot shot)
        {
            if (shot == null) return null;
            if (string.IsNullOrEmpty(shot.Id)) throw new ArgumentException("a catalogued shot needs an Id");
            lock (ById)
            {
                // two different shots under one id: the later one wins, and the id is kept for the catalogue's check
                if (ById.TryGetValue(shot.Id, out var had) && !ReferenceEquals(had, shot)) Clashed.Add(shot.Id);
                ById[shot.Id] = shot;
            }
            return shot;
        }

        /// <summary>Ids that two different shots were registered under (a copy-paste slip: one of them is never seen by QA).</summary>
        public static List<string> Clashes { get { lock (ById) return Clashed.OrderBy(x => x, StringComparer.Ordinal).ToList(); } }

        public static void Register(params StageShot[] shots) { if (shots != null) foreach (var s in shots) Register(s); }

        public static StageShot Find(string id) { if (id == null) return null; lock (ById) return ById.TryGetValue(id, out var s) ? s : null; }
        public static bool Remove(string id) { if (id == null) return false; lock (ById) { Clashed.Remove(id); return ById.Remove(id); } }
        public static int Count { get { lock (ById) return ById.Count; } }

        /// <summary>Every shot, ordered by id.</summary>
        public static List<StageShot> All { get { lock (ById) return ById.Values.OrderBy(s => s.Id, StringComparer.Ordinal).ToList(); } }

        /// <summary>The shots of one level (and those for any level), ordered by id.</summary>
        public static List<StageShot> ForLevel(string level) => All.Where(s => s.Level == null || s.Level == level).ToList();

        /// <summary>
        /// Registers every StageShot held in a static field (StageShot, StageShot[] or any IEnumerable of them) of the
        /// assembly's types, running their static initialisers: scene classes that nobody has touched yet are found too.
        /// Returns how many fields it read (0 when this assembly was walked already). A type that fails to initialise is skipped.
        /// </summary>
        public static int Discover(Assembly assembly = null)
        {
            assembly ??= typeof(StageShots).Assembly;
            lock (Walked) { if (!Walked.Add(assembly.FullName)) return 0; }
            int n = 0;
            Type[] types;
            try { types = assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
            foreach (var type in types)
            {
                if (type.IsGenericTypeDefinition) continue;
                FieldInfo[] fields;
                try { fields = type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); }
                catch (Exception) { continue; }
                foreach (var f in fields)
                {
                    bool one = f.FieldType == typeof(StageShot);
                    bool many = !one && typeof(IEnumerable<StageShot>).IsAssignableFrom(f.FieldType);
                    if (!one && !many) continue;
                    object v;
                    try { v = f.GetValue(null); }
                    catch (Exception) { continue; } // the type's initialiser threw: not QA's problem
                    if (v is StageShot s) { if (!string.IsNullOrEmpty(s.Id)) Register(s); n++; }
                    else if (v is IEnumerable<StageShot> list) { foreach (var x in list) if (x != null && !string.IsNullOrEmpty(x.Id)) Register(x); n++; }
                }
            }
            return n;
        }

        /// <summary>Play mode started (domain reload may be off): Discover walks the assemblies again when asked.</summary>
        public static void ResetRuntime() { lock (Walked) Walked.Clear(); }
    }

    public static partial class StageMath
    {
        /// <summary>A reaction beat lasts this long (seconds): long enough to read, short enough not to stall the story.</summary>
        public const double ReactMin = 0.6, ReactMax = 1.5, ReactDefault = 0.9;
        /// <summary>The eye never dollies closer to its target than this (m).</summary>
        public const double MinLensGap = 0.3;

        public static double Clamp01(double k) => k < 0 ? 0 : k > 1 ? 1 : k;

        public static double Ease(string name, double k) =>
            (name != null && StoryCine.Eases.TryGetValue(name, out var f) ? f : StoryCine.Eases["inout"])(Clamp01(k));

        /// <summary>The flat direction a yaw faces: (x east, z south). Yaw 0 is north (0, -1); positive turns left (west).</summary>
        public static (double x, double z) Forward(double yaw) => (-Math.Sin(yaw), -Math.Cos(yaw));

        /// <summary>The flat direction to the right of a yaw. Yaw 0: east (1, 0).</summary>
        public static (double x, double z) Right(double yaw) => (Math.Cos(yaw), -Math.Sin(yaw));

        /// <summary>The yaw that faces from one flat point to another (as StoryCine.Actor turns a walker).</summary>
        public static double YawToward(double fromX, double fromZ, double toX, double toZ) => Math.Atan2(-(toX - fromX), -(toZ - fromZ));

        /// <summary>origin moved right / up / forward in the frame of a yaw.</summary>
        public static double[] Offset(double[] origin, double yaw, double right, double up, double forward)
        {
            var (fx, fz) = Forward(yaw);
            var (rx, rz) = Right(yaw);
            return new[] { origin[0] + rx * right + fx * forward, origin[1] + up, origin[2] + rz * right + fz * forward };
        }

        public static double Distance(double[] a, double[] b)
        {
            double x = a[0] - b[0], y = a[1] - b[1], z = a[2] - b[2];
            return Math.Sqrt(x * x + y * y + z * z);
        }

        /// <summary>A ref as a point of the level; false when its object is not there (find answers null).</summary>
        public static bool TryResolve(StageRef r, Func<string, StageFrame?> find, out double[] p)
        {
            p = null;
            if (r == null) return false;
            if (r.Id == null) { p = new[] { r.A, r.B, r.C }; return true; }
            StageFrame? got;
            try { got = find?.Invoke(r.Id); } catch (Exception) { got = null; }
            if (got == null) return false;
            var f = got.Value;
            p = r.Space == StageSpace.Local
                ? Offset(new[] { f.X + r.PreEast, f.Y + r.PreUp, f.Z + r.PreSouth }, r.Facing ?? f.Yaw, r.A, r.B, r.C)
                : new[] { f.X + r.A, f.Y + r.B, f.Z + r.C };
            if (double.IsNaN(p[0]) || double.IsNaN(p[1]) || double.IsNaN(p[2])) { p = null; return false; }
            return true;
        }

        /// <summary>
        /// A shot's eye, target and lens against the level as it is; false (with why) when a ref cannot be found or the
        /// eye sits on its target.
        /// </summary>
        public static bool TryPose(StageShot shot, Func<string, StageFrame?> find, out StagePose pose, out string why)
        {
            pose = null; why = null;
            if (shot == null) { why = "no shot"; return false; }
            if (!TryResolve(shot.Eye, find, out var eye)) { why = "eye not found: " + (shot.Eye?.ToString() ?? "(none)"); return false; }
            if (!TryResolve(shot.Target, find, out var target)) { why = "target not found: " + (shot.Target?.ToString() ?? "(none)"); return false; }
            if (Distance(eye, target) < 0.05) { why = "the eye sits on its target"; return false; }
            pose = new StagePose(eye, target, ClampFov(shot.Fov));
            return true;
        }

        public static double ClampFov(double fov) => double.IsNaN(fov) || fov <= 0 ? 40 : Math.Max(8, Math.Min(90, fov));

        /// <summary>
        /// The engine's own answer for an id, without a host: "player"; a level point; an NPC (its height is the player's:
        /// IStoryPerson has no Y); a spawn or anchor. A "kind:" prefix asks for that kind only. The Unity host answers
        /// NPCs, actors and scene objects from their transforms first (IStageFx.TryResolve).
        /// </summary>
        public static StageFrame? Find(IStoryEngine e, string id)
        {
            if (e == null || string.IsNullOrEmpty(id)) return null;
            if (id == "player") return new StageFrame(e.PlayerX, e.PlayerY, e.PlayerZ, e.PlayerYaw);
            string kind = null, name = id;
            int i = id.IndexOf(':');
            if (i > 0) { kind = id.Substring(0, i); name = id.Substring(i + 1); }
            if (kind == null || kind == "point")
            {
                var pts = e.Points;
                if (pts != null) foreach (var p in pts) if (p != null && p.Id == name) return new StageFrame(p.X, p.Y, p.Z);
            }
            if (kind == null || kind == "npc")
            {
                var n = e.Npc(name);
                if (n != null) return new StageFrame(n.X, e.PlayerY, n.Z);
            }
            if (kind == null || kind == "spawn")
            {
                if (e.TryGetSpawn(name, out var x, out var y, out var z, out var yaw)) return new StageFrame(x, y, z, yaw);
            }
            return null;
        }

        /// <summary>The camera of a resolved shot t seconds after it started. still (reduce motion): its last framing, no drift.</summary>
        public static StagePose PoseAt(StageCam cam, double t, bool still)
        {
            var b = cam.Base;
            double[] eye = (double[])b.Eye.Clone();
            double[] target = null;
            if (!still && cam.LiveTarget != null)
            {
                try { target = cam.LiveTarget(); } catch (Exception) { target = null; }
                if (target != null && (target.Length < 3 || double.IsNaN(target[0]) || double.IsNaN(target[1]) || double.IsNaN(target[2]))) target = null;
                if (target != null) target = (double[])target.Clone();
            }
            target ??= (double[])b.Target.Clone();
            double fov = b.Fov;
            var push = cam.Push;
            if (push != null)
            {
                double k = still || cam.Settled || push.Seconds <= 0 ? 1 : Ease(push.Ease ?? "out", t / push.Seconds);
                double dx = target[0] - eye[0], dy = target[1] - eye[1], dz = target[2] - eye[2];
                double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (len > 1e-6)
                {
                    dx /= len; dy /= len; dz /= len;
                    // camera right = forward x up (right-handed story frame): facing north, east
                    double rx = -dz, rz = dx, rl = Math.Sqrt(rx * rx + rz * rz);
                    if (rl > 1e-6) { rx /= rl; rz /= rl; } else { rx = 1; rz = 0; }
                    double dolly = Math.Min(push.Dolly, Math.Max(0, len - MinLensGap)) * k, truck = push.Truck * k, rise = push.Rise * k;
                    eye[0] += dx * dolly + rx * truck; eye[1] += dy * dolly + rise; eye[2] += dz * dolly + rz * truck;
                    target[0] += rx * truck; target[1] += rise; target[2] += rz * truck;
                }
                if (push.FovTo.HasValue) fov += (ClampFov(push.FovTo.Value) - fov) * k;
            }
            if (!still && cam.Hand != 0)
            {
                // StoryCine's handheld sway: slow, small, on the target only (the eye stays put)
                double h = cam.Hand;
                target[0] += h * (Math.Sin(t * 1.3) + 0.5 * Math.Sin(t * 3.1 + 1));
                target[1] += h * 0.7 * Math.Sin(t * 1.7 + 2);
                target[2] += h * Math.Sin(t * 0.9 + 4);
            }
            return new StagePose(eye, target, fov);
        }

        /// <summary>From one pose to another at k (0..1), eased.</summary>
        public static StagePose Blend(StagePose a, StagePose b, double k, string ease = "inout")
        {
            if (a == null) return b;
            double e = Ease(ease, k);
            double[] L(double[] p, double[] q) => new[] { p[0] + (q[0] - p[0]) * e, p[1] + (q[1] - p[1]) * e, p[2] + (q[2] - p[2]) * e };
            return new StagePose(L(a.Eye, b.Eye), L(a.Target, b.Target), a.Fov + (b.Fov - a.Fov) * e);
        }

        /// <summary>A reaction's length: 0.6 to 1.5 s; reduce motion keeps the shortest (a cut needs no settling time).</summary>
        public static double ReactSeconds(double seconds, bool reduceMotion)
        {
            if (double.IsNaN(seconds) || seconds <= 0) seconds = ReactDefault;
            if (reduceMotion) return ReactMin;
            return Math.Max(ReactMin, Math.Min(ReactMax, seconds));
        }

        /// <summary>How long a staged line stays (seconds): the given ms, else reading time (1.2 s + 70 ms a character, 1.6 to 6 s).</summary>
        public static double LineSeconds(string text, int? ms)
        {
            if (ms.HasValue) return Math.Max(0.3, ms.Value / 1000.0);
            int n = 0;
            if (text != null) foreach (var ch in text) if (!char.IsWhiteSpace(ch)) n++;
            return Math.Max(1.6, Math.Min(6, 1.2 + n * 0.07));
        }
    }
}

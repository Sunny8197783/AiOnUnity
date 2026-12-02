using System;
using System.Collections.Generic;

namespace AiOn.People
{
    /// <summary>
    /// What one crowd extra looks like: which crowd avatar (a Tier.Crowd preset of <see cref="RocketboxCast"/>), which of
    /// its colourways (0 = the avatar's own clothes, 1.. the offline recolours of Tools/people-anim/outfits.py), whether
    /// light-brown hair is darkened, and a small height and build difference. Avatar + outfit is the <see cref="Key"/>
    /// the casting keeps apart; hair, height and build only add to it.
    /// </summary>
    public readonly struct CrowdLook : IEquatable<CrowdLook>
    {
        public readonly string Preset;
        public readonly int Outfit;
        public readonly bool DarkHair;
        /// <summary>Height multiplier on the avatar's Korean-average scale (1 ± <see cref="CrowdCasting.HeightJitter"/>).</summary>
        public readonly float Height;
        /// <summary>Width and depth multiplier (1 ± <see cref="CrowdCasting.BuildJitter"/>).</summary>
        public readonly float Build;
        public readonly int Seed;

        public CrowdLook(string preset, int outfit, bool darkHair, float height, float build, int seed)
        {
            Preset = preset; Outfit = outfit; DarkHair = darkHair; Height = height; Build = build; Seed = seed;
        }

        public bool IsValid => !string.IsNullOrEmpty(Preset);
        public string Key => Preset + "/" + Outfit;
        public bool SameKey(in CrowdLook o) => Outfit == o.Outfit && string.Equals(Preset, o.Preset, StringComparison.Ordinal);

        public bool Equals(CrowdLook o) => SameKey(o) && DarkHair == o.DarkHair && Height == o.Height && Build == o.Build && Seed == o.Seed;
        public override bool Equals(object obj) => obj is CrowdLook o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(Preset, Outfit, DarkHair, Height, Build, Seed);
        public override string ToString() => $"{Key}{(DarkHair ? " dark" : "")} h{Height:0.000} b{Build:0.000}";
    }

    /// <summary>
    /// The casting director: the one place that turns a crowd body (preset "crowd" + seed, or a cutscene extra) into a
    /// <see cref="CrowdLook"/>. The crowd used six avatars picked by seed % 6, and the cutscenes' extras all fell back to
    /// the first one, so the same face showed again and again (competition feedback). Now every extra is cast against
    /// everyone already on the <see cref="Board"/>:
    /// <list type="bullet">
    /// <item>no two bodies within <see cref="NearM"/> share avatar + outfit, and a nearby body prefers an avatar nobody
    /// near wears (a different shirt on the same face is still the same face up close);</item>
    /// <item>extras of one cinematic shot (<see cref="Kind.Shot"/>: the cutscene actors alive together) never share
    /// avatar + outfit and avoid sharing an avatar at all, wherever they stand;</item>
    /// <item>heroes (<see cref="RocketboxCast.IsHero"/>) are never in the pool; named crowd people (an explicit
    /// "crowd3" neighbour) keep their avatar and are only recast when the same avatar already plays in the shot.</item>
    /// </list>
    /// Deterministic: the same board and the same seed give the same look (ties are broken by a hash of the seed, not by
    /// chance), so a crowd made in seed order is always cast the same way. Pure logic, no Unity objects: the members'
    /// positions and liveness are delegates (CrowdView and UnityPerson pass their bodies and transforms).
    /// </summary>
    public static class CrowdCasting
    {
        /// <summary>Same avatar + outfit never closer than this (metres).</summary>
        public const double NearM = 12;
        /// <summary>Within this a repeat is still costly (one street's view).</summary>
        public const double FarM = 30;
        /// <summary>±4 % height and ±3 % build on top of the avatar's own size.</summary>
        public const float HeightJitter = 0.04f, BuildJitter = 0.03f;
        /// <summary>Share of an avatar's appearances with its dark-hair variant (most Korean adults have dark hair; some dye it brown).</summary>
        public const double DarkHairShare = 0.65;

        /// <summary>A crowd extra (CrowdView), an extra of a cinematic shot (a cutscene actor), or a named crowd person.</summary>
        public enum Kind { Crowd, Shot, Named }

        /// <summary>One avatar of the pool: its preset, how many outfits it has (1 = only its own), whether it has dark hair.</summary>
        public sealed class Avatar
        {
            public readonly string Preset;
            public readonly int Outfits;
            public readonly bool HasDarkHair;
            public readonly bool Female;

            public Avatar(string preset, int outfits, bool hasDarkHair, bool female = false)
            {
                Preset = preset; Outfits = Math.Max(1, outfits); HasDarkHair = hasDarkHair; Female = female;
            }
        }

        /// <summary>The crowd rows of the cast table with the given outfit count each (the pool before the wardrobe is built, and in tests).</summary>
        public static List<Avatar> DefaultPool(int outfits = 3)
        {
            var list = new List<Avatar>();
            foreach (var e in RocketboxCast.Crowd) list.Add(new Avatar(e.Preset, outfits, e.DarkHair > 0, e.Female));
            return list;
        }

        /// <summary>"crowd": anyone from the pool. The only preset the casting picks freely.</summary>
        public const string AnyCrowd = "crowd";

        /// <summary>Whether a preset is one crowd avatar ("crowd3"): a Tier.Crowd row.</summary>
        public static bool IsCrowdRow(string preset) => RocketboxCast.ForPreset(preset)?.Tier == RocketboxCast.Tier.Crowd;

        // ------------------------------------------------------------------ hashing (stable across runs and platforms)

        static uint Mix(uint h)
        {
            h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
            return h;
        }

        /// <summary>A stable number in [0, 1) for a seed and a salt.</summary>
        public static double Unit(int seed, int salt) => Mix(Mix((uint)seed) ^ (uint)(salt * 0x9E3779B1)) / 4294967296.0;

        /// <summary>A seed for an extra placed by position (a cutscene table): the same spot gives the same seed.</summary>
        public static int SeedAt(double x, double z, string preset = AnyCrowd)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (var c in preset ?? "") h = (h ^ c) * 16777619;
                h = Mix(h ^ (uint)Math.Round(x * 10)) ^ Mix((uint)Math.Round(z * 10) + 0x51ED27u);
                return (int)(Mix(h) & 0x7fffffff);
            }
        }

        /// <summary>The per-body extras of a look: dark hair (when the avatar has it), height and build.</summary>
        public static CrowdLook Dress(Avatar a, int outfit, int seed)
        {
            bool dark = a.HasDarkHair && Unit(seed, 101) < DarkHairShare;
            float h = 1f + (float)(Unit(seed, 102) * 2 - 1) * HeightJitter;
            float b = 1f + (float)(Unit(seed, 103) * 2 - 1) * BuildJitter;
            return new CrowdLook(a.Preset, outfit, dark, h, b, seed);
        }

        /// <summary>Someone on the board: a look and where it stands now.</summary>
        public sealed class Member
        {
            public CrowdLook Look { get; internal set; }
            public Kind Kind { get; internal set; }
            internal Func<(double x, double z)> Where;
            internal Func<bool> Alive, Shown;

            public (double x, double z) Position => Where != null ? Where() : (0, 0);
            public bool IsAlive => Alive == null || Alive();
            public bool IsShown => Shown == null || Shown();
        }

        /// <summary>Everyone cast in a scene, and the casting itself.</summary>
        public sealed class Board
        {
            readonly List<Avatar> _pool;
            readonly List<Member> _members = new();

            readonly HashSet<string> _reserved = new(StringComparer.Ordinal);

            public Board(IEnumerable<Avatar> pool) { _pool = new List<Avatar>(pool ?? DefaultPool()); }

            /// <summary>
            /// Keeps avatar + outfit of a look for one person for the whole session (the guardian who walks with the
            /// player through every level): crowds and extras use it only when nothing else is left.
            /// </summary>
            public void Reserve(in CrowdLook look) { if (look.IsValid) _reserved.Add(look.Key); }

            public bool IsReserved(string preset, int outfit) => _reserved.Contains(preset + "/" + outfit);

            public IReadOnlyList<Avatar> Pool => _pool;
            public IReadOnlyList<Member> Members => _members;

            public Avatar Find(string preset)
            {
                foreach (var a in _pool) if (string.Equals(a.Preset, preset, StringComparison.Ordinal)) return a;
                return null;
            }

            /// <summary>Drops members whose body is gone (a level unloaded, a cutscene actor removed).</summary>
            public void Prune() => _members.RemoveAll(m => !m.IsAlive);

            public void Clear() => _members.Clear();

            /// <summary>Puts a look on the board.</summary>
            public Member Add(CrowdLook look, Kind kind, Func<(double x, double z)> where, Func<bool> alive = null, Func<bool> shown = null)
            {
                var m = new Member { Look = look, Kind = kind, Where = where, Alive = alive, Shown = shown };
                _members.Add(m);
                return m;
            }

            public void Remove(Member m) => _members.Remove(m);

            /// <summary>
            /// How bad avatar <paramref name="a"/> in outfit <paramref name="outfit"/> would be for a body of
            /// <paramref name="kind"/> at (x, z): large for a clone in sight, small for a repeat across the scene.
            /// </summary>
            public double Cost(Avatar a, int outfit, double x, double z, Kind kind)
            {
                double s = IsReserved(a.Preset, outfit) ? 20000 : 0;
                foreach (var m in _members)
                {
                    if (!string.Equals(m.Look.Preset, a.Preset, StringComparison.Ordinal) || !m.IsAlive) continue;
                    bool same = m.Look.Outfit == outfit;
                    if (kind == Kind.Shot && m.Kind == Kind.Shot) { s += same ? 5000 : 800; continue; } // one cinematic shot
                    if (!m.IsShown) { s += same ? 2 : 0.3; continue; }                                  // hidden: a repeat somewhere
                    var (mx, mz) = m.Position;
                    double d = Math.Sqrt((mx - x) * (mx - x) + (mz - z) * (mz - z));
                    // a twin (same face, same clothes) in one street's view is worse than the same face in other
                    // clothes close by; a repeat across the scene costs little
                    if (same) s += d < NearM ? 10000 : d < FarM ? 400 : 3;
                    else s += d < 6 ? 300 : d < NearM ? 120 : d < FarM ? 10 : 0.5;
                }
                return s;
            }

            /// <summary>
            /// The best look for a body of this seed at (x, z); not added (see <see cref="CastAndAdd"/>).
            /// <paramref name="female"/>: only women (true) or men (false), for an extra the story wrote as one of them.
            /// </summary>
            public CrowdLook Cast(int seed, double x, double z, Kind kind = Kind.Crowd, bool? female = null)
            {
                Prune();
                Avatar best = null; int bestOutfit = 0; double bestCost = double.MaxValue;
                int k = 0;
                foreach (var a in _pool)
                    for (int o = 0; o < a.Outfits; o++, k++)
                    {
                        if (female.HasValue && a.Female != female.Value) continue;
                        // the tie-break is a hash of the seed and the candidate: deterministic, and spread over the pool
                        double c = Cost(a, o, x, z, kind) + Unit(seed, k + 7) * 0.9;
                        if (c < bestCost) { bestCost = c; best = a; bestOutfit = o; }
                    }
                return best == null ? default : Dress(best, bestOutfit, seed);
            }

            /// <summary>
            /// Whether another shown body within <see cref="NearM"/> of this member wears its avatar + outfit. Bodies move
            /// (a town crowd's groups are reused by every mode and walk to new places when the story switches the mode), so
            /// the casting at placement alone cannot keep twins apart; CrowdView asks again when a body shows.
            /// </summary>
            public bool HasTwinNear(Member m)
            {
                if (m == null || !m.Look.IsValid) return false;
                var (x, z) = m.Position;
                foreach (var o in _members)
                {
                    if (ReferenceEquals(o, m) || !o.Look.SameKey(m.Look) || !o.IsAlive || !o.IsShown) continue;
                    var (ox, oz) = o.Position;
                    if ((ox - x) * (ox - x) + (oz - z) * (oz - z) < NearM * NearM) return true;
                }
                return false;
            }

            /// <summary>
            /// Casts a member again where it stands now when a twin is within <see cref="NearM"/> (see
            /// <see cref="HasTwinNear"/>), keeping its seed (so its height and build stay) and its kind. True when the look
            /// changed; the caller dresses the body again (a different avatar needs a new instance).
            /// </summary>
            public bool Recast(Member m)
            {
                if (m == null || m.Kind != Kind.Crowd || !HasTwinNear(m)) return false;
                var (x, z) = m.Position;
                var was = m.Look;
                _members.Remove(m);
                var look = Cast(was.Seed, x, z, m.Kind);
                _members.Add(m);
                if (!look.IsValid || look.SameKey(was)) return false;
                m.Look = look;
                return true;
            }

            public CrowdLook CastAndAdd(int seed, double x, double z, Kind kind, Func<(double x, double z)> where, Func<bool> alive = null, Func<bool> shown = null)
            {
                var look = Cast(seed, x, z, kind);
                if (look.IsValid) Add(look, kind, where ?? (() => (x, z)), alive, shown);
                return look;
            }

            /// <summary>
            /// A named crowd person ("crowd3", the neighbour who helps): keeps that avatar in its own clothes, the look the
            /// story chose, unless another spawned person (a cutscene extra or another named one) already plays that
            /// avatar, when it is recast like an extra: a table that names the same crowd preset twice gets two people.
            /// Crowd extras do not displace a named person; they avoid it instead (it is on the board).
            /// </summary>
            public CrowdLook CastNamed(string preset, int seed, double x, double z)
            {
                Prune();
                if (Find(preset) == null) return default;
                foreach (var m in _members)
                    if (m.Kind != Kind.Crowd && m.IsAlive && string.Equals(m.Look.Preset, preset, StringComparison.Ordinal))
                        return Cast(seed, x, z, Kind.Shot);
                return new CrowdLook(preset, 0, false, 1f, 1f, seed);
            }

            /// <summary>
            /// A spawned extra that a cutscene table names ("crowd3" in a shot): the table names presets only to get
            /// different faces, so it is cast like a bare "crowd" extra of the shot (any avatar and colourway nobody in
            /// the shot has), keeping only the named avatar's sex, which the scene may have written for.
            /// </summary>
            public CrowdLook CastShotNamed(string preset, int seed, double x, double z)
            {
                var named = Find(preset);
                if (named == null) return default;
                var look = Cast(seed, x, z, Kind.Shot, named.Female);
                return look.IsValid ? look : Cast(seed, x, z, Kind.Shot);
            }
        }

        /// <summary>
        /// The guardian's look (지체 장애 mode: a companion who walks a step behind the player in every level): the same
        /// person all session, whatever level it is spawned in, so it is a pure function of the pool. A colourway (not the
        /// avatar's own clothes, which the original six wore everywhere) of an avatar picked by a fixed hash; the board
        /// reserves it (<see cref="Board.Reserve"/>) so no crowd extra wears it too.
        /// </summary>
        public static CrowdLook CompanionLook(IReadOnlyList<Avatar> pool)
        {
            if (pool == null || pool.Count == 0) return default;
            var a = pool[(int)(Unit(CompanionSeed, 1) * pool.Count) % pool.Count];
            return Dress(a, a.Outfits > 1 ? 1 : 0, CompanionSeed);
        }

        public const int CompanionSeed = 7310;

        /// <summary>
        /// StoryDirector.GuardianFrame spawns the guardian 1.3 m behind and 0.6 m to the right of the player
        /// (|offset| = 1.43 m) as a bare "crowd" person; no other spawn lands on that ring around the player at the
        /// moment it is made (cutscene extras stand at fixed map places, the looter 14 m away).
        /// </summary>
        public static bool IsCompanionSpot(double dx, double dz)
        {
            double d = Math.Sqrt(dx * dx + dz * dz);
            return Math.Abs(d - CompanionRing) < 0.08;
        }

        public static readonly double CompanionRing = Math.Sqrt(1.3 * 1.3 + 0.6 * 0.6);
    }
}

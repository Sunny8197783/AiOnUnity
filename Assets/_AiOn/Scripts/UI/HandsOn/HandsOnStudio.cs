// 손으로 익히기 (hands-on benches): the modelling-viewport set. A MiniStudio dressed as a dark neutral studio: the object
// stands on a low turntable over a faint floor grid, a soft key light with a cool rim behind it, and a headlight that
// travels with the camera so whatever faces the viewer can be read. The camera is an orbit camera: OrbitState holds the
// yaw, pitch and distance (the rules), and every frame this turns them into a framing through StudioCam.Cut (the one way
// a studio camera is placed).
//
// It also keeps the part registry: a bench names the things that can be pointed at (id, label, a box in the space of the
// transform it moves with, the way it faces). Pick finds the part under a point of the picture by a ray against those
// boxes (studio objects carry no colliders); the hovered part gets a small light of its own (a soft glow); the screen's
// overlay draws the labels, the leader lines and the selection brackets from ViewportOf / ScreenRect.
using System;
using System.Collections.Generic;
using AiOn.Game.HandsOn;
using AiOn.UI.Studio;
using AiOn.UI.Studio.Polish;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AiOn.UI.HandsOn
{
    /// <summary>Something on the object that can be pointed at, labelled and lit.</summary>
    public sealed class HandsOnPart
    {
        public string Id;
        /// <summary>The callout's text ("안전핀"); null or empty: no callout.</summary>
        public string Label;
        /// <summary>The transform the part moves with; Box, Normal and LabelPoint are in its local space.</summary>
        public Transform Anchor;
        public Bounds Box;
        /// <summary>The way the part faces (outward). Zero: it has no front (its callout shows from every side).</summary>
        public Vector3 Normal;
        /// <summary>Where the leader line touches the part.</summary>
        public Vector3 LabelPoint;
        /// <summary>Of two parts under the pointer the higher priority wins, then the nearer.</summary>
        public int Priority;
        /// <summary>Extra reach round the box for the pointer (metres): small parts are easy to catch.</summary>
        public float Pad = 0.006f;
        /// <summary>Off: neither picked nor labelled (the part is gone or not in play).</summary>
        public bool Enabled = true;
        /// <summary>The callout is shown (a bench hides the names the look-round has not found yet).</summary>
        public bool Labelled = true;
        /// <summary>Found or done: the callout turns teal with a tick.</summary>
        public bool Lit;
        /// <summary>The part the current step is about: the callout pulses.</summary>
        public bool Attention;
        /// <summary>
        /// The part's box is opaque to the pointer (a tank body): a part whose hit lies more than SolidSlack behind it is
        /// not picked through it, so a click on the back of the tank never finds the gauge on its front.
        /// </summary>
        public bool Solid;

        public bool Alive => Enabled && Anchor;
        public Vector3 WorldCentre => Anchor ? Anchor.TransformPoint(Box.center) : Vector3.zero;
        public Vector3 WorldLabelPoint => Anchor ? Anchor.TransformPoint(LabelPoint) : Vector3.zero;
    }

    public sealed class HandsOnStudio : MonoBehaviour
    {
        public const float DefaultFov = 32f;
        /// <summary>The studio's background: near black with a little blue, the colour the floor falls off to.</summary>
        public static readonly Color Backdrop = new(0.02f, 0.023f, 0.028f);
        public static readonly Color GlowTeal = new(0.55f, 1f, 0.92f), GlowAmber = new(1f, 0.72f, 0.3f);

        public MiniStudio Studio { get; private set; }
        public StudioCam Cam { get; private set; }
        public OrbitState Orbit { get; private set; }
        /// <summary>The turntable: build the object under it (metres, the floor at y = 0, the front towards +z).</summary>
        public Transform Table { get; private set; }
        public bool ReduceMotion { get; private set; }
        /// <summary>The bench's sounds (set by the screen; null in a set built without one: check before use).</summary>
        public HandsOnSound Sound;
        public float Fov = DefaultFov;
        /// <summary>The framing Frame set: the reset button and the hand-over come back to it.</summary>
        public float HomeDistance { get; private set; } = 1.4f;
        public Vector3 HomeCentre { get; private set; }
        public float HomeYaw { get; private set; }
        public float HomePitch { get; private set; } = (float)OrbitState.LevelPitch;

        readonly List<HandsOnPart> _parts = new();
        Light _head, _glow;
        HandsOnPart _hover;
        float _glowLevel, _flash, _glowOff = 0.07f, _flashOff = 0.09f;
        Color _glowColor = GlowTeal, _flashColor = GlowAmber;
        Vector3 _flashAt;

        public IReadOnlyList<HandsOnPart> Parts => _parts;

        /// <summary>The set for a screen (it goes when the owner does), drawing pixels; every frame while it lives.</summary>
        public static HandsOnStudio Create(Component owner, Vector2Int pixels, bool reduceMotion)
        {
            var s = MiniStudio.Create("HandsOn", owner, pixels, Backdrop);
            var me = s.gameObject.AddComponent<HandsOnStudio>();
            me.Studio = s;
            me.ReduceMotion = reduceMotion;
            me.Cam = StudioCam.On(s, reduceMotion);
            // a viewport camera is locked off: no handheld sway (a jolt from Kick still springs back)
            me.Cam.SwayMetres = 0f; me.Cam.SwayDegrees = 0f;
            me.Orbit = new OrbitState { ReduceMotion = reduceMotion };
            // the powder's soft particles read the depth texture (the same shader variant the game's smoke uses)
            var data = s.Cam.GetUniversalAdditionalCameraData();
            if (data) data.requiresDepthTexture = true;
            s.Cam.nearClipPlane = 0.02f;
            me.BuildSet();
            s.Live = true; // an interactive view: it is drawn every frame
            me.Apply();
            return me;
        }

        // ------------------------------------------------------------------ the set

        static Texture2D _grid;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _grid = null; }

        /// <summary>The floor is this wide (m); the grid's small squares are GridMinor apart, every GridMajor-th line is brighter.</summary>
        public const float FloorSize = 7f, GridMinor = 0.1f;
        public const int GridMajor = 5;
        /// <summary>The grid has faded out completely this far from the centre (m).</summary>
        public const float FadeOut = 2.6f;

        /// <summary>
        /// How bright the floor grid is at a point (metres from the centre): thin lines every GridMinor, brighter every
        /// GridMajor lines, fading out with distance so the floor has no edge (pure; tested).
        /// </summary>
        public static float GridLevel(float x, float z, float pixel)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            // (Mathf.SmoothStep blends between two values; this is the 0..1 ramp between two radii)
            float k = Mathf.InverseLerp(0.5f, FadeOut, r);
            float fade = 1f - k * k * (3f - 2f * k);
            if (fade <= 0f) return 0f;
            float Line(float v, float step, float half)
            {
                float d = Mathf.Abs(v / step - Mathf.Round(v / step)) * step; // metres to the nearest line
                return Mathf.Clamp01((half + pixel * 0.5f - d) / pixel);
            }
            float major = GridMinor * GridMajor;
            float minor = Mathf.Max(Line(x, GridMinor, 0.0012f), Line(z, GridMinor, 0.0012f));
            float big = Mathf.Max(Line(x, major, 0.0026f), Line(z, major, 0.0026f));
            return Mathf.Max(minor * 0.34f, big * 0.8f) * fade;
        }

        static Texture2D Grid
        {
            get
            {
                if (_grid) return _grid;
                const int n = 1024, h = n / 2;
                float pixel = FloorSize / n;
                var px = new Color32[n * n]; // zero (black) where the grid has faded out
                var black = new Color32(0, 0, 0, 255);
                for (int i = 0; i < px.Length; i++) px[i] = black;
                // the grid is the same in all four quarters (GridLevel is even in x and z, and pixel centres mirror
                // exactly), and nothing is drawn past the fade radius: a quarter, inside the circle, is all that is
                // computed (about a tenth of the pixels), so the first bench after a title return opens without a hitch
                float reach = FadeOut + pixel;
                for (int y = h; y < n; y++)
                {
                    float z = (y + 0.5f) * pixel - FloorSize / 2;
                    if (z > reach) break;
                    for (int x = h; x < n; x++)
                    {
                        float wx = (x + 0.5f) * pixel - FloorSize / 2;
                        if (wx * wx + z * z > reach * reach) break;
                        float v = GridLevel(wx, z, pixel);
                        if (v <= 0f) continue;
                        // a cool grey line, as a viewport's home grid
                        var c = new Color32((byte)(v * 150), (byte)(v * 172), (byte)(v * 190), 255);
                        int mx = n - 1 - x, my = n - 1 - y;
                        px[y * n + x] = c; px[y * n + mx] = c; px[my * n + x] = c; px[my * n + mx] = c;
                    }
                }
                var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8, filterMode = FilterMode.Trilinear };
                t.SetPixels32(px);
                t.Apply(true, true);
                return _grid = StudioShared.Keep(t, "HandsOnGrid");
            }
        }

        void BuildSet()
        {
            var s = Studio;
            // the floor: dark and a little glossy, so the lights leave a soft pool on it; the grid is self-lit and thin
            var floor = s.Lit(new Color(0.055f, 0.06f, 0.068f), 0.5f);
            floor.EnableKeyword("_EMISSION");
            floor.SetTexture("_EmissionMap", Grid);
            floor.SetColor("_EmissionColor", Color.white * 0.55f);
            floor.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            s.Part(PrimitiveType.Quad, "Floor", null, Vector3.zero, new Vector3(90, 0, 0), new Vector3(FloorSize, FloorSize, 1), floor, false);

            Table = s.Empty("Table", null, Vector3.zero, Vector3.zero).transform;
            var plate = s.Lit(new Color(0.1f, 0.105f, 0.115f), 0.62f, 0.55f);
            s.Part(PrimitiveType.Cylinder, "Turntable", null, new Vector3(0, 0.004f, 0), Vector3.zero, new Vector3(0.52f, 0.004f, 0.52f), plate);
            // a thin lit rim round the plate: where the object stands reads at a glance from any side
            s.Part(PrimitiveType.Cylinder, "TurntableRim", null, new Vector3(0, 0.0015f, 0), Vector3.zero, new Vector3(0.535f, 0.0015f, 0.535f), s.Glow(new Color(0.3f, 0.75f, 0.7f), 0.9f), false);

            // key from the front right and above (the one shadow), a low fill from the left, a cool rim from behind:
            // the object keeps its shape from every side the camera can reach
            // (levels as the other studios': about one unit of light on the object from the key, half that from the fill)
            s.Spot("Key", new Vector3(1.25f, 2.0f, 1.55f), new Vector3(0, 0.3f, 0), new Color(1f, 0.97f, 0.93f), 8f, 7f, 52f, true);
            s.Spot("Fill", new Vector3(-1.7f, 0.9f, 1.1f), new Vector3(0, 0.3f, 0), new Color(0.82f, 0.88f, 1f), 2.4f, 6f, 60f, false);
            s.Spot("Rim", new Vector3(-0.7f, 1.7f, -1.9f), new Vector3(0, 0.35f, 0), new Color(0.7f, 0.85f, 1f), 6f, 7f, 50f, false);
            s.Spot("BackFill", new Vector3(1.5f, 0.8f, -1.4f), new Vector3(0, 0.3f, 0), new Color(1f, 0.93f, 0.86f), 1.8f, 6f, 60f, false);
            s.Ambient(new Color(0.03f, 0.033f, 0.04f), new Color(0.05f, 0.055f, 0.06f));
            _head = s.Point("Headlight", new Vector3(0, 0.5f, 1.4f), new Color(1f, 0.99f, 0.97f), 0.7f, 4f);
            _glow = s.Point("PartGlow", Vector3.zero, GlowTeal, 0f, 0.3f);
            var v = s.Vignette;
            if (v != null) v.intensity.Override(0.36f);
        }

        /// <summary>
        /// The object's framing: the point the camera turns about (table space), the starting view, and how near and far
        /// the wheel can go. Cuts there now.
        /// </summary>
        public void Frame(Vector3 centre, float distance, float minDistance, float maxDistance, float yaw = 0f, float pitch = (float)OrbitState.LevelPitch)
        {
            HomeCentre = centre; HomeDistance = distance; HomeYaw = yaw; HomePitch = pitch;
            Orbit.MinDistance = minDistance; Orbit.MaxDistance = maxDistance;
            Orbit.Cut(yaw, pitch, distance, centre.x, centre.y, centre.z);
            Apply();
        }

        /// <summary>
        /// Moves the home framing without touching the camera: a bench whose steps happen at different places (a pin up
        /// close, a target a metre away) sets it per step, so "처음" and the view buttons come back to where the step is.
        /// </summary>
        public void SetHome(Vector3 centre, float distance, float yaw, float pitch)
        {
            HomeCentre = centre; HomeYaw = yaw; HomePitch = pitch;
            HomeDistance = Mathf.Clamp(distance, (float)Orbit.MinDistance, (float)Orbit.MaxDistance);
        }

        /// <summary>Sets the home framing (SetHome) and eases there (a cut with reduce motion).</summary>
        public void GoHome(Vector3 centre, float distance, float yaw, float pitch, float seconds = 0.6f)
        {
            SetHome(centre, distance, yaw, pitch);
            Home(seconds);
        }

        // ------------------------------------------------------------------ camera

        /// <summary>One frame: the orbit coasts, zooms or eases; the camera, the headlight and the part glow follow.</summary>
        public void Tick(float dt)
        {
            Orbit.Tick(dt);
            Apply();
            float want = _hover != null && _hover.Alive ? 1f : 0f;
            _glowLevel = Mathf.Lerp(_glowLevel, want, 1f - Mathf.Exp(-(want > _glowLevel ? 18f : 9f) * dt));
            _flash = Mathf.Max(0f, _flash - dt * 2.2f);
            if (_glow)
            {
                // a point light this near a surface is very strong (it falls off with the square of the distance): its
                // intensity is worked back from the light wanted on the part (GlowLux) and how far off it hangs
                var camPos = Studio.Cam.transform.position;
                if (_flash > 0.01f)
                {
                    _glow.color = _flashColor;
                    _glow.range = Mathf.Clamp(_flashOff * 4f, 0.3f, 0.9f);
                    _glow.intensity = GlowIntensity(FlashLux * _flash * _flash, _flashOff);
                    _glow.transform.position = _flashAt + (camPos - _flashAt).normalized * _flashOff;
                }
                else
                {
                    _glow.color = _glowColor;
                    // a slow breath on the glow: the part reads as live, not as lit by a lamp
                    float breath = ReduceMotion ? 1f : 0.86f + 0.14f * Mathf.Sin(Time.unscaledTime * 4.2f);
                    if (_hover != null && _hover.Alive)
                    {
                        var c = _hover.WorldCentre;
                        float reach = Mathf.Max(0.035f, _hover.Box.extents.magnitude * 0.6f);
                        _glowOff = reach + 0.03f;
                        _glow.range = Mathf.Clamp(_glowOff * 4f, 0.2f, 0.8f);
                        _glow.transform.position = c + (camPos - c).normalized * _glowOff;
                    }
                    _glow.intensity = GlowIntensity(GlowLux * _glowLevel * breath, _glowOff);
                }
            }
        }

        /// <summary>The light wanted on a hovered part and on a flashed one (about 1 is what the key light gives).</summary>
        public const float GlowLux = 0.5f, FlashLux = 1.6f;

        /// <summary>The point light's intensity that puts lux on a surface at distance metres (inverse square; pure, tested).</summary>
        public static float GlowIntensity(float lux, float distance) => Mathf.Max(0f, lux) * distance * distance;

        void Apply()
        {
            Orbit.Eye(out var ex, out var ey, out var ez);
            var eye = new Vector3((float)ex, Mathf.Max(0.03f, (float)ey), (float)ez); // never under the floor
            var at = new Vector3((float)Orbit.CenterX, (float)Orbit.CenterY, (float)Orbit.CenterZ);
            Cam.Cut(eye, at, Fov);
            if (_head)
            {
                // over the viewer's right shoulder, so faces towards the camera are lit a little from the side
                var fwd = (at - eye).normalized;
                var right = Vector3.Cross(Vector3.up, fwd).normalized;
                _head.transform.localPosition = eye + right * 0.25f + Vector3.up * 0.2f;
                _head.range = Mathf.Max(2f, (float)Orbit.Distance * 3f);
            }
        }

        /// <summary>Eases to a view button (OrbitState.Front, Side, Back, Top) at the home distance and centre.</summary>
        public void View(string preset, float seconds = 0.45f)
        {
            var v = OrbitState.Preset(preset, HomeDistance);
            Orbit.Go(v.Yaw, v.Pitch, v.Distance, HomeCentre.x, HomeCentre.y, HomeCentre.z, seconds);
        }

        /// <summary>Eases back to the framing Frame set.</summary>
        public void Home(float seconds = 0.45f) => Orbit.Go(HomeYaw, HomePitch, HomeDistance, HomeCentre.x, HomeCentre.y, HomeCentre.z, seconds);

        /// <summary>Eases to look straight at a part from distance (a part without a front keeps the current angle).</summary>
        public void FocusOn(HandsOnPart part, float distance, float seconds = 0.55f)
        {
            if (part == null || !part.Anchor) return;
            var c = ToSet(part.WorldCentre);
            double yaw = Orbit.Yaw, pitch = Orbit.Pitch;
            if (part.Normal != Vector3.zero)
            {
                var n = Studio.Set.InverseTransformDirection(part.Anchor.TransformDirection(part.Normal));
                Orbit.Toward(n.x, n.y, n.z, out yaw, out pitch);
            }
            Orbit.Go(yaw, pitch, distance, c.x, c.y, c.z, seconds);
        }

        /// <summary>A jolt of the camera (a pin popping free): metres along a set-space direction, sprung back. None with reduce motion.</summary>
        public void Kick(Vector3 dir, float metres) { if (Cam) Cam.Kick(dir, metres); }

        public Vector3 ToSet(Vector3 world) => Studio.Set.InverseTransformPoint(world);
        public Vector3 ToWorld(Vector3 setPoint) => Studio.Set.TransformPoint(setPoint);

        // ------------------------------------------------------------------ parts

        /// <summary>
        /// Registers a part. anchor: the transform it moves with. localBox: its box in the anchor's space (LocalBounds
        /// measures one from renderers). localNormal: the way it faces (zero: no front).
        /// </summary>
        public HandsOnPart AddPart(string id, string label, Transform anchor, Bounds localBox, Vector3 localNormal = default, int priority = 0, float pad = 0.006f)
        {
            _parts.RemoveAll(p => p.Id == id);
            var part = new HandsOnPart { Id = id, Label = label, Anchor = anchor, Box = localBox, Normal = localNormal, LabelPoint = localBox.center, Priority = priority, Pad = pad };
            _parts.Add(part);
            return part;
        }

        public HandsOnPart Part(string id)
        {
            foreach (var p in _parts) if (p.Id == id) return p;
            return null;
        }

        /// <summary>The box of every renderer under root, in anchor's local space (a part's pick box from its meshes).</summary>
        public static Bounds LocalBounds(Transform anchor, Transform root)
        {
            var b = new Bounds();
            bool any = false;
            if (!anchor || !root) return b;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var lb = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = anchor.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// <summary>The ray under a point of the picture (0..1 from the lower left).</summary>
        public Ray RayAt(Vector2 viewport) => Studio.Cam.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0));

        /// <summary>
        /// Where a world-space ray meets a box given in a transform's local space, as the distance along the ray; false
        /// when it misses (static and pure but for the transform: the picking rule).
        /// </summary>
        public static bool RayBox(Ray world, Transform anchor, Bounds box, float pad, out float distance)
        {
            distance = 0;
            if (!anchor) return false;
            var o = anchor.InverseTransformPoint(world.origin);
            var d = anchor.InverseTransformVector(world.direction);
            float len = d.magnitude;
            if (len < 1e-9f) return false;
            var scale = anchor.lossyScale;
            float k = Mathf.Max(1e-5f, Mathf.Min(Mathf.Abs(scale.x), Mathf.Min(Mathf.Abs(scale.y), Mathf.Abs(scale.z))));
            var grown = new Bounds(box.center, box.size + Vector3.one * (2f * pad / k));
            if (!grown.IntersectRay(new Ray(o, d / len), out float local)) return false;
            if (local < 0) local = 0; // the camera is inside the box
            distance = local / len; // local units along a direction scaled by len: back to world metres
            return true;
        }

        /// <summary>The part under a point of the picture: of those the filter lets through, the highest priority, then the nearest.</summary>
        /// <summary>How far behind a Solid part's surface a part may still be picked (metres): parts mounted on it, partly sunk in its box.</summary>
        public const float SolidSlack = 0.035f;

        public HandsOnPart Pick(Vector2 viewport, Func<HandsOnPart, bool> filter = null)
        {
            var ray = RayAt(viewport);
            // the nearest opaque box (whatever the filter): parts hidden behind it are out of reach
            float wall = float.MaxValue;
            foreach (var p in _parts)
                if (p.Solid && p.Alive && RayBox(ray, p.Anchor, p.Box, 0f, out var w) && w < wall) wall = w;
            HandsOnPart best = null;
            float bestD = float.MaxValue;
            foreach (var p in _parts)
            {
                if (!p.Alive || (filter != null && !filter(p))) continue;
                if (!RayBox(ray, p.Anchor, p.Box, p.Pad, out var d)) continue;
                if (!p.Solid && d > wall + SolidSlack) continue;
                if (best == null || p.Priority > best.Priority || (p.Priority == best.Priority && d < bestD)) { best = p; bestD = d; }
            }
            return best;
        }

        /// <summary>Where a world point lands on the picture (0..1 from the lower left); front: it is before the camera.</summary>
        public Vector2 ViewportOf(Vector3 world, out bool front)
        {
            var v = Studio.Cam.WorldToViewportPoint(world);
            front = v.z > Studio.Cam.nearClipPlane;
            return new Vector2(v.x, v.y);
        }

        /// <summary>The part's box on the picture (viewport units); false when any of it is behind the camera.</summary>
        public bool ScreenRect(HandsOnPart p, out Rect rect)
        {
            rect = default;
            if (p == null || !p.Anchor) return false;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = p.Box.center + Vector3.Scale(p.Box.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var v = ViewportOf(p.Anchor.TransformPoint(corner), out bool front);
                if (!front) return false;
                x0 = Mathf.Min(x0, v.x); y0 = Mathf.Min(y0, v.y); x1 = Mathf.Max(x1, v.x); y1 = Mathf.Max(y1, v.y);
            }
            rect = Rect.MinMaxRect(x0, y0, x1, y1);
            return true;
        }

        /// <summary>How squarely the part faces the camera: 1 straight on, 0 edge on, below 0 turned away (1 for a part without a front).</summary>
        public float Facing(HandsOnPart p)
        {
            if (p == null || !p.Anchor) return 0f;
            if (p.Normal == Vector3.zero) return 1f;
            var n = p.Anchor.TransformDirection(p.Normal).normalized;
            var c = p.WorldCentre;
            return Vector3.Dot(n, (Studio.Cam.transform.position - c).normalized);
        }

        /// <summary>Metres from the camera to the part.</summary>
        public float DistanceTo(HandsOnPart p) => p == null || !p.Anchor ? float.MaxValue : Vector3.Distance(Studio.Cam.transform.position, p.WorldCentre);

        /// <summary>The part under the pointer: it glows softly (teal, or the colour given) until Hover changes.</summary>
        public HandsOnPart Hover
        {
            get => _hover;
            set { _hover = value; if (value != null) _glowColor = GlowTeal; }
        }

        public void HoverColor(Color c) => _glowColor = c;

        /// <summary>A short flash of light on a part (amber on a bind): seen at once, gone in half a second.</summary>
        public void Flash(HandsOnPart p, Color color)
        {
            if (p == null || !p.Anchor) return;
            _flashAt = p.WorldCentre; _flashColor = color; _flash = 1f;
            // outside the part, towards the camera (a light inside a tank lights nothing)
            _flashOff = Mathf.Max(0.035f, p.Box.extents.magnitude * 0.6f) + 0.05f;
        }
    }
}

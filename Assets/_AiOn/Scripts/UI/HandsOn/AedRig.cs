// The AED by hand: the 3D controls on a real unit, in any studio (the CPR minigame's CprStudio and the gallery bench's
// HandsOnStudio both use it). It owns what the player handles: the two pads (resting on the pad pack until taken, carried
// over the chest under the pointer, stuck where their picture shows or sliding back), their leads (one smooth cable each,
// rebuilt as they move, around the head to the far side as CprStudio has always drawn them), the connector of a unit that
// ships it unplugged (lying beside the unit until it is plugged in), the ghost outlines on the chest (the picture printed
// on the pads), the damp sheen a wipe takes off, the cloth, the pulsing ring on the control to use now and the dip of a
// pressed button. It never decides anything: the rules are AedDrill / CprLogic / AedBenchLogic; the caller asks Pick and
// ChestAt with the pointer's ray, tells it what the rules said (Sync, Settle...) and ticks it.
//
// Space: everything is in the root's local space (CprStudio's set, the bench's table); the floor is y = 0. The chest frame
// (AedChest) is the AedZones frame: across toward the patient's left, down toward the feet, up out of the chest.
using System.Collections.Generic;
using AiOn.Game.HandsOn;
using AiOn.UI.Studio;
using AiOn.UI.Studio.Polish;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    /// <summary>The chest in the root's space: the skin at the top of the breastbone and the AedZones axes.</summary>
    public struct AedChest
    {
        public Vector3 Notch, Across, Down, Up;
        /// <summary>The chest's curve (m): AedZones.TorsoRadius / 100 for an adult.</summary>
        public float Radius;

        public Vector3 ToFrame(Vector3 p) { var d = p - Notch; return new Vector3(Vector3.Dot(d, Across), Vector3.Dot(d, Up), Vector3.Dot(d, Down)); }
        public Vector3 DirToFrame(Vector3 v) => new(Vector3.Dot(v, Across), Vector3.Dot(v, Up), Vector3.Dot(v, Down));
        public Vector3 FromFrame(Vector3 f) => Notch + Across * f.x + Up * f.y + Down * f.z;

        /// <summary>The skin at a place (cm, AedZones) and its outward normal.</summary>
        public Vector3 Point(double across, double down, out Vector3 normal)
        {
            AedZones.OnTorso(across, down, Radius, out var x, out var y, out var z);
            var n = new Vector3((float)x, (float)y + Radius, 0f).normalized;
            normal = (Across * n.x + Up * n.y).normalized;
            return FromFrame(new Vector3((float)x, (float)y, (float)z));
        }
    }

    /// <summary>A pad model's pose in the root's space.</summary>
    public struct AedPadPose
    {
        public Vector3 Pos;
        public Quaternion Rot;
        public AedPadPose(Vector3 pos, Quaternion rot) { Pos = pos; Rot = rot; }
    }

    public sealed class AedRig
    {
        /// <summary>A pad held over the chest floats this far off the skin (m); the pads' foam and gel are this thick together.</summary>
        public const float Hover = 0.018f, PadLift = 0.0042f;
        /// <summary>The connector goes in when let go this close to the socket (m).</summary>
        public const float PlugSnap = 0.05f;
        /// <summary>Seconds of a pad sliding back or settling on, and of the connector going in.</summary>
        public const float SlideBack = 0.28f, Settle = 0.18f;
        /// <summary>Wiping: metres rubbed on the chest per AedDrill.WipeNeed (about two firm strokes across).</summary>
        public const float WipeMetres = 0.6f;

        sealed class Pad
        {
            public Transform T, Out;
            public Bounds Box;
            public AedPadPose Rest, Target, From, To;
            public float Tween = 1f, Dur = 0.2f, Pop;
            public bool Held, Placed, Lifted;
            public GameObject Ghost, Wet;
            public Material GhostMat, GhostPrint, WetMat;
            public MeshFilter Lead;
            public Vector3 LastOut = new(9e9f, 0, 0), LastPlug;
        }

        readonly MiniStudio _s;
        readonly Transform _root, _aed;
        Transform _holder; // everything the rig makes (at the root's origin, so its space is the root's)
        readonly bool _reduce;
        AedChest _chest;
        readonly Pad[] _pads = new Pad[2];
        Material _leadMat, _ringMat;
        GameObject _ring, _cloth;
        Transform _power, _shock, _plug, _socket;
        Bounds _powerBox, _shockBox, _plugBox;
        // the connector: _plugHome / _plugRest / _plugFrom / _plugTo are its mesh centre (root space); _plugCentreOff is that
        // centre minus the node's origin (constant: the node is only ever moved, never turned); _socketAt is the socket's centre
        Vector3 _powerRest, _shockRest, _plugOutLocal, _plugHome, _plugRest, _plugFrom, _plugTo, _outward, _plugCentreOff, _socketAt;
        float _plugTween = 1f, _powerDip, _shockDip, _t, _ringScale = 1f;
        bool _plugged = true, _plugHeld, _ghosts;
        string _focus;
        Vector3 _wipeLast;
        bool _wiping;

        public bool Valid => _power && _shock;
        /// <summary>The unit's connector can be unplugged and plugged (the model has the plug, socket and lead-out).</summary>
        public bool HasPlug => _plug && _socket;
        public bool Plugged => _plugged;
        public AedChest Chest => _chest;
        /// <summary>The unit's parts (for a bench's callouts and pick boxes); Plug and Socket are null on the stand-in boxes.</summary>
        public Transform PowerT => _power;
        public Transform ShockT => _shock;
        public Transform PlugT => _plug;
        public Transform SocketT => _socket;
        public Transform PadT(int pad) => _pads[pad == 2 ? 1 : 0].T;
        /// <summary>A pad is in the hand, or the connector is.</summary>
        public bool Holding => _pads[0].Held || _pads[1].Held || _plugHeld;
        public Transform Aed => _aed;
        /// <summary>The pads, leads, ghosts and ring are shown (the caller hides them until the unit is there).</summary>
        public bool Visible { get => _holder && _holder.gameObject.activeSelf; set { if (_holder && _holder.gameObject.activeSelf != value) _holder.gameObject.SetActive(value); } }

        AedRig(MiniStudio s, Transform root, Transform aed, bool reduce) { _s = s; _root = root; _aed = aed; _reduce = reduce; }

        /// <summary>
        /// The controls of <paramref name="aed"/> (a dressed Aed.glb under <paramref name="root"/>, or the stand-in boxes),
        /// the pads aimed at <paramref name="target1"/> / <paramref name="target2"/> (null: worked out on the chest frame).
        /// separate: the connector lies unplugged beside the unit. Null when the unit has no power or shock button.
        /// </summary>
        public static AedRig Build(MiniStudio s, Transform root, Transform aed, AedChest chest, AedPadPose? target1, AedPadPose? target2, bool separate, bool damp, bool reduceMotion)
        {
            if (s == null || !root || !aed) return null;
            var r = new AedRig(s, root, aed, reduceMotion) { _chest = chest };
            r._holder = s.Empty("AedHands", root, Vector3.zero, Vector3.zero).transform;
            r._power = PropKit.Find(aed, "PowerButton"); if (!r._power) r._power = PropKit.Find(aed, "Power");
            r._shock = PropKit.Find(aed, "ShockButton"); if (!r._shock) r._shock = PropKit.Find(aed, "Button");
            if (!r.Valid) return null;
            r._powerBox = HandsOnStudio.LocalBounds(r._power, r._power); r._powerRest = r._power.localPosition;
            r._shockBox = HandsOnStudio.LocalBounds(r._shock, r._shock); r._shockRest = r._shock.localPosition;
            r._plug = PropKit.Find(aed, "Plug"); r._socket = PropKit.Find(aed, "Socket");
            var leadOut = PropKit.Find(aed, "LeadOut");
            r._outward = -chest.Down;
            if (r._plug)
            {
                // Aed.glb's Plug node sits at the unit's origin (identity) with its mesh off to the side: every place below
                // is the connector's mesh centre, and the node is moved so that centre lands where it should
                r._plugBox = HandsOnStudio.LocalBounds(r._plug, r._plug);
                r._plugOutLocal = leadOut ? r._plug.InverseTransformPoint(leadOut.position) : r._plugBox.center;
                r._plugHome = r.Local(r._plug.TransformPoint(r._plugBox.center));
                r._plugCentreOff = r._plugHome - r.Local(r._plug.position);
                if (r._socket)
                {
                    // the socket's mouth: the plugged connector's centre is drawn onto it when the model has one
                    var sb = HandsOnStudio.LocalBounds(r._socket, r._socket);
                    if (sb.size.sqrMagnitude > 1e-8f) r._socketAt = r.Local(r._socket.TransformPoint(sb.center));
                    else r._socketAt = r._plugHome;
                }
                else r._socketAt = r._plugHome;
                var unit = PropKit.Find(aed, "Body");
                var c = unit ? r.Local(unit.TransformPoint(HandsOnStudio.LocalBounds(unit, unit).center)) : r.Local(aed.position);
                var o = r._plugHome - c; o.y = 0;
                if (o.sqrMagnitude < 1e-6f) { o = r._plugHome - r.Local(aed.position); o.y = 0; }
                r._outward = o.sqrMagnitude > 1e-6f ? o.normalized : -chest.Down;
                // unplugged: lying on the floor a hand's width out from the socket, its centre half its height up
                float lie = Mathf.Max(0.006f, r._plugBox.extents.y) + 0.001f;
                r._plugRest = new Vector3(r._plugHome.x, lie, r._plugHome.z) + r._outward * 0.11f + chest.Down * 0.03f;
            }
            r._leadMat = s.Lit(new Color(0.08f, 0.08f, 0.09f), 0.45f);
            r.BuildPads(target1, target2, damp);
            r.BuildRing();
            r._cloth = s.SoftBox("WipeCloth", r._holder, Vector3.zero, Vector3.zero, new Vector3(0.075f, 0.007f, 0.06f), 0.003f, s.Lit(new Color(0.96f, 0.96f, 0.94f), 0.15f), false);
            r._cloth.SetActive(false);
            if (separate && r.HasPlug) { r._plugged = false; r._plugTween = 1f; r._plugFrom = r._plugTo = r._plugRest; r.PutPlug(r._plugRest); }
            r.Leads(true);
            return r;
        }

        Vector3 Local(Vector3 world) => _root.InverseTransformPoint(world);
        Vector3 World(Vector3 local) => _root.TransformPoint(local);
        Quaternion LocalRot(Quaternion world) => Quaternion.Inverse(_root.rotation) * world;

        // ------------------------------------------------------------------ build

        void BuildPads(AedPadPose? t1, AedPadPose? t2, bool damp)
        {
            var prefab = PropKit.Load(PropKit.Pad);
            var cable = _s.Lit(new Color(0.08f, 0.08f, 0.09f), 0.45f);
            var dress = new Dictionary<string, Material>
            {
                ["Foam"] = _s.Lit(new Color(0.94f, 0.94f, 0.92f), 0.18f, 0, StudioTextures.Fabric, new Vector2(3, 3), StudioTextures.FabricNormal, 0.25f),
                ["Gel"] = _s.Lit(new Color(0.5f, 0.56f, 0.6f), 0.8f), ["Tab"] = cable, ["Strain"] = cable,
            };
            var padMat = _s.Lit(new Color(0.95f, 0.95f, 0.93f), 0.3f);
            // the pack: the pads lie on it, pad 1 on top
            var pack = PropKit.Find(_aed, "PadPack");
            var pb = pack ? HandsOnStudio.LocalBounds(pack, pack) : default;
            Vector3 packTop = pack && pb.size.sqrMagnitude > 0 ? Local(pack.TransformPoint(pb.center + Vector3.up * pb.extents.y)) : Local(_aed.position) + Vector3.up * 0.095f;
            var flat = LocalRot(_aed.rotation) * Quaternion.Euler(0, 90, 0);
            for (int i = 0; i < 2; i++)
            {
                var p = new Pad();
                p.Rest = new AedPadPose(packTop + Vector3.up * (0.0035f + (1 - i) * 0.0045f) + flat * new Vector3(0.004f * i, 0, 0.006f * i), flat);
                p.Target = (i == 0 ? t1 : t2) ?? TargetOnChest(i);
                GameObject go = prefab ? PropKit.Place(_s, prefab, null, _holder, p.Rest.Pos, p.Rest.Rot, Vector3.one, dress, padMat) : null;
                if (!go)
                {
                    go = _s.Empty("AedPad", _holder, p.Rest.Pos, Vector3.zero);
                    _s.SoftBox("Foam", go.transform, new Vector3(0, 0.0015f, 0), Vector3.zero, new Vector3(0.125f, 0.003f, 0.085f), 0.004f, padMat);
                }
                go.name = "HandsOnPad" + (i + 1);
                p.T = go.transform;
                p.T.localRotation = p.Rest.Rot;
                var printMat = MiniStudio.Cutout(_s.Lit(Color.white, 0.25f, 0, Pictograms.PadPrint(i == 0)), 0.35f);
                _s.Part(PrimitiveType.Quad, "Print", p.T, new Vector3(0, 0.0032f, 0), new Vector3(90, 0, 0), new Vector3(0.1f, 0.068f, 1f), printMat, false);
                p.Out = PropKit.Find(p.T, "LeadOut");
                if (!p.Out) { var e = _s.Empty("LeadOut", p.T, new Vector3(0.068f, 0.002f, 0), Vector3.zero); p.Out = e.transform; }
                p.Box = new Bounds(new Vector3(0, 0.002f, 0), new Vector3(0.13f, 0.012f, 0.09f));
                p.From = p.To = p.Rest;
                // the ghost: a pale pad where it goes, with its picture
                p.Ghost = _s.Empty("PadGhost" + (i + 1), _holder, p.Target.Pos, Vector3.zero);
                p.Ghost.transform.localRotation = p.Target.Rot;
                p.GhostMat = _s.Clear(new Color(0.55f, 1f, 0.92f, 0.3f), 0.2f);
                _s.SoftBox("Outline", p.Ghost.transform, new Vector3(0, 0.0045f, 0), Vector3.zero, new Vector3(0.128f, 0.0025f, 0.088f), 0.006f, p.GhostMat, false);
                p.GhostPrint = _s.Clear(new Color(1f, 1f, 1f, 0.55f), 0.2f, Pictograms.PadPrint(i == 0));
                _s.Part(PrimitiveType.Quad, "GhostPrint", p.Ghost.transform, new Vector3(0, 0.0062f, 0), new Vector3(90, 0, 0), new Vector3(0.1f, 0.068f, 1f), p.GhostPrint, false);
                p.Ghost.SetActive(false);
                if (damp)
                {
                    p.WetMat = _s.Clear(new Color(0.86f, 0.93f, 1f, 0.34f), 0.97f);
                    p.Wet = _s.Part(PrimitiveType.Sphere, "Sweat" + (i + 1), _holder, p.Target.Pos, Vector3.zero, new Vector3(0.17f, 0.022f, 0.125f), p.WetMat, false);
                    p.Wet.transform.localRotation = p.Target.Rot;
                    p.Wet.transform.localPosition = p.Target.Pos - p.Target.Rot * Vector3.up * 0.006f;
                }
                var lead = _s.Empty("HandsOnLead" + (i + 1), _holder, Vector3.zero, Vector3.zero);
                p.Lead = lead.AddComponent<MeshFilter>();
                lead.AddComponent<MeshRenderer>().sharedMaterial = _leadMat;
                _s.Take(lead, false);
                _pads[i] = p;
            }
        }

        /// <summary>The pad's place on the chest frame (pad 1 its long side across, pad 2 along the body on the flank).</summary>
        AedPadPose TargetOnChest(int i)
        {
            var z = AedZones.Of(i + 1);
            var at = _chest.Point(z.Across, z.Down, out var n);
            var along = i == 0 ? _chest.Across : _chest.Down;
            var rot = Quaternion.LookRotation(Vector3.Cross(along, n), n);
            return new AedPadPose(at + n * PadLift, rot);
        }

        void BuildRing()
        {
            var tex = HudDraw.RingSprite ? HudDraw.RingSprite.texture : null;
            _ringMat = _s.Glow(new Color(0.55f, 1f, 0.92f), 2.4f);
            if (tex)
            {
                _ringMat.SetTexture("_BaseMap", tex); _ringMat.mainTexture = tex;
                _ringMat.SetTexture("_EmissionMap", tex);
                MiniStudio.Cutout(_ringMat, 0.3f);
            }
            _ring = _s.Part(PrimitiveType.Quad, "FocusRing", _holder, Vector3.zero, Vector3.zero, Vector3.one * 0.05f, _ringMat, false);
            _ring.SetActive(false);
        }

        // ------------------------------------------------------------------ picking

        static bool Hit(Ray ray, Transform t, Bounds b, float pad, out float d)
        {
            d = 0;
            return t && HandsOnStudio.RayBox(ray, t, b, pad, out d);
        }

        /// <summary>
        /// The control under a world ray, among <paramref name="allowed"/> (AedDrill / AedText control ids): the buttons,
        /// the pads still to be stuck, the connector, and the chest for the wipe. The nearest wins; null for none.
        /// </summary>
        public string Pick(Ray world, IList<string> allowed)
        {
            string best = null;
            float bestD = float.MaxValue;
            void Try(string id, Transform t, Bounds b, float pad)
            {
                if (allowed == null || !allowed.Contains(id)) return;
                if (Hit(world, t, b, pad, out var d) && d < bestD) { best = id; bestD = d; }
            }
            Try(AedDrill.Power, _power, _powerBox, 0.01f);
            Try(AedText.Shock, _shock, _shockBox, 0.01f);
            if (HasPlug && !_plugged) Try(AedDrill.Connect, _plug, _plugBox, 0.014f);
            for (int i = 0; i < 2; i++) if (!_pads[i].Placed) Try(i == 0 ? AedDrill.PadOne : AedDrill.PadTwo, _pads[i].T, _pads[i].Box, 0.006f);
            if (best == null && allowed != null && allowed.Contains(AedDrill.Wipe) && ChestAt(world, out _, out _, out _, out _)) best = AedDrill.Wipe;
            return best;
        }

        /// <summary>Where a world ray meets the chest: the place (cm, AedZones), the point and the normal (root space).</summary>
        public bool ChestAt(Ray world, out double across, out double down, out Vector3 point, out Vector3 normal)
        {
            point = normal = default;
            var o = _chest.ToFrame(Local(world.origin));
            var d = _chest.DirToFrame(_root.InverseTransformDirection(world.direction));
            if (!AedZones.TorsoHit(o.x, o.y, o.z, d.x, d.y, d.z, _chest.Radius, out across, out down)) return false;
            if (down < -6 || down > AedZones.TorsoLength) return false;
            point = _chest.Point(across, down, out normal);
            return true;
        }

        /// <summary>A control's centre in the world (for the screen's callouts and the focus ring).</summary>
        public Vector3 WorldOf(string control)
        {
            switch (control)
            {
                case AedDrill.Power: return _power.TransformPoint(_powerBox.center);
                case AedText.Shock: return _shock.TransformPoint(_shockBox.center);
                case AedDrill.Connect: return HasPlug ? _plug.TransformPoint(_plugBox.center) : _aed.position;
                case AedDrill.PadOne: return _pads[0].T.position;
                case AedDrill.PadTwo: return _pads[1].T.position;
                case AedDrill.Wipe: return World(_chest.Point(0, 12, out _));
                default: return _aed.position;
            }
        }

        /// <summary>Where a pad goes (world), for the screen's words under the ghost.</summary>
        public Vector3 TargetOf(int pad) => World(_pads[pad == 2 ? 1 : 0].Target.Pos);

        // ------------------------------------------------------------------ the pads

        public bool PadPlaced(int pad) => _pads[pad == 2 ? 1 : 0].Placed;

        public void GrabPad(int pad)
        {
            var p = _pads[pad == 2 ? 1 : 0];
            if (p.Placed) return;
            p.Held = true; p.Lifted = true; p.Tween = 1f;
        }

        /// <summary>The held pad follows the ray over the chest (true when it is over the chest: across and down are its place).</summary>
        public bool HoldPad(int pad, Ray world, out double across, out double down)
        {
            var p = _pads[pad == 2 ? 1 : 0];
            across = down = 0;
            if (!p.Held) return false;
            if (ChestAt(world, out across, out down, out var pt, out var n))
            {
                var along = across > 10 ? _chest.Down : _chest.Across;
                var rot = Quaternion.LookRotation(Vector3.Cross(along, n), n);
                Pose(p, pt + n * Hover, Quaternion.Slerp(p.T.localRotation, rot, 0.5f));
                return true;
            }
            // off the chest: in the air at chest height, under the pointer
            var o = Local(world.origin); var d = _root.InverseTransformDirection(world.direction);
            float h = _chest.Notch.y + 0.03f;
            if (Mathf.Abs(d.y) > 1e-4f)
            {
                float k = (h - o.y) / d.y;
                // a near-level ray meets the plane far away (or right at the lens): keep the pad near the chest
                if (k > 0.05f && k < 3f)
                {
                    var at = o + d * k;
                    var off = at - _chest.Notch; off.y = 0f;
                    if (off.sqrMagnitude > 0.64f) at = new Vector3(_chest.Notch.x, at.y, _chest.Notch.z) + off.normalized * 0.8f;
                    Pose(p, at, p.T.localRotation);
                }
            }
            return false;
        }

        /// <summary>The held pad is let go: it settles onto its place (placed) or slides back to the pack.</summary>
        public void SettlePad(int pad, bool placed)
        {
            var p = _pads[pad == 2 ? 1 : 0];
            p.Held = false;
            if (placed) Go(p, p.Target, Settle, true);
            else Go(p, p.Rest, SlideBack, false);
        }

        /// <summary>The pad goes onto its place by itself (Enter, a click for the no-drag profiles, the helper).</summary>
        public void PlacePad(int pad)
        {
            var p = _pads[pad == 2 ? 1 : 0];
            if (p.Placed) return;
            p.Held = false; p.Lifted = true;
            Go(p, p.Target, _reduce ? 0f : 0.45f, true);
        }

        void Go(Pad p, AedPadPose to, float seconds, bool placed)
        {
            p.From = new AedPadPose(p.T.localPosition, p.T.localRotation);
            p.To = to; p.Dur = seconds; p.Tween = seconds <= 0 ? 1f : 0f;
            p.Placed = placed;
            if (!placed && to.Pos == p.Rest.Pos) p.Lifted = false;
            if (seconds <= 0) Pose(p, to.Pos, to.Rot);
        }

        static void Pose(Pad p, Vector3 pos, Quaternion rot) { p.T.localPosition = pos; p.T.localRotation = rot; }

        // ------------------------------------------------------------------ the connector

        public void GrabPlug() { if (HasPlug && !_plugged) { _plugHeld = true; _plugTween = 1f; } }

        /// <summary>The held connector follows the ray on the floor plane at the socket's height; true when it would go in.</summary>
        public bool HoldPlug(Ray world)
        {
            if (!_plugHeld) return false;
            var o = Local(world.origin); var d = _root.InverseTransformDirection(world.direction);
            float h = _plugHome.y;
            if (Mathf.Abs(d.y) < 1e-4f) return false;
            float k = (h - o.y) / d.y;
            if (k <= 0) return false;
            var at = o + d * k;
            bool near = Flat(at - _plugHome) <= PlugSnap || Flat(at - _socketAt) <= PlugSnap;
            PutPlug(near ? Vector3.Lerp(at, _plugHome, 0.6f) : at);
            return near;
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        /// <summary>The held connector is let go (or plugged by itself): in the socket, or back on the floor.</summary>
        public void SettlePlug(bool plugged)
        {
            if (!HasPlug) return;
            _plugHeld = false;
            _plugFrom = PlugCentre();
            _plugTo = plugged ? _plugHome : _plugRest;
            _plugTween = _reduce ? 1f : 0f;
            if (_reduce) PutPlug(_plugTo);
            _plugged = plugged;
        }

        /// <summary>Puts the connector's mesh centre at a place (root space): the node goes where that centre lands there.</summary>
        void PutPlug(Vector3 centre) { if (_plug) _plug.position = World(centre - _plugCentreOff); }

        Vector3 PlugCentre() => _plug ? Local(_plug.TransformPoint(_plugBox.center)) : _plugHome;

        // ------------------------------------------------------------------ the wipe, the buttons

        /// <summary>A wiping stroke on the chest under the ray: the metres rubbed since the last call (the cloth follows).</summary>
        public float WipeAt(Ray world)
        {
            if (!ChestAt(world, out _, out _, out var pt, out var n)) return 0f;
            _cloth.SetActive(true);
            _cloth.transform.localPosition = pt + n * 0.006f;
            _cloth.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(_chest.Across, n), n);
            float m = _wiping ? Vector3.Distance(pt, _wipeLast) : 0f;
            _wiping = true; _wipeLast = pt;
            return Mathf.Min(m, 0.08f); // a jump across the picture is not a stroke
        }

        public void EndWipe() { _wiping = false; if (_cloth) _cloth.SetActive(false); }

        /// <summary>The button gives under the finger (power or shock).</summary>
        public void Press(string control)
        {
            if (control == AedDrill.Power) _powerDip = 1f;
            else if (control == AedText.Shock) _shockDip = 1f;
        }

        // ------------------------------------------------------------------ the frame

        /// <summary>
        /// What the rules say now: the pads and the connector catch up (the helper or Enter did it), the damp sheen fades
        /// with the wipe, the ghosts show while the pads are the step, the ring sits on the control to use.
        /// </summary>
        public void Sync(bool pad1, bool pad2, bool plugged, double wiped01, bool ghosts, string focus)
        {
            if (pad1 && !_pads[0].Placed && !_pads[0].Held) PlacePad(1);
            if (pad2 && !_pads[1].Placed && !_pads[1].Held) PlacePad(2);
            if (plugged && !_plugged && !_plugHeld) SettlePlug(true);
            foreach (var p in _pads)
                if (p.WetMat)
                {
                    float a = 0.34f * Mathf.Clamp01(1f - (float)wiped01);
                    p.WetMat.SetColor("_BaseColor", new Color(0.86f, 0.93f, 1f, a));
                    if (p.Wet.activeSelf != a > 0.01f) p.Wet.SetActive(a > 0.01f);
                }
            _ghosts = ghosts;
            _focus = focus;
        }

        public void Tick(float dt)
        {
            _t += dt;
            foreach (var p in _pads)
            {
                if (p.Tween < 1f)
                {
                    p.Tween = Mathf.Min(1f, p.Tween + dt / Mathf.Max(0.01f, p.Dur));
                    float k = StudioCam.Ease(p.Tween);
                    // a long move (back to the pack, or from the pack onto him) arcs up; settling from the hover comes straight down
                    float arc = Mathf.Min(0.08f, Vector3.Distance(p.From.Pos, p.To.Pos) * 0.35f);
                    var pos = Vector3.Lerp(p.From.Pos, p.To.Pos, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc);
                    Pose(p, pos, Quaternion.Slerp(p.From.Rot, p.To.Rot, k));
                    if (p.Tween >= 1f && p.Placed && !_reduce) p.Pop = 1f;
                }
                // the stick: the pad presses flat for a moment (squash), then rests
                if (p.Pop > 0f)
                {
                    p.Pop = Mathf.Max(0f, p.Pop - dt * 6f);
                    float sq = 1f + 0.08f * p.Pop;
                    p.T.localScale = new Vector3(sq, 1f / sq, sq);
                }
                else if (p.T.localScale != Vector3.one) p.T.localScale = Vector3.one;
                bool show = _ghosts && !p.Placed;
                if (p.Ghost.activeSelf != show) p.Ghost.SetActive(show);
                if (show)
                {
                    float pulse = _reduce ? 0.8f : 0.6f + 0.4f * Mathf.Sin(_t * 4f);
                    p.GhostMat.SetColor("_BaseColor", new Color(0.55f, 1f, 0.92f, 0.16f + 0.2f * pulse * (p.Held ? 1.4f : 1f)));
                }
            }
            if (HasPlug && _plugTween < 1f)
            {
                _plugTween = Mathf.Min(1f, _plugTween + dt / Settle);
                PutPlug(Vector3.Lerp(_plugFrom, _plugTo, StudioCam.Ease(_plugTween)));
            }
            _powerDip = Mathf.Max(0f, _powerDip - dt * 6f);
            _shockDip = Mathf.Max(0f, _shockDip - dt * 6f);
            _power.localPosition = _powerRest + Vector3.down * (0.0018f * Dip(_powerDip));
            _shock.localPosition = _shockRest + Vector3.down * (0.0022f * Dip(_shockDip));
            Leads(false);
            Ring(dt);
        }

        static float Dip(float k) => k > 0.6f ? (1f - k) / 0.4f : k / 0.6f;

        void Ring(float dt)
        {
            bool on = !string.IsNullOrEmpty(_focus) && _focus != AedText.Clear && !(_focus == AedDrill.Wipe && _wiping);
            bool wasOn = _ring.activeSelf;
            if (wasOn != on) _ring.SetActive(on);
            if (!on) return;
            var w = WorldOf(_focus);
            float size = _focus == AedText.Shock ? 0.06f : _focus == AedDrill.Power ? 0.045f : _focus == AedDrill.Wipe ? 0.2f : 0.15f;
            float pulse = _reduce ? 1f : 1f + 0.12f * Mathf.Sin(_t * 6f);
            // a ring that just turned on starts at its size (not grown from the last or the initial 1 m)
            if (!wasOn) _ringScale = size * pulse;
            else _ringScale = Mathf.MoveTowards(_ringScale, size * pulse, dt * 0.6f);
            var cam = _s.Cam.transform;
            _ring.transform.position = w + (cam.position - w).normalized * 0.01f;
            _ring.transform.rotation = Quaternion.LookRotation(w - cam.position, cam.up);
            _ring.transform.localScale = Vector3.one * _ringScale;
        }

        /// <summary>The ring's colour: teal for the step, amber when the control is the one that must wait (a hand still on him).</summary>
        public void RingColor(bool warn) => _ringMat.SetColor("_EmissionColor", (warn ? new Color(1f, 0.72f, 0.3f) : new Color(0.55f, 1f, 0.92f)) * 2.4f);

        void Leads(bool force)
        {
            var plugOut = HasPlug ? Local(_plug.TransformPoint(_plugOutLocal)) : Local(_aed.position) + Vector3.up * 0.04f;
            for (int i = 0; i < 2; i++)
            {
                var p = _pads[i];
                var o = Local(p.Out.position);
                if (!force && (o - p.LastOut).sqrMagnitude < 2e-6f && (plugOut - p.LastPlug).sqrMagnitude < 2e-6f) continue;
                p.LastOut = o; p.LastPlug = plugOut;
                var tab = o - Local(p.T.position); tab = tab.sqrMagnitude > 1e-8f ? tab.normalized : _outward;
                var pts = new List<Vector3> { plugOut };
                if (!p.Lifted)
                {
                    pts.Add(plugOut + _outward * 0.03f + Vector3.up * 0.015f);
                    pts.Add(o + tab * 0.03f);
                }
                else
                {
                    pts.Add(Floor(plugOut + _outward * 0.05f));
                    if (i == 1)
                    {
                        // around his head to the far side, never across the chest
                        pts.Add(Floor(_chest.Notch - _chest.Down * 0.42f));
                        pts.Add(Floor(_chest.Notch - _chest.Down * 0.22f + _chest.Across * 0.3f));
                    }
                    else pts.Add(Floor(_chest.Notch - _chest.Down * 0.02f - _chest.Across * 0.28f));
                    pts.Add(o + tab * 0.05f + Vector3.down * 0.02f);
                }
                pts.Add(o);
                var old = p.Lead.sharedMesh;
                p.Lead.sharedMesh = MeshKit.Tube(MeshKit.Spline(pts, 6), 0.0042f, 8);
                if (old) Object.Destroy(old);
            }
        }

        static Vector3 Floor(Vector3 v) => new(v.x, 0.012f, v.z);

        /// <summary>Removes the meshes made for the leads (the rest goes with the studio).</summary>
        public void Dispose()
        {
            foreach (var p in _pads)
                if (p != null && p.Lead && p.Lead.sharedMesh) { Object.Destroy(p.Lead.sharedMesh); p.Lead.sharedMesh = null; }
        }
    }
}

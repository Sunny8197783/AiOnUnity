// 손으로 익히기, the extinguisher bench: the object on the turntable. The same model the first-person view holds
// (Resources/Props/KoreanExtinguisherHeld.glb through HeldKit: its lever, gauge needle and hose are reused as they are),
// stood on the plate as a product: no arms, the nozzle in its clip on the side with the hose looped down to it, and a
// practice target a metre behind it. The bench moves the pin, the seal and the nozzle itself (HeldKit would throw them
// out of the hand, here they come off onto the plate and stay there), so those are taken from the kit.
//
// Spaces: Root is the model's own space (metres; the gauge faces +z, the lever points to -x, the hose leaves to +x)
// shifted so the tank stands on the middle of the plate. Everything named "Table" below is the turntable's space.
// The measurements come from the model file (see Tools/extinguisher/build_held.py) and are constants here, as
// HeldKit.FaceCentre is. Nothing asks for a shader by name: materials are the studio's own or SafeMaterials.
using AiOn.Game.HandsOn;
using AiOn.Story;
using AiOn.UI.Studio;
using AiOn.UI.Studio.Polish;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    public sealed class ExtinguisherBenchModel
    {
        /// <summary>The tank in model space: its bottom, its axis (x = 0) and its radius; the plate's top in table space.</summary>
        public const float BaseY = 0.0612f, TankAxisZ = 0.0296f, TankRadius = 0.0915f, PlateTop = 0.008f;
        /// <summary>Root's place on the table: the tank's axis on the plate's centre, its bottom on the plate.</summary>
        public static readonly Vector3 Offset = new(0f, PlateTop - BaseY, -TankAxisZ);

        /// <summary>The nozzle's outlet in its clip (Root space), pointing down the tank's +x side.</summary>
        public static readonly Vector3 ClipOutlet = new(0.107f, 0.19f, TankAxisZ);
        public static readonly Quaternion ClipRot = Quaternion.LookRotation(Vector3.down, Vector3.right);
        /// <summary>Out of the clip: up and a little outward, this far, before it is free.</summary>
        public static readonly Vector3 LiftDir = new Vector3(0.45f, 0.89f, 0f).normalized;
        public const float LiftTravel = 0.08f;
        /// <summary>The nozzle held out, pointing away from the holder (table space): where the powder leaves.</summary>
        public static readonly Vector3 HeldOutletTable = new(0.21f, 0.44f, -0.2f);

        /// <summary>The practice target (table space): three boards side by side, facing the nozzle.</summary>
        public static readonly Vector3 TargetAt = new(0.21f, 0f, -1.2f);
        public const float TargetHalf = 0.45f, TargetMidY = 0.33f, BoardHeight = 0.42f;

        /// <summary>The way the seal comes off (Root space) and how far a drag takes it.</summary>
        public static readonly Vector3 SealPull = new Vector3(-0.25f, -0.45f, 0.85f).normalized;
        public static readonly Vector3 SealCentre = new(-0.007f, 0.599f, 0.052f);
        public const float SealTravel = 0.05f;

        public HeldKit Kit { get; private set; }
        public Transform Root { get; private set; }
        public Transform NozzleRoot { get; private set; }
        public Transform Pin { get; private set; }
        public Transform Seal { get; private set; }
        public Transform Target { get; private set; }
        public BenchPowder Powder { get; private set; }
        public bool PinOut => _pinOut;
        public bool SealOff => _sealOff;
        /// <summary>The nozzle is out of the clip and has reached the hand (0..1).</summary>
        public float Taken => _taken;

        HandsOnStudio _s;
        bool _reduce, _pinOut, _sealOff, _targetShown;
        Transform _hand, _handL;
        Vector3 _pinRest, _pinDir = Vector3.forward, _sealRest, _sealPullLocal;
        HoseMesh _hose;
        Material _band;
        readonly Material[] _boards = new Material[3], _lamps = new Material[3];
        readonly float[] _cover = new float[3];
        float _lift, _taken, _takenWant, _aim, _targetRise, _bandLevel, _bandWant, _pick;
        bool _bandHeld;
        Toss _pinToss, _sealToss;

        static readonly Color BoardBare = new(0.16f, 0.17f, 0.19f), BoardPowder = new(0.9f, 0.9f, 0.87f);
        static readonly Color LampOff = new(0.5f, 0.34f, 0.1f), LampOn = new(0.3f, 1f, 0.85f);

        // ------------------------------------------------------------------ pure placement (tested)

        /// <summary>Smootherstep.</summary>
        public static float Smoother(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6f - 15f) + 10f); }

        /// <summary>
        /// Where the powder lands for an aim of -1 (left) .. 1 (right), in table space: across the three boards. Left and
        /// right are the holder's, who stands at +z and faces the boards at -z: their left is +x (and so is the left of
        /// the picture in the view the squeeze is done from).
        /// </summary>
        public static Vector3 LandTable(float aim) => TargetAt + new Vector3(-Mathf.Clamp(aim, -1f, 1f) * TargetHalf, TargetMidY, 0.014f);

        /// <summary>The aim (-1 left .. 1 right) that lands on a table-space x: LandTable the other way round.</summary>
        public static float AimOf(float tableX) => Mathf.Clamp((TargetAt.x - tableX) / TargetHalf, -1f, 1f);

        /// <summary>A board's middle across the target (target space x): board 0 is the holder's left (+x), 2 their right.</summary>
        public static float BoardX(int board) => TargetHalf - TargetHalf * 2f / 3f * (board + 0.5f);

        /// <summary>The board (0 left, 1 centre, 2 right, as the holder sees them) a table-space x falls on, or -1 beside them.</summary>
        public static int BoardAt(float tableX)
        {
            float rel = TargetAt.x + TargetHalf - tableX;
            if (rel < 0f || rel > TargetHalf * 2f) return -1;
            return Mathf.Min(2, (int)(rel / (TargetHalf * 2f / 3f)));
        }

        /// <summary>
        /// The nozzle's outlet and facing in Root space. lift: how far it has been drawn out of the clip (0..1, a drag in
        /// progress). taken: 0 in the clip, 1 held out. aim: -1..1 across the target.
        /// </summary>
        public static void NozzlePose(float lift, float taken, float aim, out Vector3 pos, out Quaternion rot)
        {
            float l = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(lift)), k = Smoother(taken);
            var clip = ClipOutlet + LiftDir * (LiftTravel * l);
            var held = HeldOutletTable - Offset;
            var heldRot = Quaternion.LookRotation((LandTable(aim) - Offset - held).normalized, Vector3.up);
            // on the way it swings out round the tank, not through it
            pos = Vector3.Lerp(clip, held, k) + new Vector3(0.05f, 0.03f, 0f) * Mathf.Sin(k * Mathf.PI);
            rot = Quaternion.Slerp(ClipRot, heldRot, k);
        }

        // ------------------------------------------------------------------ build

        public static ExtinguisherBenchModel Build(HandsOnStudio s, bool reduceMotion)
        {
            var st = s.Studio;
            var m = new ExtinguisherBenchModel { _s = s, _reduce = reduceMotion };
            m.Root = st.Empty("Extinguisher", s.Table, Offset, Vector3.zero).transform;
            // HeldKit turns the model for the first-person hold (HoldYaw): turned back here, so Root is the model's space
            var modelRoot = st.Empty("Model", m.Root, Vector3.zero, new Vector3(0f, -HeldKit.HoldYaw, 0f)).transform;
            m.NozzleRoot = st.Empty("Nozzle", m.Root, ClipOutlet, Vector3.zero).transform;
            m.NozzleRoot.localRotation = ClipRot;
            var kit = m.Kit = HeldKit.Build(modelRoot, m.NozzleRoot);

            // a product on a turntable: no arms. The right glove stays, hidden: it shows where the supporting hand is
            Hide(PropKit.Find(kit.Model, "SleeveR"));
            Hide(PropKit.Find(m.NozzleRoot, "HandL"));
            Hide(PropKit.Find(m.NozzleRoot, "SleeveL"));
            m._hand = kit.HandR;
            Hide(m._hand);
            // the left glove comes with the nozzle once it is out of the clip: a nozzle in the air is a nozzle in a hand
            m._handL = PropKit.Find(m.NozzleRoot, "HandL");

            // the pin and the seal are the bench's own from here: the kit never moves, drops or destroys them
            m.Pin = kit.Pin; kit.Pin = null;
            m.Seal = kit.Seal; kit.Seal = null;
            if (m.Pin)
            {
                m._pinRest = m.Pin.localPosition;
                if (kit.PinOutMark && kit.PinOutMark.parent == m.Pin.parent)
                {
                    var d = kit.PinOutMark.localPosition - m._pinRest;
                    if (d.sqrMagnitude > 1e-8f) m._pinDir = d.normalized;
                }
            }
            if (m.Seal)
            {
                m._sealRest = m.Seal.localPosition;
                var parent = m.Seal.parent;
                m._sealPullLocal = parent ? parent.InverseTransformDirection(m.Root.TransformDirection(SealPull)) : SealPull;
            }

            var rubber = st.Lit(new Color(0.035f, 0.035f, 0.04f), 0.32f);
            if (rubber.HasProperty("_Cull")) rubber.SetFloat("_Cull", 0f); // either winding draws
            m._hose = HoseMesh.Create(m.Root, rubber);
            st.Take(m.Root.gameObject); // the studio's layer, lights and shadows (the kit was built for a view without them)

            m.BuildBand(st);
            m.BuildSticker(st);
            m.BuildTarget(st);
            m.Powder = BenchPowder.Create(s, m.Root);
            m.Place();
            m.LayHose();
            return m;
        }

        static void Hide(Transform t) { if (t) t.gameObject.SetActive(false); }

        /// <summary>
        /// Where the supporting hand takes the body (Root space): the middle and the height of the grip band, high on the
        /// straight part of the tank, so it is in the picture while the pin is handled.
        /// </summary>
        public const float GripY = 0.40f, GripHeight = 0.1f;

        /// <summary>The grip band: a soft sleeve of light round the tank where the supporting hand belongs.</summary>
        void BuildBand(MiniStudio st)
        {
            _band = st.Clear(new Color(0.78f, 0.94f, 1f, 0f), 0.1f);
            float d = (TankRadius + 0.004f) * 2f;
            st.Part(PrimitiveType.Cylinder, "GripBand", Root, new Vector3(0f, GripY, TankAxisZ), Vector3.zero, new Vector3(d, GripHeight / 2f, d), _band, false);
        }

        /// <summary>The maker's sticker on the back of the tank: where the month of manufacture is read.</summary>
        void BuildSticker(MiniStudio st)
        {
            var go = new GameObject("DateSticker");
            go.transform.SetParent(Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = st.Own(StickerMesh(TankRadius + 0.0012f, 0.305f, 0.365f, 22f));
            var mat = st.Lit(Color.white, 0.18f, 0f, st.Own(StickerTexture()));
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            st.Take(go, false);
        }

        /// <summary>A strip of the tank's wall on its back (-z), between two heights, half a turn of halfAngle each way.</summary>
        public static Mesh StickerMesh(float radius, float y0, float y1, float halfAngleDeg, int seg = 10)
        {
            var v = new Vector3[(seg + 1) * 2];
            var n = new Vector3[v.Length];
            var uv = new Vector2[v.Length];
            var tri = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(-halfAngleDeg, halfAngleDeg, i / (float)seg) * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
                var foot = new Vector3(0f, 0f, TankAxisZ) + outward * radius;
                v[i * 2] = foot + Vector3.up * y0; v[i * 2 + 1] = foot + Vector3.up * y1;
                n[i * 2] = n[i * 2 + 1] = outward;
                uv[i * 2] = new Vector2(i / (float)seg, 0f); uv[i * 2 + 1] = new Vector2(i / (float)seg, 1f);
            }
            for (int i = 0, k = 0; i < seg; i++)
            {
                int b0 = i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                tri[k++] = b0; tri[k++] = t0; tri[k++] = b1;
                tri[k++] = b1; tri[k++] = t0; tri[k++] = t1;
            }
            var mesh = new Mesh { name = "DateSticker", vertices = v, normals = n, uv = uv, triangles = tri };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The sticker's print: rows of small type and a boxed line (the date), drawn as marks, not as words.</summary>
        static Texture2D StickerTexture()
        {
            const int w = 128, h = 96;
            var px = new Color32[w * h];
            Color32 paper = new(236, 234, 226, 255), ink = new(44, 46, 52, 255), box = new(250, 222, 150, 255);
            bool Row(int x, int y, int y0, int y1, int x0, int x1, int gapEvery) => y >= y0 && y < y1 && x >= x0 && x < x1 && (x - x0) % gapEvery < gapEvery - 3;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = paper;
                    if (x < 3 || x >= w - 3 || y < 3 || y >= h - 3) c = ink;
                    else if (Row(x, y, 74, 82, 12, 96, 17) || Row(x, y, 60, 66, 12, 78, 13) || Row(x, y, 50, 55, 12, 104, 11)) c = ink;
                    else if (x >= 10 && x < w - 10 && y >= 12 && y < 40)
                    {
                        bool edge = x < 12 || x >= w - 12 || y < 14 || y >= 38;
                        c = edge ? ink : Row(x, y, 21, 31, 20, 108, 15) ? ink : box;
                    }
                    px[y * w + x] = c;
                }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "DateSticker", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        void BuildTarget(MiniStudio st)
        {
            Target = st.Empty("PracticeTarget", _s.Table, TargetAt, Vector3.zero).transform;
            var frame = st.Lit(new Color(0.09f, 0.095f, 0.105f), 0.45f, 0.6f);
            float bw = TargetHalf * 2f / 3f;
            for (int i = 0; i < 3; i++)
            {
                float x = BoardX(i);
                _boards[i] = st.Lit(BoardBare, 0.12f);
                st.Part(PrimitiveType.Cube, "Board" + i, Target, new Vector3(x, TargetMidY, 0f), Vector3.zero, new Vector3(bw - 0.02f, BoardHeight, 0.014f), _boards[i]);
                _lamps[i] = st.Glow(LampOff, 0.5f);
                st.Part(PrimitiveType.Cube, "Lamp" + i, Target, new Vector3(x, TargetMidY + BoardHeight / 2f + 0.022f, 0f), Vector3.zero, new Vector3(bw - 0.06f, 0.012f, 0.012f), _lamps[i], false);
            }
            st.Part(PrimitiveType.Cube, "Rail", Target, new Vector3(0f, TargetMidY - BoardHeight / 2f - 0.012f, -0.012f), Vector3.zero, new Vector3(TargetHalf * 2f, 0.016f, 0.016f), frame);
            for (int i = -1; i <= 1; i += 2)
            {
                st.Part(PrimitiveType.Cube, "Leg", Target, new Vector3(i * (TargetHalf - 0.03f), (TargetMidY - BoardHeight / 2f) / 2f, -0.012f), Vector3.zero, new Vector3(0.016f, TargetMidY - BoardHeight / 2f, 0.016f), frame);
                st.Part(PrimitiveType.Cube, "Foot", Target, new Vector3(i * (TargetHalf - 0.03f), 0.006f, -0.012f), Vector3.zero, new Vector3(0.03f, 0.012f, 0.22f), frame);
            }
            Target.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ what the bench sets

        /// <summary>The right glove on the lever and the carry handle: shown while the supporting hand is there.</summary>
        public void HandOnLever(bool on) { if (_hand && _hand.gameObject.activeSelf != on) _hand.gameObject.SetActive(on); }

        /// <summary>The grip band: off, asking (amber, breathing: "the hand belongs here") or held (teal).</summary>
        public void Grip(bool show, bool held) { _bandWant = show ? 1f : 0f; _bandHeld = held; }

        /// <summary>The pin slid out by shown (0..1 of its travel; a little under 0 on the spring back), plus a strain shake.</summary>
        public void SetPin(float shown, Vector3 shakeLocal)
        {
            if (!Pin || _pinOut) return;
            Pin.localPosition = _pinRest + _pinDir * (HeldKit.PinTravel * Mathf.Clamp(shown, -0.04f, 1f)) + shakeLocal;
        }

        /// <summary>The pin's travel in the world: from where it rests to where it is free.</summary>
        public bool PinAxis(out Vector3 from, out Vector3 to)
        {
            from = to = default;
            if (!Pin || _pinOut || !Pin.parent) return false;
            from = Pin.parent.TransformPoint(_pinRest);
            to = Pin.parent.TransformPoint(_pinRest + _pinDir * HeldKit.PinTravel);
            return true;
        }

        /// <summary>The pin comes free: it leaves the valve, falls onto the plate and stays there (set down at once with reduce motion).</summary>
        public void PopPin()
        {
            if (_pinOut) return;
            _pinOut = true;
            if (!Pin) return;
            var dir = Pin.parent ? _s.Table.InverseTransformDirection(Pin.parent.TransformDirection(_pinDir)) : Vector3.forward;
            _pinToss = Toss.Start(_s, Pin, Pin.TransformPoint(new Vector3(0f, 0f, 0.0175f)), dir * 0.5f + Vector3.up * 0.55f + Vector3.right * 0.12f,
                new Vector3(380f, 140f, -260f), 0.0022f, Quaternion.identity, new Vector3(0.07f, 0f, 0.2f), _reduce);
        }

        /// <summary>The seal stretched by a drag in progress (0..1).</summary>
        public void SetSeal(float progress)
        {
            if (!Seal || _sealOff) return;
            Seal.localPosition = _sealRest + _sealPullLocal * (0.012f * Mathf.Clamp01(progress));
        }

        public void SealAxis(out Vector3 from, out Vector3 to)
        {
            from = Root.TransformPoint(SealCentre);
            to = Root.TransformPoint(SealCentre + SealPull * SealTravel);
        }

        /// <summary>The seal snaps off and drops onto the plate.</summary>
        public void PopSeal()
        {
            if (_sealOff) return;
            _sealOff = true;
            if (!Seal) return;
            var dir = _s.Table.InverseTransformDirection(Root.TransformDirection(SealPull));
            _sealToss = Toss.Start(_s, Seal, Root.TransformPoint(SealCentre), dir * 0.45f + Vector3.up * 0.35f,
                new Vector3(-240f, 90f, 420f), 0.0014f, Quaternion.Euler(0f, 0f, 90f), new Vector3(-0.05f, 0f, 0.19f), _reduce);
        }

        /// <summary>How far a drag has drawn the nozzle out of its clip (0..1); it goes back when the drag lets go.</summary>
        public void Lift(float progress) => _lift = Mathf.Clamp01(progress);

        /// <summary>The nozzle leaves the clip for the hand (eased; at once with reduce motion).</summary>
        public void TakeNozzle()
        {
            _takenWant = 1f;
            if (_reduce) _taken = 1f;
            if (_handL && !_handL.gameObject.activeSelf) _handL.gameObject.SetActive(true);
        }

        public void Aim(float aim) => _aim = Mathf.Clamp(aim, -1f, 1f);

        public void NozzleAxis(out Vector3 from, out Vector3 to)
        {
            var mid = ClipOutlet + Vector3.up * 0.06f;
            from = Root.TransformPoint(mid);
            to = Root.TransformPoint(mid + LiftDir * LiftTravel);
        }

        /// <summary>The practice target stands up behind the object (once).</summary>
        public void ShowTarget()
        {
            if (_targetShown || !Target) return;
            _targetShown = true;
            Target.gameObject.SetActive(true);
            _targetRise = _reduce ? 1f : 0f;
            Target.localScale = new Vector3(1f, _reduce ? 1f : 0.02f, 1f);
        }

        public bool TargetShown => _targetShown;

        /// <summary>How covered a board is (0..1): it whitens with the powder and its lamp turns once it has had its share.</summary>
        public void Cover(int board, float k)
        {
            if (board < 0 || board > 2) return;
            k = Mathf.Clamp01(k);
            if (Mathf.Abs(k - _cover[board]) < 0.002f) return;
            _cover[board] = k;
            if (_boards[board]) _boards[board].SetColor("_BaseColor", Color.Lerp(BoardBare, BoardPowder, k * k * (3f - 2f * k)));
            if (_lamps[board]) _lamps[board].SetColor("_EmissionColor", k >= 1f ? LampOn * 1.6f : LampOff * 0.5f);
        }

        /// <summary>Picked up (the hand-over): the object leaves the plate by k (0..1).</summary>
        public void PickUp(float k) => _pick = Mathf.Clamp01(k);

        public Vector3 NozzleWorld => NozzleRoot.position;
        public Quaternion NozzleAim => NozzleRoot.rotation;
        /// <summary>Where the powder lands now (world).</summary>
        public Vector3 LandWorld => _s.Table.TransformPoint(LandTable(_aim));
        /// <summary>Where powder squeezed out of the nozzle still in its clip lands: on the plate under the clip (world).</summary>
        public Vector3 ClipLandWorld => Root.TransformPoint(new Vector3(ClipOutlet.x + 0.05f, BaseY + 0.01f, ClipOutlet.z));

        // ------------------------------------------------------------------ frame

        /// <summary>One frame (unscaled seconds). shake: the nozzle's tremble while it discharges (Root space, metres).</summary>
        public void Tick(float dt, Vector3 shake)
        {
            if (_taken < _takenWant) _taken = Mathf.MoveTowards(_taken, _takenWant, dt / 0.55f);
            Place(shake);
            LayHose();
            Kit.Tick(dt);
            _pinToss?.Tick(dt);
            _sealToss?.Tick(dt);

            if (_targetShown && _targetRise < 1f && Target)
            {
                _targetRise = Mathf.MoveTowards(_targetRise, 1f, dt / 0.4f);
                float k = _targetRise, back = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f); // a small overshoot as it stands up
                Target.localScale = new Vector3(1f, Mathf.Max(0.02f, back), 1f);
            }

            _bandLevel = Mathf.MoveTowards(_bandLevel, _bandWant, dt * 5f);
            if (_band)
            {
                // an invitation, not a warning: pale where the hand may go, teal once it is there (amber is for slips)
                var c = _bandHeld ? new Color(0.35f, 1f, 0.88f) : new Color(0.78f, 0.94f, 1f);
                float breath = _bandHeld || _reduce ? 1f : 0.62f + 0.38f * Mathf.Sin(Time.unscaledTime * 4.4f);
                c.a = _bandLevel * (_bandHeld ? 0.3f : 0.2f) * breath;
                _band.SetColor("_BaseColor", c);
            }
            Root.localPosition = Offset + Vector3.up * (0.07f * Smoother(_pick));
        }

        void Place(Vector3 shake = default)
        {
            NozzlePose(_lift, _taken, _aim, out var pos, out var rot);
            NozzleRoot.localPosition = pos + shake * Smoother(_taken);
            NozzleRoot.localRotation = rot;
        }

        void LayHose()
        {
            var k = Kit;
            if (!_hose || !k.HoseOut || !k.HoseOutDir || !k.HoseIn || !k.HoseInDir) return;
            var d0 = (k.HoseOutDir.position - k.HoseOut.position).normalized;
            var d3 = (k.HoseInDir.position - k.HoseIn.position).normalized;
            // in the clip the hose is a tight loop down the side; in the hand it hangs between the valve and the nozzle
            _hose.Lay(k.HoseOut.position - d0 * 0.006f, d0, k.HoseIn.position + d3 * 0.004f, d3, Mathf.Lerp(0f, 0.07f, Smoother(_taken)));
        }

        // ------------------------------------------------------------------ small things that come off

        /// <summary>
        /// A small part that has come off: it flies, falls onto the plate (or the floor beside it), bounces once or twice
        /// and lies flat where it stops. Table space, real gravity, unscaled time.
        /// </summary>
        sealed class Toss
        {
            Transform _t;
            Vector3 _v, _spin;
            Quaternion _flat;
            float _half;
            bool _rest;

            public static Toss Start(HandsOnStudio s, Transform part, Vector3 pivotWorld, Vector3 velocity, Vector3 spin, float half, Quaternion flatTurn, Vector3 restAt, bool reduce)
            {
                // the part turns about its own middle (its node's origin may be elsewhere): a pivot there carries it
                var pivot = s.Studio.Empty(part.name + "Loose", s.Table, s.Table.InverseTransformPoint(pivotWorld), Vector3.zero).transform;
                pivot.rotation = part.rotation;
                part.SetParent(pivot, true);
                var t = new Toss { _t = pivot, _v = velocity, _spin = spin, _half = half };
                t._flat = Quaternion.Euler(0f, 37f, 0f) * flatTurn * pivot.localRotation;
                if (reduce)
                {
                    pivot.localPosition = new Vector3(restAt.x, Floor(restAt) + half, restAt.z);
                    pivot.localRotation = t._flat;
                    t._rest = true; t._v = Vector3.zero;
                }
                return t;
            }

            /// <summary>The plate's top under the plate, the floor beside it.</summary>
            static float Floor(Vector3 p) => new Vector2(p.x, p.z).magnitude < 0.26f ? PlateTop : 0f;

            public void Tick(float dt)
            {
                if (!_t) return;
                if (_rest)
                {
                    _t.localRotation = Quaternion.Slerp(_t.localRotation, _flat, 1f - Mathf.Exp(-22f * dt));
                    return;
                }
                _v += Vector3.down * (9.81f * dt);
                var p = _t.localPosition + _v * dt;
                float floor = Floor(p) + _half;
                if (p.y <= floor)
                {
                    p.y = floor;
                    if (Mathf.Abs(_v.y) < 0.6f) { _rest = true; _v = Vector3.zero; }
                    else { _v = new Vector3(_v.x * 0.45f, -_v.y * 0.3f, _v.z * 0.45f); _spin *= 0.35f; }
                }
                _t.localPosition = p;
                if (!_rest) _t.localRotation = Quaternion.Euler(_spin * dt) * _t.localRotation;
            }
        }
    }
}

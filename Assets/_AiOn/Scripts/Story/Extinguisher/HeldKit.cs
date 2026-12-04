// The extinguisher in 정민's hands, first person: Resources/Props/KoreanExtinguisherHeld.glb (made by
// Tools/extinguisher/build_held.py from the CC0 Poly Haven korean_fire_extinguisher_01: the stand and the clipped hose
// cut off, the squeeze lever split onto its hinge, a pin and tamper seal on the holder's side, 정민's own Rocketbox hands in jacket
// sleeves, the nozzle horn). Its "Model" rides the camera low on the right, its "NozzleKit" (left hand and horn) where
// the view points; the hose between them is a live tube (HoseMesh). The gauge gets a face and a needle of our own that
// falls as the powder runs out.
// Without the .glb (an old checkout) the older prefab (Props/KoreanExtinguisher) stands in with a plain pin and nozzle.
// Nothing here asks for a shader by name: materials come from SafeMaterials.
using UnityEngine;

namespace AiOn.Story
{
    public sealed class HeldKit
    {
        public const string GlbPath = "Props/KoreanExtinguisherHeld", FallbackPath = "Props/KoreanExtinguisher";

        // pose.json (Tools/extinguisher): where the held extinguisher sits in the camera's space; build_held.py aimed the
        // sleeves at the shoulders from these numbers, so they change together
        public static readonly Vector3 HoldAt = new(0.25f, -0.8f, 0.6f), HoldTilt = new(-6f, 0f, -5f), NozzleAt = new(-0.03f, -0.24f, 0.62f);
        public const float HoldYaw = 205f, HoldScale = 1f;

        /// <summary>The gauge face (model space: centre, radius; the face looks along +z), as measured on the model.</summary>
        public static readonly Vector3 FaceCentre = new(0f, 0.5755f, 0.0728f);
        public const float FaceRadius = 0.0212f;

        /// <summary>How far the lever turns when squeezed fully (degrees) and how far the pin slides before it is free (m).</summary>
        public const float LeverTravel = 9f, PinTravel = 0.045f;

        public Transform Model, Nozzle, Lever, Pin, PinOutMark, Seal, HandR, HoseOut, HoseOutDir, HoseIn, HoseInDir;
        public bool FromGlb;

        Quaternion _leverRest, _handRest;
        Vector3 _leverPivot, _leverAxis, _handPos, _pinRest, _pinDir;
        Transform _needle;
        bool _pinGone, _sealGone;
        Vector3 _pinVel, _pinSpin, _sealVel;
        float _pinFall = -1, _sealFall = -1;

        static Transform Find(Transform root, string name)
        {
            if (!root) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = Find(root.GetChild(i), name);
                if (f) return f;
            }
            return null;
        }

        static Transform Mark(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        /// <summary>
        /// Builds the kit: modelRoot is the camera-following holder of the extinguisher (its yaw is added here), nozzleRoot
        /// the camera-following holder of the nozzle (its +z is where the powder goes).
        /// </summary>
        public static HeldKit Build(Transform modelRoot, Transform nozzleRoot)
        {
            var k = new HeldKit();
            var yaw = new GameObject("Yaw").transform;
            yaw.SetParent(modelRoot, false);
            yaw.localRotation = Quaternion.Euler(0, HoldYaw, 0);
            k.Model = yaw;
            k.Nozzle = nozzleRoot;

            var glb = Resources.Load<GameObject>(GlbPath);
            GameObject inst = glb ? Object.Instantiate(glb, yaw, false) : null;
            var model = inst ? Find(inst.transform, "Model") : null;
            var kit = inst ? Find(inst.transform, "NozzleKit") : null;
            if (model && kit)
            {
                k.FromGlb = true;
                inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
                kit.SetParent(nozzleRoot, false);
                kit.localPosition = Vector3.zero; kit.localRotation = Quaternion.identity; kit.localScale = Vector3.one;
                k.Lever = Find(model, "Lever");
                k.Pin = Find(model, "Pin");
                k.PinOutMark = Find(model, "PinOut");
                k.Seal = Find(model, "Seal");
                k.HandR = Find(model, "HandR");
                k.HoseOut = Find(model, "HoseOut");
                k.HoseOutDir = Find(model, "HoseOutDir");
                k.HoseIn = Find(kit, "HoseIn");
                k.HoseInDir = Find(kit, "HoseInDir");
                var tip = k.Lever ? Find(k.Lever, "LeverTip") : null;
                if (k.Lever && tip && k.Lever.parent)
                {
                    var p = k.Lever.parent;
                    k._leverRest = k.Lever.localRotation;
                    k._leverPivot = k.Lever.localPosition;
                    var v = p.InverseTransformPoint(tip.position) - k._leverPivot;
                    // turning about cross(lever, down) brings its tip down towards the carry handle
                    k._leverAxis = Vector3.Cross(v, Vector3.down).normalized;
                }
                if (k.HandR) { k._handRest = k.HandR.localRotation; k._handPos = k.HandR.localPosition; }
            }
            else
            {
                if (inst) Object.Destroy(inst);
                BuildFallback(k, yaw, nozzleRoot);
            }
            if (k.Pin)
            {
                k._pinRest = k.Pin.localPosition;
                k._pinDir = k.PinOutMark && k.PinOutMark.parent == k.Pin.parent ? (k.PinOutMark.localPosition - k._pinRest).normalized : Vector3.forward;
            }
            // the in-hand view has no business with physics: no colliders (the aim ray and the powder ignore it), no shadows
            foreach (var c in modelRoot.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var c in nozzleRoot.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var r in modelRoot.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var r in nozzleRoot.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            k.BuildGauge(yaw);
            return k;
        }

        static void BuildFallback(HeldKit k, Transform yaw, Transform nozzleRoot)
        {
            var prefab = Resources.Load<GameObject>(FallbackPath);
            if (prefab) Object.Instantiate(prefab, yaw, false);
            else
            {
                var body = Part(PrimitiveType.Cylinder, "Body", yaw, new Vector3(0, 0.28f, 0), Vector3.zero, new Vector3(0.24f, 0.28f, 0.24f));
                SafeMaterials.Apply(body, SafeMaterials.Lit("ExtRed", new Color(0.75f, 0.08f, 0.06f), 0.45f));
            }
            // the same marks the .glb carries (its Blender empties, as glTFast reads them)
            k.HoseOut = Mark(yaw, "HoseOut", new Vector3(0.071f, 0.5765f, 0.03f));
            k.HoseOutDir = Mark(yaw, "HoseOutDir", new Vector3(0.111f, 0.5765f, 0.03f));
            k.Pin = Mark(yaw, "Pin", new Vector3(0.002f, 0.6115f, 0.046f));
            k.PinOutMark = Mark(yaw, "PinOut", new Vector3(0.002f, 0.6115f, 0.096f));
            var ring = Part(PrimitiveType.Cylinder, "PinRing", k.Pin, new Vector3(0, 0, 0.0175f), Vector3.zero, new Vector3(0.03f, 0.0015f, 0.03f));
            SafeMaterials.Apply(ring, SafeMaterials.Lit("PinSteel", new Color(0.72f, 0.72f, 0.7f), 0.7f, 1f));
            var horn = Part(PrimitiveType.Cylinder, "Horn", nozzleRoot, new Vector3(0, 0, -0.05f), new Vector3(90, 0, 0), new Vector3(0.026f, 0.05f, 0.026f));
            SafeMaterials.Apply(horn, SafeMaterials.Lit("Horn", new Color(0.03f, 0.03f, 0.035f), 0.45f));
            k.HoseIn = Mark(nozzleRoot, "HoseIn", new Vector3(0, 0, -0.1f));
            k.HoseInDir = Mark(nozzleRoot, "HoseInDir", new Vector3(0, 0, -0.14f));
        }

        static Renderer Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            return go.GetComponent<Renderer>();
        }

        // ---------------------------------------------------------------- the gauge

        static Texture2D _dial;
        static Mesh _disc;

        /// <summary>
        /// Our own dial (the model's 1k texture is unreadable this close): a white face, the 낮음 / 정상 / 높음 bands in the
        /// gauge check's legend colours over the 240° scale, ticks, as seen from the front (+z).
        /// </summary>
        static Texture2D Dial
        {
            get
            {
                if (_dial) return _dial;
                const int n = 256;
                var px = new Color32[n * n];
                Color32 face = new(238, 236, 228, 255), ink = new(24, 24, 26, 255), rim = new(70, 72, 76, 255);
                Color32 low = new(242, 179, 61, 255), ok = new(76, 195, 138, 255), high = new(230, 72, 73, 255);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float vx = (x + 0.5f) / n * 2 - 1, vy = (y + 0.5f) / n * 2 - 1, r = Mathf.Sqrt(vx * vx + vy * vy);
                        Color32 c = face;
                        // φ: clockwise from up as seen; the scale runs from -120° (left stop) to +120° (right stop)
                        float phi = Mathf.Atan2(vx, vy) * Mathf.Rad2Deg;
                        float v = (phi + 120f) / 240f;
                        if (r > 0.9f) c = rim;
                        else if (r > 0.58f && r < 0.76f && v >= 0 && v <= 1)
                            c = v < (float)AiOn.Game.ExtinguisherCheck.GreenFrom ? low : v <= (float)AiOn.Game.ExtinguisherCheck.GreenTo ? ok : high;
                        else if (r > 0.76f && r < 0.86f && v >= 0 && v <= 1)
                        {
                            float tick = v * 10f, d = Mathf.Abs(tick - Mathf.Round(tick));
                            if (d < 0.045f) c = ink;
                        }
                        px[y * n + x] = c;
                    }
                _dial = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "HeldDial", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
                _dial.SetPixels32(px);
                _dial.Apply(true, true);
                return _dial;
            }
        }

        /// <summary>A flat disc of radius 1 in the XY plane facing +z, UVs as seen from +z (its +x is the viewer's left).</summary>
        static Mesh Disc
        {
            get
            {
                if (_disc) return _disc;
                const int seg = 40;
                var v = new Vector3[seg + 1];
                var uv = new Vector2[seg + 1];
                var nrm = new Vector3[seg + 1];
                var tri = new int[seg * 3];
                v[0] = Vector3.zero; uv[0] = new Vector2(0.5f, 0.5f);
                for (int i = 0; i < seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    v[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    uv[i + 1] = new Vector2(0.5f - 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a));
                    tri[i * 3] = 0; tri[i * 3 + 1] = 1 + (i + 1) % seg; tri[i * 3 + 2] = 1 + i;
                }
                for (int i = 0; i <= seg; i++) nrm[i] = Vector3.forward;
                _disc = new Mesh { name = "HeldDialDisc", vertices = v, uv = uv, normals = nrm, triangles = tri };
                _disc.RecalculateBounds();
                return _disc;
            }
        }

        void BuildGauge(Transform yaw)
        {
            var faceMat = SafeMaterials.Lit("HeldDial", Color.white, 0.25f);
            if (faceMat)
            {
                if (faceMat.HasProperty("_BaseMap")) faceMat.SetTexture("_BaseMap", Dial);
                if (faceMat.HasProperty("_MainTex")) faceMat.SetTexture("_MainTex", Dial);
                if (faceMat.HasProperty("_Cull")) faceMat.SetFloat("_Cull", 0f); // either winding draws
            }
            var face = new GameObject("DialFace");
            face.transform.SetParent(yaw, false);
            face.transform.localPosition = FaceCentre + new Vector3(0, 0, 0.0009f);
            face.transform.localScale = Vector3.one * (FaceRadius * 0.97f);
            face.AddComponent<MeshFilter>().sharedMesh = Disc;
            SafeMaterials.Apply(face.AddComponent<MeshRenderer>(), faceMat);

            var pivot = new GameObject("Needle").transform;
            pivot.SetParent(yaw, false);
            pivot.localPosition = FaceCentre + new Vector3(0, 0, 0.0021f);
            _needle = pivot;
            var black = SafeMaterials.Lit("HeldNeedle", new Color(0.03f, 0.03f, 0.035f), 0.5f, 0.2f);
            SafeMaterials.Apply(Part(PrimitiveType.Cube, "Pointer", pivot, new Vector3(0, FaceRadius * 0.4f, 0), Vector3.zero, new Vector3(0.0012f, FaceRadius * 1.0f, 0.0006f)), black);
            SafeMaterials.Apply(Part(PrimitiveType.Cylinder, "Hub", pivot, Vector3.zero, new Vector3(90, 0, 0), new Vector3(0.0052f, 0.0007f, 0.0052f)), black);
        }

        /// <summary>The needle at v (0 the left stop, 1 the right stop over 240°), as GaugeStudio and ExtGaugeScreen turn it.</summary>
        public void SetNeedle(float v)
        {
            if (_needle) _needle.localRotation = Quaternion.Euler(0, 0, -(120f - 240f * Mathf.Clamp(v, -0.03f, 1.03f)));
        }

        // ---------------------------------------------------------------- the hands

        /// <summary>The lever pressed by k (0 free, 1 fully squeezed); the right hand goes down with it by half.</summary>
        public void SetSqueeze(float k)
        {
            if (!Lever || _leverAxis == Vector3.zero) return;
            var q = Quaternion.AngleAxis(LeverTravel * Mathf.Clamp01(k), _leverAxis);
            Lever.localRotation = q * _leverRest;
            if (HandR)
            {
                var h = Quaternion.AngleAxis(LeverTravel * 0.5f * Mathf.Clamp01(k), _leverAxis);
                HandR.localPosition = _leverPivot + h * (_handPos - _leverPivot);
                HandR.localRotation = h * _handRest;
            }
        }

        /// <summary>The pin drawn out by progress (0..1) while it is still in; the seal snaps a third of the way.</summary>
        public void SetPin(float progress, bool reduceMotion)
        {
            if (Pin && !_pinGone) Pin.localPosition = _pinRest + _pinDir * (PinTravel * Mathf.Clamp01(progress));
            if (Seal && !_sealGone && progress > 0.35f)
            {
                _sealGone = true;
                if (reduceMotion) Seal.gameObject.SetActive(false);
                else { _sealVel = Seal.parent.TransformDirection(_pinDir) * 0.25f + Vector3.down * 0.2f; Seal.SetParent(null, true); _sealFall = 0; }
            }
        }

        /// <summary>The pin comes free: it drops out of the hand (or just goes, under reduce motion). True the first time.</summary>
        public bool ReleasePin(bool reduceMotion)
        {
            if (_pinGone || !Pin) return false;
            _pinGone = true;
            if (Seal && !_sealGone) SetPin(1f, reduceMotion);
            if (reduceMotion) { Pin.gameObject.SetActive(false); return true; }
            var parent = Pin.parent;
            _pinVel = (parent ? parent.TransformDirection(_pinDir) : Vector3.forward) * 0.6f + Vector3.up * 0.4f;
            _pinSpin = new Vector3(Random.Range(-540f, 540f), Random.Range(-360f, 360f), Random.Range(-720f, 720f));
            Pin.SetParent(null, true);
            _pinFall = 0;
            return true;
        }

        /// <summary>The falling pin and seal (world space, a second and a bit, then gone).</summary>
        public void Tick(float dt)
        {
            if (_pinFall >= 0 && Pin)
            {
                _pinFall += dt;
                _pinVel += Physics.gravity * dt;
                Pin.position += _pinVel * dt;
                Pin.rotation = Quaternion.Euler(_pinSpin * dt) * Pin.rotation;
                if (_pinFall > 1.3f) { Object.Destroy(Pin.gameObject); Pin = null; _pinFall = -1; }
            }
            if (_sealFall >= 0 && Seal)
            {
                _sealFall += dt;
                _sealVel += Physics.gravity * dt * 0.6f;
                Seal.position += _sealVel * dt;
                if (_sealFall > 1.2f) { Object.Destroy(Seal.gameObject); Seal = null; _sealFall = -1; }
            }
        }

        /// <summary>Whatever left the hands (the pin, the seal) and lives outside the kit's hierarchy.</summary>
        public void Dispose()
        {
            if (Pin && _pinGone) Object.Destroy(Pin.gameObject);
            if (Seal && _sealGone) Object.Destroy(Seal.gameObject);
        }
    }
}

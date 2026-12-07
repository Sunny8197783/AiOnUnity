// The 1장 소화기 점검 screen's picture (competition upgrade, minigame art): the corridor extinguisher itself (the CC0 Poly
// Haven korean_fire_extinguisher_01, Resources/Props/KoreanExtinguisher, the one the 3D extinguisher scene holds) seen up
// close at its pressure gauge, framed tight so the dial fills the picture and the model's valve and lever (whose 1k
// texture will not stand more zoom) stay at the edges: a sharp face of our own over the model's (the yellow / green / red
// bands from ExtinguisherCheck in the legend's own colours, mostly self-lit so the light does not wash them out, ticks),
// a real needle at the reading, a hub and a glass cover that catches the corridor light. Closer still in low vision.
// Against the corridor wall by the hydrant cabinet.
//
// Competition polish (minigames-a): the gauge is dressed as a real one: a crimped chrome bezel, a domed glass with the
// corridor window's streak on it (it slides against the camera's movement like a reflection does), a tapered needle
// with its counterweight and a domed hub cap. The camera comes in from arm's length to the dial as the screen opens
// (the focus pulling with it), then holds with a slight handheld drift; a click on the dial leans closer and knocks the
// glass: the needle (a damped spring, Polish/NeedleSpring) jumps and settles back on the same reading. Reduce motion: a
// cut straight to the dial, no drift; a knock still settles but is not animated (the needle stays on its reading).
using AiOn.UI.Studio.Polish;
using UnityEngine;

namespace AiOn.UI.Studio
{
    public sealed class GaugeStudio : MonoBehaviour
    {
        /// <summary>The model's gauge: its face centre and radius (m, model space; measured by ray against the mesh).</summary>
        static readonly Vector3 FaceCentre = new(0f, 0.5755f, 0.0728f);
        const float FaceRadius = 0.0212f;

        MiniStudio _s;
        Transform _needle, _streak;
        StudioCam _cam;
        NeedleSpring _spring;
        bool _reduce, _lowVision, _close;
        Vector3 _streakBase;

        public MiniStudio Studio => _s;

        /// <summary>The camera's field of view: the dial about three quarters of the picture's height (low vision: nearly all of it).</summary>
        public const float Fov = 17f, FovLowVision = 15.5f;

        /// <summary>The legend's colours (ExtGaugeScreen: 낮음 #F2B33D, 정상 #4CC38A, 높음 #E64849), so the dial and its key match.</summary>
        public static readonly Color Low = new Color32(242, 179, 61, 255), Normal = new Color32(76, 195, 138, 255), High = new Color32(230, 72, 73, 255);

        /// <summary>The set with the needle at <paramref name="needle"/> (0..1 over the dial); null without the model.</summary>
        public static GaugeStudio Create(Component owner, Vector2Int pixels, double needle, bool lowVision = false, bool reduceMotion = false)
        {
            var prefab = Resources.Load<GameObject>("Props/KoreanExtinguisher");
            if (!prefab) return null;
            var s = MiniStudio.Create("Gauge", owner, pixels, new Color(0.05f, 0.055f, 0.06f));
            var me = s.gameObject.AddComponent<GaugeStudio>();
            me._s = s;
            me._reduce = reduceMotion;
            me._lowVision = lowVision;
            me._spring = new NeedleSpring((float)System.Math.Max(0, System.Math.Min(1, needle)));
            me._cam = StudioCam.On(s, reduceMotion);
            me._cam.SwayMetres = 0.0007f; me._cam.SwayDegrees = 0.06f; me._cam.SwayRate = 0.25f;
            me.Build(prefab, lowVision);
            me.Set(needle);
            return me;
        }

        void Build(GameObject prefab, bool lowVision)
        {
            // the corridor: the wall behind, the floor, the hydrant cabinet's red edge to one side
            var plaster = _s.Lit(new Color(0.6f, 0.61f, 0.6f), 0.2f, 0, StudioTextures.Plaster, new Vector2(3, 3), StudioTextures.PlasterNormal, 0.25f);
            _s.Part(PrimitiveType.Cube, "Wall", null, new Vector3(0, 1.2f, -0.28f), Vector3.zero, new Vector3(3f, 2.6f, 0.05f), plaster);
            var floor = _s.Lit(new Color(0.55f, 0.55f, 0.55f), 0.45f, 0, StudioTextures.Tile, new Vector2(3, 3), StudioTextures.TileNormal, 0.6f);
            _s.Part(PrimitiveType.Cube, "Floor", null, new Vector3(0, -0.05f, 0.6f), Vector3.zero, new Vector3(3f, 0.1f, 2f), floor);
            var cabinet = _s.Lit(new Color(0.62f, 0.07f, 0.06f), 0.55f, 0.3f);
            _s.Part(PrimitiveType.Cube, "HydrantCabinet", null, new Vector3(-0.62f, 1.0f, -0.2f), Vector3.zero, new Vector3(0.75f, 1.5f, 0.14f), cabinet);
            var ext = Instantiate(prefab, _s.Set, false);
            ext.name = "Extinguisher";
            ext.transform.localPosition = new Vector3(0, 0, 0);
            _s.Take(ext);

            // our dial face over the model's (sharp at any size), the needle, the hub, the glass
            // self-lit and drawn without tonemapping (Untoned below): the printed colours come out as printed, the
            // legend's own, instead of washed pale by the light and the tonemap
            var faceMat = MiniStudio.Cutout(_s.Lit(Color.black, 0f, 0, DialTexture));
            faceMat.EnableKeyword("_EMISSION");
            faceMat.SetTexture("_EmissionMap", DialTexture);
            faceMat.SetColor("_EmissionColor", Color.white);
            faceMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            var face = _s.Part(PrimitiveType.Quad, "DialFace", null, FaceCentre + new Vector3(0, 0, 0.0009f), new Vector3(0, 180, 0), Vector3.one * (FaceRadius * 2f), faceMat, false);
            face.GetComponent<MeshRenderer>().receiveShadows = true;
            var pivot = _s.Empty("Needle", null, FaceCentre + new Vector3(0, 0, 0.0022f), Vector3.zero);
            _needle = pivot.transform;
            var black = _s.Lit(new Color(0.03f, 0.03f, 0.035f), 0.55f, 0.2f);
            // a tapered needle (a fine point, a broad root) with a round counterweight behind the pivot
            Mesh("Pointer", _needle, Vector3.zero, Quaternion.identity, NeedleMesh(FaceRadius), black, false);
            var chrome = _s.Lit(new Color(0.86f, 0.87f, 0.88f), 0.88f, 1f);
            var hubDark = _s.Lit(new Color(0.1f, 0.1f, 0.11f), 0.75f, 0.8f);
            var up = Quaternion.Euler(90, 0, 0); // a lathe's +y onto the face's normal (+z, toward the camera)
            Mesh("Hub", null, FaceCentre + new Vector3(0, 0, 0.0026f), up, MeshKit.Lathe(HubProfile(), 32), hubDark, false);
            // the crimped chrome bezel round the face
            Mesh("Bezel", null, FaceCentre + new Vector3(0, 0, -0.0004f), up, MeshKit.Lathe(BezelProfile(FaceRadius), 72), chrome, true);
            // the domed glass: clear with a hard specular, and the window's streak on it
            var glass = _s.Clear(new Color(0.85f, 0.9f, 0.95f, 0.06f), 0.97f);
            glass.SetFloat("_EnvironmentReflections", 0); glass.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); // a highlight, not a milky sheet
            Mesh("Glass", null, FaceCentre + new Vector3(0, 0, 0.0004f), up, MeshKit.Lathe(GlassProfile(FaceRadius), 64), glass, false);
            var streakMat = _s.Clear(new Color(1f, 1f, 1f, 1f), 0.9f, Pictograms.GlassStreak);
            var streak = _s.Part(PrimitiveType.Quad, "Streak", null, FaceCentre + new Vector3(0.003f, 0.004f, 0.0052f), new Vector3(0, 180, 0), new Vector3(FaceRadius * 1.5f, FaceRadius * 1.5f, 1f), streakMat, false);
            _streak = streak.transform;
            _streakBase = _streak.localPosition;

            // light: the corridor's ceiling light ahead and above, a soft fill from the open end, a glint on the glass
            _s.Spot("Ceiling", new Vector3(0.25f, 1.9f, 0.9f), FaceCentre, new Color(0.96f, 0.98f, 1f), 2.8f, 4f, 40f, true);
            _s.Spot("Fill", new Vector3(-0.7f, 0.8f, 0.8f), FaceCentre, new Color(0.9f, 0.88f, 0.84f), 0.7f, 4f, 50f, false);
            _s.Point("Glint", FaceCentre + new Vector3(0.05f, 0.06f, 0.12f), new Color(1f, 1f, 1f), 0.05f, 0.25f);
            // from the side, so the black lever and the valve keep their shape instead of a flat silhouette
            _s.Spot("Side", FaceCentre + new Vector3(0.35f, 0.25f, 0.12f), FaceCentre + new Vector3(0, 0.07f, 0), new Color(1f, 0.97f, 0.92f), 1.6f, 3f, 35f, false);

            // a close look at the gauge: the dial fills most of the picture, the valve at the edges; the camera comes in
            // to it from arm's length as the screen opens (a cut with reduce motion)
            _s.Untoned();
            var eye = FaceCentre + Eye;
            var at = FaceCentre + new Vector3(0.0f, -0.001f, 0f);
            float fov = lowVision ? FovLowVision : Fov;
            _cam.Cut(FaceCentre + ArmsLength, at + new Vector3(0, -0.03f, 0), 26f);
            _cam.Go(eye, at, fov, 1.7f);
            // a macro lens: the dial sharp, the valve and lever behind it soft (their 1k texture never shows its pixels)
            StudioLens.Focus(_s, Vector3.Distance(eye, FaceCentre), 4f, 70f);
        }

        /// <summary>The dial view (from the face centre) and where the camera starts as the screen opens.</summary>
        public static readonly Vector3 Eye = new(0.045f, 0.03f, 0.2f), ArmsLength = new(0.16f, 0.05f, 0.62f);

        /// <summary>Points the needle at <paramref name="v"/> (0 the left stop, 1 the right stop, over 240°).</summary>
        public void Set(double v)
        {
            _spring.Target = Mathf.Clamp01((float)v);
            _spring.Rest();
            Point(_spring.Value);
        }

        /// <summary>The needle's turn for a reading (degrees about +z as seen from the camera; as ExtGaugeScreen.NeedleAngle).</summary>
        public static float Angle(float v) => -(120f - 240f * Mathf.Clamp01(v));

        void Point(float v)
        {
            _needle.localRotation = Quaternion.Euler(0, 0, -(120f - 240f * v)); // seen from +z (the camera), a turn about +z reads clockwise
            _s.Invalidate();
        }

        /// <summary>
        /// A knock on the glass (a click on the dial): the needle jumps and settles back on its reading, and the view
        /// leans a little closer (again: back out). Returns whether it leaned in.
        /// </summary>
        public bool Tap()
        {
            _close = !_close;
            var at = FaceCentre + new Vector3(0.0f, -0.001f, 0f);
            float fov = _lowVision ? FovLowVision : Fov;
            var eye = FaceCentre + (_close ? Eye * 0.72f : Eye);
            _cam.Go(eye, at, _close ? fov * 0.92f : fov, 0.6f);
            StudioLens.FocusOn(_s, Vector3.Distance(eye, FaceCentre));
            _cam.Kick(Vector3.back, 0.0012f);
            if (!_reduce) _spring.Tap((Random.value < 0.5f ? -1f : 1f) * 0.55f);
            return _close;
        }

        void LateUpdate()
        {
            if (_spring == null || !_needle) return;
            if (!_spring.Settled)
            {
                _spring.Advance(Time.unscaledDeltaTime);
                if (_spring.Settled || _reduce) _spring.Rest();
                Point(Mathf.Clamp(_spring.Value, -0.03f, 1.03f)); // the stop pins hold it a hair past either end
            }
            // the window's streak slides against the camera's drift, as a reflection on the dome does
            if (_streak && _s.Cam)
            {
                var off = _s.Set.InverseTransformPoint(_s.Cam.transform.position) - (FaceCentre + Eye);
                // held on the glass: during the 1.7 s dolly in from arm's length the raw offset slid it off the dial
                var shift = Vector2.ClampMagnitude(new Vector2(off.x, off.y) * 0.35f, FaceRadius * 0.4f);
                _streak.localPosition = _streakBase - new Vector3(shift.x, shift.y, 0);
            }
        }

        GameObject Mesh(string name, Transform parent, Vector3 pos, Quaternion rot, Mesh mesh, Material mat, bool shadows)
        {
            var g = _s.Empty(name, parent, pos, Vector3.zero);
            g.transform.localRotation = rot;
            g.AddComponent<MeshFilter>().sharedMesh = _s.Own(mesh);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            _s.Take(g, shadows);
            return g;
        }

        /// <summary>The bezel's section (radius, height over the face): a low outer wall, a rolled top, the lip over the glass's edge.</summary>
        public static Vector2[] BezelProfile(float r)
        {
            float ro = r * 1.17f, ri = r * 1.0f;
            return new[]
            {
                new Vector2(ro, 0f), new Vector2(ro, 0.0022f), new Vector2(ro - 0.0005f, 0.0036f), new Vector2(ro - 0.0016f, 0.0044f),
                new Vector2(ri + 0.0012f, 0.0046f), new Vector2(ri + 0.0002f, 0.0040f), new Vector2(ri, 0.0030f), new Vector2(ri, 0.0006f),
            };
        }

        /// <summary>The glass's section: from its edge under the bezel's lip, domed up to the centre.</summary>
        public static Vector2[] GlassProfile(float r)
        {
            const int n = 10;
            var o = new Vector2[n + 1];
            float rim = r * 1.02f, h0 = 0.0032f, dome = 0.0024f;
            for (int i = 0; i <= n; i++)
            {
                float k = i / (float)n, rr = rim * (1f - k);
                o[i] = new Vector2(rr, h0 + dome * (1f - (rr / rim) * (rr / rim)));
            }
            return o;
        }

        /// <summary>The hub cap's section: a small dome over the needle's root.</summary>
        static Vector2[] HubProfile()
        {
            var o = new Vector2[8];
            o[0] = new Vector2(0.0029f, 0f);
            for (int i = 1; i < 8; i++)
            {
                float a = Mathf.PI * 0.5f * i / 7f;
                o[i] = new Vector2(0.0029f * Mathf.Cos(a), 0.0004f + 0.0011f * Mathf.Sin(a));
            }
            return o;
        }

        /// <summary>The needle (in the dial's plane, pointing +y from the pivot): a long taper to a fine point and a round counterweight.</summary>
        public static Mesh NeedleMesh(float r)
        {
            var outline = new System.Collections.Generic.List<Vector2>
            {
                new(0f, r * 0.93f), new(-0.00045f, r * 0.6f), new(-0.0009f, 0f),
            };
            const int arc = 10;
            float cw = 0.0018f, cy = -r * 0.2f;
            for (int i = 0; i <= arc; i++) // the counterweight's round end, from its left round to its right
            {
                float a = Mathf.PI * (1f + i / (float)arc);
                outline.Add(new Vector2(Mathf.Cos(a) * cw, cy + Mathf.Sin(a) * cw));
            }
            outline.Add(new Vector2(0.0009f, 0f));
            outline.Add(new Vector2(0.00045f, r * 0.6f));
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            const float th = 0.00025f;
            // front (+z, toward the camera) and back faces, fanned from the pivot
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? th : -th;
                int c = verts.Count;
                verts.Add(new Vector3(0, 0, z)); norms.Add(side == 0 ? Vector3.forward : Vector3.back);
                foreach (var o in outline) { verts.Add(new Vector3(o.x, o.y, z)); norms.Add(side == 0 ? Vector3.forward : Vector3.back); }
                for (int i = 0; i < outline.Count; i++)
                {
                    int a = c + 1 + i, b = c + 1 + (i + 1) % outline.Count;
                    // the outline runs clockwise seen from +z: (c, a, b) faces +z; the back the other way
                    if (side == 0) { tris.Add(c); tris.Add(a); tris.Add(b); }
                    else { tris.Add(c); tris.Add(b); tris.Add(a); }
                }
            }
            var m = new Mesh { name = "Needle" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }

        static Texture2D _dial;

        /// <summary>The dial face, 512 px: cream paper, the three bands (ExtinguisherCheck), black ticks, a fine print ring.</summary>
        public static Texture2D DialTexture
        {
            get
            {
                if (_dial) return _dial;
                const int n = 512;
                var t = StudioShared.Keep(new Texture2D(n, n, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }, "GaugeDial");
                var px = new Color32[n * n];
                var paper = new Color(0.94f, 0.93f, 0.88f);
                var yellow = Low;
                var green = Normal;
                var red = High;
                var ink = new Color(0.08f, 0.08f, 0.09f);
                var rim = new Color(0.55f, 0.56f, 0.57f);
                float px1 = 2f / n; // one pixel in radius units (for anti-aliased edges)
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // 0 up, + to the right
                        float v = (ang + 120f) / 240f;
                        var c = paper * (0.97f + 0.03f * (1 - r)); // a faint vignette on the paper
                        // the bands
                        if (r > 0.6f && r < 0.84f && v >= 0 && v <= 1)
                        {
                            var band = v < AiOn.Game.ExtinguisherCheck.GreenFrom ? yellow : v <= AiOn.Game.ExtinguisherCheck.GreenTo ? green : red;
                            float e = Mathf.Min(Mathf.Clamp01((r - 0.6f) / px1), Mathf.Clamp01((0.84f - r) / px1));
                            c = Color.Lerp(c, band, e);
                        }
                        // ticks: 21 over the arc, every fifth longer
                        if (v >= -0.01f && v <= 1.01f)
                        {
                            float step = v * 20f, k = Mathf.Round(step);
                            float off = Mathf.Abs(step - k) * (240f / 20f) * Mathf.Deg2Rad * r; // distance along the arc
                            bool major = ((int)k % 5) == 0;
                            float inner = major ? 0.84f : 0.86f, w = major ? 0.018f : 0.01f;
                            if (r > inner && r < 0.94f && k >= 0 && k <= 20)
                                c = Color.Lerp(c, ink, Mathf.Clamp01((w - off) / px1));
                        }
                        // a fine print ring inside the bands
                        float ring = Mathf.Abs(r - 0.52f);
                        c = Color.Lerp(c, ink * 1.5f, 0.6f * Mathf.Clamp01((0.006f - ring) / px1));
                        // the metal rim at the edge, transparent outside
                        if (r > 0.96f) c = Color.Lerp(c, rim, Mathf.Clamp01((r - 0.96f) / px1));
                        float a = Mathf.Clamp01((1f - r) / px1);
                        c.a = a;
                        px[y * n + x] = c;
                    }
                t.SetPixels32(px);
                t.Apply(true, true);
                return _dial = t;
            }
        }
    }
}

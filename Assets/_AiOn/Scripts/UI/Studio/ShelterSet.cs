// The CPR picture's surroundings (final update: "CPR할때 ... 검은 배경이 아니라 실제 바닥이나 다른 환경처럼"): the underground
// shelter of 2장 on the evening of the alert, a parking level, as the level itself looks (Art/Levels/shelter.glb: the
// green epoxy floor, walls painted dark green to 0.9 m under a yellow stripe, square concrete columns, green signs).
// Around the grandfather's straw mat: the next families' mats (a plastic picnic mat, a foil mat) with a blanket, a
// pillow, a daypack, bottles and slippers; floor tape between the rows and the aisle's painted line; the wall with its
// low green exit guide light, a column with its painted band, rubber corner guards, a stencilled bay number and an
// extinguisher; a portable 대피소 board; three people from the crowd sitting or crouching at the edges, watching, held
// still and left soft by the lens. Light: the ceiling's fluorescent pool over the back rows (the key over him stays
// CprStudio's), the guide light's green spill, and the set's own ambient raised so nothing reads black.
//
// Every place is relative to the hands' spot on his chest (x) and to his spine's line (z = 0; -z is the rescuer's side,
// +z the camera's). No framing CprScreen uses looks above about 0.9 m at the back of the set, so there is no ceiling to
// build: its lights show as the pools on the floor. The footprints (Footprints) keep clear of the patient, the
// rescuer's knees and shins, the AED and its leads, and of every camera's line to them (EditMode tests check it).
using System.Collections.Generic;
using AiOn.People;
using AiOn.UI.Studio.Polish;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiOn.UI.Studio
{
    public sealed class ShelterSet
    {
        // ---------------------------------------------------------------- the layout (x from the hands' spot, y and z the set's)

        /// <summary>The set's own ambient (all round, and more from above): the floor and the near surroundings read, never black.</summary>
        public static readonly Color AmbientAll = new(0.15f, 0.158f, 0.162f), AmbientAbove = new(0.075f, 0.08f, 0.085f);
        /// <summary>The clear colour behind everything (only ever seen through a gap): the shelter's dark, not black.</summary>
        public static readonly Color Background = new(0.07f, 0.08f, 0.078f);

        /// <summary>The back wall's face (z).</summary>
        public const float WallZ = -3.6f;
        /// <summary>The column against the wall (centre; x from the hands' spot) and its section.</summary>
        public static readonly Vector3 ColumnAt = new(-2.9f, 0f, -3.23f);
        public const float ColumnSide = 0.74f;
        /// <summary>The next family's picnic mat and the foil mat beyond it (centres and sizes along x, z).</summary>
        public static readonly Vector3 PicnicAt = new(0.35f, 0f, -1.9f), FoilAt = new(-2.0f, 0f, -2.05f);
        public static readonly Vector2 PicnicSize = new(2.0f, 1.25f), FoilSize = new(1.8f, 1.2f);
        /// <summary>The big bottle of water on the picnic mat (the tallest thing on it, the daypack lower) and its footprint's height.</summary>
        public const float WaterBigH = 0.3f, PicnicThingsH = WaterBigH + 0.02f;
        /// <summary>The floor tape between our row and the next (z) and the aisle's painted line (z).</summary>
        public const float TapeZ = -1.17f, AisleZ = -2.78f;
        /// <summary>The low exit guide light on the wall (centre).</summary>
        public static readonly Vector3 GuideAt = new(-1.7f, 0.5f, WallZ + 0.03f);
        /// <summary>The portable 대피소 board in the aisle (its feet).</summary>
        public static readonly Vector3 BoardAt = new(0.55f, 0f, -3.1f);
        /// <summary>The fluorescent over the back rows (the light's place; it points straight down).</summary>
        public static readonly Vector3 CeilingAt = new(-1.3f, 2.8f, -2.2f);
        /// <summary>Its reach (m): the back rows (2.8-3.2 m from it) keep the pool; the mat and his chest (about 3.6 m)
        /// fall in the falloff, so it does not fill the key light's shadow under the rescuer's arms.</summary>
        public const float CeilingRange = 4.2f;

        /// <summary>One onlooker: a crowd preset, where (feet), the clip state held and its arms, how far into the clip.</summary>
        public readonly struct Onlooker
        {
            public readonly string Preset, State, Arms;
            public readonly Vector3 At;
            public readonly float Phase;
            public Onlooker(string preset, Vector3 at, string state, string arms, float phase) { Preset = preset; At = at; State = state; Arms = arms; Phase = phase; }
        }

        /// <summary>
        /// The people watching: two sitting on the foil mat (hands on the knees, leaning back on the hands) and one who
        /// came over and crouches in the aisle to the right, past the next family's mat (out of the line through the
        /// rescuer's face in the pressing framing, so the two heads never merge; seen at the edge of the wide one). Wave-2 crowd faces, never the neighbour (crowd5) or the
        /// volunteer (crowd1), who take over the presses.
        /// </summary>
        public static readonly Onlooker[] Onlookers =
        {
            new("crowd12", new Vector3(-1.35f, 0.006f, -1.85f), "sit", PersonClips.ArmsSitKnees, 0.2f),
            new("crowd13", new Vector3(-2.45f, 0.006f, -2.35f), "sit", PersonClips.ArmsSitBack, 0.6f),
            new("crowd16", new Vector3(1.6f, 0f, -2.85f), "crouch", PersonClips.ArmsNone, 0.3f),
        };

        /// <summary>
        /// Where the set's pieces stand (set space for a hands' spot at <paramref name="chest"/>): every group's box, for
        /// the tests that keep them out of the action and the cameras' lines. Build places them from the same values.
        /// </summary>
        public static IEnumerable<(string name, Bounds box)> Footprints(Vector3 chest)
        {
            float cx = chest.x;
            Bounds B(float x, float y, float z, float sx, float sy, float sz) => new(new Vector3(cx + x, y, z), new Vector3(sx, sy, sz));
            yield return ("Wall", B(-1f, 1.5f, WallZ - 0.05f, 14f, 3f, 0.12f));
            yield return ("Column", B(ColumnAt.x, 1.5f, ColumnAt.z, ColumnSide + 0.06f, 3f, ColumnSide + 0.06f));
            yield return ("Extinguisher", B(ColumnAt.x + 0.52f, 0.3f, ColumnAt.z + 0.3f, 0.22f, 0.6f, 0.22f));
            yield return ("Guide", B(GuideAt.x, GuideAt.y, GuideAt.z, 0.4f, 0.16f, 0.06f));
            yield return ("Board", B(BoardAt.x, 0.55f, BoardAt.z, 0.62f, 1.1f, 0.5f));
            yield return ("PicnicMat", B(PicnicAt.x, PicnicThingsH * 0.5f, PicnicAt.z, PicnicSize.x, PicnicThingsH, PicnicSize.y)); // with the big bottle and the pack on it
            yield return ("FoilMat", B(FoilAt.x, 0.15f, FoilAt.z, FoilSize.x, 0.3f, FoilSize.y));
            yield return ("Slippers", B(0.75f, 0.02f, -1.23f, 0.34f, 0.04f, 0.3f));
            yield return ("HisSlippers", B(1.0f, 0.02f, -0.68f, 0.3f, 0.04f, 0.3f));
            yield return ("HisThings", B(-1.28f, 0.12f, -0.98f, 0.5f, 0.24f, 0.32f));
            yield return ("HisBlanket", B(-1.2f, 0.045f, 0.27f, 0.5f, 0.09f, 0.42f));
            yield return ("HisBag", B(1.36f, 0.12f, 0.78f, 0.4f, 0.24f, 0.32f));
            foreach (var o in Onlookers)
                yield return ("Onlooker_" + o.Preset, B(o.At.x, o.State == "crouch" ? 0.55f : 0.45f, o.At.z, 0.7f, o.State == "crouch" ? 1.1f : 0.9f, 1.1f)); // the legs reach toward him
        }

        // ---------------------------------------------------------------- the built set

        readonly MiniStudio _s;
        Light _ceiling, _guide;
        float _ceilingBase, _guideBase;
        readonly List<Animator> _people = new();

        /// <summary>How many onlookers came out (0 without the host's people prefabs).</summary>
        public int People => _people.Count;

        ShelterSet(MiniStudio s) { _s = s; }

        /// <summary>
        /// Builds the shelter round the grandfather: <paramref name="chest"/> is the hands' spot (set space). The
        /// grandfather's own straw mat goes where it always lay (the patient and the AED's leads rest on its height).
        /// </summary>
        public static ShelterSet Build(MiniStudio s, Vector3 chest)
        {
            var me = new ShelterSet(s);
            me.Floor(chest.x);
            me.HisMat(chest.x);
            me.Wall(chest.x);
            me.Column(chest.x);
            me.NextRow(chest.x);
            me.Signs(chest.x);
            me.Watchers(chest);
            me.Lights(chest.x);
            return me;
        }

        /// <summary>
        /// Low vision: the surroundings step back (the ceiling pool and the green spill dimmer) so the patient under the
        /// key light stands out more; false puts them back. The ambient is left alone: it is one block for every renderer
        /// in the studio, so lowering it would dim him and the rescuer too.
        /// </summary>
        public void LowVision(bool on)
        {
            float k = on ? 0.55f : 1f;
            if (_ceiling) _ceiling.intensity = _ceilingBase * k;
            if (_guide) _guide.intensity = _guideBase * k;
            _s.Invalidate();
        }

        void Floor(float cx)
        {
            // the green epoxy over the whole level, one map about every 3 m
            var epoxy = _s.Lit(new Color(0.94f, 0.95f, 0.94f), 0.46f, 0, StudioTextures.Epoxy, new Vector2(8, 8), StudioTextures.EpoxyNormal, 0.5f);
            _s.Part(PrimitiveType.Quad, "Floor", null, new Vector3(cx - 1f, 0, -2f), new Vector3(90, 0, 0), new Vector3(24, 24, 1), epoxy, false); // receives only: casting would add a draw to the shadow map and no image
            // the aisle's painted line (worn white) and the bay stubs from it to the wall
            var line = _s.Lit(new Color(0.8f, 0.8f, 0.74f), 0.4f, 0, StudioTextures.Concrete, new Vector2(12, 0.3f), StudioTextures.ConcreteNormal, 0.3f);
            _s.Part(PrimitiveType.Cube, "AisleLine", null, new Vector3(cx - 1f, 0.0008f, AisleZ), Vector3.zero, new Vector3(12f, 0.0016f, 0.12f), line, false);
            foreach (float x in new[] { -3.75f, 1.25f })
                _s.Part(PrimitiveType.Cube, "BayLine", null, new Vector3(cx + x, 0.0008f, (AisleZ + WallZ) * 0.5f), Vector3.zero, new Vector3(0.12f, 0.0016f, AisleZ - WallZ), line, false);
            // the shelter's floor tape between the rows of mats (yellow, a little lifted at one end)
            var tape = _s.Lit(new Color(0.92f, 0.74f, 0.16f), 0.55f, 0, StudioTextures.Fabric, new Vector2(40, 1), StudioTextures.FabricNormal, 0.3f);
            _s.Part(PrimitiveType.Cube, "Tape", null, new Vector3(cx - 0.6f, 0.0012f, TapeZ), new Vector3(0, 0.6f, 0), new Vector3(6.4f, 0.0012f, 0.05f), tape, false);
            _s.Part(PrimitiveType.Cube, "TapeEnd", null, new Vector3(cx + 2.62f, 0.002f, TapeZ + 0.004f), new Vector3(0, 9f, 2.5f), new Vector3(0.12f, 0.0012f, 0.05f), tape, false);
        }

        void HisMat(float cx)
        {
            // the grandfather's straw mat (돗자리), as it lay before, with its cloth binding round the edge
            var straw = _s.Lit(new Color(0.9f, 0.85f, 0.68f), 0.24f, 0, StudioTextures.StrawMat, new Vector2(3, 6), StudioTextures.StrawMatNormal, 1.1f);
            _s.Part(PrimitiveType.Cube, "Mat", null, new Vector3(-0.15f, 0.004f, 0.05f), new Vector3(0, 90, 0), new Vector3(1.05f, 0.008f, 2.1f), straw);
            var binding = _s.Lit(new Color(0.42f, 0.16f, 0.13f), 0.3f, 0, StudioTextures.Fabric, new Vector2(12, 1), StudioTextures.FabricNormal, 0.8f);
            const float x0 = -1.2f, x1 = 0.9f, z0 = -0.475f, z1 = 0.575f, w = 0.035f;
            _s.Part(PrimitiveType.Cube, "BindN", null, new Vector3((x0 + x1) * 0.5f, 0.0045f, z0 + w * 0.5f), Vector3.zero, new Vector3(x1 - x0, 0.0095f, w), binding, false);
            _s.Part(PrimitiveType.Cube, "BindS", null, new Vector3((x0 + x1) * 0.5f, 0.0045f, z1 - w * 0.5f), Vector3.zero, new Vector3(x1 - x0, 0.0095f, w), binding, false);
            _s.Part(PrimitiveType.Cube, "BindW", null, new Vector3(x0 + w * 0.5f, 0.0045f, 0.05f), Vector3.zero, new Vector3(w, 0.0095f, z1 - z0), binding, false);
            _s.Part(PrimitiveType.Cube, "BindE", null, new Vector3(x1 - w * 0.5f, 0.0045f, 0.05f), Vector3.zero, new Vector3(w, 0.0095f, z1 - z0), binding, false);

            // his things: the folded blanket at the head end (off the mat, clear of the AED's leads), his bag by his feet,
            // his slippers side by side at the mat's edge, a bottle of water and a cloth pouch toward the next row
            var wool = _s.Lit(new Color(0.24f, 0.3f, 0.42f), 0.12f, 0, StudioTextures.Fabric, new Vector2(2, 2), StudioTextures.FabricNormal, 0.9f);
            _s.SoftBox("Blanket", null, new Vector3(cx - 1.2f, 0.032f, 0.27f), new Vector3(0, 8, 0), new Vector3(0.42f, 0.064f, 0.34f), 0.02f, wool);
            _s.SoftBox("BlanketFold", null, new Vector3(cx - 1.2f, 0.07f, 0.26f), new Vector3(0, 11, 0), new Vector3(0.38f, 0.018f, 0.3f), 0.008f, wool, false);
            var bag = _s.Lit(new Color(0.16f, 0.17f, 0.15f), 0.2f, 0, StudioTextures.Fabric, Vector2.one, StudioTextures.FabricNormal, 1f);
            _s.SoftBox("Bag", null, new Vector3(cx + 1.36f, 0.11f, 0.78f), new Vector3(0, -14, 0), new Vector3(0.34f, 0.22f, 0.2f), 0.04f, bag);
            var strap = _s.Lit(new Color(0.1f, 0.1f, 0.1f), 0.25f, 0, StudioTextures.Fabric, new Vector2(1, 6), StudioTextures.FabricNormal, 1.2f);
            _s.SoftBox("BagStrap", null, new Vector3(cx + 1.18f, 0.006f, 0.6f), new Vector3(0, 32, 0), new Vector3(0.035f, 0.008f, 0.34f), 0.003f, strap, false);
            var slipper = _s.Lit(new Color(0.22f, 0.27f, 0.36f), 0.3f, 0, StudioTextures.Fabric, Vector2.one, StudioTextures.FabricNormal, 0.6f);
            Slippers("HisSlipper", new Vector3(cx + 1.0f, 0, -0.68f), 186f, slipper);
            Bottle("HisBottle", new Vector3(cx - 1.42f, 0, -0.95f), 0.11f, 0.24f);
            var pouch = _s.Lit(new Color(0.55f, 0.46f, 0.34f), 0.2f, 0, StudioTextures.Fabric, new Vector2(2, 2), StudioTextures.FabricNormal, 1f);
            _s.SoftBox("Pouch", null, new Vector3(cx - 1.2f, 0.045f, -1.0f), new Vector3(0, -22, 0), new Vector3(0.24f, 0.09f, 0.16f), 0.035f, pouch);
        }

        void Wall(float cx)
        {
            // painted concrete above, the dark green dado to 0.9 m under its yellow stripe, an epoxy cove at the floor
            var paintUp = _s.Lit(new Color(0.74f, 0.73f, 0.69f), 0.18f, 0, StudioTextures.Plaster, new Vector2(5, 1.2f), StudioTextures.PlasterNormal, 0.5f);
            _s.Part(PrimitiveType.Cube, "Wall", null, new Vector3(cx - 1f, 1.5f, WallZ - 0.05f), Vector3.zero, new Vector3(14f, 3f, 0.1f), paintUp, false);
            var dado = _s.Lit(new Color(0.22f, 0.38f, 0.3f), 0.38f, 0, StudioTextures.Plaster, new Vector2(10, 0.7f), StudioTextures.PlasterNormal, 0.6f);
            _s.Part(PrimitiveType.Cube, "Dado", null, new Vector3(cx - 1f, 0.45f, WallZ + 0.006f), Vector3.zero, new Vector3(14f, 0.9f, 0.012f), dado, false);
            var stripe = _s.Lit(new Color(0.9f, 0.68f, 0.13f), 0.4f);
            _s.Part(PrimitiveType.Cube, "Stripe", null, new Vector3(cx - 1f, 0.935f, WallZ + 0.007f), Vector3.zero, new Vector3(14f, 0.07f, 0.014f), stripe, false);
            var cove = _s.Lit(new Color(0.24f, 0.33f, 0.28f), 0.45f);
            _s.Part(PrimitiveType.Cube, "Cove", null, new Vector3(cx - 1f, 0.05f, WallZ + 0.016f), Vector3.zero, new Vector3(14f, 0.1f, 0.03f), cove, false);
            // a cable tray's conduit along the wall at the dado's top (it reads at the top of the pressing framing)
            var conduit = _s.Lit(new Color(0.62f, 0.64f, 0.66f), 0.5f, 0.2f); // low metal: the studio has no reflection probe
            _s.Part(PrimitiveType.Cylinder, "Conduit", null, new Vector3(cx - 1f, 1.12f, WallZ + 0.03f), new Vector3(0, 0, 90), new Vector3(0.028f, 7f, 0.028f), conduit, false);
        }

        void Column(float cx)
        {
            var at = new Vector3(cx + ColumnAt.x, 0, ColumnAt.z);
            var concrete = _s.Lit(new Color(0.66f, 0.66f, 0.63f), 0.15f, 0, StudioTextures.Concrete, new Vector2(1, 3), StudioTextures.ConcreteNormal, 0.7f);
            _s.Part(PrimitiveType.Cube, "Column", null, at + new Vector3(0, 1.5f, 0), Vector3.zero, new Vector3(ColumnSide, 3f, ColumnSide), concrete, false);
            var dado = _s.Lit(new Color(0.22f, 0.38f, 0.3f), 0.38f, 0, StudioTextures.Plaster, new Vector2(2, 1), StudioTextures.PlasterNormal, 0.6f);
            _s.Part(PrimitiveType.Cube, "ColumnBand", null, at + new Vector3(0, 0.45f, 0), Vector3.zero, new Vector3(ColumnSide + 0.016f, 0.9f, ColumnSide + 0.016f), dado, false);
            var stripe = _s.Lit(new Color(0.9f, 0.68f, 0.13f), 0.4f);
            _s.Part(PrimitiveType.Cube, "ColumnStripe", null, at + new Vector3(0, 0.935f, 0), Vector3.zero, new Vector3(ColumnSide + 0.02f, 0.07f, ColumnSide + 0.02f), stripe, false);
            // rubber corner guards, black with yellow reflective bands (the parking level's)
            var rubber = _s.Lit(new Color(0.07f, 0.07f, 0.075f), 0.3f, 0, StudioTextures.Fabric, new Vector2(1, 4), StudioTextures.FabricNormal, 0.6f);
            float h = ColumnSide * 0.5f + 0.012f;
            foreach (var c in new[] { new Vector3(h, 0, h), new Vector3(-h, 0, h), new Vector3(h, 0, -h) })
            {
                _s.Part(PrimitiveType.Cube, "Guard", null, at + c + new Vector3(0, 0.5f, 0), new Vector3(0, 45, 0), new Vector3(0.05f, 1f, 0.05f), rubber, false);
                _s.Part(PrimitiveType.Cube, "GuardBand", null, at + c + new Vector3(0, 0.62f, 0), new Vector3(0, 45, 0), new Vector3(0.054f, 0.08f, 0.054f), stripe, false);
            }
            // the bay number stencilled on the band's face toward the room
            Print("BayNumber", null, at + new Vector3(0, 0.56f, ColumnSide * 0.5f + 0.011f), Quaternion.identity, new Vector2(500, 200), 0.0011f,
                ("B2-14", 150, new Color(0.93f, 0.93f, 0.88f), 0f, 200f, FontStyle.Bold));
            // a red extinguisher on the floor at its foot (the project's CC0 model), as there is at every column
            var ext = Resources.Load<GameObject>("Props/KoreanExtinguisher");
            if (ext)
            {
                var e = Object.Instantiate(ext, _s.Set, false);
                e.name = "Extinguisher";
                foreach (var col in e.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                foreach (var mb in e.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
                e.transform.localPosition = at + new Vector3(0.52f, 0, 0.3f);
                e.transform.localRotation = Quaternion.Euler(0, 200f, 0);
                _s.Take(e, false);
            }
        }

        void NextRow(float cx)
        {
            // the next family's picnic mat: a rumpled blanket, a pillow, their daypack, a big bottle of water, slippers at the edge
            var picnic = _s.Lit(new Color(0.92f, 0.92f, 0.92f), 0.42f, 0, StudioTextures.PicnicMat, new Vector2(PicnicSize.x * 1.6f, PicnicSize.y * 1.6f), StudioTextures.PicnicMatNormal, 0.8f);
            var p = new Vector3(cx + PicnicAt.x, 0, PicnicAt.z);
            _s.Part(PrimitiveType.Cube, "PicnicMat", null, p + new Vector3(0, 0.003f, 0), new Vector3(0, -2f, 0), new Vector3(PicnicSize.x, 0.006f, PicnicSize.y), picnic, false);
            var fleece = _s.Lit(new Color(0.62f, 0.3f, 0.26f), 0.1f, 0, StudioTextures.Fabric, new Vector2(3, 3), StudioTextures.FabricNormal, 1.3f);
            _s.SoftBox("Blanket", null, p + new Vector3(0.3f, 0.04f, -0.1f), new Vector3(0, 14, 0), new Vector3(0.95f, 0.07f, 0.7f), 0.035f, fleece);
            _s.SoftBox("BlanketRuck", null, p + new Vector3(0.12f, 0.085f, 0.05f), new Vector3(4, -20, 6), new Vector3(0.42f, 0.06f, 0.2f), 0.03f, fleece);
            var pillow = _s.Lit(new Color(0.85f, 0.86f, 0.84f), 0.15f, 0, StudioTextures.Fabric, new Vector2(2, 2), StudioTextures.FabricNormal, 0.8f);
            _s.SoftBox("Pillow", null, p + new Vector3(-0.68f, 0.05f, -0.35f), new Vector3(0, 6, 0), new Vector3(0.48f, 0.1f, 0.32f), 0.045f, pillow);
            Daypack(p + new Vector3(0.82f, 0f, -0.42f), 64f);
            Bottle("WaterBig", p + new Vector3(-0.35f, 0, 0.22f), 0.105f, WaterBigH);
            Bottle("WaterSmall", p + new Vector3(-0.22f, 0, 0.3f), 0.065f, 0.2f);
            var cup = _s.Lit(new Color(0.9f, 0.88f, 0.82f), 0.5f);
            _s.Part(PrimitiveType.Cylinder, "Cup", null, p + new Vector3(-0.1f, 0.045f, 0.12f), Vector3.zero, new Vector3(0.08f, 0.045f, 0.08f), cup, false);
            var slipper = _s.Lit(new Color(0.55f, 0.58f, 0.62f), 0.3f, 0, StudioTextures.Fabric, Vector2.one, StudioTextures.FabricNormal, 0.6f);
            Slippers("Slipper", new Vector3(cx + 0.75f, 0, -1.23f), 168f, slipper);

            // the foil mat beyond (은박 돗자리), where two of the watchers sit: a sleeping bag rolled, a bag, a thermos
            var foil = _s.Lit(new Color(0.7f, 0.72f, 0.74f), 0.5f, 0.2f, StudioTextures.Fabric, new Vector2(5, 5), StudioTextures.FabricNormal, 1.4f); // low metal: no probe
            var f = new Vector3(cx + FoilAt.x, 0, FoilAt.z);
            _s.Part(PrimitiveType.Cube, "FoilMat", null, f + new Vector3(0, 0.003f, 0), new Vector3(0, 3f, 0), new Vector3(FoilSize.x, 0.006f, FoilSize.y), foil, false);
            var roll = _s.Lit(new Color(0.3f, 0.16f, 0.18f), 0.2f, 0, StudioTextures.Fabric, new Vector2(2, 1), StudioTextures.FabricNormal, 1f);
            _s.Part(PrimitiveType.Capsule, "SleepingBag", null, f + new Vector3(-0.5f, 0.13f, -0.42f), new Vector3(0, 8, 90), new Vector3(0.26f, 0.32f, 0.26f), roll);
            var bag = _s.Lit(new Color(0.15f, 0.2f, 0.26f), 0.25f, 0, StudioTextures.Fabric, new Vector2(2, 2), StudioTextures.FabricNormal, 1.2f);
            _s.SoftBox("ShopBag", null, f + new Vector3(0.62f, 0.11f, -0.44f), new Vector3(0, -12, 0), new Vector3(0.36f, 0.22f, 0.16f), 0.03f, bag);
            var steel = _s.Lit(new Color(0.7f, 0.72f, 0.74f), 0.6f, 0.3f);
            _s.Part(PrimitiveType.Cylinder, "Thermos", null, f + new Vector3(0.78f, 0.13f, -0.2f), Vector3.zero, new Vector3(0.075f, 0.13f, 0.075f), steel);
        }

        /// <summary>A pair of slippers on the floor at <paramref name="at"/>, toes toward <paramref name="yaw"/> (degrees).</summary>
        void Slippers(string name, Vector3 at, float yaw, Material m)
        {
            var g = _s.Empty(name, null, at, new Vector3(0, yaw, 0)).transform;
            for (int k = 0; k < 2; k++)
            {
                float x = k == 0 ? -0.065f : 0.065f;
                _s.SoftBox("Sole", g, new Vector3(x, 0.011f, k * 0.03f), new Vector3(0, k == 0 ? 4f : -6f, 0), new Vector3(0.1f, 0.022f, 0.26f), 0.01f, m);
                _s.SoftBox("Strap", g, new Vector3(x, 0.032f, 0.05f + k * 0.03f), new Vector3(0, k == 0 ? 4f : -6f, 0), new Vector3(0.105f, 0.03f, 0.09f), 0.012f, m, false);
            }
        }

        /// <summary>A plastic bottle of water standing at <paramref name="at"/>: the clear body, the water in it, a blue cap.</summary>
        void Bottle(string name, Vector3 at, float width, float height)
        {
            var g = _s.Empty(name, null, at, Vector3.zero).transform;
            var water = _s.Clear(new Color(0.62f, 0.78f, 0.9f, 0.35f), 0.92f);
            _s.Part(PrimitiveType.Cylinder, "Body", g, new Vector3(0, height * 0.45f, 0), Vector3.zero, new Vector3(width, height * 0.45f, width), water, false);
            var label = _s.Lit(new Color(0.18f, 0.45f, 0.78f), 0.4f);
            _s.Part(PrimitiveType.Cylinder, "Label", g, new Vector3(0, height * 0.5f, 0), Vector3.zero, new Vector3(width * 1.01f, height * 0.12f, width * 1.01f), label, false);
            var cap = _s.Lit(new Color(0.1f, 0.3f, 0.75f), 0.45f);
            _s.Part(PrimitiveType.Cylinder, "Cap", g, new Vector3(0, height * 0.94f, 0), Vector3.zero, new Vector3(width * 0.32f, height * 0.05f, width * 0.32f), cap, false);
        }

        /// <summary>The modelled daypack lying on its back (Resources/Minigames/A/Backpack.glb), else a soft box.</summary>
        void Daypack(Vector3 at, float yaw)
        {
            var body = _s.Lit(new Color(0.16f, 0.24f, 0.2f), 0.3f, 0, StudioTextures.Fabric, new Vector2(3, 3), StudioTextures.FabricNormal, 1.6f);
            var webbing = _s.Lit(new Color(0.1f, 0.1f, 0.11f), 0.2f, 0, StudioTextures.Fabric, new Vector2(1, 6), StudioTextures.FabricNormal, 2f);
            var zip = _s.Lit(new Color(0.02f, 0.02f, 0.022f), 0.6f, 0.4f);
            var model = PropKit.Load(PropKit.Backpack);
            if (model)
            {
                var dress = new Dictionary<string, Material>
                {
                    ["PackBody"] = body, ["Pocket"] = body, ["PackHandle"] = webbing, ["Strap1"] = webbing, ["Strap2"] = webbing,
                    ["MainZip"] = zip, ["PocketZip"] = zip, ["ZipPull"] = zip, ["Piping"] = webbing, ["PocketPiping"] = webbing,
                    ["Tail1"] = webbing, ["Tail2"] = webbing, ["Buckle1"] = zip, ["Buckle2"] = zip,
                };
                if (PropKit.Place(_s, model, null, null, at, Quaternion.Euler(0, yaw, 0), Vector3.one, dress, body)) return;
            }
            _s.SoftBox("Daypack", null, at + new Vector3(0, 0.07f, 0), new Vector3(0, yaw, 0), new Vector3(0.3f, 0.14f, 0.42f), 0.055f, body);
        }

        void Signs(float cx)
        {
            // the low exit guide light on the wall (green face, white print), glowing, and its green spill
            var housing = _s.Lit(new Color(0.86f, 0.87f, 0.85f), 0.5f);
            var g = new Vector3(cx + GuideAt.x, GuideAt.y, GuideAt.z);
            _s.Part(PrimitiveType.Cube, "GuideBox", null, g, Vector3.zero, new Vector3(0.38f, 0.15f, 0.05f), housing);
            _s.Part(PrimitiveType.Cube, "GuideFace", null, g + new Vector3(0, 0, 0.026f), Vector3.zero, new Vector3(0.34f, 0.115f, 0.004f), _s.Glow(new Color(0.08f, 0.62f, 0.3f), 1.5f), false);
            Print("GuidePrint", null, g + new Vector3(0, 0, 0.0285f), Quaternion.identity, new Vector2(680, 230), 0.0005f,
                ("← 비상구", 120, new Color(0.97f, 1f, 0.97f), 0f, 230f, FontStyle.Bold));

            // the portable 대피소 board in the aisle: a green head with the word, a white face, two legs
            var b = new Vector3(cx + BoardAt.x, 0, BoardAt.z);
            var frame = _s.Lit(new Color(0.75f, 0.77f, 0.78f), 0.5f, 0.3f);
            var board = _s.Empty("Board", null, b, new Vector3(-8f, 12f, 0)).transform; // leaning back on its legs, turned a little toward the room
            _s.Part(PrimitiveType.Cube, "Face", board, new Vector3(0, 0.66f, 0), Vector3.zero, new Vector3(0.56f, 0.76f, 0.018f), _s.Lit(new Color(0.94f, 0.94f, 0.92f), 0.3f));
            _s.Part(PrimitiveType.Cube, "Head", board, new Vector3(0, 0.92f, 0.011f), Vector3.zero, new Vector3(0.56f, 0.24f, 0.004f), _s.Lit(new Color(0.05f, 0.5f, 0.26f), 0.35f), false);
            foreach (float x in new[] { -0.26f, 0.26f })
                _s.Part(PrimitiveType.Cube, "Leg", board, new Vector3(x, 0.5f, -0.02f), Vector3.zero, new Vector3(0.025f, 1.0f, 0.025f), frame, false);
            Print("BoardPrint", board, new Vector3(0, 0.66f, 0.0142f), Quaternion.identity, new Vector2(560, 760), 0.001f,
                ("대피소", 130, new Color(1f, 1f, 1f), 0f, 240f, FontStyle.Bold),
                ("민방위 대피 시설", 56, new Color(0.12f, 0.16f, 0.14f), 300f, 90f, FontStyle.Bold),
                ("자리를 지키고\n안내에 따라 주세요", 46, new Color(0.2f, 0.24f, 0.22f), 420f, 200f, FontStyle.Normal));
        }

        /// <summary>
        /// A print on a surface (a world-space canvas read from +z of <paramref name="rot"/> at <paramref name="at"/>, in
        /// <paramref name="parent"/>'s space, the set's when null): each line is text, size, colour, top and height in
        /// canvas units across the canvas's whole width.
        /// </summary>
        const float PrintShrink = 2.5f;

        void Print(string name, Transform parent, Vector3 at, Quaternion rot, Vector2 canvasSize, float metresPerUnit, params (string text, int size, Color color, float top, float height, FontStyle style)[] lines)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent ? parent : _s.Set, false);
            go.transform.localPosition = at;
            go.transform.localRotation = rot * Quaternion.Euler(0, 180f, 0); // a canvas faces -z: turned to read from +z
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = _s.Cam;
            // the lines are authored large; they are rasterised PrintShrink times smaller on a canvas that much denser (the
            // same size in the world), so the shared dynamic font's atlas does not grow by big bold Hangul and rebuild
            // every on-screen text (they land only 10-25 px tall in the picture)
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = canvasSize / PrintShrink;
            rt.localScale = Vector3.one * (metresPerUnit * PrintShrink);
            int i = 0;
            foreach (var l in lines)
            {
                var t = UiKit.Print("Line" + i++, rt, l.text, Mathf.Max(Readability.PrintFloor, Mathf.RoundToInt(l.size / PrintShrink)), l.color, TextAnchor.MiddleCenter, l.style);
                t.lineSpacing = 1.1f;
                UiKit.At(t.rectTransform, 0, l.top / PrintShrink, canvasSize.x / PrintShrink, l.height / PrintShrink);
            }
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = MiniStudio.Layer;
        }

        void Watchers(Vector3 chest)
        {
            foreach (var o in Onlookers)
            {
                var at = new Vector3(chest.x + o.At.x, o.At.y, o.At.z);
                var look = new Vector3(chest.x, 0, chest.z) - at; // facing him
                float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                var an = _s.Puppet(o.Preset, at, yaw);
                if (!an) continue;
                Hold(an, o.State, o.Arms, o.Phase);
                // out of the key light's shadow pass (they sit beyond its cone): the picture's one shadowed light stays cheap
                foreach (var r in an.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                // they never move: the animator stops (the bones keep the held pose) and the bodies stop re-fitting
                // their bounds, so the live picture does not re-evaluate and re-skin three frozen people every frame
                an.enabled = false;
                foreach (var smr in an.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = false;
                _people.Add(an);
            }
        }

        /// <summary>Holds a puppet in <paramref name="state"/> (and the arms layer's <paramref name="arms"/>) at <paramref name="phase"/>; leaves the idle when the controller lacks it.</summary>
        static void Hold(Animator an, string state, string arms, float phase)
        {
            if (!an.HasState(0, Animator.StringToHash(state))) return;
            an.speed = 1f;
            an.Play(state, 0, phase);
            if (an.layerCount > PersonClips.ArmsLayer && an.HasState(PersonClips.ArmsLayer, Animator.StringToHash(arms)))
                an.Play(arms, PersonClips.ArmsLayer, 0f);
            an.Update(0f);
            an.speed = 0f;
        }

        void Lights(float cx)
        {
            // the fluorescent over the back rows: a broad pool on the mats, the watchers and the wall, falling off into the
            // dark of the far bays (no shadows: the key over him is the one shadowed light)
            var c = new Vector3(cx + CeilingAt.x, CeilingAt.y, CeilingAt.z);
            _ceiling = _s.Spot("Ceiling", c, new Vector3(c.x, 0, c.z + 0.2f), new Color(0.93f, 0.96f, 1f), 5f, CeilingRange, 128f, false);
            _ceilingBase = _ceiling.intensity;
            // the exit guide light's green on the wall and the floor below it
            _guide = _s.Point("GuideSpill", new Vector3(cx + GuideAt.x, GuideAt.y - 0.05f, GuideAt.z + 0.3f), new Color(0.3f, 1f, 0.55f), 0.5f, 1.4f);
            _guideBase = _guide.intensity;
        }
    }
}

// The CPR screen's picture (competition upgrade, minigame art): the grandfather (the "patient" Rocketbox preset, eyes
// shut, head rolled a little to one side) lying on his back on a shelter mat, and the rescuer kneeling at his right
// side, seen from across him (from his left, a little toward his feet and low, so the rescuer's face and the hands
// fill the frame): 정민 in his red track jacket or, when they take over at the same spot, the neighbour (crowd5, his
// dark hoodie made a blue jumper, 파란 점퍼) or the volunteer (crowd1, his waistcoat made a safety-yellow vest with
// reflective bands, 노란 조끼). The knees rest on the floor against his flank, the trunk leans from the hips until the
// shoulders are straight over the hands, the arms all but locked, the heel of one hand on the lower half of the
// breastbone (measured from his shoulder line) and the other hand stacked on it, its fingers curled over. A press
// lowers the body with the arms kept straight and the chest gives under the hands. The AED arrives as a box by his head;
// its pads go on bare skin (the shirt pulled aside), one below the right collarbone and one on the left side under the
// armpit, their leads run around his head on the mat, clear of the hands. CprScreen drives it.
//
// Competition polish (minigames-a): the AED is the Blender-made unit (Resources/Minigames/A/Aed.glb: a moulded case with
// a clamshell lid that the volunteer opens, the power and shock buttons, a status light that blinks with each voice
// prompt and flashes while it charges, a speaker grille, the lead's plug), its pads the Blender pad with its placement
// print, the leads one smooth cable each. The camera lives (Polish/StudioCam): it eases to his face for 반응 확인, low
// along his chest for 호흡 확인, onto the hands for the presses and sinks a little with each one, and cranes up when
// the paramedics take over (a torch sweeping in); a shallow focus keeps the chest sharp. Reduce motion: cuts and a
// still camera. Without the model the old boxes stand in.
using AiOn.Game;
using AiOn.Game.HandsOn;
using AiOn.UI.HandsOn;
using AiOn.UI.Studio.Polish;
using UnityEngine;

namespace AiOn.UI.Studio
{
    public sealed class CprStudio : MonoBehaviour
    {
        public const string Me = "jeongmin", Neighbour = "crowd5", Volunteer = "crowd1", Patient = AiOn.People.RocketboxCast.Patient;

        /// <summary>The neighbour's dark brown hoodie (linear value under 0.2, so the lighter skin of the hands stays) as a navy jumper.</summary>
        public static readonly Recolor BlueJumper = new Recolor { FromHue = 0.07f, HueWidth = 0.09f, MinSat = 0.2f, MaxSat = 2f, MinVal = -1f, MaxVal = 0.2f, ToHue = 0.6f, SatScale = 1.15f, ValScale = 1.6f };

        /// <summary>
        /// The volunteer's dark waistcoat (m015's body map: the back, upper middle; the two front panels, lower middle,
        /// where the lighter shirt in the V stays) as a fluorescent safety-yellow vest with two silver reflective bands
        /// across the front and the back.
        /// </summary>
        public static readonly Recolor YellowVest = new Recolor
        {
            FromHue = 0f, HueWidth = 0.5f, MinSat = 0f, MaxSat = 2f, MinVal = -1f, MaxVal = 2f,
            ToHue = 0.165f, SatScale = 0f, SatAdd = 0.88f, ValScale = 5f, ValAdd = 0.5f,
            RectA = new Vector4(0.29f, 0.555f, 0.71f, 1f),      // the back (upside down in the map)
            RectB = new Vector4(0.29f, 0.15f, 0.71f, 0.555f),   // the front panels
            MaxValB = 0.075f,                                   // the shirt in the V is lighter: it stays
            Bands = new Vector4(0.41f, 0.275f, 0.70f, 0.845f), BandHalf = 0.0095f,
        };

        /// <summary>How far a full press goes (m): the guideline's 약 5cm.</summary>
        public const float Depth = 0.05f;
        /// <summary>The wrist bent back so the heel of the hand presses (degrees the fingers rise).</summary>
        public const float WristUp = 22f;

        // the picture's layout (statics so a play-mode check can try values; the shipped values are these)
        /// <summary>The hands' spot: this far from his shoulder line (the top of the breastbone) toward his feet: the middle of
        /// the chest, the lower half of the breastbone, level with the nipples.</summary>
        public static float HandsFromNotch = 0.15f;
        /// <summary>The hands' height on his chest (m above the floor, the shirt's surface over the breastbone).</summary>
        public static float ChestTop = 0.235f;
        /// <summary>The camera, from the hands' spot (set space: +x toward his feet, +z his left, away from the rescuer).</summary>
        public static Vector3 EyeOffset = new(0.55f, 1.0f, 1.25f), LookOffset = new(-0.12f, 0.22f, -0.22f);
        public static float Fov = 42f;
        /// <summary>The framing before anyone presses (the intro, 반응 확인, 도움 요청, 호흡 pages): the grandfather from his
        /// head to his knees, centred. The pressing framing above left him in the lower left corner with no rescuer.</summary>
        public static Vector3 WideEye = new(0.3f, 1.25f, 1.45f), WideLook = new(0.2f, 0.02f, -0.05f);
        public static float WideFov = 40f;
        /// <summary>The top hand's fingers curl down over the lower hand (degrees at each finger joint).</summary>
        public static float TopCurl = 28f;

        MiniStudio _s;
        StudioCam _cam;
        bool _reduce;
        Animator _patient;
        Rescuer _me, _neighbour, _volunteer, _shown;
        bool _triedNeighbour, _triedVolunteer;
        Transform _pChest, _pNeck, _pHead;
        Transform[] _pChestKids;
        GameObject _aed, _pads;
        Vector3 _chestLocal; // the heel of the lower hand on the breastbone, set space
        Vector3 _headLocal;  // his face, set space (반응 확인's framing)
        // the modelled AED's moving parts (null with the stand-in boxes)
        Transform _lid;
        float _lidAngle, _lidSign = -1f;
        Material _ledMat, _shockMat;
        Color _shockBase;
        GameObject _padPack;
        CprPhase _aedPhase = CprPhase.Check;
        bool _aedDone;
        float _aedPhaseAt;
        Light _torch;
        float _handoverAt = -1f;
        // the AED by hand (UI/HandsOn/AedRig): the drawn pads' places, the chest frame, the static pads and leads it replaces
        AedPadPose _padPoseA, _padPoseB;
        AedChest _chestFrame;
        readonly System.Collections.Generic.List<GameObject> _padStatic = new();
        AedRig _aedRig;

        // driven each frame by the screen
        string _who = "none";
        float _press, _gasp;
        Vector2 _shake;

        public MiniStudio Studio => _s;
        /// <summary>The patient and 정민 are there (else the screen draws the flat picture).</summary>
        public bool Ready => _patient && _me != null;
        /// <summary>True while the camera eases between framings (the screen holds its chest overlay until it lands).</summary>
        public bool CamMoving => _cam && _cam.Moving;

        /// <summary>The set for <paramref name="owner"/>, rendering <paramref name="pixels"/>; null when the people prefabs are missing.</summary>
        public static CprStudio Create(Component owner, Vector2Int pixels, bool reduceMotion)
        {
            var s = MiniStudio.Create("Cpr", owner, pixels, new Color(0.035f, 0.04f, 0.045f));
            var me = s.gameObject.AddComponent<CprStudio>();
            me._s = s;
            me._reduce = reduceMotion;
            me._cam = StudioCam.On(s, reduceMotion);
            me._cam.SwayMetres = 0.005f; me._cam.SwayDegrees = 0.2f; me._cam.SwayRate = 0.3f;
            s.Ambient(new Color(0.055f, 0.066f, 0.07f), new Color(0.035f, 0.045f, 0.05f)); // the shelter's (measured in the level)
            me.Build();
            if (!me.Ready) { Destroy(s.gameObject); return null; }
            s.Live = true; // the presses move every frame
            return me;
        }

        void Build()
        {
            // the shelter floor and the grandfather's mat (돗자리)
            var floor = _s.Lit(new Color(0.55f, 0.56f, 0.56f), 0.18f, 0, StudioTextures.Concrete, new Vector2(9, 9), StudioTextures.ConcreteNormal, 0.6f);
            _s.Part(PrimitiveType.Quad, "Floor", null, Vector3.zero, new Vector3(90, 0, 0), new Vector3(24, 24, 1), floor);
            var mat = _s.Lit(new Color(0.86f, 0.8f, 0.62f), 0.22f, 0, StudioTextures.StrawMat, new Vector2(3, 6), StudioTextures.StrawMatNormal, 0.9f);
            _s.Part(PrimitiveType.Cube, "Mat", null, new Vector3(-0.15f, 0.004f, 0.05f), new Vector3(0, 90, 0), new Vector3(1.05f, 0.008f, 2.1f), mat);
            var blanket = _s.Lit(new Color(0.2f, 0.27f, 0.36f), 0.12f, 0, StudioTextures.Fabric, new Vector2(2, 2), StudioTextures.FabricNormal, 0.7f);
            _s.Part(PrimitiveType.Cube, "Blanket", null, new Vector3(-1.45f, 0.03f, -0.45f), new Vector3(0, 8, 0), new Vector3(0.42f, 0.06f, 0.34f), blanket); // a folded blanket by the mat
            var bag = _s.Lit(new Color(0.16f, 0.17f, 0.15f), 0.2f, 0, StudioTextures.Fabric, Vector2.one, StudioTextures.FabricNormal, 1f);
            _s.Part(PrimitiveType.Cube, "Bag", null, new Vector3(0.95f, 0.11f, 0.78f), new Vector3(0, -14, 0), new Vector3(0.34f, 0.22f, 0.2f), bag);

            // the grandfather on his back: spine along x, head toward -x, his right side toward the rescuer (-z)
            _patient = _s.Puppet(Patient, new Vector3(0.82f, 0, 0), 90f);
            if (!_patient) return;
            var model = _patient.transform;
            model.localRotation = Quaternion.Euler(-90f, 0f, 0f) * model.localRotation; // tipped back about the feet (UnityPerson "lie")
            model.localPosition += new Vector3(0, AiOn.People.UnityPerson.LieLift, 0);
            MiniStudio.Shape(_patient.gameObject, "AK_09_EyeBlinkLeft", 100f);
            MiniStudio.Shape(_patient.gameObject, "AK_10_EyeBlinkRight", 100f);
            _patient.Update(0f);
            _pChest = _patient.GetBoneTransform(HumanBodyBones.UpperChest);
            if (!_pChest) _pChest = _patient.GetBoneTransform(HumanBodyBones.Chest); // Unity null test, not `??`
            _pNeck = _patient.GetBoneTransform(HumanBodyBones.Neck);
            _pHead = _patient.GetBoneTransform(HumanBodyBones.Head);
            if (_pChest)
            {
                _pChestKids = new Transform[_pChest.childCount];
                for (int i = 0; i < _pChestKids.Length; i++) _pChestKids[i] = _pChest.GetChild(i);
            }
            // the lower half of the breastbone: from the shoulder line (level with the top of the breastbone) toward his feet
            var spineB = _patient.GetBoneTransform(HumanBodyBones.Spine);
            var lSh = _patient.GetBoneTransform(HumanBodyBones.LeftUpperArm); var rSh = _patient.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var notch = _s.Set.InverseTransformPoint(lSh && rSh ? (lSh.position + rSh.position) * 0.5f : _pNeck ? _pNeck.position : _patient.transform.position);
            var toFeet = spineB ? _s.Set.InverseTransformPoint(spineB.position) - notch : Vector3.right;
            toFeet.y = 0; toFeet = toFeet.sqrMagnitude > 1e-6f ? toFeet.normalized : Vector3.right;
            var spot = notch + toFeet * HandsFromNotch;
            _chestLocal = new Vector3(spot.x, ChestTop, spot.z);
            var face = _pHead ? _s.Set.InverseTransformPoint(_pHead.position) : notch - toFeet * 0.25f;
            _headLocal = new Vector3(face.x, Mathf.Max(0.12f, face.y), face.z);

            _me = Rescuer.Make(_s, Me, _chestLocal, null);
            if (_me == null) return;
            _me.Root.SetActive(false); // nobody until the screen names who presses
            _shown = null;

            BuildAed(notch, toFeet);
            BuildShelter();

            // light: a cool overhead fluorescent a little toward us, a warm fill low from his head end, a rim behind the rescuer
            _s.Spot("Key", new Vector3(_chestLocal.x - 0.3f, 2.7f, 0.9f), _chestLocal + new Vector3(0, 0.3f, -0.2f), new Color(0.95f, 0.97f, 1f), 10f, 6f, 64f, true);
            _s.Spot("Fill", new Vector3(_chestLocal.x - 1.7f, 0.8f, 0.7f), _chestLocal + new Vector3(0, 0.3f, 0), new Color(1f, 0.86f, 0.7f), 1.8f, 5f, 80f, false);
            _s.Spot("Face", _chestLocal + new Vector3(0.6f, 0.55f, 1.3f), _chestLocal + new Vector3(0, 0.6f, -0.35f), new Color(0.95f, 0.95f, 1f), 1.6f, 5f, 40f, false);
            _s.Spot("Rim", new Vector3(_chestLocal.x + 0.5f, 1.7f, -1.6f), _chestLocal + new Vector3(0, 0.6f, 0), new Color(0.75f, 0.85f, 1f), 4f, 5f, 55f, false);
            // the paramedics' torch: dark until they arrive, then it sweeps in from beyond his feet
            _torch = _s.Spot("Torch", new Vector3(_chestLocal.x + 2.6f, 1.6f, 1.2f), _chestLocal, new Color(0.92f, 0.96f, 1f), 0f, 7f, 28f, false);
            // a shallow focus on the chest: the shelter behind and the near mat edge fall soft
            StudioLens.Focus(_s, Vector3.Distance(_chestLocal + WideEye, _chestLocal + WideLook), 7f, 42f);

            _cam.Cut(_chestLocal + WideEye, _chestLocal + WideLook, WideFov);
        }

        /// <summary>The pressing framing (true: the rescuer over his chest) or the wider one of him alone (false); <paramref name="cut"/> jumps there.</summary>
        public void Frame(bool hands, bool cut = false)
        {
            if (hands) Go(_chestLocal + EyeOffset, _chestLocal + LookOffset, Fov, cut ? 0f : 1.1f);
            else Go(_chestLocal + WideEye, _chestLocal + WideLook, WideFov, cut ? 0f : 1.2f);
        }

        /// <summary>
        /// The framing for a step before the presses: 반응 확인 close on his face and shoulders (where the hands tap),
        /// 도움 요청 wide (the people around), 호흡 확인 low along his chest (to watch whether it rises).
        /// </summary>
        public void FrameFor(CprPhase p)
        {
            switch (p)
            {
                case CprPhase.Check: Go(_headLocal + CheckEye, _headLocal + CheckLook, CheckFov, 1.3f); break;
                case CprPhase.Breath: Go(_chestLocal + BreathEye, _chestLocal + BreathLook, BreathFov, 1.3f); break;
                default: Frame(false); break;
            }
        }

        /// <summary>반응 확인: from above his left shoulder, his face and both shoulders filling the picture.</summary>
        public static Vector3 CheckEye = new(0.42f, 0.62f, 0.78f), CheckLook = new(0.1f, 0.0f, -0.04f);
        public static float CheckFov = 34f;
        /// <summary>호흡 확인: low at his left side, across the chest toward the rescuer's side, so a rise would show.</summary>
        public static Vector3 BreathEye = new(0.12f, 0.3f, 1.0f), BreathLook = new(-0.06f, 0.04f, -0.12f);
        public static float BreathFov = 34f;

        void Go(Vector3 eye, Vector3 at, float fov, float seconds)
        {
            _cam.Go(eye, at, fov, seconds);
            StudioLens.FocusOn(_s, Vector3.Distance(eye, at));
        }

        /// <summary>
        /// The paramedics take over: the rescuer is off him, the camera cranes up and back over the scene and a cool
        /// torch beam sweeps in from beyond his feet (the light only; nobody new is drawn).
        /// </summary>
        public void Handover()
        {
            if (_handoverAt >= 0) return;
            _handoverAt = Time.unscaledTime;
            Go(_chestLocal + new Vector3(0.9f, 2.1f, 1.7f), _chestLocal + new Vector3(-0.15f, 0f, -0.1f), 44f, 3.2f);
            if (_reduce && _torch) { _torch.intensity = 6f; _torch.transform.localPosition = new Vector3(_chestLocal.x + 1.6f, 1.7f, 0.6f); }
        }

        /// <summary>The dim shelter behind the rescuer: a concrete wall and pillar, a strip light, the next family's mat.</summary>
        void BuildShelter()
        {
            var wall = _s.Lit(new Color(0.5f, 0.52f, 0.5f), 0.12f, 0, StudioTextures.Concrete, new Vector2(4, 1.5f), StudioTextures.ConcreteNormal, 0.5f);
            _s.Part(PrimitiveType.Cube, "Wall", null, new Vector3(_chestLocal.x, 1.5f, -2.9f), Vector3.zero, new Vector3(9f, 3f, 0.1f), wall);
            var paint = _s.Lit(new Color(0.24f, 0.4f, 0.34f), 0.25f);
            _s.Part(PrimitiveType.Cube, "WallBand", null, new Vector3(_chestLocal.x, 0.5f, -2.84f), Vector3.zero, new Vector3(9f, 1f, 0.02f), paint); // the painted dado
            _s.Part(PrimitiveType.Cube, "Pillar", null, new Vector3(_chestLocal.x + 1.5f, 1.5f, -2.3f), Vector3.zero, new Vector3(0.6f, 3f, 0.6f), wall);
            _s.Part(PrimitiveType.Cube, "PillarBand", null, new Vector3(_chestLocal.x + 1.5f, 0.5f, -2.3f), Vector3.zero, new Vector3(0.62f, 1f, 0.62f), paint);
            _s.Part(PrimitiveType.Cube, "Exit", null, new Vector3(_chestLocal.x - 1.2f, 2.2f, -2.84f), Vector3.zero, new Vector3(0.4f, 0.16f, 0.02f), _s.Glow(new Color(0.2f, 0.95f, 0.45f), 1.4f), false);
            _s.Part(PrimitiveType.Cube, "Strip", null, new Vector3(_chestLocal.x + 0.2f, 2.75f, -2.8f), Vector3.zero, new Vector3(1.2f, 0.05f, 0.05f), _s.Glow(new Color(0.85f, 0.92f, 1f), 1.2f), false);
            var foil = _s.Lit(new Color(0.42f, 0.44f, 0.47f), 0.35f, 0.5f, StudioTextures.Fabric, new Vector2(4, 4), StudioTextures.FabricNormal, 1.4f);
            _s.Part(PrimitiveType.Cube, "NextMat", null, new Vector3(_chestLocal.x + 0.3f, 0.004f, -1.75f), new Vector3(0, 92, 0), new Vector3(0.95f, 0.008f, 1.9f), foil);
            var roll = _s.Lit(new Color(0.3f, 0.16f, 0.18f), 0.2f, 0, StudioTextures.Fabric, new Vector2(2, 1), StudioTextures.FabricNormal, 1f);
            _s.Part(PrimitiveType.Capsule, "SleepingBag", null, new Vector3(_chestLocal.x - 0.45f, 0.13f, -1.85f), new Vector3(0, 0, 90), new Vector3(0.26f, 0.32f, 0.26f), roll);
            var slipper = _s.Lit(new Color(0.22f, 0.3f, 0.38f), 0.3f);
            _s.Part(PrimitiveType.Cube, "SlipperL", null, new Vector3(_chestLocal.x + 1.2f, 0.015f, -1.05f), new Vector3(0, 12, 0), new Vector3(0.1f, 0.03f, 0.26f), slipper);
            _s.Part(PrimitiveType.Cube, "SlipperR", null, new Vector3(_chestLocal.x + 1.33f, 0.015f, -1.02f), new Vector3(0, 4, 0), new Vector3(0.1f, 0.03f, 0.26f), slipper);
            var bottle = _s.Clear(new Color(0.75f, 0.85f, 0.95f, 0.45f), 0.9f);
            _s.Part(PrimitiveType.Cylinder, "Bottle", null, new Vector3(_chestLocal.x - 0.9f, 0.1f, -1.4f), Vector3.zero, new Vector3(0.07f, 0.1f, 0.07f), bottle, false);
        }

        /// <summary>
        /// The AED: the box on the floor by his head on the rescuer's side; the two pads on bare skin (the shirt pulled
        /// aside under each), one below his right collarbone and one on his left side under the armpit, facing out; the
        /// leads from the box around his head on the mat, never across his chest.
        /// </summary>
        void BuildAed(Vector3 notch, Vector3 toFeet)
        {
            var boxAt = notch + toFeet * -0.6f + new Vector3(0, 0, -0.34f);
            _aed = BuildAedModel(new Vector3(boxAt.x, 0, boxAt.z));
            if (!_aed) _aed = BuildAedBoxes(new Vector3(boxAt.x, 0, boxAt.z)); // Unity null test, not `??`
            _aed.SetActive(false);

            _pads = _s.Empty("Pads", null, Vector3.zero, Vector3.zero);
            var p = _pads.transform;
            var side = Vector3.Cross(Vector3.up, toFeet).normalized; // toward his right (the rescuer's side, -z)
            var skin = _s.Lit(new Color(0.66f, 0.47f, 0.38f), 0.36f);
            var pad = _s.Lit(new Color(0.95f, 0.95f, 0.93f), 0.3f);
            var print = _s.Lit(new Color(0.75f, 0.18f, 0.16f), 0.3f);
            float yaw = Mathf.Atan2(toFeet.x, toFeet.z) * Mathf.Rad2Deg;
            var padModel = PropKit.Load(PropKit.Pad);
            // his right upper chest, below the collarbone: nearly flat, rolled a little toward his right
            var aPos = notch + toFeet * 0.075f + side * 0.07f; aPos.y = ChestTop + 0.012f; // the upper chest (and the jacket bunched at it) stands higher than the lower breastbone
            var aRot = Quaternion.Euler(0, yaw, 0) * Quaternion.AngleAxis(-10f, Vector3.forward);
            // the model's lead leaves from its tab (local -x): turned so the tab points back toward the rescuer's side
            var aModelRot = Quaternion.Euler(0, yaw + 180f, 0) * Quaternion.AngleAxis(10f, Vector3.forward);
            var aEnd = Pad("PadA", p, aPos, aRot, aModelRot, new Vector2(0.115f, 0.08f), skin, pad, print, padModel, true) ?? aPos + side * 0.06f + Vector3.up * 0.002f;
            // his left side under the armpit (the far side from the rescuer, facing us): steep, facing out and up
            var bPos = notch + toFeet * 0.17f - side * 0.16f; bPos.y = ChestTop - 0.085f;
            var bRot = Quaternion.Euler(0, yaw, 0) * Quaternion.AngleAxis(62f, Vector3.forward);
            // the model lies with its long side along his body, the tab toward his head, rolled up onto his side
            var bModelRot = Quaternion.Euler(0, yaw - 90f, 0) * Quaternion.AngleAxis(62f, Vector3.right);
            var bEnd = Pad("PadB", p, bPos, bRot, bModelRot, new Vector2(0.08f, 0.115f), skin, pad, print, padModel, false) ?? bPos - side * 0.01f;
            // the AED by hand: the same places for the pads the player sticks on, the chest frame of AedZones (across toward his left)
            _padPoseA = new AedPadPose(aPos + aRot * new Vector3(0, 0.0042f, 0), aModelRot);
            _padPoseB = new AedPadPose(bPos + bRot * new Vector3(0, 0.0042f, 0), bModelRot);
            _chestFrame = new AedChest { Notch = new Vector3(notch.x, ChestTop + 0.02f, notch.z), Across = -side, Down = toFeet, Up = Vector3.up, Radius = (float)AedZones.TorsoRadius / 100f };
            // the leads: from the box's plug down to the mat, around his head, and up to each pad
            var lead = _s.Lit(new Color(0.08f, 0.08f, 0.09f), 0.45f);
            var plug = PropKit.Find(_aed.transform, "LeadOut");
            var socket = plug ? _s.Set.InverseTransformPoint(plug.position) : _s.Set.InverseTransformPoint(_aed.transform.TransformPoint(new Vector3(0.12f, 0.06f, 0.06f)));
            var head = notch - toFeet * 0.4f;
            Lead("LeadA", p, lead, new[]
            {
                socket, new Vector3(socket.x + 0.06f, 0.012f, socket.z + 0.04f),
                new Vector3(aPos.x - 0.04f, 0.012f, aPos.z - 0.12f) + side * 0.12f, aEnd + side * 0.02f, aEnd,
            });
            Lead("LeadB", p, lead, new[]
            {
                socket, new Vector3(socket.x + 0.03f, 0.012f, socket.z + 0.06f),
                new Vector3(head.x - 0.16f, 0.012f, notch.z), new Vector3(head.x + 0.05f, 0.012f, notch.z - side.z * 0.32f),
                bPos - side * 0.06f + new Vector3(0, -0.06f, 0), bEnd,
            });
            // what the AED by hand replaces with its own pads and leads (the bared skin under each pad stays)
            foreach (Transform c in p)
            {
                if (c.name == "PadA" || c.name == "PadB") { foreach (Transform g in c) if (g.name != "Skin") _padStatic.Add(g.gameObject); }
                else _padStatic.Add(c.gameObject);
            }
            _pads.SetActive(false);
        }

        /// <summary>The Blender AED (null without the model): its parts dressed, its lid, light, shock button and label found.</summary>
        GameObject BuildAedModel(Vector3 at)
        {
            var prefab = PropKit.Load(PropKit.Aed);
            if (!prefab) return null;
            var shell = _s.Lit(new Color(0.05f, 0.4f, 0.23f), 0.5f, 0, StudioTextures.Plaster, new Vector2(1.5f, 1.5f), StudioTextures.PlasterNormal, 0.12f); // moulded plastic: a faint texture
            var rubber = _s.Lit(new Color(0.035f, 0.04f, 0.042f), 0.22f, 0, StudioTextures.Fabric, new Vector2(2, 2), StudioTextures.FabricNormal, 0.5f);
            var face = _s.Lit(new Color(0.8f, 0.81f, 0.8f), 0.45f);
            var dark = _s.Lit(new Color(0.03f, 0.03f, 0.035f), 0.5f);
            _ledMat = _s.Glow(new Color(0.25f, 1f, 0.45f), 0f);
            _shockMat = _s.Lit(new Color(0.95f, 0.38f, 0.06f), 0.55f);
            _shockMat.EnableKeyword("_EMISSION");
            _shockBase = new Color(1f, 0.35f, 0.05f);
            _shockMat.SetColor("_EmissionColor", Color.black);
            var dress = new System.Collections.Generic.Dictionary<string, Material>
            {
                ["Body"] = shell, ["Lid"] = shell, ["Bumper"] = rubber, ["Handle"] = rubber, ["Plug"] = rubber,
                ["Panel"] = face, ["LidLabel"] = face, ["LidInner"] = face,
                ["PowerButton"] = _s.Lit(new Color(0.1f, 0.6f, 0.22f), 0.55f), ["ShockButton"] = _shockMat,
                ["PowerRing"] = dark, ["ShockRing"] = dark, ["Socket"] = dark, ["Seam"] = dark, ["Grille"] = _s.Lit(new Color(0.05f, 0.055f, 0.06f), 0.3f),
                ["StatusLed"] = _ledMat, ["PadPack"] = _s.Lit(new Color(0.7f, 0.72f, 0.75f), 0.62f, 0.7f),
            };
            var go = PropKit.Place(_s, prefab, null, null, at, Quaternion.Euler(0, 18, 0), Vector3.one, dress, dark);
            if (!go) return null;
            go.name = "Aed";
            _lid = PropKit.Find(go.transform, "Lid");
            var packT = PropKit.Find(go.transform, "PadPack");
            _padPack = packT ? packT.gameObject : null;
            if (_lid) _lidSign = OpenSign(_lid);
            // the printed parts: the lid's label (the generic heart-and-bolt mark and the name, no maker), the bolt on
            // the shock button, the power symbol, the word by the power button
            var anchor = PropKit.Find(go.transform, "LabelAnchor");
            if (anchor) LidLabel(anchor); // seen only in the moment before the lid opens
            // the lid stands open toward the camera for the rest of the scene: its inside carries the name, the mark and the
            // pads' placement drawing, as a real unit's lid does, so that is the face the rescuer (and the player) reads
            if (_lid) InnerLabel(_lid, PropKit.Find(go.transform, "InnerAnchor"));
            Decal(PropKit.Find(go.transform, "ShockButton"), Pictograms.Bolt, 0.017f);
            var power = PropKit.Find(go.transform, "PowerButton");
            Decal(power, Pictograms.Power, 0.013f);
            if (power) Words(go.transform, power, "전원", new Vector3(0, 0, -0.026f));
            return go;
        }

        /// <summary>Which way about its hinge (local x) the lid lifts its free edge: +1 or -1.</summary>
        static float OpenSign(Transform lid)
        {
            var mf = lid.GetComponent<MeshFilter>();
            return OpenSign(mf && mf.sharedMesh ? mf.sharedMesh.bounds.center : new Vector3(0, 0, 0.08f));
        }

        /// <summary>The opening direction for a lid whose mesh centre (its own space) is <paramref name="free"/>.</summary>
        public static float OpenSign(Vector3 free)
        {
            var lifted = Quaternion.AngleAxis(-30f, Vector3.right) * free;
            return lifted.y > free.y ? -1f : 1f;
        }

        /// <summary>The lid's printed label: the mark on the left, the name beside it (a small world-space canvas, as the partition's notice).</summary>
        void LidLabel(Transform anchor)
        {
            var mark = MiniStudio.Cutout(_s.Lit(Color.white, 0.35f, 0, Pictograms.AedMark), 0.4f);
            _s.Part(PrimitiveType.Quad, "Mark", anchor, new Vector3(0.07f, 0.0004f, 0f), new Vector3(90, 180, 0), new Vector3(0.07f, 0.07f, 1f), mark, false);
            var go = new GameObject("LabelCanvas", typeof(RectTransform));
            go.transform.SetParent(anchor, false);
            go.transform.localPosition = new Vector3(-0.04f, 0.0006f, 0f);
            go.transform.localRotation = Quaternion.Euler(90, 180, 0); // lying on the lid, read from the front (+z)
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = _s.Cam;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(560, 400);
            rt.localScale = Vector3.one * 0.00025f;
            var title = UiKit.Label("Name", rt, "자동심장충격기", 84, new Color(0.08f, 0.09f, 0.1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            title.fontSize = 84; // a print on the unit keeps its size (글자 크기 is for the HUD, as in LookStudio)
            UiKit.At(title.rectTransform, 0, 90, 560, 120);
            var aed = UiKit.Label("Aed", rt, "AED", 120, new Color(0.75f, 0.1f, 0.08f), TextAnchor.MiddleCenter, FontStyle.Bold);
            aed.fontSize = 120;
            UiKit.At(aed.rectTransform, 0, 210, 560, 140);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = MiniStudio.Layer;
        }

        /// <summary>
        /// The print inside the lid (the face toward the camera once it is open): the pads' placement drawing on the left,
        /// the heart-and-bolt mark and the unit's name on the right. Its top runs toward the lid's free edge, so it reads
        /// upright when the lid stands open. On the model's inner card (InnerAnchor), else just under the shell's ceiling.
        /// </summary>
        void InnerLabel(Transform lid, Transform anchor)
        {
            var mf = lid.GetComponent<MeshFilter>();
            var b = mf && mf.sharedMesh ? mf.sharedMesh.bounds : new Bounds(new Vector3(0, 0.01f, 0.084f), new Vector3(0.296f, 0.022f, 0.168f));
            var at = anchor ? lid.InverseTransformPoint(anchor.position) : new Vector3(b.center.x, b.max.y - LidWall, b.center.z);
            var g = new GameObject("InnerLabel");
            g.transform.SetParent(lid, false);
            g.transform.localPosition = at + new Vector3(0, -0.0005f, 0); // a hair off the card, toward the camera
            g.transform.localRotation = InnerFacing(b.center.z);
            g.layer = MiniStudio.Layer;
            var guide = MiniStudio.Cutout(_s.Lit(Color.white, 0.3f, 0, Pictograms.LidGuide), 0.35f);
            _s.Part(PrimitiveType.Quad, "Guide", g.transform, new Vector3(-0.052f, 0, 0), Vector3.zero, new Vector3(0.118f, 0.081f, 1f), guide, false);
            var mark = MiniStudio.Cutout(_s.Lit(Color.white, 0.35f, 0, Pictograms.AedMark), 0.4f);
            _s.Part(PrimitiveType.Quad, "Mark", g.transform, new Vector3(0.062f, 0.024f, 0), Vector3.zero, new Vector3(0.044f, 0.044f, 1f), mark, false);
            var cg = new GameObject("InnerCanvas", typeof(RectTransform));
            cg.transform.SetParent(g.transform, false);
            cg.transform.localPosition = new Vector3(0.062f, -0.028f, -0.0001f); // g space: +x is the viewer's right, +y up the open lid
            var canvas = cg.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = _s.Cam;
            var rt = (RectTransform)cg.transform;
            rt.sizeDelta = new Vector2(440, 200);
            rt.localScale = Vector3.one * 0.00025f;
            var inName = UiKit.Label("Name", rt, "자동심장충격기", 54, new Color(0.08f, 0.09f, 0.1f), TextAnchor.MiddleCenter, FontStyle.Bold); inName.fontSize = 54;
            UiKit.At(inName.rectTransform, 0, 0, 440, 90);
            var inAed = UiKit.Label("Aed", rt, "AED", 78, new Color(0.75f, 0.1f, 0.08f), TextAnchor.MiddleCenter, FontStyle.Bold); inAed.fontSize = 78;
            UiKit.At(inAed.rectTransform, 0, 96, 440, 100);
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = MiniStudio.Layer;
        }

        /// <summary>The lid shell's wall (m), from build_models.py's solidify: the inside ceiling is this far under its top.</summary>
        const float LidWall = 0.0025f;

        /// <summary>
        /// The inner print's turn in the lid's space: its face down (the lid's inside, -y, toward the camera once open) and
        /// its top toward the free edge (the side of the hinge the lid's mesh lies on, <paramref name="freeZ"/>), so the
        /// print is never mirrored whichever way the importer turned the model.
        /// </summary>
        public static Quaternion InnerFacing(float freeZ) => Quaternion.LookRotation(Vector3.up, freeZ >= 0 ? Vector3.forward : Vector3.back);

        /// <summary>The lid's turn when open (in its own space) for a lid whose free edge lies toward <paramref name="freeZ"/>.</summary>
        public static Quaternion LidOpenTurn(float freeZ) => Quaternion.AngleAxis(OpenSign(new Vector3(0, 0.01f, freeZ)) * LidOpen, Vector3.right);

        /// <summary>A small printed word on the panel (beside <paramref name="near"/>, offset in the AED's space).</summary>
        void Words(Transform aed, Transform near, string text, Vector3 offset)
        {
            var r = near.GetComponent<Renderer>();
            var top = r ? r.bounds.center : near.position;
            var go = new GameObject("Print_" + text, typeof(RectTransform));
            go.transform.SetParent(aed, false);
            var local = aed.InverseTransformPoint(top) + offset;
            local.y = PanelTop(aed) + 0.0008f;
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(90, 180, 0);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = _s.Cam;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(200, 80);
            rt.localScale = Vector3.one * 0.00012f;
            var print = UiKit.Label("T", rt, text, 60, new Color(0.1f, 0.11f, 0.12f), TextAnchor.MiddleCenter, FontStyle.Bold); print.fontSize = 60;
            UiKit.At(print.rectTransform, 0, 0, 200, 80);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = MiniStudio.Layer;
        }

        /// <summary>The control panel's top (AED space), from the panel part's bounds.</summary>
        static float PanelTop(Transform aed)
        {
            var panel = PropKit.Find(aed, "Panel");
            var r = panel ? panel.GetComponent<Renderer>() : null;
            return r ? aed.InverseTransformPoint(new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z)).y : 0.08f;
        }

        /// <summary>A printed icon lying on top of a round button (just above its dome's crown).</summary>
        void Decal(Transform button, Texture2D tex, float size)
        {
            if (!button) return;
            var r = button.GetComponent<Renderer>();
            if (!r) return;
            var top = new Vector3(r.bounds.center.x, r.bounds.max.y + 0.0003f, r.bounds.center.z);
            var m = MiniStudio.Cutout(_s.Lit(Color.white, 0.5f, 0, tex), 0.4f);
            var q = _s.Part(PrimitiveType.Quad, "Icon", button, Vector3.zero, Vector3.zero, Vector3.one * size, m, false);
            q.transform.position = top;
            q.transform.rotation = (button.parent ? button.parent.rotation : Quaternion.identity) * Quaternion.Euler(90, 180, 0);
        }

        /// <summary>The stand-in AED of boxes (no model).</summary>
        GameObject BuildAedBoxes(Vector3 at)
        {
            var aedBody = _s.Lit(new Color(0.12f, 0.45f, 0.3f), 0.45f);
            var aedFace = _s.Lit(new Color(0.9f, 0.88f, 0.82f), 0.5f);
            var g = _s.Empty("Aed", null, at, new Vector3(0, 18, 0));
            _s.Part(PrimitiveType.Cube, "Case", g.transform, new Vector3(0, 0.045f, 0), Vector3.zero, new Vector3(0.28f, 0.09f, 0.24f), aedBody);
            _s.Part(PrimitiveType.Cube, "Face", g.transform, new Vector3(0, 0.091f, 0.01f), Vector3.zero, new Vector3(0.24f, 0.004f, 0.17f), aedFace);
            _s.Part(PrimitiveType.Cylinder, "Button", g.transform, new Vector3(0.05f, 0.095f, 0.03f), Vector3.zero, new Vector3(0.05f, 0.004f, 0.05f), _s.Glow(new Color(1f, 0.45f, 0.1f), 2.2f));
            _s.Part(PrimitiveType.Cylinder, "Power", g.transform, new Vector3(-0.07f, 0.095f, 0.03f), Vector3.zero, new Vector3(0.035f, 0.004f, 0.035f), _s.Glow(new Color(0.3f, 1f, 0.5f), 2f));
            return g;
        }

        /// <summary>
        /// A pad on bare skin: the skin where the shirt is pulled aside, then the modelled pad with its placement print
        /// (or, without the model, a thin box with a printed mark). Returns where its lead leaves it (set space; null for the box).
        /// </summary>
        Vector3? Pad(string name, Transform parent, Vector3 pos, Quaternion rot, Quaternion modelRot, Vector2 size, Material skin, Material pad, Material print, GameObject model, bool a)
        {
            var g = _s.Empty(name, parent, pos, Vector3.zero);
            g.transform.localRotation = rot;
            _s.Part(PrimitiveType.Sphere, "Skin", g.transform, new Vector3(0, -0.009f, 0), Vector3.zero, new Vector3(size.x * 1.35f, 0.028f, size.y * 1.4f), skin, false);
            if (model)
            {
                var cable = _s.Lit(new Color(0.08f, 0.08f, 0.09f), 0.45f);
                var dress = new System.Collections.Generic.Dictionary<string, Material>
                {
                    ["Foam"] = _s.Lit(new Color(0.94f, 0.94f, 0.92f), 0.18f, 0, StudioTextures.Fabric, new Vector2(3, 3), StudioTextures.FabricNormal, 0.25f),
                    ["Gel"] = _s.Lit(new Color(0.5f, 0.56f, 0.6f), 0.8f), ["Tab"] = cable, ["Strain"] = cable,
                };
                // on the skin's crown (the patch under it rises 5 mm over the pad's centre); modelRot lies in rot's plane
                var m = PropKit.Place(_s, model, null, parent, pos + rot * new Vector3(0, 0.0042f, 0), modelRot, Vector3.one, dress, pad);
                if (m)
                {
                    var printMat = MiniStudio.Cutout(_s.Lit(Color.white, 0.25f, 0, Pictograms.PadPrint(a)), 0.35f);
                    _s.Part(PrimitiveType.Quad, "Print", m.transform, new Vector3(0, 0.0032f, 0), new Vector3(90, 0, 0), new Vector3(0.1f, 0.068f, 1f), printMat, false);
                    var outT = PropKit.Find(m.transform, "LeadOut");
                    return outT ? _s.Set.InverseTransformPoint(outT.position) : (Vector3?)null;
                }
            }
            _s.Part(PrimitiveType.Cube, "Gel", g.transform, new Vector3(0, 0.0045f, 0), Vector3.zero, new Vector3(size.x, 0.0025f, size.y), pad, false);
            _s.Part(PrimitiveType.Cube, "Mark", g.transform, new Vector3(0, 0.0062f, 0), Vector3.zero, new Vector3(size.x * 0.45f, 0.0008f, size.y * 0.12f), print, false);
            return null;
        }

        /// <summary>A pad's lead through <paramref name="points"/> (set space): one smooth cable (Catmull-Rom, a tube mesh).</summary>
        void Lead(string name, Transform parent, Material mat, Vector3[] points)
        {
            var g = _s.Empty(name, parent, Vector3.zero, Vector3.zero);
            g.AddComponent<MeshFilter>().sharedMesh = _s.Own(MeshKit.Tube(MeshKit.Spline(points, 8), 0.0042f, 10));
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            _s.Take(g, false);
        }

        /// <summary>Where the hands go on the picture, 0..1 from the lower left (the screen's beat ring sits there).</summary>
        public Vector2 ChestOnView => _s.ViewportOf(_chestLocal + new Vector3(0, 0.04f, -0.01f));

        /// <summary>Who presses ("me", "neighbour", "volunteer", "none"), how far down (0..1), the tremble (m) and the gasp (0..1).</summary>
        public void Drive(string who, float press, Vector2 shake, float gasp)
        {
            _who = who ?? "none";
            _press = Mathf.Clamp01(press);
            _shake = shake;
            _gasp = Mathf.Clamp01(gasp);
            if (_cam) _cam.Press(_who == "none" ? 0f : _press, 0.004f); // the view sinks a little with each press
        }

        public void ShowAed(bool box, bool pads)
        {
            if (_aed && _aed.activeSelf != box) _aed.SetActive(box);
            if (_aedRig != null)
            {
                // the AED by hand: its own pads, leads and pack; here only the bared skin under the pads
                _aedRig.Visible = box;
                if (_pads && _pads.activeSelf != pads) _pads.SetActive(pads);
                return;
            }
            if (_pads && _pads.activeSelf != pads) _pads.SetActive(pads);
            if (_padPack && _padPack.activeSelf == pads) _padPack.SetActive(!pads); // the pack is open and empty once they are on
        }

        /// <summary>
        /// Where the AED is in its steps (CprLogic's phase, and whether the shock is done): the lid opens as it is put
        /// down, the status light blinks with each voice prompt (green), holds amber while it analyses, the shock button
        /// glows and the light flashes while it is charged and ready.
        /// </summary>
        public void AedPhase(CprPhase phase, bool done)
        {
            if (phase != _aedPhase || done != _aedDone) { _aedPhase = phase; _aedDone = done; _aedPhaseAt = Time.unscaledTime; }
        }

        /// <summary>The status light's colour and level for a phase at <paramref name="t"/> seconds into it (pure: the tests read it).</summary>
        public static Color LedAt(CprPhase phase, bool done, float t)
        {
            var green = new Color(0.25f, 1f, 0.45f);
            switch (phase)
            {
                case CprPhase.AedPower: return Color.black; // not on yet
                case CprPhase.AedAnalyze: return new Color(1f, 0.7f, 0.15f) * (Mathf.Repeat(t, 0.5f) < 0.3f ? 3f : 0.6f);
                case CprPhase.AedShock: return new Color(1f, 0.3f, 0.08f) * (Mathf.Repeat(t, 0.25f) < 0.12f ? 4f : 0.4f);
                case CprPhase.AedPads: return green * (Mathf.Repeat(t, 1f) < 0.5f ? 2.5f : 0.4f);
                default: return done ? green * (Mathf.Repeat(t, 2f) < 0.15f ? 3f : 0.25f) : Color.black; // on, watching between shocks
            }
        }

        void AnimateAed()
        {
            if (!_aed || !_aed.activeInHierarchy) return;
            float t = Time.unscaledTime - _aedPhaseAt;
            if (_lid)
            {
                // the volunteer opens it as it is put down; it stays open
                float want = _aedPhase == CprPhase.AedPower && t < 0.35f && !_aedDone ? 0f : LidOpen;
                _lidAngle = _reduce ? want : Mathf.MoveTowards(_lidAngle, want, Time.unscaledDeltaTime * 260f);
                _lid.localRotation = Quaternion.AngleAxis(_lidSign * _lidAngle, Vector3.right);
            }
            if (_ledMat) _ledMat.SetColor("_EmissionColor", LedAt(_aedPhase, _aedDone, t));
            if (_shockMat)
            {
                float glow = _aedPhase == CprPhase.AedShock ? (_reduce ? 1.6f : 1.1f + 0.9f * Mathf.Sin(t * 12f)) : 0f;
                _shockMat.SetColor("_EmissionColor", _shockBase * glow);
            }
        }

        /// <summary>How far the lid opens (degrees past shut): back past upright, resting against the handle.</summary>
        public const float LidOpen = 112f;

        // ---------------------------------------------------------------- the AED by hand

        /// <summary>The AED by hand's controls on this unit (made once; null when the unit has no buttons to press).</summary>
        public AedRig AedRig => _aedRig;

        /// <summary>
        /// Makes the AED's real controls handleable (UI/HandsOn/AedRig): the player's own pads and leads take the place of
        /// the drawn ones. separate: the connector lies unplugged beside the unit; damp: the chest has a sweat sheen to
        /// wipe. Null (and nothing changes) without the unit.
        /// </summary>
        public AedRig MakeAedRig(bool separate, bool damp)
        {
            if (_aedRig != null || !_aed) return _aedRig;
            bool was = _aed.activeSelf;
            _aed.SetActive(true); // its parts' places are read from the active hierarchy
            _aedRig = AedRig.Build(_s, _s.Set, _aed.transform, _chestFrame, _padPoseA, _padPoseB, separate, damp, _reduce);
            _aed.SetActive(was);
            if (_aedRig == null) return null;
            _aedRig.Visible = was;
            foreach (var g in _padStatic) if (g) g.SetActive(false);
            if (_padPack) _padPack.SetActive(true);
            return _aedRig;
        }

        /// <summary>The AED framing's field of view and how much of the gap is kept round the unit and the pads' places.</summary>
        public static float AedFov = 40f, AedMargin = 0.14f;
        /// <summary>The AED framing's direction from what it looks at: from above, on his left (our side) and toward his head.</summary>
        public static Vector3 AedFrom = new(0.5f, 1f, -0.3f);

        /// <summary>
        /// The camera eases to frame the AED and his chest together (both pads' places): the unit near, the chest beyond.
        /// Reduce motion: a cut. false: back to the pressing framing.
        /// </summary>
        public void FrameAed(bool on, bool cut = false)
        {
            if (!on || !_aed) { Frame(true, cut); return; }
            var unit = _s.Set.InverseTransformPoint(_aed.transform.position) + Vector3.up * 0.05f;
            var pads = (_padPoseA.Pos + _padPoseB.Pos) * 0.5f;
            var centre = Vector3.Lerp(unit, pads, 0.55f);
            float r = Mathf.Max(Vector3.Distance(centre, unit), Mathf.Max(Vector3.Distance(centre, _padPoseA.Pos), Vector3.Distance(centre, _padPoseB.Pos))) + AedMargin;
            float dist = r / Mathf.Tan(AedFov * 0.5f * Mathf.Deg2Rad);
            var dir = (_chestFrame.Across * AedFrom.x + Vector3.up * AedFrom.y + _chestFrame.Down * AedFrom.z).normalized;
            Go(centre + dir * dist, centre, AedFov, cut || _reduce ? 0f : 1.0f);
        }

        void AnimateTorch()
        {
            if (_handoverAt < 0 || !_torch || _reduce) return;
            float k = StudioCam.Ease(Mathf.Clamp01((Time.unscaledTime - _handoverAt) / 2.4f));
            _torch.intensity = Mathf.Lerp(0f, 6f, k);
            // from beyond his feet, swinging round onto him
            var from = new Vector3(_chestLocal.x + 2.6f, 1.6f, 1.2f);
            var to = new Vector3(_chestLocal.x + 1.6f, 1.7f, 0.6f);
            _torch.transform.localPosition = Vector3.Lerp(from, to, k);
            var aim = Vector3.Lerp(_chestLocal + new Vector3(1.0f, 0f, 0.6f), _chestLocal, k);
            _torch.transform.localRotation = Quaternion.LookRotation(aim - _torch.transform.localPosition, Vector3.up);
        }

        /// <summary>The rescuer for <paramref name="who"/>; the neighbour and the volunteer are only built the first time they take over.</summary>
        Rescuer For(string who)
        {
            switch (who)
            {
                case "me": return _me;
                case "neighbour":
                    if (_neighbour == null && !_triedNeighbour) { _triedNeighbour = true; _neighbour = Rescuer.Make(_s, Neighbour, _chestLocal, BlueJumper); }
                    return _neighbour ?? _me; // 정민's own body if the neighbour's prefab is missing
                case "volunteer":
                    if (_volunteer == null && !_triedVolunteer) { _triedVolunteer = true; _volunteer = Rescuer.Make(_s, Volunteer, _chestLocal, YellowVest); }
                    return _volunteer ?? _me;
                default: return null;
            }
        }

        void Show(Rescuer r)
        {
            if (r == _shown) return;
            if (_me != null) _me.Root.SetActive(r == _me);
            if (_neighbour != null) _neighbour.Root.SetActive(r == _neighbour);
            if (_volunteer != null) _volunteer.Root.SetActive(r == _volunteer);
            _shown = r;
        }

        void LateUpdate()
        {
            AnimateAed();
            AnimateTorch();
            if (!_patient) return;
            var active = For(_who);
            Show(active);
            float drop = _press * Depth;

            // the chest gives under the hands (the chest bone down, its children kept in place), and a gasp lifts it
            if (_pChest)
            {
                float dy = -drop * 0.9f + _gasp * 0.012f;
                if (Mathf.Abs(dy) > 1e-5f)
                {
                    var up = _s.Set.up;
                    _pChest.position += up * dy;
                    foreach (var k in _pChestKids) if (k) k.position -= up * dy;
                }
            }
            // slack: the head rolled a little toward the camera about the spine (LieSlump's 22°, the neck a third)
            if (_pHead && _pNeck && _pChest)
            {
                var axis = (_pHead.position - _pChest.position).normalized;
                _pNeck.rotation = Quaternion.AngleAxis(AiOn.People.UnityPerson.LieHeadRoll / 3f, axis) * _pNeck.rotation;
                _pHead.rotation = Quaternion.AngleAxis(AiOn.People.UnityPerson.LieHeadRoll * 2f / 3f, axis) * _pHead.rotation;
            }

            if (active != null)
            {
                var target = _chestLocal + new Vector3(_shake.x, -drop + _shake.y, 0);
                active.Pose(_s.Set, _s.Set.TransformPoint(target), drop);
            }
        }

        /// <summary>A recolour of a body map's clothes (Hidden/AiOn/HueSwap's window, target and optional map regions, linear values).</summary>
        public struct Recolor
        {
            public float FromHue, HueWidth, MinSat, MaxSat, MinVal, MaxVal, ToHue, SatScale, SatAdd, ValScale, ValAdd;
            /// <summary>Map regions (u min, v min, u max, v max): when RectA has area only pixels in A, or in B under MaxValB, change.</summary>
            public Vector4 RectA, RectB;
            public float MaxValB;
            /// <summary>Up to four v positions of silver bands (reflective tape) inside the changed pixels, BandHalf wide each way.</summary>
            public Vector4 Bands;
            public float BandHalf;
        }

        /// <summary>A kneeling rescuer: the knees on the floor by his flank, the trunk leaning over the chest, the arms reaching by IK.</summary>
        sealed class Rescuer
        {
            public GameObject Root;
            float _lean, _trunk;
            Transform _hips, _spine, _neck;
            Transform _lUp, _lLo, _lHand, _rUp, _rLo, _rHand;
            Transform _lMid, _lIdx, _lPinky, _rMid, _rIdx, _rPinky;
            Transform[] _topFingers; // the top (right) hand's finger joints, proximal to distal
            Leg _lLeg, _rLeg;
            Vector3 _base;

            /// <summary>One leg's bones and where it kneels.</summary>
            sealed class Leg
            {
                public Transform Thigh, Calf, Foot, Toes;
                public Vector3 Knee, Ankle; // set space, on the floor

                public static Leg Of(Animator an, bool left)
                {
                    var l = new Leg
                    {
                        Thigh = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg),
                        Calf = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg),
                        Foot = an.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot),
                        Toes = an.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes),
                    };
                    return l.Thigh && l.Calf && l.Foot ? l : null;
                }

                /// <summary>The knee down on its spot, the shin back along the floor, the top of the foot flat behind it.</summary>
                public void Kneel(Transform set, Vector3 fwd, Vector3 up)
                {
                    var knee = set.TransformPoint(Knee);
                    Arm(Thigh, Calf, Foot, set.TransformPoint(Ankle), knee + fwd * 0.4f);
                    if (!Toes) return;
                    var want = (-fwd * Mathf.Cos(24f * Mathf.Deg2Rad) - up * Mathf.Sin(24f * Mathf.Deg2Rad)).normalized;
                    var have = Toes.position - Foot.position;
                    if (have.sqrMagnitude > 1e-8f) Foot.rotation = Quaternion.FromToRotation(have, want) * Foot.rotation;
                }
            }

            public static Rescuer Make(MiniStudio s, string preset, Vector3 chest, Recolor? hue)
            {
                // kneeling at his right side (-z), facing across him (+z)
                var an = s.Puppet(preset, Vector3.zero, 0f);
                if (!an) return null;
                var r = new Rescuer { Root = an.transform.parent.parent.gameObject };
                r._hips = an.GetBoneTransform(HumanBodyBones.Hips);
                r._spine = an.GetBoneTransform(HumanBodyBones.Spine);
                r._neck = an.GetBoneTransform(HumanBodyBones.Neck);
                r._lUp = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); r._lLo = an.GetBoneTransform(HumanBodyBones.LeftLowerArm); r._lHand = an.GetBoneTransform(HumanBodyBones.LeftHand);
                r._rUp = an.GetBoneTransform(HumanBodyBones.RightUpperArm); r._rLo = an.GetBoneTransform(HumanBodyBones.RightLowerArm); r._rHand = an.GetBoneTransform(HumanBodyBones.RightHand);
                r._lMid = an.GetBoneTransform(HumanBodyBones.LeftMiddleProximal); r._lIdx = an.GetBoneTransform(HumanBodyBones.LeftIndexProximal); r._lPinky = an.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
                r._rMid = an.GetBoneTransform(HumanBodyBones.RightMiddleProximal); r._rIdx = an.GetBoneTransform(HumanBodyBones.RightIndexProximal); r._rPinky = an.GetBoneTransform(HumanBodyBones.RightLittleProximal);
                r._topFingers = new[]
                {
                    an.GetBoneTransform(HumanBodyBones.RightIndexProximal), an.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
                    an.GetBoneTransform(HumanBodyBones.RightRingProximal), an.GetBoneTransform(HumanBodyBones.RightLittleProximal),
                    an.GetBoneTransform(HumanBodyBones.RightIndexIntermediate), an.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate),
                    an.GetBoneTransform(HumanBodyBones.RightRingIntermediate), an.GetBoneTransform(HumanBodyBones.RightLittleIntermediate),
                };
                r._lLeg = Leg.Of(an, true); r._rLeg = Leg.Of(an, false);
                if (!r._hips || !r._spine || !r._lUp || !r._rUp || !r._lLo || !r._rLo || !r._lHand || !r._rHand || !r._lMid || !r._rMid || r._lLeg == null || r._rLeg == null)
                { Object.Destroy(r.Root); return null; }

                // measure the standing body, then kneel: the hips where the legs on the floor and the straight arms agree
                var shoulders = (r._lUp.position + r._rUp.position) * 0.5f;
                var hipJoints = (r._lLeg.Thigh.position + r._rLeg.Thigh.position) * 0.5f;
                float trunk = Vector3.Distance(hipJoints, shoulders);
                float arm = Vector3.Distance(r._lUp.position, r._lLo.position) + Vector3.Distance(r._lLo.position, r._lHand.position); // to the wrist
                float half = Vector3.Distance(r._lUp.position, r._rUp.position) * 0.5f;
                float thigh = Vector3.Distance(r._lLeg.Thigh.position, r._lLeg.Calf.position);
                float shin = Vector3.Distance(r._lLeg.Calf.position, r._lLeg.Foot.position);
                const float kneeY = 0.055f, ankleY = 0.075f;
                // the shoulders over the lower wrist (WristFor: back from the heel and up by the hand); the knees come up
                // against his right side, about 0.2 m from the middle of his chest
                var wrist = WristFor(chest, Fingers(Vector3.forward, Vector3.up));
                var k = StudioMath.Kneel(trunk, arm, half, thigh, wrist.y, 0.21f - (chest.z - wrist.z), kneeY);
                r._lean = k.Lean; r._trunk = trunk;
                float hipNow = s.Set.InverseTransformPoint(hipJoints).y;
                float hipBack = s.Set.InverseTransformPoint(hipJoints).z - s.Set.InverseTransformPoint(r.Root.transform.position).z;
                r._base = new Vector3(chest.x, k.HipHeight - hipNow, wrist.z - k.Back - hipBack);
                r.Root.transform.localPosition = r._base;
                // the knees on the floor in front of the hip joints, a little apart; the shins back along the floor
                foreach (var leg in new[] { r._lLeg, r._rLeg })
                {
                    var hj = s.Set.InverseTransformPoint(leg.Thigh.position);
                    float sideways = (hj.x - chest.x) * 1.5f;
                    leg.Knee = new Vector3(chest.x + sideways, kneeY, hj.z + k.KneeForward);
                    float flat = Mathf.Sqrt(Mathf.Max(0.01f, shin * shin - (ankleY - kneeY) * (ankleY - kneeY)));
                    leg.Ankle = new Vector3(chest.x + sideways * 1.15f, ankleY, leg.Knee.z - flat);
                }

                if (hue.HasValue) Recolour(s, an.gameObject, hue.Value);
                s.HairFromAbove(an.gameObject);
                return r;
            }

            public void Pose(Transform set, Vector3 heel, float drop)
            {
                var root = Root.transform;
                // a press comes mostly from the hips (the trunk hinges further forward, the knees stay put), a little from
                // the whole body sinking; the arms stay straight either way
                root.localPosition = _base + Vector3.down * (drop * 0.35f);
                float cos = Mathf.Cos(_lean * Mathf.Deg2Rad) - drop * 0.65f / _trunk;
                float lean = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
                var right = root.right;
                var fwd = root.forward;
                var up = Vector3.up;
                // the trunk leans from the hip joints (the pelvis turns), then the legs reach back to the knees on the floor
                _hips.rotation = Quaternion.AngleAxis(lean, right) * _hips.rotation;
                _lLeg.Kneel(set, fwd, up);
                _rLeg.Kneel(set, fwd, up);
                if (_neck) _neck.rotation = Quaternion.AngleAxis(12f, right) * _neck.rotation; // looks down at the hands

                // the heel of the left hand on the spot, the right hand stacked straight on top of it, fingers raised
                var fingers = Fingers(fwd, up);
                var lowerHeel = heel;
                var upperHeel = heel + up * 0.027f + fwd * 0.004f;
                Arm(_lUp, _lLo, _lHand, WristFor(lowerHeel, fingers), _lUp.position + right * -0.45f - fwd * 0.25f);
                Arm(_rUp, _rLo, _rHand, WristFor(upperHeel, fingers), _rUp.position + right * 0.45f - fwd * 0.25f);
                Orient(_lLo, _lHand, _lMid, _lIdx, _lPinky, fingers, right);   // left thumb to the right
                Orient(_rLo, _rHand, _rMid, _rIdx, _rPinky, fingers, -right);  // right thumb to the left
                // the top hand's fingers curl down over the lower hand's back (interlaced)
                var bend = Quaternion.AngleAxis(TopCurl, right);
                foreach (var f in _topFingers)
                    if (f) f.rotation = bend * f.rotation;
            }

            /// <summary>Where the fingers point: across him, raised by the bent-back wrist.</summary>
            static Vector3 Fingers(Vector3 fwd, Vector3 up) => (fwd * Mathf.Cos(WristUp * Mathf.Deg2Rad) + up * Mathf.Sin(WristUp * Mathf.Deg2Rad)).normalized;

            /// <summary>The wrist joint for a heel of the hand at <paramref name="heel"/>: a little back along the fingers and up by the hand's thickness.</summary>
            static Vector3 WristFor(Vector3 heel, Vector3 fingers) => heel - fingers * 0.03f + Vector3.up * 0.028f;

            /// <summary>Two-bone reach: <paramref name="up"/> and <paramref name="lo"/> turned so <paramref name="end"/> meets <paramref name="target"/>, the middle joint bent toward <paramref name="pole"/>.</summary>
            static void Arm(Transform up, Transform lo, Transform end, Vector3 target, Vector3 pole)
            {
                float la = Vector3.Distance(up.position, lo.position), lb = Vector3.Distance(lo.position, end.position);
                var mid = StudioMath.Elbow(up.position, target, la, lb, pole, out _);
                up.rotation = Quaternion.FromToRotation(lo.position - up.position, mid - up.position) * up.rotation;
                lo.rotation = Quaternion.FromToRotation(end.position - lo.position, target - lo.position) * lo.rotation;
            }

            /// <summary>Turns the hand palm down, fingers along <paramref name="fingers"/>, thumb toward <paramref name="thumb"/>; the turn about the forearm goes into the forearm.</summary>
            static void Orient(Transform lo, Transform hand, Transform mid, Transform idx, Transform pinky, Vector3 fingers, Vector3 thumb)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    var f = (mid.position - hand.position).normalized;
                    var s = idx && pinky ? (idx.position - pinky.position).normalized : Vector3.Cross(f, Vector3.up);
                    var want = Quaternion.LookRotation(fingers, Vector3.Cross(fingers, thumb));
                    var have = Quaternion.LookRotation(f, Vector3.Cross(f, s));
                    var delta = want * Quaternion.Inverse(have);
                    if (pass == 0) lo.rotation = StudioMath.Twist(delta, hand.position - lo.position) * lo.rotation;
                    else hand.rotation = delta * hand.rotation;
                }
            }

            static Material _hueMat;

            /// <summary>The clothes recoloured (the body map through Hidden/AiOn/HueSwap into a texture the studio owns, at the map's own size).</summary>
            static void Recolour(MiniStudio s, GameObject body, Recolor hue)
            {
                if (!_hueMat)
                {
                    var sh = Resources.Load<Shader>("Shaders/AiOnHueSwap");
                    if (!sh) return;
                    _hueMat = StudioShared.Keep(new Material(sh), "HueSwap");
                }
                foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mats = smr.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (!m || !m.name.EndsWith("_body") || !m.HasProperty("_BaseMap")) continue;
                        var src = m.GetTexture("_BaseMap");
                        if (!src) continue;
                        var rt = new RenderTexture(Mathf.Clamp(src.width, 64, 2048), Mathf.Clamp(src.height, 64, 2048), 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                        { useMipMap = true, autoGenerateMips = true, name = "ClothesRecolour", anisoLevel = 4 };
                        rt.Create();
                        _hueMat.SetFloat("_FromHue", hue.FromHue);
                        _hueMat.SetFloat("_HueWidth", hue.HueWidth);
                        _hueMat.SetFloat("_MinSat", hue.MinSat);
                        _hueMat.SetFloat("_MaxSat", hue.MaxSat);
                        _hueMat.SetFloat("_MinVal", hue.MinVal);
                        _hueMat.SetFloat("_MaxVal", hue.MaxVal);
                        _hueMat.SetFloat("_ToHue", hue.ToHue);
                        _hueMat.SetFloat("_SatScale", hue.SatScale);
                        _hueMat.SetFloat("_SatAdd", hue.SatAdd);
                        _hueMat.SetFloat("_ValScale", hue.ValScale);
                        _hueMat.SetFloat("_ValAdd", hue.ValAdd);
                        bool rects = hue.RectA.z > hue.RectA.x;
                        _hueMat.SetFloat("_UseRects", rects ? 1f : 0f);
                        _hueMat.SetVector("_RectA", hue.RectA);
                        _hueMat.SetVector("_RectB", hue.RectB);
                        _hueMat.SetFloat("_MaxValB", hue.MaxValB);
                        _hueMat.SetVector("_BandV", hue.Bands);
                        _hueMat.SetFloat("_BandHalf", hue.BandHalf);
                        Graphics.Blit(src, rt, _hueMat);
                        s.Own(rt);
                        var copy = s.Own(new Material(m) { name = m.name + "_recolour" });
                        copy.SetTexture("_BaseMap", rt);
                        mats[i] = copy;
                        changed = true;
                    }
                    if (changed) smr.sharedMaterials = mats;
                }
            }

        }
    }
}

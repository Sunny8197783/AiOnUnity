// IStageFx on the Unity host: the held camera of a staged moment (cut or blend, slow push, handheld drift), the letterbox
// and hidden HUD, the controls held for as long as the hold lasts, the player's body hidden, stand-in bodies, level
// states drawn for the hold only, and (UnityStageFx.Dressing.cs) the soft lights, the focus pull and the spoken line.
// One per story host, a child of it (a title return destroys it with the host), made on first use and found by the
// Stage facade through Stage.Provider, which is installed here when play mode starts. FakeStoryHost never gets one.
//
// Time is unscaled throughout: a judgement's slowed world (DecisionMoment) does not slow the camera, the line or a beat.
// The camera is written to the rig in LateUpdate before PlayerCameraRig reads it (execution order), every frame, so:
//   - TalkFacing finds the camera overridden and not its own, and leaves it (TalkFacing.RigFree). It still turns the
//     speaker's body toward the player and moves their mouth, which a staged talk wants; the stand-in it walks in for a
//     speaker with no body near the player is taken out again here (a held frame shows only who the scene placed);
//   - a StoryCine.Play inside a hold takes the camera while it is Busy and the held shot is back the frame it ends;
//   - ctx.Modal switching the controls on in its finally frees nothing: the stage keeps its own InputGate hold;
//   - the letterbox hides the HUD, but not the toasts: a fact shown as a toast between two staged talks must be read, so
//     the overlay's toast list is switched back on for as long as the hold lasts (a cutscene inside it hides them again).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Levels;
using AiOn.People;
using AiOn.Player;
using AiOn.Settings;
using AiOn.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AiOn.Story
{
    [DefaultExecutionOrder(-60)]
    public sealed partial class UnityStageFx : MonoBehaviour, IStageFx
    {
        // ------------------------------------------------------------------ one per host

        static readonly Dictionary<int, UnityStageFx> ByHost = new Dictionary<int, UnityStageFx>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Install()
        {
            ByHost.Clear();
            Stage.ResetStatics();
            Stage.Provider = Resolve;
            Stage.PresentSink = StagePresentLink.Apply;
            Stage.Log = (what, e) => Debug.LogWarning(e != null ? what + ": " + e : what);
        }

        /// <summary>
        /// The real game's context never has the host as its engine: StoryDirector wraps it (DirectorEngine /
        /// DirectorEngineFx, so ctx.goto drops what is in hand). Its Ui is the raw host, so that is asked too.
        /// Under FakeStoryHost both are the fake, and there is no stage.
        /// </summary>
        internal static IStageFx Resolve(StoryContext ctx)
        {
            if (ctx == null) return null;
            var host = ctx.Engine as UnityStoryHost;
            if (!host) host = ctx.Ui as UnityStoryHost;
            return host ? For(host) : null;
        }

        /// <summary>The stage effects of a host (made on first use); null for a destroyed host.</summary>
        public static UnityStageFx For(UnityStoryHost host)
        {
            if (!host) return null;
            int id = host.GetInstanceID();
            if (ByHost.TryGetValue(id, out var fx) && fx) return fx;
            var go = new GameObject("StageFx");
            go.transform.SetParent(host.transform, false);
            fx = go.AddComponent<UnityStageFx>();
            fx.Host = host;
            fx._generation = TitleReturn.Generation;
            host.LevelEntered += fx.OnLevelEntered;
            ByHost[id] = fx;
            return fx;
        }

        public UnityStoryHost Host { get; private set; }
        int _generation; // the title return this was made under: a host left behind by '메인 메뉴로' stages nothing more

        // ------------------------------------------------------------------ IStageFx: state of the world

        public bool Ready => this && Host && _generation == TitleReturn.Generation && Host.isActiveAndEnabled && Host.LevelId != null && !Host.Loading
            && Host.cameraRig && Host.cameraRig.cam;

        public int Epoch { get; private set; }

        /// <summary>A hold is on.</summary>
        public bool Holding => _on;

        readonly Dictionary<string, Transform> _npcs = new Dictionary<string, Transform>();
        readonly HashSet<string> _noNpc = new HashSet<string>();
        readonly Dictionary<string, Transform> _objects = new Dictionary<string, Transform>();

        public bool TryResolve(string id, out StageFrame frame)
        {
            frame = default;
            if (!Host || string.IsNullOrEmpty(id)) return false;
            if (id == "player") { frame = new StageFrame(Host.PlayerX, Host.PlayerY, Host.PlayerZ, Host.PlayerYaw); return true; }
            string kind = null, name = id;
            int i = id.IndexOf(':');
            if (i > 0) { kind = id.Substring(0, i); name = id.Substring(i + 1); }
            if (kind == "actor") return false; // the facade knows its own actors
            if (kind == "obj") return FromTransform(SceneObject(name), out frame);
            if (kind == null || kind == "point")
            {
                foreach (var p in Host.Points)
                    if (p != null && p.Id == name) { frame = new StageFrame(p.X, p.Y, p.Z); return true; }
            }
            if (kind == null || kind == "npc")
            {
                if (FromTransform(NpcTransform(name), out frame)) return true;
            }
            if (kind == null || kind == "spawn")
            {
                if (Host.TryGetSpawn(name, out var x, out var y, out var z, out var yaw)) { frame = new StageFrame(x, y, z, yaw); return true; }
            }
            return false;
        }

        /// <summary>Every id this host or the engine can answer (the QA runner resolves shots with it).</summary>
        public StageFrame? Find(string id) => TryResolve(id, out var f) ? f : StageMath.Find(Host, id);

        static bool FromTransform(Transform t, out StageFrame frame)
        {
            frame = default;
            if (!t) return false;
            var p = t.position;
            frame = new StageFrame(p.x, p.y, -p.z, -t.eulerAngles.y * Mathf.Deg2Rad);
            return true;
        }

        /// <summary>A named NPC's root, hidden or shown (the host scans the scene for it: asked once per level, misses too).</summary>
        Transform NpcTransform(string name)
        {
            if (_npcs.TryGetValue(name, out var t)) { if (t) return t; _npcs.Remove(name); }
            if (_noNpc.Contains(name)) return null;
            var up = Host.Npc(name) as UnityPerson;
            if (up != null && up.Root) { _npcs[name] = up.Root.transform; return up.Root.transform; }
            _noNpc.Add(name);
            return null;
        }

        Transform SceneObject(string name)
        {
            if (_objects.TryGetValue(name, out var t) && t) return t;
            var go = GameObject.Find(name);
            if (!go) return null;
            _objects[name] = go.transform;
            return go.transform;
        }

        internal static Vector3 ToUnity(double[] p) => LevelLayout.ToUnity((float)p[0], (float)p[1], (float)p[2]);

        // ------------------------------------------------------------------ the hold

        bool _on, _gate, _hidePlayer, _suspended;
        int _genAtBegin;
        Func<bool> _busy;
        bool _prevOverride, _prevCinematic, _prevBodyHidden, _keepOverride;
        Vector3 _prevPos, _prevTarget;
        float _prevFov;

        public void Begin(StageBegin options)
        {
            if (!Ready) return;
            if (_on) { if (options?.Busy != null) _busy = options.Busy; return; }
            var rig = Host.cameraRig;
            _on = true;
            _genAtBegin = TitleReturn.Generation;
            _busy = options?.Busy;
            _hidePlayer = options == null || options.HidePlayer;
            _prevOverride = rig.overrideActive; _prevPos = rig.overridePosition; _prevTarget = rig.overrideTarget; _prevFov = rig.overrideFov;
            // A camera already overridden is put back only when a cutscene holds its last frame. Otherwise it is a talk
            // shot on its way out (TalkFacing hands back 0.15 s after a dialog): TalkFacing finds the camera no longer
            // its own and lets go, so putting its shot back at the end would leave the view stuck on it for good.
            _keepOverride = _prevOverride && Truthy(options?.Held);
            _prevBodyHidden = _keepOverride && rig.forceBodyHidden;
            _prevCinematic = GameHud.Cinematic;
            // the stage's own hold on the controls: counted, so a talk's or a card's release inside the hold leaves it.
            // Whether the player was free before it is kept: code inside the hold that samples ControlsEnabled (it reads
            // false all through the hold) and "puts back" what it found leaves the host's own hold on (StoryCine.Play,
            // HandsOn, ExtinguisherScene.Run3D, Cutscenes.ElderScene); End lets that go when the player was free.
            _controlsWereFree = !InputGate.Blocked;
            InputGate.Hold(); _gate = true;
            if (Host.overlay && !GameHud.Cinematic) Host.overlay.SetCinematic(true);
            _toasts = Host.overlay ? FindDeep(Host.overlay.transform, OverlayToasts) : null;
            _cam = null; _now = null; _from = null; _blendT = 1; _suspended = false;
        }

        /// <summary>The name of StoryOverlay's toast list (its letterbox switches the list off with the rest of the HUD).</summary>
        public const string OverlayToasts = "Toasts";
        Transform _toasts;

        static Transform FindDeep(Transform root, string name)
        {
            if (!root) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDeep(root.GetChild(i), name);
                if (found) return found;
            }
            return null;
        }

        public void End()
        {
            // the dressing goes whether or not a camera was held (Stage.Clear outside a hold)
            for (int i = 0; i < _lamps.Length; i++) LampOff(i, 0.3f);
            Line(null, null, 0);
            Focus(null, 0, 0);
            StatesBack();
            PlayerBack();
            if (!_on) return;
            _on = false; _cam = null; _now = null; _from = null; _busy = null; _suspended = false;
            var rig = Host ? Host.cameraRig : null;
            if (rig)
            {
                rig.forceBodyHidden = _prevBodyHidden;
                BodyOut(false);
                if (_keepOverride) { rig.overrideActive = true; rig.overridePosition = _prevPos; rig.overrideTarget = _prevTarget; rig.overrideFov = _prevFov; }
                else
                {
                    // the rig eases out of the last frame by itself (a cut under reduce motion); from far away or behind a
                    // wall that ease would fly through the set, so the next frame cuts instead
                    if (rig.cam && CutOnExit(rig.cam.transform.position)) _cutOut = 2;
                    rig.overrideActive = false;
                }
            }
            if (Host && Host.overlay && !_prevCinematic) Host.overlay.SetCinematic(false);
            else if (_toasts && _toasts.gameObject.activeSelf) _toasts.gameObject.SetActive(false); // a held cutscene frame goes on: hidden as it had them
            _toasts = null;
            bool free = _controlsWereFree && _gate && _genAtBegin == TitleReturn.Generation;
            _controlsWereFree = false;
            LetGoOfControls();
            // the player was free when the hold began: a host hold something inside it left behind goes too (a no-op
            // when there is none; a stale host takes none)
            if (free && Host && InputGate.Blocked) Host.SetControls(true);
        }

        bool _controlsWereFree;
        int _cutOut;

        /// <summary>The held eye is too far from the player's eye, or a wall is between them: end the hold on a cut.</summary>
        bool CutOnExit(Vector3 eye)
        {
            if (!Host || !Host.player) return false;
            var head = Host.player.transform.position + Vector3.up * 1.6f;
            if (StageMath.ExitCuts((head - eye).magnitude, false)) return true;
            var to = head - eye;
            float d = to.magnitude;
            if (d < 0.5f) return false;
            // stop short of the head: the player's own capsule is there
            return Physics.Raycast(eye, to / d, d - 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// The stage's hold on the controls is let go only in the run it was taken in: a title return clears every hold
        /// first, and a late release would take the new title's hold instead of its own.
        /// </summary>
        void LetGoOfControls()
        {
            if (!_gate) return;
            _gate = false;
            if (_genAtBegin == TitleReturn.Generation) InputGate.Release();
        }

        // ------------------------------------------------------------------ the camera

        StageCam _cam;
        StagePose _from, _now;
        float _blendT = 1, _blendDur = 1;
        string _ease = "inout";
        double _shotT;

        public StagePose Now => _now != null ? _now.Clone() : _cam != null ? StageMath.PoseAt(_cam, 0, Still) : null;

        bool Still => Host && Host.ReduceMotion;

        public void Camera(StageCam cam, double blendSeconds, string ease)
        {
            if (!_on || cam == null || cam.Base == null || !Host || !Host.cameraRig) return;
            if (blendSeconds > 0 && !Still)
            {
                _from = _now != null ? _now.Clone() : PoseOnScreen(cam.Base);
                _blendT = _from != null ? 0 : 1;
                _blendDur = Mathf.Max(0.05f, (float)blendSeconds);
                _ease = ease ?? "inout";
            }
            else { _from = null; _blendT = 1; }
            _cam = cam;
            _shotT = 0;
            // On the rig at once, not at the next LateUpdate: a talk opened in the same frame as the hold must find the
            // camera taken (TalkFacing.RigFree), or it would start its own shoulder shot and push the unseen player back.
            Drive(0);
        }

        /// <summary>The picture on screen now as a pose (story frame), looking as far as the new shot's subject is.</summary>
        StagePose PoseOnScreen(StagePose toward)
        {
            var c = Host.cameraRig.cam;
            if (!c) return null;
            var t = c.transform;
            float d = Mathf.Max(1f, Vector3.Distance(t.position, ToUnity(toward.Target)));
            var look = t.position + t.forward * d;
            return new StagePose(new double[] { t.position.x, t.position.y, -t.position.z }, new double[] { look.x, look.y, -look.z }, c.fieldOfView);
        }

        public void HidePlayer(bool hidden) => _hidePlayer = hidden;

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); // a hitch does not jump the blend
            if (_cutOut > 0)
            {
                // the rig started its ease out of the held frame last frame: finish it at once (a cut)
                _cutOut--;
                if (!_on && Host && Host.cameraRig) Host.cameraRig.BlendFrom(Vector3.zero, Quaternion.identity, 0f, 0f);
            }
            TickDressing(dt);
            TickActors(dt);
            SweepStandIns();
            Drive(dt);
        }

        /// <summary>The held shot dt seconds on, written to the rig (PlayerCameraRig reads it later in the frame).</summary>
        void Drive(float dt)
        {
            if (!_on || _cam == null || !Host) return;
            var rig = Host.cameraRig;
            if (!rig) return;
            if (IsBusy()) { _suspended = true; return; } // a cutscene inside the hold: its camera, its bars
            if (_suspended) { _suspended = false; _from = null; _blendT = 1; } // it ended: straight back on the held shot
            _shotT += dt;
            var pose = StageMath.PoseAt(_cam, _shotT, Still);
            if (_blendT < 1f && _from != null)
            {
                _blendT = Mathf.Min(1f, _blendT + dt / _blendDur);
                pose = StageMath.Blend(_from, pose, _blendT, _ease);
            }
            _now = pose;
            rig.overrideActive = true;
            rig.overridePosition = ToUnity(pose.Eye);
            rig.overrideTarget = ToUnity(pose.Target);
            rig.overrideFov = (float)pose.Fov;
            rig.forceBodyHidden = _hidePlayer || _prevBodyHidden;
            BodyOut(_hidePlayer);
            if (Host.overlay && !GameHud.Cinematic) Host.overlay.SetCinematic(true); // lifted by a cutscene that ended inside the hold
            if (_toasts && !_toasts.gameObject.activeSelf) _toasts.gameObject.SetActive(true);
        }

        bool _bodyOff;

        /// <summary>
        /// The player's own body out of the held picture altogether, as a cutscene takes it out (IStoryEngine.SetModelHidden):
        /// the rig's forceBodyHidden alone keeps its shadow, and a shadow with nobody casting it would lie in the shot.
        /// Put back only if the stage took it out (a held cutscene frame had it out already). Checked every frame: a
        /// cutscene that ended inside the hold switched the body back on.
        /// </summary>
        void BodyOut(bool hide)
        {
            var rig = Host ? Host.cameraRig : null;
            var body = rig ? rig.body : null;
            if (hide)
            {
                if (body && body.activeSelf) { body.SetActive(false); _bodyOff = true; }
                return;
            }
            if (!_bodyOff) return;
            _bodyOff = false;
            if (Host) Host.SetModelHidden(false); // on again as the view has it (third person only)
        }

        bool IsBusy() => Truthy(_busy);

        static bool Truthy(Func<bool> f)
        {
            if (f == null) return false;
            try { return f(); } catch (Exception) { return false; }
        }

        // ------------------------------------------------------------------ the player's place, the level's states

        bool _placed;
        double _px, _py, _pz, _pyaw;
        Vector3 _placedAt; // where the stage last put the player (Unity frame)

        public void PlacePlayer(double x, double y, double z, double yaw)
        {
            if (!Host || !Host.player) return;
            if (!_placed) { _placed = true; _px = Host.PlayerX; _py = Host.PlayerY; _pz = Host.PlayerZ; _pyaw = Host.PlayerYaw; }
            // on the floor under the place, as bodies are (a point id may sit at waist height)
            var at = OnFloor(LevelLayout.ToUnity((float)x, (float)y, (float)z), Host.player.transform);
            Host.TeleportTo(at.x, at.y, -at.z, yaw);
            _placedAt = Host.player.transform.position;
        }

        /// <summary>
        /// Back to where the player was before the first StandAt, but only if they are still where the stage put them:
        /// a teleport the story made inside the hold (Engine.TeleportTo, a Goto) wins.
        /// </summary>
        void PlayerBack()
        {
            if (!_placed) return;
            _placed = false;
            if (!Host || !Host.player) return;
            var now = Host.player.transform.position;
            if (!StageMath.StillWhereLeft(now.x - _placedAt.x, now.y - _placedAt.y, now.z - _placedAt.z)) return;
            Host.TeleportTo(_px, _py, _pz, _pyaw);
        }

        readonly Dictionary<string, JToken> _stateBefore = new Dictionary<string, JToken>();
        readonly Dictionary<string, JToken> _stateDrawn = new Dictionary<string, JToken>();

        public void State(string key, JToken value)
        {
            if (!Host || Host.LevelId == null || key == null) return;
            if (value == null) { StateBack(key, null); return; }
            if (!_stateBefore.ContainsKey(key))
            {
                var before = StateNow(key);
                if (before == null) Debug.LogWarning($"[stage] {Host.LevelId}: state '{key}' has no value to put back after the shot (it stays as the shot set it)");
                _stateBefore[key] = before;
            }
            _stateDrawn[key] = value.DeepClone();
            Host.ApplyLevelState(key, value);
        }

        public void StateBack(string key, JToken truth)
        {
            if (!Host || Host.LevelId == null || key == null) return;
            if (!_stateBefore.TryGetValue(key, out var was)) return;
            _stateBefore.Remove(key);
            _stateDrawn.TryGetValue(key, out var drawn);
            _stateDrawn.Remove(key);
            Host.LevelStateNow.TryGetValue(key, out var now);
            var back = StageMath.StateToPutBack(was, drawn, now, truth);
            if (back != null) Host.ApplyLevelState(key, back);
        }

        /// <summary>What the level shows for a key now: the state applied last, else the level's default (StoryContext.LevelDefaults).</summary>
        JToken StateNow(string key)
        {
            if (Host.LevelStateNow.TryGetValue(key, out var v) && v != null) return v.DeepClone();
            if (StoryContext.LevelDefaults.TryGetValue(Host.LevelId, out var d) && d.TryGetValue(key, out var dv) && dv != null) return dv.DeepClone();
            return null;
        }

        void StatesBack()
        {
            if (_stateBefore.Count == 0) return;
            var keys = new List<string>(_stateBefore.Keys);
            foreach (var k in keys) StateBack(k, null);
            _stateBefore.Clear(); _stateDrawn.Clear();
        }

        // ------------------------------------------------------------------ waits (real seconds)

        readonly List<(double left, TaskCompletionSource<bool> done)> _waits = new List<(double, TaskCompletionSource<bool>)>();

        public Task Wait(double seconds)
        {
            if (seconds <= 0) return Task.CompletedTask;
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _waits.Add((seconds, tcs));
            return tcs.Task;
        }

        // the staged line being waited for: Space / Enter / a click finishes it (StageMath.LineSkips)
        TaskCompletionSource<bool> _lineDone;
        double _lineFor, _lineShown, _otherKeysAgo = 99;

        public Task WaitLine(double seconds)
        {
            if (seconds <= 0) return Task.CompletedTask;
            _lineDone?.TrySetResult(true); // a new line ends the wait for the one before it
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _lineDone = tcs; _lineFor = seconds; _lineShown = 0;
            return tcs.Task;
        }

        void TickLineWait(double dt)
        {
            // a talk, a screen or a cutscene had the keys: the press that closed it must not also skip the line
            bool others = StoryOverlay.TalkOpen || UiScreen.OpenCount > 0 || IsBusy();
            _otherKeysAgo = others ? 0 : _otherKeysAgo + dt;
            if (_lineDone == null) return;
            _lineShown += dt;
            bool done = _lineShown >= _lineFor;
            if (!done && StageMath.LineSkips(true, _lineShown, InputGate.Blocked, _otherKeysAgo) && SkipPressed())
            {
                done = true;
                Line(null, null, 0); // the plate fades now
            }
            if (!done) return;
            var tcs = _lineDone; _lineDone = null;
            tcs.TrySetResult(true);
        }

        static bool SkipPressed()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) return true;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        void Update()
        {
            TickLineWait(Math.Min(Time.unscaledDeltaTime, 0.25));
            if (_waits.Count == 0) return;
            double dt = Math.Min(Time.unscaledDeltaTime, 0.25);
            for (int i = 0; i < _waits.Count; i++)
            {
                var (left, done) = _waits[i];
                left -= dt;
                if (left <= 0) { _waits.RemoveAt(i); i--; done.TrySetResult(true); }
                else _waits[i] = (left, done);
            }
        }

        // ------------------------------------------------------------------ the level went, the host went

        void OnLevelEntered(string level)
        {
            // a new level: the bodies, the states and the places of the old one are gone, and so is whatever was held
            Epoch++;
            _npcs.Clear(); _noNpc.Clear(); _objects.Clear();
            foreach (var a in _actors) a.LevelGone();
            _actors.Clear();
            _placed = false;
            _stateBefore.Clear(); _stateDrawn.Clear();
            End();
            try { Stage.PresentSink?.Invoke(false, null, null, null); } catch (Exception e) { Debug.LogException(e); }
        }

        void OnEnable() { DecisionMoment.Began += OnDecision; StoryOverlay.TalkStarted += OnTalkStarted; StoryOverlay.TalkEnded += OnTalkEnded; }
        void OnDisable() { DecisionMoment.Began -= OnDecision; StoryOverlay.TalkStarted -= OnTalkStarted; StoryOverlay.TalkEnded -= OnTalkEnded; }

        /// <summary>The name TalkFacing gives the body it walks in for a speaker the level has none for.</summary>
        public const string TalkStandInPrefix = "TalkStandIn_";
        int _sweep;
        static readonly List<GameObject> Roots = new List<GameObject>(256);

        /// <summary>A talk opened: for the next frames, a stand-in TalkFacing made for it is taken out of the held frame.</summary>
        void OnTalkStarted(string speaker, string role) { if (_on) _sweep = 3; }

        void SweepStandIns()
        {
            if (_sweep <= 0) return;
            _sweep--;
            if (!_on || IsBusy()) return;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            scene.GetRootGameObjects(Roots);
            foreach (var go in Roots)
                if (go && go.name.StartsWith(TalkStandInPrefix, StringComparison.Ordinal)) Destroy(go); // TalkFacing sees its body gone and forgets it
            Roots.Clear();
        }

        /// <summary>
        /// A judgement asked while a shot is held: its slowed time stays (the world waits for the answer), but the world
        /// is the picture here, so it is not thrown out of focus behind the choices.
        /// </summary>
        void OnDecision(string topic)
        {
            if (_on) AiOn.Rendering.AtmosphereDirector.Focus(false);
        }

        void OnDestroy()
        {
            Epoch++;
            if (Host) Host.LevelEntered -= OnLevelEntered;
            foreach (var kv in new List<KeyValuePair<int, UnityStageFx>>(ByHost)) if (kv.Value == this) ByHost.Remove(kv.Key);
            LetGoOfControls();
            _on = false;
            try { Stage.PresentSink?.Invoke(false, null, null, null); } catch (Exception) { /* torn down */ }
            DestroyDressing();
            // waits never complete: the run they belong to ended with the host (as the overlay's abandoned awaits)
            _waits.Clear();
            _lineDone = null;
        }
    }
}

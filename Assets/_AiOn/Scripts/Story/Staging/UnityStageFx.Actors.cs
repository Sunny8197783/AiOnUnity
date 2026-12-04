// UnityStageFx, the bodies of a staged moment. A stand-in is spawned through the host (UnityStoryHost.SpawnPerson), so it
// is named Spawned_<preset> like every story person: TalkFacing finds it as the speaker's body and moves its mouth, and
// a crowd preset (crowd, crowd1..6) is cast by the crowd wardrobe where it is first put, so two stand-ins do not share a
// face. It is set on the floor under the place asked for. A borrowed NPC of the level remembers where and how it was and
// goes back to that when it is let go, property by property, and only where the stage changed it and the story has not
// changed it since (a story move, show or animation inside the moment wins). Stage walks run here on unscaled time and
// stop when the body is let go.
using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Levels;
using AiOn.People;
using AiOn.UI;
using UnityEngine;

namespace AiOn.Story
{
    public sealed partial class UnityStageFx
    {
        readonly List<UnityStageActor> _actors = new List<UnityStageActor>();

        static readonly RaycastHit[] FloorHits = new RaycastHit[8];

        /// <summary>
        /// The floor under a place (a ray down from chest height); the place itself when nothing is below. People (a
        /// CharacterController, a body with a PersonAnimator) and the transform to ignore (the player) are not floor.
        /// </summary>
        static Vector3 OnFloor(Vector3 at, Transform ignore = null)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 1.2f, Vector3.down, FloorHits, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, y = at.y;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = FloorHits[i];
                var c = h.collider;
                if (!c || h.distance >= best) continue;
                if (c is CharacterController || IsPerson(c.transform)) continue;
                if (ignore && c.transform.IsChildOf(ignore)) continue;
                best = h.distance; y = h.point.y; found = true;
            }
            if (found) at.y = y;
            return at;
        }

        /// <summary>
        /// A person's body or part of one: a level NPC (Npc_), a story person or stand-in (Spawned_, TalkStandIn_), or
        /// anything under a PersonAnimator. People are subjects, never floor or walls (the QA runner uses this too).
        /// </summary>
        public static bool IsPerson(Transform t)
        {
            for (var p = t; p; p = p.parent)
            {
                var n = p.name;
                if (n.StartsWith("Npc_", System.StringComparison.Ordinal) || n.StartsWith("Spawned_", System.StringComparison.Ordinal)
                    || n.StartsWith(TalkStandInPrefix, System.StringComparison.Ordinal)) return true;
            }
            return t && t.GetComponentInParent<PersonAnimator>(true);
        }

        public IStageActorFx Spawn(string preset, double x, double y, double z, double yaw)
        {
            if (!Host || Host.LevelId == null) return null;
            var at = OnFloor(LevelLayout.ToUnity((float)x, (float)y, (float)z));
            var person = Host.SpawnPerson(preset, at.x, at.y, -at.z, yaw) as UnityPerson;
            if (person == null || !person.Root) return null;
            var a = new UnityStageActor(this, person, true);
            _actors.Add(a);
            return a;
        }

        public IStageActorFx Npc(string name)
        {
            if (!Host || Host.LevelId == null) return null;
            var person = Host.Npc(name) as UnityPerson;
            if (person == null || !person.Root) return null;
            var a = new UnityStageActor(this, person, false);
            _actors.Add(a);
            return a;
        }

        internal void Forget(UnityStageActor a) => _actors.Remove(a);

        void TickActors(float dt)
        {
            for (int i = _actors.Count - 1; i >= 0; i--)
            {
                var a = _actors[i];
                if (!a.Alive) { _actors.RemoveAt(i); continue; }
                a.Tick(dt);
            }
        }

        /// <summary>A talk closed: TalkFacing let go of the speaker's head, so staged eye lines are put back over the next frames.</summary>
        void OnTalkEnded()
        {
            foreach (var a in _actors) a.Relook();
        }

        internal sealed class UnityStageActor : IStageActorFx
        {
            /// <summary>A nod: the head dips for this long, then comes back.</summary>
            public const float NodSeconds = 0.42f, NodDown = 0.24f;

            readonly UnityStageFx _fx;
            readonly UnityPerson _p;
            readonly bool _spawned;
            // a borrowed NPC as it was
            readonly bool _wasVisible;
            readonly Vector3 _wasPos;
            readonly Quaternion _wasRot;
            readonly string _wasAnim;
            // what the stage itself last did to it: only that is undone, and only while it is still so (the story wins)
            bool? _shownByStage;
            bool _movedByStage;
            Vector3 _stagePos;
            string _animByStage; // PersonAnimator.Current right after the stage's last animation
            bool _removed;

            bool _turning;
            Quaternion _turnFrom, _turnTo;
            float _turnT, _turnDur;
            float _nod = -1;
            Vector3? _look;
            int _relook;
            PersonFace _face;
            bool _faceLooked;
            PersonAnimator _pa;

            // the stage's own walk (unscaled time, so a judgement's slowed world does not stretch it; stopped by Remove)
            List<Vector3> _walk;
            int _walkAt;
            float _walkSpeed;
            TaskCompletionSource<bool> _walkDone;

            public UnityStageActor(UnityStageFx fx, UnityPerson p, bool spawned)
            {
                _fx = fx; _p = p; _spawned = spawned;
                var t = p.Root.transform;
                _wasVisible = p.Root.activeSelf; _wasPos = t.position; _wasRot = t.rotation;
                _pa = p.Root.GetComponentInChildren<PersonAnimator>(true);
                _wasAnim = _pa ? _pa.Current : null;
            }

            public IStoryPerson Person => _p;
            public bool Alive => !_removed && _p.Root;
            Transform T => _p.Root.transform;

            public StageFrame Frame
            {
                get
                {
                    if (!Alive) return default;
                    var p = T.position;
                    return new StageFrame(p.x, p.y, -p.z, -T.eulerAngles.y * Mathf.Deg2Rad);
                }
            }

            /// <summary>The face rig, looked up once (a nod reads it every frame).</summary>
            PersonFace Face0
            {
                get
                {
                    if (!Alive) return null;
                    if (!_faceLooked || !_face) { _face = _p.Root.GetComponentInChildren<PersonFace>(true); _faceLooked = true; }
                    return _face;
                }
            }

            string AnimNow
            {
                get
                {
                    if (!_pa && _p.Root) _pa = _p.Root.GetComponentInChildren<PersonAnimator>(true);
                    return _pa ? _pa.Current : null;
                }
            }

            void Moved() { _movedByStage = true; _stagePos = T.position; }
            void Animated() => _animByStage = AnimNow ?? "";

            public void Anim(string anim, double? speed) { if (!Alive) return; _p.SetAnim(anim, speed); Animated(); }
            public void Clip(string clip) { if (Alive) _p.Play(clip); }

            public void LookAt(double[] at)
            {
                if (!Alive) return;
                _look = at != null && at.Length >= 3 ? ToUnity(at) : (Vector3?)null;
                _nod = -1;
                ApplyLook(_look);
            }

            /// <summary>Put the staged eye line back over the next few frames (TalkFacing clears the head when a talk closes).</summary>
            public void Relook() { if (Alive && _look.HasValue) _relook = 3; }

            void ApplyLook(Vector3? point)
            {
                var face = Face0;
                if (face) { face.LookAt(point); return; }
                // a body without a face rig: the story person's own head turn (flat)
                if (point.HasValue) _p.LookAt(point.Value.x, -point.Value.z); else _p.LookAt(null, null);
            }

            public void Face(double yaw, double seconds)
            {
                if (!Alive) return;
                var to = Quaternion.Euler(0, LevelLayout.ToUnityYaw((float)yaw), 0);
                StopWalk();
                Moved();
                if (seconds <= 0) { _turning = false; T.rotation = to; return; }
                _turning = true; _turnFrom = T.rotation; _turnTo = to; _turnT = 0; _turnDur = Mathf.Max(0.05f, (float)seconds);
            }

            public void Place(double x, double y, double z, double yaw)
            {
                if (!Alive) return;
                var at = OnFloor(LevelLayout.ToUnity((float)x, (float)y, (float)z));
                _turning = false;
                StopWalk();
                _p.SetPosition(at.x, at.y, -at.z, yaw);
                Moved();
            }

            public void Show(bool visible)
            {
                if (!Alive) return;
                _p.Visible = visible;
                _shownByStage = visible;
            }

            public void Prop(string prop, bool on) { if (Alive) _p.SetProp(prop, on); }

            public void Speak(double seconds)
            {
                var face = Face0;
                if (face) face.Speak(Mathf.Max(0f, (float)seconds));
            }

            public void Nod() { if (Alive) _nod = 0; }

            public Task Walk(IReadOnlyList<(double x, double z)> path, double speed)
            {
                if (!Alive || path == null || path.Count == 0) return Task.CompletedTask;
                StopWalk();
                _turning = false;
                _walk = new List<Vector3>(path.Count);
                foreach (var (x, z) in path) _walk.Add(LevelLayout.ToUnity((float)x, T.position.y, (float)z));
                _walkAt = 0;
                _walkSpeed = Mathf.Clamp((float)speed, 0.2f, 6f);
                _walkDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _p.SetAnim(speed > 3 ? "run" : speed > 1.8 ? "brisk" : "walk", speed);
                Animated();
                Moved();
                return _walkDone.Task;
            }

            /// <summary>The walk ends where it is; its task completes.</summary>
            void StopWalk()
            {
                if (_walk == null) return;
                _walk = null;
                var done = _walkDone; _walkDone = null;
                done?.TrySetResult(true);
            }

            void TickWalk(float dt)
            {
                if (_walk == null) return;
                var t = T;
                while (_walkAt < _walk.Count)
                {
                    var target = _walk[_walkAt];
                    target.y = t.position.y;
                    var to = target - t.position;
                    if (to.sqrMagnitude > 0.0025f)
                    {
                        to.y = 0;
                        if (to.sqrMagnitude > 0.0001f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(to), Mathf.Min(1f, dt * 8f));
                        t.position = Vector3.MoveTowards(t.position, target, _walkSpeed * dt);
                        _stagePos = t.position;
                        return;
                    }
                    _walkAt++;
                }
                // arrived: it stands
                _p.SetAnim("idle");
                Animated();
                _stagePos = t.position;
                StopWalk();
            }

            public void Tick(float dt)
            {
                if (!Alive) return;
                TickWalk(dt);
                if (_turning)
                {
                    _turnT = Mathf.Min(1f, _turnT + dt / _turnDur);
                    float k = _turnT * _turnT * (3 - 2 * _turnT);
                    T.rotation = Quaternion.Slerp(_turnFrom, _turnTo, k);
                    if (_turnT >= 1f) _turning = false;
                }
                if (_nod >= 0)
                {
                    // the head and eyes drop to a point low in front, then return to what they looked at before
                    bool wasDown = _nod < NodDown;
                    _nod += dt;
                    if (wasDown && _nod >= NodDown) ApplyLook(_look);
                    else if (wasDown) ApplyLook(T.position + T.forward * 0.55f + Vector3.up * 1.0f);
                    if (_nod >= NodSeconds) _nod = -1;
                }
                else if (_relook > 0)
                {
                    _relook--;
                    if (_look.HasValue && !StoryOverlay.TalkOpen) ApplyLook(_look);
                }
            }

            /// <summary>The level unloaded: the body went with it.</summary>
            public void LevelGone() { _removed = true; StopWalk(); }

            public void Remove()
            {
                if (_removed) return;
                _removed = true;
                StopWalk();
                _fx.Forget(this);
                if (!_p.Root) return;
                if (_spawned)
                {
                    if (_fx.Host) _fx.Host.RemovePerson(_p); else Object.Destroy(_p.Root);
                    return;
                }
                var face = _face ? _face : _p.Root.GetComponentInChildren<PersonFace>(true);
                if (face) { face.LookAt(null); face.Speak(0); }
                var t = _p.Root.transform;
                var now = t.position;
                // each only if the stage changed it and it is still as the stage left it: what the story did wins
                if (_movedByStage && StageMath.StillWhereLeft(now.x - _stagePos.x, now.y - _stagePos.y, now.z - _stagePos.z))
                    t.SetPositionAndRotation(_wasPos, _wasRot);
                if (_animByStage != null && !string.IsNullOrEmpty(_wasAnim) && (AnimNow ?? "") == _animByStage) _p.SetAnim(_wasAnim);
                if (_shownByStage.HasValue && _p.Root.activeSelf == _shownByStage.Value) _p.Visible = _wasVisible;
            }
        }
    }
}

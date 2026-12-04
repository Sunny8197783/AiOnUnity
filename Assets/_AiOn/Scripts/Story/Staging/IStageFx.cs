// Staging, part 2 (pure): what the host draws for a staged moment and the contract has no member for. Like ICineFx and
// IEpilogueFx it is SILENT: FakeStoryHost does not implement it, so nothing here is ever recorded in a test log. The
// Unity host's implementation is UnityStageFx (found through Stage.Provider); scene code never talks to this interface,
// only to the Stage facade, which does nothing at all when there is no IStageFx.
// Every position is in the story frame (x east, y up, z south; yaw radians, 0 north, positive left).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace AiOn.Story
{
    /// <summary>What the first hold of a staged moment asks of the host.</summary>
    public sealed class StageBegin
    {
        /// <summary>The player's own body is not drawn while the camera is held.</summary>
        public bool HidePlayer = true;
        /// <summary>True while something else owns the camera for now (a StoryCine.Play inside the hold): the held shot waits.</summary>
        public Func<bool> Busy;
        /// <summary>
        /// True when a cutscene's last frame is being held on screen (StoryCine.HoldOnExit): that camera is put back when
        /// the hold ends. Any other camera found at Begin is a passing one (a talk shot easing out) and is let go instead.
        /// </summary>
        public Func<bool> Held;
    }

    public interface IStageFx
    {
        /// <summary>A level stands and the camera can be held (false while loading, at the title, on a host left behind).</summary>
        bool Ready { get; }

        /// <summary>
        /// Goes up whenever the host dropped everything by itself (a level change, a teardown): holds made before are dead
        /// and their Dispose must do nothing.
        /// </summary>
        int Epoch { get; }

        /// <summary>Where a level point / NPC / spawn / scene object is now ("npc:", "point:", "spawn:", "obj:" or bare); false = unknown here.</summary>
        bool TryResolve(string id, out StageFrame frame);

        /// <summary>The first hold: letterbox on, HUD hidden, controls held (also between the talks inside), player body hidden.</summary>
        void Begin(StageBegin options);

        /// <summary>The last hold ended: camera, letterbox, HUD, body, controls, lights, line, focus, states and the player's place as they were.</summary>
        void End();

        /// <summary>Holds this shot; blendSeconds > 0 eases there from the picture on screen now, else it cuts.</summary>
        void Camera(StageCam cam, double blendSeconds, string ease);

        /// <summary>The camera as it is now (null when nothing is held).</summary>
        StagePose Now { get; }

        void HidePlayer(bool hidden);

        /// <summary>Moves the player (unseen) for the hold; End puts them back where they were.</summary>
        void PlacePlayer(double x, double y, double z, double yaw);

        /// <summary>A body by preset at a place (snapped to the floor); null when it cannot be made.</summary>
        IStageActorFx Spawn(string preset, double x, double y, double z, double yaw);

        /// <summary>An NPC of the level by name; null when the level has none.</summary>
        IStageActorFx Npc(string name);

        /// <summary>A soft light in slot 0..2, eased to intensity over seconds; intensity 0 fades it out.</summary>
        void Light(int slot, double x, double y, double z, double intensity, string color, double range, double seconds);

        /// <summary>A spoken line as a subtitle (never IStoryHud.Caption); null text clears it. Read aloud for low vision.</summary>
        void Line(string speaker, string text, double seconds);

        /// <summary>Depth of field on the point at() returns (read every frame); null turns it off.</summary>
        void Focus(Func<double[]> at, double aperture, double seconds);

        /// <summary>A level state drawn for the hold only (not the story's own record); null is StateBack(key, null).</summary>
        void State(string key, JToken value);

        /// <summary>
        /// A key drawn for the hold goes back (StageMath.StateToPutBack): to truth, the story's own record for it, when there
        /// is one (the story may have changed it inside the hold); else to what was there before, only while the level
        /// still shows what the stage drew. Nothing for a key the stage did not draw.
        /// </summary>
        void StateBack(string key, JToken truth);

        /// <summary>Completes after this many real seconds (the world's time scale does not stretch it).</summary>
        Task Wait(double seconds);

        /// <summary>
        /// The wait for a staged line: real seconds, or sooner when the player presses Space / Enter / clicks while the
        /// controls are held (StageMath.LineSkips), which also takes the line off. A new line ends the wait for the last.
        /// </summary>
        Task WaitLine(double seconds);
    }

    /// <summary>A body in a staged moment: one the stage spawned, or an NPC of the level it borrowed.</summary>
    public interface IStageActorFx
    {
        IStoryPerson Person { get; }
        /// <summary>False once removed or once its level went.</summary>
        bool Alive { get; }
        /// <summary>Where it stands now.</summary>
        StageFrame Frame { get; }
        void Anim(string anim, double? speed);
        void Clip(string clip);
        /// <summary>Head and eyes toward a point; null looks ahead again.</summary>
        void LookAt(double[] at);
        /// <summary>The body turns to this yaw over seconds (0 = at once).</summary>
        void Face(double yaw, double seconds);
        void Place(double x, double y, double z, double yaw);
        void Show(bool visible);
        void Prop(string prop, bool on);
        /// <summary>The mouth moves for this long.</summary>
        void Speak(double seconds);
        /// <summary>A short nod of the head.</summary>
        void Nod();
        Task Walk(IReadOnlyList<(double x, double z)> path, double speed);
        /// <summary>
        /// A spawned body is destroyed. A borrowed NPC goes back to how it was (place and facing, animation, shown or
        /// hidden), each only if the stage changed it and it is still as the stage left it: what the story did wins.
        /// A walk still going is stopped first.
        /// </summary>
        void Remove();
    }
}

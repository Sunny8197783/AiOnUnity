using System.Collections.Generic;
using UnityEngine;

namespace AiOn.Levels.Vehicles
{
    /// <summary>Lamp levels a vehicle's head and tail lamp materials switch between (Resources/Vehicles/Materials).</summary>
    public enum HeadLamp { Off, Day, Night }

    public enum TailLamp { Off, Night, Brake }

    /// <summary>
    /// The live parts of a realistic vehicle prefab (built by AiOn/Vehicles/Build Vehicle Prefabs): wheels that spin with
    /// the distance driven (and the front pair that steers), the material slots that take the paint, the plate and the
    /// lamp states, and the bus's doors. Materials are swapped as shared assets (never instanced), so the SRP batcher
    /// keeps drawing every car of a paint together. Moving vehicles carry no static flags.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VehicleRig : MonoBehaviour
    {
        public const int SlotPaint = 0, SlotHead = 1, SlotTail = 2, SlotPlate = 3;

        [Tooltip("Model name (Sedan, Hatch, Suv, Truck, Bus, Bicycle, BicycleBasket, Scooter).")]
        public string model;
        public Transform[] wheels = new Transform[0];
        [Tooltip("Each wheel's spin axis in its own local space (the vehicle's right).")]
        public Vector3[] wheelAxes = new Vector3[0];
        public Quaternion[] wheelRest = new Quaternion[0];
        public float[] wheelRadius = new float[0];
        public bool[] wheelFront = new bool[0];
        [Tooltip("The vehicle's up in each wheel's parent space (the steering axis of the front wheels).")]
        public Vector3[] wheelSteerAxis = new Vector3[0];
        [Tooltip("Renderer / slot / kind triples of the swappable material slots (0 paint, 1 head lamp, 2 tail lamp, 3 plate).")]
        public Renderer[] slotRenderer = new Renderer[0];
        public int[] slotIndex = new int[0];
        public int[] slotKind = new int[0];
        public Transform[] doors = new Transform[0];
        public Vector3[] doorClosed = new Vector3[0];
        [Tooltip("Local offset of each door leaf out of the body when open (plug door), then along it.")]
        public Vector3[] doorOut = new Vector3[0];
        public Vector3[] doorSlide = new Vector3[0];
        [Tooltip("Length, width and height of the body in metres (for colliders and placement).")]
        public Vector3 size = new Vector3(1.8f, 1.5f, 4.7f);

        float _spin, _steer, _doors = -1;
        HeadLamp _head = (HeadLamp)(-1);
        TailLamp _tail = (TailLamp)(-1);
        readonly Dictionary<Renderer, Material[]> _mats = new();

        Material[] MatsOf(Renderer r)
        {
            if (!_mats.TryGetValue(r, out var m)) { m = r.sharedMaterials; _mats[r] = m; }
            return m;
        }

        /// <summary>Puts a material into every slot of a kind (paint, lamps, plate). Null leaves the slots as they are.</summary>
        public void SetSlots(int kind, Material m)
        {
            if (!m) return;
            var touched = new HashSet<Renderer>();
            for (int i = 0; i < slotRenderer.Length && i < slotKind.Length && i < slotIndex.Length; i++)
            {
                var r = slotRenderer[i];
                if (slotKind[i] != kind || !r) continue;
                var arr = MatsOf(r);
                if (slotIndex[i] < 0 || slotIndex[i] >= arr.Length || arr[slotIndex[i]] == m) continue;
                arr[slotIndex[i]] = m;
                touched.Add(r);
            }
            foreach (var r in touched) r.sharedMaterials = _mats[r];
        }

        public void SetPaint(Material m) => SetSlots(SlotPaint, m);
        public void SetPlate(Material m) => SetSlots(SlotPlate, m);

        /// <summary>Head and tail lamp states; only a change touches the renderers.</summary>
        public void SetLamps(HeadLamp head, TailLamp tail)
        {
            if (head != _head) { _head = head; SetSlots(SlotHead, VehicleLibrary.HeadLampMaterial(head)); }
            if (tail != _tail) { _tail = tail; SetSlots(SlotTail, VehicleLibrary.TailLampMaterial(tail)); }
        }

        /// <summary>Turns the wheels by the distance driven (metres, forward positive).</summary>
        public void Roll(float metres)
        {
            if (wheels.Length == 0 || Mathf.Abs(metres) < 1e-5f) return;
            float r = wheelRadius.Length > 0 ? wheelRadius[0] : 0.33f;
            _spin = Mathf.Repeat(_spin + VehicleLook.SpinDegrees(metres, r), 360f);
            Apply();
        }

        /// <summary>Front-wheel steering angle in degrees (positive turns right).</summary>
        public void Steer(float degrees)
        {
            degrees = Mathf.Clamp(degrees, -35f, 35f);
            if (Mathf.Abs(degrees - _steer) < 0.05f) return;
            _steer = degrees;
            Apply();
        }

        void Apply()
        {
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (!w) continue;
                // the radii differ on a truck (small duals at the back): spin each by its own radius
                float k = wheelRadius.Length > i && wheelRadius[i] > 1e-4f && wheelRadius.Length > 0 ? wheelRadius[0] / wheelRadius[i] : 1f;
                var axis = wheelAxes.Length > i ? wheelAxes[i] : Vector3.right;
                var rest = wheelRest.Length > i ? wheelRest[i] : Quaternion.identity;
                var spin = Quaternion.AngleAxis(_spin * k, axis);
                var steer = wheelFront.Length > i && wheelFront[i] && Mathf.Abs(_steer) > 0.01f && wheelSteerAxis.Length > i
                    ? Quaternion.AngleAxis(_steer, wheelSteerAxis[i])
                    : Quaternion.identity;
                w.localRotation = steer * rest * spin;
            }
        }

        /// <summary>Door leaves from closed (0) to open (1), eased (plug-sliding doors move out, then along).</summary>
        public void SetDoors(float open01)
        {
            open01 = Mathf.Clamp01(open01);
            if (Mathf.Abs(open01 - _doors) < 1e-4f) return;
            _doors = open01;
            float outT = Mathf.SmoothStep(0, 1, Mathf.Clamp01(open01 / 0.3f));
            float slideT = Mathf.SmoothStep(0, 1, Mathf.Clamp01((open01 - 0.2f) / 0.8f));
            for (int i = 0; i < doors.Length; i++)
            {
                if (!doors[i] || i >= doorClosed.Length || i >= doorOut.Length || i >= doorSlide.Length) continue;
                doors[i].localPosition = doorClosed[i] + doorOut[i] * outT + doorSlide[i] * slideT;
            }
        }

        public float DoorsOpen => Mathf.Max(0, _doors);
    }
}

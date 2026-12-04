// 손으로 익히기, the radio bench: the object (Resources/HandsOn/Radio.glb, built by Tools/handson/ho_radio.py). The node
// names are the interface (Tools/handson/README.md): the bench finds them, keeps their rest poses and writes what the rules
// say: the battery door swinging down, the cells carried from the table to the bay and seated on the slot markers, the
// thumb wheel rolling, the band switch sliding, the antenna rising and telescoping, the dial turning while the needle runs
// along the scale, the crank unfolding and turning, the two lamps. Beside the radio stands a small signal meter (five bars
// on a dark plate): it shows what the hiss and the voice say, so a player who cannot hear them misses nothing.
//
// Unity axes after glTFast: the front faces +Z, up is +Y, the viewer's right is -X. Moving nodes rest with identity
// rotation and their origin on their axis. Materials stay the imported ones; the lamps are lit by swapping in a studio
// Glow material (never Shader.Find, never URP Unlit).
using System;
using AiOn.UI.Studio.Polish;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AiOn.UI.HandsOn
{
    public sealed class RadioBenchModel
    {
        public const string Asset = "HandsOn/Radio";
        public static readonly Color PowerColour = new(0.184f, 0.816f, 0.353f), ChargeColour = new(0.94f, 0.627f, 0.125f);
        public static readonly Color MeterOn = new(0.4f, 1f, 0.85f), MeterDim = new(0.13f, 0.15f, 0.17f);
        /// <summary>How far each antenna section slides out of the one below (m), and the cell's lift on its way to the bay.</summary>
        public const float SectionTravel = 0.095f, CarryLift = 0.035f, HoverBack = 0.034f;
        /// <summary>Where the signal meter stands on the table (the viewer's right of the radio, a little forward).</summary>
        public static readonly Vector3 MeterAt = new(-0.142f, 0f, 0.035f);
        public const int MeterBars = 5;

        public Transform Root, Body, Door, Wheel, Band, Antenna, Ant4, Tip, Dial, Needle, Scale, Crank, Handle, Bay, PowerLed, ChargeLed, Meter;
        public readonly Transform[] Slots = new Transform[2];
        public readonly Transform[] Cells = new Transform[2];
        readonly Transform[] _ant = new Transform[4];
        readonly Vector3[] _antRest = new Vector3[4];
        readonly Vector3[] _cellRest = new Vector3[2];
        readonly Quaternion[] _cellRestRot = new Quaternion[2];
        Vector3 _needleMin, _needleMax, _bandFm, _bandAm;
        Renderer _powerR, _chargeR;
        Material _powerOff, _chargeOff, _powerGlow, _chargeGlow, _barOn, _barOff;
        readonly Renderer[] _bars = new Renderer[MeterBars];
        HandsOnStudio _s;

        /// <summary>The antenna tip's travel in table space: folded, and fully up and out.</summary>
        public Vector3 TipFolded { get; private set; }
        public Vector3 TipOut { get; private set; }

        static Transform Need(Transform root, string name)
        {
            var t = PropKit.Find(root, name);
            if (!t) throw new InvalidOperationException($"[HandsOn] the radio model has no node '{name}'");
            return t;
        }

        /// <summary>Loads and places the radio on the turntable. Throws when the model is missing (the screen then closes with an error result).</summary>
        public static RadioBenchModel Build(HandsOnStudio s)
        {
            var prefab = Resources.Load<GameObject>(Asset);
            if (!prefab) throw new InvalidOperationException("[HandsOn] Resources/" + Asset + " is not imported");
            var go = Object.Instantiate(prefab, s.Table, false);
            go.name = "Radio";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            s.Studio.Take(go);
            var m = new RadioBenchModel { _s = s };
            m.Body = Need(go.transform, "Body");
            m.Root = m.Body.parent;
            m.Door = Need(m.Body, "BatteryDoor");
            m.Wheel = Need(m.Body, "PowerWheel");
            m.Band = Need(m.Body, "BandSwitch");
            m._bandFm = Need(m.Body, "BandFM").localPosition;
            m._bandAm = Need(m.Body, "BandAM").localPosition;
            m.Antenna = Need(m.Body, "Antenna");
            for (int i = 0; i < 4; i++) { m._ant[i] = Need(m.Antenna, "Ant" + (i + 1)); m._antRest[i] = m._ant[i].localPosition; }
            m.Ant4 = m._ant[3];
            m.Tip = Need(m.Antenna, "AntennaTip");
            m.Dial = Need(m.Body, "Dial");
            m.Scale = Need(m.Body, "ScaleWindow");
            m.Needle = Need(m.Scale, "Needle");
            m._needleMin = Need(m.Scale, "NeedleMin").localPosition;
            m._needleMax = Need(m.Scale, "NeedleMax").localPosition;
            m.Crank = Need(m.Body, "Crank");
            m.Handle = Need(m.Crank, "CrankHandle");
            m.Bay = Need(m.Body, "BatteryBay");
            m.Slots[0] = Need(m.Bay, "SlotA");
            m.Slots[1] = Need(m.Bay, "SlotB");
            m.Cells[0] = Need(m.Root, "BatteryA");
            m.Cells[1] = Need(m.Root, "BatteryB");
            for (int i = 0; i < 2; i++) { m._cellRest[i] = m.Cells[i].localPosition; m._cellRestRot[i] = m.Cells[i].localRotation; }
            m.PowerLed = Need(m.Body, "PowerLed");
            m.ChargeLed = Need(m.Body, "ChargeLed");
            m._powerR = m.PowerLed.GetComponent<Renderer>();
            m._chargeR = m.ChargeLed.GetComponent<Renderer>();
            if (m._powerR) { m._powerOff = m._powerR.sharedMaterial; m._powerGlow = s.Studio.Glow(PowerColour, 2.5f); }
            if (m._chargeR) { m._chargeOff = m._chargeR.sharedMaterial; m._chargeGlow = s.Studio.Glow(ChargeColour, 2.5f); }

            // the tip's travel: measured by posing the antenna fully out once, then back to rest
            m.SetAntenna(0f, 0f);
            m.TipFolded = s.Table.InverseTransformPoint(m.Tip.position);
            m.SetAntenna(1f, 1f);
            m.TipOut = s.Table.InverseTransformPoint(m.Tip.position);
            m.SetAntenna(0f, 0f);
            m.BuildMeter();
            return m;
        }

        /// <summary>The way round each slot takes a cell, as the model's markers have it: +1 when a cell lying as it lies on the table fits.</summary>
        public int SlotSign(int slot)
        {
            var sl = Slots[slot];
            return Vector3.Dot(sl.right, Root.TransformDirection(_cellRestRot[0] * Vector3.right)) >= 0f ? 1 : -1;
        }

        // ------------------------------------------------------------------ poses

        public void SetDoor(float open) => Door.localRotation = Quaternion.Euler(-100f * Mathf.Clamp01(open), 0f, 0f);
        public void SetWheel(float w) => Wheel.localRotation = Quaternion.Euler(0f, 0f, -120f * Mathf.Clamp01(w));
        /// <summary>fm: 1 at FM, 0 at AM (a slide in between while it moves).</summary>
        public void SetBand(float fm) => Band.localPosition = Vector3.Lerp(_bandAm, _bandFm, Mathf.Clamp01(fm));
        public void SetDial(float degrees) => Dial.localRotation = Quaternion.Euler(0f, 0f, degrees);
        public void SetNeedle(float t) => Needle.localPosition = Vector3.Lerp(_needleMin, _needleMax, Mathf.Clamp01(t));
        public void SetCrank(float degrees, float unfold)
        {
            Crank.localRotation = Quaternion.Euler(0f, 0f, degrees);
            Handle.localRotation = Quaternion.Euler(0f, 90f * Mathf.Clamp01(unfold), 0f);
        }

        /// <summary>raise 0 folded .. 1 upright; extend 0 nested .. 1 every section out (the tip section first, as a pull on the tip does).</summary>
        public void SetAntenna(float raise, float extend)
        {
            Antenna.localRotation = Quaternion.Euler(0f, 0f, -90f * Mathf.Clamp01(raise));
            float e = Mathf.Clamp01(extend) * 4f;
            for (int i = 0; i < 4; i++)
            {
                // Ant4 (index 3) slides out of Ant3 first, then Ant3 out of Ant2...
                float k = Mathf.Clamp01(e - (3 - i));
                _ant[i].localPosition = _antRest[i] + Vector3.up * (SectionTravel * k);
            }
        }

        /// <summary>
        /// A cell between the table and a slot. carry: 0 on the table .. 1 held just behind the bay, lifted on an arc on the
        /// way. flipDegrees: the turn end for end the hand has given it. seat: 0 held behind the bay .. 1 pressed home.
        /// fits: its + end is on the slot's + mark the way it is held (only the seated pose depends on it).
        /// </summary>
        public void PoseCell(int cell, int slot, float carry, float flipDegrees, float seat, int slotSign)
        {
            var c = Cells[cell];
            var restPos = Root.TransformPoint(_cellRest[cell]);
            var restRot = Root.rotation * _cellRestRot[cell];
            if (slot < 0) slot = 0;
            var sl = Slots[slot];
            // the rotation that seats a cell lying as it lay: the slot's own, or turned end for end for a slot running the other way
            var seatAsLying = slotSign > 0 ? sl.rotation : sl.rotation * Quaternion.Euler(0f, 180f, 0f);
            var back = -Body.forward;
            var hover = sl.position + back * HoverBack;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(carry));
            var pos = Vector3.Lerp(restPos, hover, k) + Root.up * (CarryLift * Mathf.Sin(k * Mathf.PI));
            pos = Vector3.Lerp(pos, sl.position, Mathf.Clamp01(seat));
            var rot = Quaternion.Slerp(restRot, seatAsLying, k) * Quaternion.Euler(0f, flipDegrees, 0f);
            c.SetPositionAndRotation(pos, rot);
        }

        /// <summary>A seated cell, exactly on its slot marker (README: SetPositionAndRotation(slot.position, slot.rotation)).</summary>
        public void SeatCell(int cell, int slot) => Cells[cell].SetPositionAndRotation(Slots[slot].position, Slots[slot].rotation);

        public Vector3 CellRestWorld(int cell) => Root.TransformPoint(_cellRest[cell]);
        public Vector3 HoverWorld(int slot) => Slots[Mathf.Clamp(slot, 0, 1)].position - Body.forward * HoverBack;

        // ------------------------------------------------------------------ lamps

        /// <summary>The power lamp at 0..1 (off restores the imported material).</summary>
        public void PowerLamp(float level) => Lamp(_powerR, _powerOff, _powerGlow, PowerColour, level);
        public void ChargeLamp(float level) => Lamp(_chargeR, _chargeOff, _chargeGlow, ChargeColour, level);

        static void Lamp(Renderer r, Material off, Material glow, Color c, float level)
        {
            if (!r || !glow) return;
            if (level < 0.02f) { if (r.sharedMaterial != off) r.sharedMaterial = off; return; }
            glow.SetColor("_EmissionColor", c * (0.25f + 2.25f * Mathf.Clamp01(level)));
            if (r.sharedMaterial != glow) r.sharedMaterial = glow;
        }

        // ------------------------------------------------------------------ the signal meter

        void BuildMeter()
        {
            var st = _s.Studio;
            Meter = st.Empty("SignalMeter", _s.Table, MeterAt, new Vector3(-8f, 0f, 0f)).transform;
            var plate = st.Lit(new Color(0.07f, 0.075f, 0.085f), 0.55f);
            st.SoftBox("Plate", Meter, new Vector3(0f, 0.034f, 0f), Vector3.zero, new Vector3(0.05f, 0.066f, 0.01f), 0.003f, plate);
            st.Part(PrimitiveType.Cube, "Foot", Meter, new Vector3(0f, 0.002f, -0.004f), Vector3.zero, new Vector3(0.046f, 0.004f, 0.026f), plate);
            _barOff = st.Lit(MeterDim, 0.4f);
            _barOn = st.Glow(MeterOn, 2.2f);
            for (int i = 0; i < MeterBars; i++)
            {
                float h = 0.01f + 0.0085f * i;
                // bars rise left to right as the viewer sees them (the viewer's right is -x)
                float x = 0.016f - i * 0.008f;
                var bar = st.Part(PrimitiveType.Cube, "Bar" + i, Meter, new Vector3(x, 0.014f + h / 2f, 0.0055f), Vector3.zero, new Vector3(0.005f, h, 0.002f), _barOff, false);
                _bars[i] = bar.GetComponent<Renderer>();
            }
            Meter.gameObject.SetActive(false);
        }

        /// <summary>The meter: shown while the radio is on, lit bars = clarity in fifths; noise: a weak flicker on the first bar.</summary>
        public void SetMeter(bool on, float clarity, float noise, float time)
        {
            if (Meter.gameObject.activeSelf != on) Meter.gameObject.SetActive(on);
            if (!on) return;
            int lit = Mathf.Clamp(Mathf.CeilToInt(clarity * MeterBars - 0.01f), 0, MeterBars);
            for (int i = 0; i < MeterBars; i++)
            {
                bool l = i < lit || (i == 0 && lit == 0 && noise > 0.2f && Mathf.PerlinNoise(time * 9f, 0.3f) > 0.62f);
                var want = l ? _barOn : _barOff;
                if (_bars[i] && _bars[i].sharedMaterial != want) _bars[i].sharedMaterial = want;
            }
        }
    }
}

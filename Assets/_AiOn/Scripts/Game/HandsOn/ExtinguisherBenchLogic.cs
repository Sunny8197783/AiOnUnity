// 손으로 익히기, the extinguisher bench: the rules of handling a powder extinguisher on the turntable, in the order the
// official guidance gives (봉인줄, 안전핀, 노즐, 손잡이) with the look-round and the gauge reading in front of it the
// first time. The Unity bench (UI/HandsOn/ExtinguisherBench) feeds it drags, clicks and holds; it answers with progress,
// notes and steps.
//
// What is modelled, and where it comes from (facts.json, extinguisher topic):
//  - the documented slip is pulling the pin while gripping the lever: here the pin moves a little and binds while the
//    supporting hand is on the lever or the lever is squeezed (ho_ext_pin_lever); the hand goes to the body
//    (ho_ext_pin_body) and the pin comes;
//  - the pin is stiff, never fragile: there is no "too hard". A pull that stops short springs back, and it has to go
//    the whole travel in one motion (ho_ext_pin_force is the reason shown);
//  - the seal comes off before the pin (ho_ext_seal); pulling the pin with the seal on only strains it;
//  - squeezing with the pin in does nothing (the first-person view's own line); with the pin out the powder comes at
//    once, even with the nozzle still in its clip (it is wasted there), and stops the moment the lever is let go
//    (ho_ext_release); sweeping covers the three parts of the practice target (ho_ext_sweep);
//  - a pressure-lost extinguisher (the gauge left of green, ho_ext_gauge) has a short, weak discharge, as the
//    first-person view that follows it does (HeldExtinguisherLogic's LowCharge and its line).
// Nothing here names a distance in metres, a discharge time or an aiming height: the sources do not agree on those.
// Pure (no UnityEngine); tested in HandsOnExtinguisherTests.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.HandsOn
{
    /// <summary>What a pull on the pin did.</summary>
    public enum PinPull { None, Moving, BoundBySeal, BoundByLever, Out }

    public sealed class ExtinguisherBenchLogic : BenchLogic
    {
        public const string BenchId = "extinguisher";
        public override string Id => BenchId;

        public const string StepLook = "look", StepGauge = "gauge", StepSeal = "seal", StepPin = "pin", StepNozzle = "nozzle", StepSqueeze = "squeeze";
        public const string PartGauge = "gauge", PartPin = "pin", PartNozzle = "nozzle", PartSeal = "seal", PartLever = "lever", PartBody = "body", PartLabel = "label";
        /// <summary>The three parts the look-round asks for.</summary>
        public static readonly string[] LookParts = { PartGauge, PartPin, PartNozzle };
        public const string HandLever = "lever", HandBody = "body";

        public const string SlipPinLever = "pin_lever", SlipPinSeal = "pin_before_seal", SlipSqueezePin = "squeeze_pin_in";

        public const string FactGauge = "ho_ext_gauge", FactLife = "ho_ext_life", FactSeal = "ho_ext_seal", FactPinLever = "ho_ext_pin_lever",
            FactPinFree = "ho_ext_pin_free", FactPinBody = "ho_ext_pin_body", FactPinForce = "ho_ext_pin_force", FactSweep = "ho_ext_sweep", FactRelease = "ho_ext_release";

        /// <summary>The first-person view's own line for a squeeze with the pin in (HeldExtinguisherLogic), word for word.</summary>
        public const string PinInLine = "안전핀이 꽂혀 있어 손잡이가 눌리지 않는다.";

        /// <summary>How far the pin slides before it binds: under the seal, and while the lever is gripped (share of its travel).</summary>
        public const double SealBind = 0.06, LeverBind = 0.14;
        /// <summary>A pull let go beyond this share was a real try that stopped short (it springs back and is counted).</summary>
        public const double HalfPull = 0.15;
        /// <summary>How much pulling against a bind before the bench says why (share of the travel, per grab).</summary>
        public const double StrainToSay = 0.3;
        /// <summary>The bench's powder, in seconds of spraying (a practice amount, never shown as a number).</summary>
        public const double Capacity = 9.0;
        /// <summary>A pressure-lost extinguisher: a short charge, and the powder comes out weakly (share of the full jet).</summary>
        public const double LowCapacity = 3.0, LowStrength = 0.35;
        /// <summary>The first-person view's own line for a weak discharge (HeldExtinguisherLogic), word for word.</summary>
        public const string LowLine = "손잡이를 움켜쥐었다. 분말이 힘없이 나온다.";
        /// <summary>The line in place of the gauge step when 1장's check of the same extinguisher was played just before.</summary>
        public const string GaugeSeenLine = "압력계는 방금 확인했다. 여기서는 가상으로 순서를 익힌다.";
        /// <summary>The line for a squeeze with the nozzle still in its clip (the powder goes to waste there).</summary>
        public const string ClipLine = "노즐부터 빼서 앞쪽으로 향한다.";
        /// <summary>The line while the lever is gripped as the pin is pulled (the source says it hardly comes, not never).</summary>
        /// <summary>What the body's label reads (a fictional bench extinguisher, well inside its service life).</summary>
        public const string LabelDate = "제조 2021년 3월";
        public const string LeverBindLine = "손잡이를 쥐고 있어 핀이 잘 빠지지 않는다. 몸통을 잡고 당긴다.";
        /// <summary>Seconds of powder each part of the target needs to count as covered; the short squeeze of the recall.</summary>
        public const double CoverNeed = 0.4, RecallSpray = 0.5;
        /// <summary>The same warning is not repeated more often than this (seconds).</summary>
        public const double SayEvery = 2.6;

        /// <summary>The extinguisher has lost pressure (the gauge reads left of green): a short, weak discharge.</summary>
        public bool Low { get; }
        /// <summary>The gauge was read a moment ago outside the bench (1장's check): the gauge step is left out.</summary>
        public bool GaugeChecked { get; }
        /// <summary>The full charge in seconds of spraying (Capacity, or LowCapacity when Low).</summary>
        public double Charge => Low ? LowCapacity : Capacity;
        /// <summary>How strong the jet is (1 full, LowStrength when Low).</summary>
        public double Strength => Low ? LowStrength : 1.0;
        /// <summary>What drives the jet now, 0..1 (what is left times its strength): the view sizes the powder and its sound by it.</summary>
        public double Pressure => Charge <= 0 ? 0 : Math.Max(0, Math.Min(1, Powder / Charge)) * Strength;
        /// <summary>Powder is coming out of the nozzle still in its clip (wasted: the view sends it down from the clip).</summary>
        public bool FromClip => Spraying && !NozzleOut;
        /// <summary>Seconds of powder wasted from the clip.</summary>
        public double ClipTime { get; private set; }

        /// <summary>Where the supporting hand is: on the lever (how people carry it) or on the body.</summary>
        public string Hand { get; private set; } = HandLever;

        public double SealProgress { get; private set; }
        public bool SealOff { get; private set; }
        public double PinProgress { get; private set; }
        public bool PinOut { get; private set; }
        /// <summary>Pulls that stopped short and sprang back, plus the one that came out.</summary>
        public int PinTries { get; private set; }
        /// <summary>The last pull ran into a bind (the view shows the pin straining).</summary>
        public PinPull LastPull { get; private set; }
        public double NozzleProgress { get; private set; }
        public bool NozzleOut { get; private set; }
        /// <summary>The lever is held down (input).</summary>
        public bool Squeezing { get; private set; }
        /// <summary>Powder is coming out this frame.</summary>
        public bool Spraying { get; private set; }
        public double Powder { get; private set; }
        /// <summary>The powder ran out during this squeeze.</summary>
        public bool Empty { get; private set; }
        /// <summary>Where the nozzle points across the target: -1 left, 0 centre, 1 right.</summary>
        public double Aim { get; private set; }
        public double SprayTime { get; private set; }
        /// <summary>All three parts of the target have had their share of powder.</summary>
        public bool Swept { get; private set; }
        public bool GaugeRead { get; private set; }
        public bool LabelRead { get; private set; }

        readonly HashSet<string> _seen = new();
        readonly double[] _cover = new double[3];
        readonly Dictionary<string, double> _saidAt = new();
        readonly double _needleStart;
        double _clock, _strain;
        bool _saidThisGrab, _bodySaid, _lowSaid;

        /// <param name="gaugeChecked">1장: the gauge of this same extinguisher was read just before (the gauge step is left out).</param>
        /// <param name="needle">Where the needle starts (0..1), when the caller knows it (the reading 1장 showed); NaN: from low.</param>
        public ExtinguisherBenchLogic(string mode = Learn, bool low = false, bool gaugeChecked = false, double needle = double.NaN) : base(mode)
        {
            Low = low;
            Powder = Charge;
            _needleStart = !double.IsNaN(needle) ? Math.Max(0, Math.Min(1, needle))
                : Low ? ExtinguisherCheck.CorridorNeedle : (ExtinguisherCheck.GreenFrom + ExtinguisherCheck.GreenTo) / 2;
            if (Mode != Recall)
            {
                StepList.Add(new BenchStep(StepLook, "둘러보기", "돌려 보며 압력계, 안전핀, 노즐을 찾는다."));
                if (gaugeChecked) { GaugeChecked = true; GaugeRead = true; Say(GaugeSeenLine); }
                else StepList.Add(new BenchStep(StepGauge, "압력계 확인", "압력계를 가까이에서 본다.", FactGauge));
            }
            StepList.Add(new BenchStep(StepSeal, "봉인줄 떼기", "안전핀에 걸린 봉인줄을 뗀다.", FactSeal));
            StepList.Add(new BenchStep(StepPin, "안전핀 뽑기", "몸통을 잡고 안전핀 고리를 끝까지 당긴다.", FactPinBody));
            StepList.Add(new BenchStep(StepNozzle, "노즐 잡기", "노즐을 빼서 앞쪽으로 향한다.", FactSweep));
            StepList.Add(new BenchStep(StepSqueeze, "손잡이 움켜쥐기",
                Mode == Recall ? "손잡이를 쥐었다가 놓는다." : "손잡이를 쥐고 좌우로 쓸듯이 뿌린 뒤 놓는다.", FactRelease));
        }

        public override IEnumerable<string> FactIds => new[] { FactGauge, FactLife, FactSeal, FactPinLever, FactPinFree, FactPinBody, FactPinForce, FactSweep, FactRelease };

        /// <summary>The parts found in the look-round so far.</summary>
        public IReadOnlyCollection<string> Seen => _seen;
        public bool HasSeen(string part) => _seen.Contains(part);

        /// <summary>
        /// The gauge needle over the dial (0 the left stop, 1 the right): the middle of green, or where 1장 found the
        /// pressure-lost one; it falls towards the stop as the powder (and the gas that drives it) goes.
        /// </summary>
        public double Needle
        {
            get
            {
                double share = Charge <= 0 ? 0 : Math.Max(0, Math.Min(1, Powder / Charge));
                return 0.03 + (_needleStart - 0.03) * (1 - Math.Pow(1 - share, 1.6));
            }
        }

        /// <summary>Which part of the target the aim is on: 0 left, 1 centre, 2 right.</summary>
        public static int Zone(double aim) => aim < -1.0 / 3 ? 0 : aim > 1.0 / 3 ? 2 : 1;

        /// <summary>How covered a part of the target is, 0..1.</summary>
        public double Cover(int zone) => zone < 0 || zone > 2 ? 0 : Math.Min(1, _cover[zone] / CoverNeed);

        /// <summary>
        /// How much of a pull turns into travel at a progress: stiff until it breaks free, then it comes. The pin is
        /// stiff by design (the standard asks 20 to 70 N), so a pull takes a real, continued drag.
        /// </summary>
        public static double PinGain(double progress) =>
            progress < 0.3 ? 0.55 : progress < 0.6 ? 0.55 + (progress - 0.3) / 0.3 * 0.45 : 1.0;

        // ------------------------------------------------------------------ 둘러보기, 압력계

        /// <summary>A labelled part faced the camera or was clicked. True the first time it counts (the look-round only).</summary>
        public bool See(string part)
        {
            if (!IsCurrent(StepLook) || Array.IndexOf(LookParts, part) < 0 || !_seen.Add(part)) return false;
            if (_seen.Count >= LookParts.Length)
            {
                Complete(StepLook);
                Say("압력계, 안전핀, 노즐을 모두 찾았다.");
            }
            return true;
        }

        /// <summary>The gauge was looked at up close. True when that finished the gauge step.</summary>
        public bool ReadGauge()
        {
            if (GaugeRead) return false;
            if (!IsCurrent(StepGauge)) return false;
            GaugeRead = true;
            Complete(StepGauge);
            string zone = ExtinguisherCheck.Zone(_needleStart);
            Say(zone == "low" ? "바늘이 녹색 구간보다 왼쪽에 있다." : zone == "over" ? "바늘이 녹색 구간보다 오른쪽에 있다." : "바늘이 녹색 구간 안에 있다.",
                FactGauge, zone != "ok");
            return true;
        }

        /// <summary>The body's label was looked at (never a step: a thing worth knowing while the object is in the hand).</summary>
        public bool ReadLabel()
        {
            if (LabelRead) return false;
            LabelRead = true;
            Say($"몸통 표시에 '{LabelDate}'라고 적혀 있다.", FactLife);
            return true;
        }

        // ------------------------------------------------------------------ 봉인줄

        /// <summary>A drag on the seal (share of what it takes). True when it came off.</summary>
        public bool PullSeal(double delta)
        {
            if (SealOff || !IsCurrent(StepSeal)) return false;
            SealProgress = Math.Max(0, Math.Min(1, SealProgress + delta));
            return SealProgress >= 1 && RemoveSeal();
        }

        /// <summary>The seal is let go before it came off.</summary>
        public void ReleaseSeal() { if (!SealOff) SealProgress = 0; }

        /// <summary>The seal comes off in one go (a click, a key). True when it did.</summary>
        public bool RemoveSeal()
        {
            if (SealOff || !IsCurrent(StepSeal)) return false;
            SealOff = true; SealProgress = 1;
            Complete(StepSeal);
            Say("봉인줄을 뗐다.", FactSeal);
            return true;
        }

        // ------------------------------------------------------------------ 손 위치

        /// <summary>The supporting hand takes the body (off the lever). True when it moved.</summary>
        public bool GripBody()
        {
            if (!Reached(StepSeal) || Hand == HandBody) return false;
            if (Squeezing) Squeeze(false);
            Hand = HandBody;
            _strain = 0; _saidThisGrab = false;
            if (!_bodySaid && !PinOut) { _bodySaid = true; Say("몸통을 잡았다. 손잡이에서 손을 뗐다.", FactPinBody); }
            return true;
        }

        /// <summary>The supporting hand goes back to the lever.</summary>
        public bool GripLever()
        {
            if (!Reached(StepSeal) || Hand == HandLever) return false;
            Hand = HandLever;
            return true;
        }

        // ------------------------------------------------------------------ 안전핀

        /// <summary>
        /// A pull on the pin ring by a share of its travel (negative: easing it back in). Under the seal, or while the
        /// lever is gripped or squeezed, it moves a little and binds; otherwise it slides (stiffly at first) and comes
        /// out at the end of its travel.
        /// </summary>
        public PinPull PullPin(double delta)
        {
            if (PinOut || !Reached(StepSeal)) return LastPull = PinPull.None;
            if (delta < 0)
            {
                PinProgress = Math.Max(0, PinProgress + delta);
                return LastPull = PinPull.Moving;
            }
            if (!SealOff)
            {
                PinProgress = Math.Min(SealBind, PinProgress + delta);
                if (Strain(delta)) Mistake(SlipPinSeal, "봉인줄이 핀에 걸려 있다. 봉인줄부터 뗀다.", FactSeal);
                return LastPull = PinPull.BoundBySeal;
            }
            if (Hand == HandLever || Squeezing)
            {
                PinProgress = Math.Min(LeverBind, PinProgress + delta);
                if (Strain(delta)) Mistake(SlipPinLever, LeverBindLine, FactPinLever);
                return LastPull = PinPull.BoundByLever;
            }
            PinProgress = Math.Min(1, PinProgress + delta * PinGain(PinProgress));
            if (PinProgress < 1) return LastPull = PinPull.Moving;
            PinOut = true;
            PinTries++;
            Complete(StepPin);
            Say("안전핀이 빠졌다.", FactPinFree);
            return LastPull = PinPull.Out;
        }

        bool Strain(double delta)
        {
            _strain += delta;
            if (_saidThisGrab || _strain < StrainToSay) return false;
            _saidThisGrab = true;
            return true;
        }

        /// <summary>
        /// The whole pull in one go (the no-drag path: a click or a key). The same binds apply, and say why at once.
        /// </summary>
        public PinPull PullPinFully()
        {
            if (PinOut || !Reached(StepSeal)) return LastPull = PinPull.None;
            if (!SealOff || Hand == HandLever || Squeezing)
            {
                _strain = StrainToSay; _saidThisGrab = false;
                return PullPin(StrainToSay);
            }
            PinProgress = 1 - 1e-9;
            return PullPin(1);
        }

        /// <summary>
        /// The ring is let go. A pin that is not out goes back to rest; a real pull that stopped short is counted and
        /// told (the pin comes in one motion). True when it sprang back from a real pull.
        /// </summary>
        public bool ReleasePin()
        {
            _strain = 0; _saidThisGrab = false;
            if (PinOut) return false;
            bool half = PinProgress > HalfPull && LastPull == PinPull.Moving;
            PinProgress = 0;
            LastPull = PinPull.None;
            if (!half) return false;
            PinTries++;
            // a try, not a slip: a plain line (amber is for slips), with the reason the pin is stiff behind it
            Say("핀이 덜 빠져 제자리로 돌아갔다. 끝까지 한 번에 당긴다.", FactPinForce);
            return true;
        }

        // ------------------------------------------------------------------ 노즐

        /// <summary>A drag on the nozzle out of its clip (share of the way). True when it came out.</summary>
        public bool LiftNozzle(double delta)
        {
            if (NozzleOut) return false;
            if (!IsCurrent(StepNozzle)) { if (delta > 0) NotYet(); return false; }
            NozzleProgress = Math.Max(0, Math.Min(1, NozzleProgress + delta));
            return NozzleProgress >= 1 && TakeNozzle();
        }

        /// <summary>The nozzle is let go before it left the clip.</summary>
        public void ReleaseNozzle() { if (!NozzleOut) NozzleProgress = 0; }

        /// <summary>The nozzle comes out and points forward in one go (a click, a key). True when it did.</summary>
        public bool TakeNozzle()
        {
            if (NozzleOut) return false;
            if (!IsCurrent(StepNozzle)) { NotYet(); return false; }
            NozzleOut = true; NozzleProgress = 1;
            Complete(StepNozzle);
            Say("노즐을 빼서 앞쪽으로 향했다.", FactSweep);
            return true;
        }

        /// <summary>A later part was handled early: one quiet line naming the step that is due.</summary>
        void NotYet()
        {
            var c = Current;
            if (c != null && Due("notyet")) Say($"지금은 '{c.Title}' 차례다.");
        }

        // ------------------------------------------------------------------ 손잡이

        /// <summary>The lever is pressed (true) or let go (false). Squeezing puts the hand on the lever.</summary>
        public void Squeeze(bool held)
        {
            if (!Reached(StepSeal)) return;
            if (held == Squeezing) return;
            Squeezing = held;
            if (held) { Hand = HandLever; return; }
            Spraying = false;
            if (Empty)
            {
                // refilled in every mode: a recall bench that ran dry (from the clip, or a weak one) must still be finishable
                Empty = false;
                Powder = Charge;
                Say("분말을 다 썼다. 연습용이라 다시 채웠다.");
            }
            if (!IsCurrent(StepSqueeze)) return;
            // a weak one is not swept across the boards: letting go after a real squeeze is the lesson (the gauge was right)
            bool enough = Mode == Recall || Low ? SprayTime >= RecallSpray : Swept;
            if (!enough) return;
            Complete(StepSqueeze);
            Say("손잡이를 놓자 분말이 멈췄다.", FactRelease);
        }

        /// <summary>Where the nozzle points across the target (-1 left .. 1 right).</summary>
        public void SetAim(double x) => Aim = Math.Max(-1, Math.Min(1, x));

        public override void Tick(double dt)
        {
            base.Tick(dt);
            if (dt <= 0) return;
            _clock += dt;
            Spraying = false;
            if (!Squeezing) return;
            if (!PinOut)
            {
                if (Due("pinin")) Mistake(SlipSqueezePin, PinInLine);
                return;
            }
            if (Empty || Powder <= 0) { Empty = true; return; }
            // with the pin out the powder comes at once, the nozzle in its clip or not (design_notes: 쥐는 즉시 분사)
            Spraying = true;
            Powder = Math.Max(0, Powder - dt);
            if (Low && !_lowSaid) { _lowSaid = true; Say(LowLine, FactGauge, true); }
            if (!NozzleOut)
            {
                // wasted from the clip: advice, not a slip (no source names it)
                ClipTime += dt;
                if (Due("nozzle")) Say(ClipLine, FactSweep);
                if (Powder <= 0) { Empty = true; Spraying = false; }
                return;
            }
            SprayTime += dt;
            _cover[Zone(Aim)] += dt * Strength;
            if (!Swept && _cover.All(c => c >= CoverNeed))
            {
                Swept = true;
                if (IsCurrent(StepSqueeze) && Mode != Recall) Say("좌우로 쓸듯이 골고루 덮었다. 이제 손잡이를 놓는다.", FactSweep);
            }
            if (Powder <= 0) { Empty = true; Spraying = false; }
        }

        /// <summary>True when this warning has not been said for SayEvery seconds (and marks it said).</summary>
        bool Due(string key)
        {
            if (_saidAt.TryGetValue(key, out var at) && _clock - at < SayEvery) return false;
            _saidAt[key] = _clock;
            return true;
        }

        public override JObject Result()
        {
            var r = base.Result();
            r["pinTries"] = PinTries;
            r["hand"] = Hand;
            r["sprayed"] = SprayTime > 0;
            r["swept"] = Swept;
            if (Low) r["low"] = true;
            if (ClipTime > 0) r["clipSpray"] = Math.Round(ClipTime, 2);
            return r;
        }
    }
}

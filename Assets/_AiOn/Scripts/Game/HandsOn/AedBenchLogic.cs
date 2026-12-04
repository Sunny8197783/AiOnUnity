// 손으로 익히기, the AED gallery bench ("aed", free-look only): the pure rules. The unit stands on the turntable beside a
// training chest panel; the player finds its parts, presses the power button, wipes the damp chest, sticks the two pads
// where their pictures show, plugs in the separate connector, has everyone stand clear while it analyses, and presses the
// flashing shock button only once nobody touches the chest. The pads, the wipe and the connector are AedDrill's rules
// (the same as the CPR minigame's); the bench adds the order of the rail and the training partner's hand on the panel.
//
// The partner's hand is scenario (it makes the clear check something to do), not a rule: the rules shown with these
// steps are the facts ho_aed_analyze and ho_aed_shock. Pressing the shock button while the hand is on the chest is the
// recorded slip ("shock_touch"). The analysis here is a short wait (AnalyzeSeconds); no device timing is claimed.
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.HandsOn
{
    public sealed class AedBenchLogic : BenchLogic
    {
        public const string BenchId = "aed";
        public const string StepLook = "look", StepPower = AedDrill.Power, StepWipe = AedDrill.Wipe, StepPad1 = AedDrill.PadOne,
            StepPad2 = AedDrill.PadTwo, StepConnect = AedDrill.Connect, StepClear = AedText.Clear, StepShock = AedText.Shock;
        /// <summary>The parts the look step asks the player to find (the part ids the view registers).</summary>
        public const string PartPower = "power", PartShock = "shock";
        public const string SlipShockTouch = "shock_touch";
        /// <summary>The bench's short analysis wait (seconds): a pause on the bench, not a device's timing.</summary>
        public const double AnalyzeSeconds = 3;

        public override string Id => BenchId;

        public AedDrill Drill { get; }
        /// <summary>The training partner's hand is on the chest panel (at the analysis and again when the shock is ready).</summary>
        public bool HelperHands { get; private set; }
        public bool Analyzing { get; private set; }
        public double AnalyzeLeft { get; private set; }
        public bool Shocked { get; private set; }
        public int Clears { get; private set; }
        public int Unclear { get; private set; }
        readonly HashSet<string> _seen = new();

        /// <summary>The gallery bench always shows every step (mode is kept for the result; the rail is the same).</summary>
        public AedBenchLogic(string mode = FreeMode) : base(mode)
        {
            Drill = new AedDrill(damp: true, separate: true);
            StepList.Add(new BenchStep(StepLook, "둘러보기", "돌려 보며 전원 버튼과 충격 버튼을 찾는다.", null, "look"));
            StepList.Add(new BenchStep(StepPower, "전원 켜기", "전원 버튼을 누른다.", FactsHandsOn.AedPower, "power"));
            StepList.Add(new BenchStep(StepWipe, "땀 닦기", "패드 붙일 자리의 땀을 닦는다.", FactsHandsOn.AedWipe, "wipe"));
            StepList.Add(new BenchStep(StepPad1, "패드 1", "그림처럼 오른쪽 빗장뼈 아래에 붙인다.", FactsHandsOn.AedPads, "pad"));
            StepList.Add(new BenchStep(StepPad2, "패드 2", "그림처럼 왼쪽 젖꼭지 아래 옆구리에 붙인다.", FactsHandsOn.AedPads, "pad"));
            StepList.Add(new BenchStep(StepConnect, "커넥터 꽂기", "떨어져 있는 커넥터를 본체에 꽂는다.", FactsHandsOn.AedConnect, "switch"));
            StepList.Add(new BenchStep(StepClear, "물러나기", "모두 환자에게서 손을 떼게 한다.", FactsHandsOn.AedAnalyze, "listen"));
            StepList.Add(new BenchStep(StepShock, "충격 버튼", "모두 떨어졌는지 보고 깜빡이는 버튼을 누른다.", FactsHandsOn.AedShock, "power"));
        }

        public override IEnumerable<string> FactIds
        {
            get
            {
                foreach (var f in base.FactIds) yield return f;
                yield return FactsHandsOn.AedResume;
                yield return FactsHandsOn.AedRepeat;
            }
        }

        public bool HasSeen(string part) => _seen.Contains(part);

        /// <summary>The shock button is lit (the analysis is over and the shock is the step).</summary>
        public bool ShockReady => IsCurrent(StepShock) && !Analyzing;

        /// <summary>A part faced the camera long enough (look step): both buttons found completes it.</summary>
        public bool See(string part)
        {
            if (!IsCurrent(StepLook) || (part != PartPower && part != PartShock) || !_seen.Add(part)) return false;
            Say(part == PartPower ? "전원 버튼을 찾았다." : "충격 버튼을 찾았다.");
            if (_seen.Contains(PartPower) && _seen.Contains(PartShock) && Complete(StepLook)) Say("두 버튼을 모두 찾았다. 이제 전원부터 켠다.");
            return true;
        }

        public bool PressPower()
        {
            if (!Past(StepLook)) { Complete(StepLook); }
            if (!IsCurrent(StepPower)) return false;
            Drill.PressPower();
            Complete(StepPower);
            Say("전원이 켜졌다. 음성 안내가 시작된다.", FactsHandsOn.AedPower);
            return true;
        }

        /// <summary>Wiping strokes (AedDrill.WipeNeed units). True on the stroke that dried the chest.</summary>
        public bool Wipe(double amount)
        {
            if (!IsCurrent(StepWipe) || !Drill.DoWipe(amount)) return false;
            Complete(StepWipe);
            Say("땀을 닦았다.", FactsHandsOn.AedWipe);
            return true;
        }

        /// <summary>A pad let go on the panel (cm from the top of the breastbone; across + toward the manikin's left).</summary>
        public AedDrop DropPad(int pad, double across, double down)
        {
            pad = pad == 2 ? 2 : 1;
            if (IsCurrent(StepWipe)) { Say("먼저 땀을 닦는다.", FactsHandsOn.AedWipe); return AedDrop.NotYet; }
            if (!Reached(StepPad1) || Drill.HasPad(pad)) return Drill.HasPad(pad) ? AedDrop.Already : AedDrop.NotYet;
            var r = Drill.Drop(pad, across, down);
            switch (r)
            {
                case AedDrop.Placed:
                    // either pad may go first: the rail ticks pad 1 and pad 2 as they go on
                    MarkPads();
                    Say(Drill.Pad1 && Drill.Pad2 ? "패드 두 장이 모두 붙었다." : "패드가 붙었다.", FactsHandsOn.AedPads);
                    break;
                case AedDrop.Swapped: Say("그 자리는 다른 패드 자리다. 패드의 그림을 본다.", FactsHandsOn.AedPads); break;
                case AedDrop.Off: Say("그 자리가 아니다. 패드의 그림대로 붙인다.", FactsHandsOn.AedPads); break;
            }
            return r;
        }

        public AedDrop PlacePad(int pad)
        {
            var z = AedZones.Of(pad);
            return DropPad(pad, z.Across, z.Down);
        }

        void MarkPads()
        {
            if (Drill.Pad1) Step(StepPad1).Done = true;
            if (Drill.Pad2) Step(StepPad2).Done = true;
            if (Drill.Pad1 && Drill.Pad2 && IsCurrent(StepConnect)) Say("음성 안내: \"패드 커넥터를 연결하세요.\"", FactsHandsOn.AedConnect);
        }

        public bool Plug()
        {
            if (!IsCurrent(StepConnect) || !Drill.Plug()) return false;
            Complete(StepConnect);
            HelperHands = true; // the partner is still pressing on the panel
            Say("커넥터를 꽂았다. 음성 안내: \"분석 중입니다.\" 짝의 손이 아직 가슴에 있다.", FactsHandsOn.AedConnect);
            return true;
        }

        /// <summary>"모두 물러나세요": the partner's hand comes off. At the analysis it also completes the step and starts it.</summary>
        public bool Clear()
        {
            if (!(IsCurrent(StepClear) || IsCurrent(StepShock))) return false;
            Clears++;
            bool had = HelperHands;
            HelperHands = false;
            if (IsCurrent(StepClear))
            {
                Complete(StepClear);
                Analyzing = true; AnalyzeLeft = AnalyzeSeconds;
                Say("\"모두 물러나세요!\" 짝이 손을 뗐다. 분석이 이어진다."); // the shout is 소방청 material: no KACPR fact under it
            }
            else if (had) Say("\"모두 물러나세요!\" 짝이 손을 뗐다.");
            else Say("모두 떨어져 있다.", FactsHandsOn.AedShock);
            return true;
        }

        /// <summary>The flashing shock button: the slip while the partner's hand is on the chest, the shock once clear.</summary>
        public bool PressShock()
        {
            if (!ShockReady) return false;
            if (!AedZones.ShockOk(HelperHands, false))
            {
                Unclear++;
                Mistake(SlipShockTouch, "멈춤. 짝의 손이 아직 가슴에 있다.", FactsHandsOn.AedShock);
                return false;
            }
            Complete(StepShock);
            Shocked = true;
            Say("충격을 주었다. 바로 가슴압박을 다시 한다.", FactsHandsOn.AedResume);
            Say("기기는 다시 분석한다. 구급대가 올 때까지 이어 간다.", FactsHandsOn.AedRepeat);
            return true;
        }

        /// <summary>Enter: the next control (power, wipe, pads, connector, the clear call, then the shock).</summary>
        public bool Next()
        {
            if (IsCurrent(StepLook)) { Complete(StepLook); return true; }
            if (IsCurrent(StepPower)) return PressPower();
            if (IsCurrent(StepWipe)) return Wipe(AedDrill.WipeNeed);
            if (IsCurrent(StepPad1) || IsCurrent(StepPad2)) return PlacePad(Drill.Pad1 ? 2 : 1) == AedDrop.Placed;
            if (IsCurrent(StepConnect)) return Plug();
            if (IsCurrent(StepClear)) return Clear();
            if (IsCurrent(StepShock)) return HelperHands ? Clear() : PressShock();
            return false;
        }

        public override void Tick(double dt)
        {
            base.Tick(dt);
            if (!Analyzing || dt <= 0) return;
            AnalyzeLeft = Math.Max(0, AnalyzeLeft - dt);
            if (AnalyzeLeft > 0) return;
            Analyzing = false;
            HelperHands = true; // the partner reaches back to the chest: the check before the button
            Say("음성 안내: \"충격이 필요합니다. 깜빡이는 버튼을 누르세요.\" 짝의 손이 다시 가슴에 있다.", FactsHandsOn.AedShock);
        }

        public override JObject Result()
        {
            var o = base.Result();
            o["padRetries"] = Drill.PadRetries;
            o["padSwaps"] = Drill.PadSwaps;
            o["clears"] = Clears;
            o["unclear"] = Unclear;
            o["shocked"] = Shocked;
            return o;
        }
    }
}

// 손으로 익히기, the distribution board bench ("breaker"): the rules of the home 분전반. The Unity bench
// (UI/HandsOn/BreakerBench) feeds it the swing of the cover, a pick among the six breakers, the test button and the
// levers; it answers with angles, notes and steps.
//
// What is modelled, and where it comes from (facts.json, aed_utilities topic):
//  - the monthly check: the earth-leakage breaker (누전차단기) is the one with a test button on its face; pressing it
//    drops the lever with a click, and that means it works (ho_elec_test, a 2007 government source, shown with its
//    source and year). The lever is then pushed back up;
//  - the flood beat: once water starts to come in, the breaker is lowered at once, and never with wet hands
//    (ho_elec_flood). Touching the board with wet hands is the slip "wet"; drying the hands first is the move.
// Not modelled: lowering the breaker in an ordinary blackout (no source says so; the official blackout guidance is to
// unplug, switch off and check the board), a button colour, or how often to test.
// Pure (no UnityEngine); tested in HandsOnUtilitiesBreakerTests.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.HandsOn
{
    public sealed class BreakerBenchLogic : BenchLogic
    {
        public const string BenchId = "breaker";
        public override string Id => BenchId;

        public const string StepCover = "cover", StepFind = "find", StepTest = "test", StepReset = "reset", StepDry = "dry", StepMain = "main";
        public const string PartCover = "cover", PartMain = "main", PartRcd = "rcd", PartTest = "test", PartTowel = "towel";
        public const string PartBranch1 = "branch1", PartBranch2 = "branch2", PartBranch3 = "branch3", PartBranch4 = "branch4";
        /// <summary>The six breakers left to right as the board shows them (the main, the earth-leakage, four branches).</summary>
        public static readonly string[] Breakers = { PartMain, PartRcd, PartBranch1, PartBranch2, PartBranch3, PartBranch4 };

        public const string SlipWet = "wet";

        /// <summary>The levers' angles (degrees about their axis, the model's convention): on (up), tripped (the middle), off (down).</summary>
        public const double On = 0, Tripped = 28, Off = 56;
        /// <summary>The cover's full swing (degrees) and the share of it from which it counts as open.</summary>
        public const double CoverSwing = 115, CoverOpenAt = 0.55;
        /// <summary>A lever pushed this close to its end (degrees) snaps there; short of it, it springs back on release.</summary>
        public const double SnapWithin = 8;

        public const string FoundLine = "누전차단기를 찾았다. 앞면에 시험 버튼이 있다.";
        public const string TripLine = "\"탁\" 하고 스위치가 내려갔다. 전기가 끊겼다.";
        public const string ResetLine = "스위치를 다시 올렸다. 전기가 들어온다.";
        public const string DryLine = "수건으로 손의 물기를 닦았다.";
        public const string WetLine = "젖은 손으로 분전반을 만졌다. 손을 뗐다.";
        public const string MainLine = "주차단기를 내렸다. 집 안 전기가 모두 끊겼다.";
        /// <summary>The flood beat's "지금" line: the situation, not the answer.</summary>
        public const string FloodHint = "물이 차오르기 시작했다. 손이 젖어 있다.";
        /// <summary>The flood beat's rail title: the situation, not the answer.</summary>
        public const string FloodTitle = "물이 차오른다";

        readonly List<string> _picks = new();

        /// <summary>The cover's swing (0 shut .. 1 open).</summary>
        public double Cover { get; private set; }
        public double MainAngle { get; private set; } = On;
        public double RcdAngle { get; private set; } = On;
        /// <summary>Breakers picked that were not the earth-leakage one (plain lines, not slips).</summary>
        public int WrongPicks { get; private set; }
        /// <summary>Times the board was touched with wet hands.</summary>
        public int WetTouches { get; private set; }
        /// <summary>The test button has dropped the lever at least once.</summary>
        public bool Tested { get; private set; }

        public BreakerBenchLogic(string mode = Learn) : base(mode)
        {
            StepList.Add(new BenchStep(StepCover, "덮개 열기", "덮개를 잡고 경첩을 축으로 돌려 연다.", icon: "seal"));
            StepList.Add(new BenchStep(StepFind, "누전차단기 찾기", "앞면에 시험 버튼이 있는 차단기를 찾는다.", FactsHandsOn.ElecTest, icon: "look"));
            StepList.Add(new BenchStep(StepTest, "시험 버튼 누르기", "누전차단기의 시험 버튼을 누른다.", FactsHandsOn.ElecTest, icon: "switch"));
            StepList.Add(new BenchStep(StepReset, "다시 올리기", "내려간 스위치를 다시 위로 올린다.", FactsHandsOn.ElecTest, icon: "switch"));
            StepList.Add(new BenchStep(StepDry, FloodTitle, FloodHint, FactsHandsOn.ElecFlood, icon: "pad"));
            StepList.Add(new BenchStep(StepMain, "주차단기 내리기", "주차단기를 아래로 내린다.", FactsHandsOn.ElecFlood, icon: "power"));
        }

        /// <summary>A breaker's name in the lines and on its callout (the board's own labels).</summary>
        public static string NameOf(string part) => part switch
        {
            PartMain => "주차단기",
            PartRcd => "누전차단기",
            PartBranch1 => "전등",
            PartBranch2 => "전열",
            PartBranch3 => "주방",
            PartBranch4 => "에어컨",
            PartTest => "시험 버튼",
            PartTowel => "수건",
            PartCover => "덮개",
            _ => "",
        };

        /// <summary>The water has started to come in (the flood beat is running or behind us).</summary>
        public bool Flooding => Reached(StepDry);
        /// <summary>The hands are wet: from the start of the flood beat until they are dried.</summary>
        public bool HandsWet => Reached(StepDry) && !IsDone(StepDry);
        /// <summary>The house has power: the main and the earth-leakage breaker are both up.</summary>
        public bool Power => MainAngle <= On + 0.5 && RcdAngle <= On + 0.5;
        /// <summary>The cover stands open enough to reach the breakers.</summary>
        public bool CoverOpen => IsDone(StepCover);

        /// <summary>Swings the cover by a share of its swing (negative closes it); open from CoverOpenAt (it then swings fully open).</summary>
        public bool SwingCover(double share)
        {
            if (CoverOpen || Skipped) return false;
            Cover = Clamp(Cover + share, 0, 1);
            if (Cover < CoverOpenAt) return false;
            Cover = 1;
            Complete(StepCover);
            return true;
        }

        /// <summary>
        /// A breaker (or its test button) is picked while the earth-leakage one is being looked for: true for the
        /// earth-leakage breaker. Another one is named, plainly. False outside the step.
        /// </summary>
        public bool Pick(string part)
        {
            if (!IsCurrent(StepFind)) return false;
            if (part == PartRcd || part == PartTest)
            {
                Complete(StepFind);
                Say(FoundLine, FactsHandsOn.ElecTest);
                return true;
            }
            if (Array.IndexOf(Breakers, part) < 0) return false;
            WrongPicks++;
            _picks.Add(part);
            Say(part == PartMain ? "이건 주차단기다." : $"이건 '{NameOf(part)}' 차단기다.");
            return false;
        }

        /// <summary>
        /// The test button is pressed: the earth-leakage lever drops to the middle with a click. During the test step (or
        /// once the bench is done, to try again); during the search the same press finds the breaker first and then
        /// trips it, so a press on the button never does nothing.
        /// </summary>
        public bool PressTest()
        {
            if (IsCurrent(StepFind)) Pick(PartTest);
            bool free = Done || IsCurrent(StepTest);
            if (!free || RcdAngle > On + 0.5 || MainAngle > On + 0.5) return false;
            RcdAngle = Tripped;
            Tested = true;
            if (IsCurrent(StepTest)) Complete(StepTest);
            Say(TripLine, FactsHandsOn.ElecTest);
            return true;
        }

        /// <summary>
        /// The hand takes the main lever: with wet hands it is the slip (the hand comes away and the lever does not
        /// move). True when the lever may now be moved.
        /// </summary>
        public bool TouchMain()
        {
            if (HandsWet)
            {
                WetTouches++;
                Mistake(SlipWet, WetLine, FactsHandsOn.ElecFlood);
                return false;
            }
            return IsCurrent(StepMain) || Done;
        }

        /// <summary>
        /// Moves a lever by degrees (positive toward off). The earth-leakage lever goes up from the middle during the
        /// reset; the main goes down during the last step (after TouchMain). A lever brought within SnapWithin of its
        /// end snaps there and the step is done.
        /// </summary>
        public bool MoveLever(string part, double degrees)
        {
            if (Skipped) return false;
            if (part == PartRcd)
            {
                bool may = IsCurrent(StepReset) || (Done && RcdAngle > On);
                if (!may) return false;
                RcdAngle = Clamp(RcdAngle + degrees, On, Tripped);
                if (RcdAngle > On + SnapWithin) return false;
                RcdAngle = On;
                if (IsCurrent(StepReset)) Complete(StepReset);
                Say(ResetLine, FactsHandsOn.ElecTest);
                return true;
            }
            if (part == PartMain)
            {
                if (HandsWet || !(IsCurrent(StepMain) || Done)) return false;
                if (Done && MainAngle >= Off) return false;
                MainAngle = Clamp(MainAngle + degrees, On, Off);
                if (MainAngle < Off - SnapWithin) return false;
                MainAngle = Off;
                if (IsCurrent(StepMain)) Complete(StepMain);
                Say(MainLine, FactsHandsOn.ElecFlood);
                return true;
            }
            return false;
        }

        /// <summary>The hand lets go of a lever short of its end: it springs back (the earth-leakage one to the middle, the main up).</summary>
        public void Release(string part)
        {
            if (part == PartRcd && RcdAngle > On && RcdAngle < Tripped) RcdAngle = Tripped;
            if (part == PartMain && MainAngle > On && MainAngle < Off) MainAngle = On;
        }

        /// <summary>The towel: the hands are dried (the flood beat's first move). False outside it.</summary>
        public bool Dry()
        {
            if (!IsCurrent(StepDry)) return false;
            Complete(StepDry);
            Say(DryLine, FactsHandsOn.ElecFlood);
            return true;
        }

        public override IEnumerable<string> FactIds => base.FactIds.Concat(new[] { FactsHandsOn.ElecTest, FactsHandsOn.ElecFlood }).Distinct();

        public override JObject Result()
        {
            var r = base.Result();
            r["tested"] = Tested;
            r["wrongPicks"] = WrongPicks;
            r["picks"] = new JArray(_picks);
            r["wetTouches"] = WetTouches;
            r["mainOff"] = MainAngle >= Off;
            return r;
        }

        static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    }
}

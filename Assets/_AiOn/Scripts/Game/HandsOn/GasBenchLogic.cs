// 손으로 익히기, the gas bench ("gas"): the rules of shutting the gas off on a kitchen wall, in the order the official
// guidance gives, then the "가스 냄새가 난다면" beat. The Unity bench (UI/HandsOn/GasBench) feeds it turns of the
// handles (a quarter turn each, by drag, key or click), presses on the two switches and the slide of the window.
//
// What is modelled, and where it comes from (facts.json, aed_utilities topic):
//  - the order: the burner's cock (연소기 콕, the range knob), then the 중간밸브, then the main valve at the meter
//    (ho_gas_close, ho_gas_main). A handle turned out of order budges and goes no further, and the line names the
//    one that comes first (ho_gas_main gives the whole order). That is a plain line, not a slip: the sources give the
//    order, they do not name turning the wrong one as a mistake;
//  - the beat: with the smell of gas in the kitchen, touching an electrical switch (the light, the range hood's fan)
//    is the documented mistake (ho_gas_no_electric), recorded as the slip "electric"; opening the window is the move
//    the guidance gives (ho_gas_close: 창문과 출입문을 열어 환기). Opened without touching a switch, a second soft line
//    carries ho_gas_no_electric, so the reason reaches the player on the right path too (the screen shows a fact only
//    with a note);
//  - the framing: the first hint starts "가스가 샌다고 해 보자", since both facts are conditional (가스가 새면, 재난이 나면).
// Not modelled as a rule: which way a handle turns. The model's handles end across the pipe because that is how a
// ball valve looks shut; no line here says so, since the sources only say "잠근다".
// Pure (no UnityEngine); tested in HandsOnUtilitiesGasTests.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.HandsOn
{
    /// <summary>What a turn of a gas handle did.</summary>
    public enum GasTurn { None, Moving, Blocked, Closed }

    public sealed class GasBenchLogic : BenchLogic
    {
        public const string BenchId = "gas";
        public override string Id => BenchId;

        public const string StepKnob = "knob", StepMid = "mid", StepMain = "main", StepAir = "air";
        public const string PartKnob = "knob", PartMid = "mid", PartMain = "main", PartWindow = "window", PartLight = "lightSwitch", PartHood = "hoodSwitch";
        /// <summary>The three handles, in the order they are shut.</summary>
        public static readonly string[] Handles = { PartKnob, PartMid, PartMain };
        /// <summary>The two electrical switches of the beat.</summary>
        public static readonly string[] Switches = { PartLight, PartHood };

        public const string SlipElectric = "electric";

        /// <summary>A handle snaps shut once turned this far (share of its quarter turn); the window counts as open from here.</summary>
        public const double CloseAt = 0.9, OpenAt = 0.75;
        /// <summary>How far a handle turned out of order budges before it stops (share of its quarter turn).</summary>
        public const double Wiggle = 0.08;
        /// <summary>The same order line is not repeated more often than this (seconds).</summary>
        public const double SayEvery = 2.6;

        public const string KnobDone = "불이 꺼졌다. 연소기 콕을 잠갔다.";
        public const string MidDone = "중간밸브를 잠갔다.";
        public const string MainDone = "계량기 옆 메인밸브까지 잠갔다.";
        public const string WindowDone = "창문을 열었다. 바람이 통한다.";
        public const string LightLine = "전등 스위치를 눌렀다.";
        public const string HoodLine = "환풍기 스위치를 눌렀다.";
        /// <summary>Said after WindowDone when no switch was pressed: the reason the switches were left alone (ho_gas_no_electric).</summary>
        public const string SwitchesLeftLine = "전등과 환풍기 스위치는 건드리지 않았다.";
        /// <summary>The first step's "지금" line: the situation first, so shutting the gas never reads as a routine check.</summary>
        public const string KnobHint = "가스가 샌다고 해 보자. 켜진 불의 손잡이를 꺼짐까지 돌린다.";
        /// <summary>The beat's rail title: the situation, not the answer.</summary>
        public const string SmellTitle = "가스 냄새가 난다면";
        /// <summary>The beat's "지금" line: the situation, not the answer.</summary>
        public const string SmellHint = "가스 냄새가 난다면? 이 주방에서 할 일을 고른다.";

        readonly Dictionary<string, double> _shut = new() { [PartKnob] = 0, [PartMid] = 0, [PartMain] = 0 };
        readonly List<string> _touched = new();
        double _clock, _saidOrderAt = double.NegativeInfinity;

        /// <summary>How open the window is (0 shut .. 1 open).</summary>
        public double Window { get; private set; }
        /// <summary>Turns stopped because another handle comes first (each told line counts once).</summary>
        public int OutOfOrder { get; private set; }
        /// <summary>The switches pressed during the beat, in order (a repeat counts again).</summary>
        public IReadOnlyList<string> Touched => _touched;
        /// <summary>The last switch pressed (the view flashes it), or null.</summary>
        public string LastSwitch { get; private set; }

        public GasBenchLogic(string mode = Learn) : base(mode)
        {
            StepList.Add(new BenchStep(StepKnob, "연소기 콕 잠그기", KnobHint, FactsHandsOn.GasClose, icon: "dial"));
            StepList.Add(new BenchStep(StepMid, "중간밸브 잠그기", "배관 중간의 중간밸브를 돌려 잠근다.", FactsHandsOn.GasClose, icon: "valve"));
            StepList.Add(new BenchStep(StepMain, "메인밸브 잠그기", "계량기 옆 메인밸브도 돌려 잠근다.", FactsHandsOn.GasMain, icon: "valve"));
            StepList.Add(new BenchStep(StepAir, SmellTitle, SmellHint, FactsHandsOn.GasNoElectric, icon: "look"));
        }

        /// <summary>The step a handle belongs to (the part ids are the step ids), or null.</summary>
        public static string StepOf(string part) => Array.IndexOf(Handles, part) >= 0 ? part : null;

        /// <summary>The handle's name in the lines.</summary>
        public static string NameOf(string part) => part switch
        {
            PartKnob => "연소기 콕",
            PartMid => "중간밸브",
            PartMain => "메인밸브",
            PartWindow => "창문",
            PartLight => "전등 스위치",
            PartHood => "환풍기 스위치",
            _ => "",
        };

        /// <summary>How far the handle is turned toward shut (0 open, the range lit .. 1 shut).</summary>
        public double Shut(string part) => _shut.TryGetValue(part ?? "", out var v) ? v : 0;
        public bool IsShut(string part) => Shut(part) >= 1;

        /// <summary>The flame on the range: 1 full, 0 out (it falls as the knob turns toward 꺼짐).</summary>
        public double Flame => IsShut(PartKnob) ? 0 : Math.Max(0, 1 - Shut(PartKnob) * 1.1);

        /// <summary>
        /// Turns a handle by a share of its quarter turn (positive toward shut). The handle of the current step turns
        /// and snaps shut at CloseAt; another one budges by Wiggle at most and the line names the one that comes first.
        /// </summary>
        public GasTurn Turn(string part, double share)
        {
            string step = StepOf(part);
            if (step == null || IsShut(part) || Skipped) return GasTurn.None;
            double v = Shut(part);
            if (!IsCurrent(step))
            {
                _shut[part] = Clamp(v + share, 0, Wiggle);
                if (share > 0 && _clock - _saidOrderAt >= SayEvery)
                {
                    _saidOrderAt = _clock;
                    OutOfOrder++;
                    var cur = Current;
                    Say(cur != null && StepOf(cur.Id) != null ? $"순서가 있다. {NameOf(cur.Id)}부터 잠근다." : "순서가 있다.", FactsHandsOn.GasMain);
                }
                return GasTurn.Blocked;
            }
            v = Clamp(v + share, 0, 1);
            if (v < CloseAt) { _shut[part] = v; return GasTurn.Moving; }
            _shut[part] = 1;
            Complete(step);
            switch (part)
            {
                case PartKnob: Say(KnobDone, FactsHandsOn.GasClose); break;
                case PartMid: Say(MidDone, FactsHandsOn.GasClose); break;
                default: Say(MainDone, FactsHandsOn.GasMain); break;
            }
            return GasTurn.Closed;
        }

        /// <summary>The hand lets go of a handle: one turned out of order goes back to where it was (open).</summary>
        public void Release(string part)
        {
            string step = StepOf(part);
            if (step != null && !IsShut(part) && !IsCurrent(step)) _shut[part] = 0;
        }

        /// <summary>The beat: a press on an electrical switch while the smell is in the room (the slip). False outside the beat.</summary>
        public bool TouchSwitch(string part)
        {
            if (Array.IndexOf(Switches, part) < 0 || !IsCurrent(StepAir)) return false;
            _touched.Add(part);
            LastSwitch = part;
            Mistake(SlipElectric, part == PartLight ? LightLine : HoodLine, FactsHandsOn.GasNoElectric);
            return true;
        }

        /// <summary>Slides the window open by a share (negative closes it); open from OpenAt: the beat is done. False outside the beat.</summary>
        public bool SlideWindow(double share)
        {
            if (!IsCurrent(StepAir)) return false;
            Window = Clamp(Window + share, 0, 1);
            if (Window < OpenAt) return false;
            Window = 1;
            Complete(StepAir);
            Say(WindowDone, FactsHandsOn.GasClose);
            // the right move alone never shows why the switches were wrong: say it here, softly, with its fact
            if (_touched.Count == 0) Say(SwitchesLeftLine, FactsHandsOn.GasNoElectric);
            return true;
        }

        public override void Tick(double dt)
        {
            base.Tick(dt);
            if (dt > 0) _clock += dt;
        }

        public override IEnumerable<string> FactIds => base.FactIds.Concat(new[] { FactsHandsOn.GasClose, FactsHandsOn.GasMain, FactsHandsOn.GasNoElectric }).Distinct();

        public override JObject Result()
        {
            var r = base.Result();
            r["outOfOrder"] = OutOfOrder;
            r["electric"] = _touched.Count > 0;
            r["switches"] = new JArray(_touched);
            r["window"] = Window >= 1;
            return r;
        }

        static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        // ------------------------------------------------------------------ turning a handle by dragging (shared by the utility benches)

        /// <summary>
        /// The turn (radians, positive about the handle's axis) a pointer movement gives when it drags the end of a
        /// handle: the movement (dx, dy) projected on the way that end moves on the screen per radian (tx, ty). An end
        /// seen almost edge on moves very little on the screen; it never counts as moving less than MinTangent per
        /// radian, so a small movement never spins it round.
        /// </summary>
        public static double DragTurn(double dx, double dy, double tx, double ty)
        {
            double len2 = tx * tx + ty * ty;
            if (len2 < 1e-12) return 0;
            return (dx * tx + dy * ty) / Math.Max(len2, MinTangent * MinTangent);
        }

        /// <summary>The least a handle's end counts as moving on the screen per radian (canvas units).</summary>
        public const double MinTangent = 60;
    }
}

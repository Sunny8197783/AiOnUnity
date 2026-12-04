// 손으로 익히기, the radio bench ("radio"): the rules (pure; the Unity half is UI/HandsOn/RadioBench). The player turns a
// portable emergency radio over to find its parts, opens the battery door on the back and seats two AA cells (a cell
// goes in only with its + end on the moulded + mark; the second slot runs the other way), rolls the power wheel past its
// click, slides the band switch to FM, pulls the antenna out, turns the dial slowly onto the broadcaster the story names
// and listens. In an emergency (recall) only power, antenna and tuning are asked for.
//
// What is official and what is not: why to do it (listen to the radio at once on an alert, keep spare batteries, keep
// listening in a shelter, the FM band) comes from the verified facts (FactsHandsOn.Radio*). How this radio is handled
// (the order of power, band, antenna, the crank) is generic device handling and is never shown as a rule: the steps run
// in the order of the rail, but power, band and antenna may be done in any order, as on a real radio. The stations are
// the story's own (fictional frequencies); nothing here names a real channel.
//
// The flat-battery branch (the story says the cells are low or dead): the cells light the lamp dimly and die; then the
// crank, unfolded and turned steadily, fills the charge lamp (never a number) and the radio runs on that. A radio with no
// cells at all (battery "none", recall only: the story found no cells to put in) goes straight to the crank.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.HandsOn
{
    /// <summary>What happened when a cell was offered to the bay.</summary>
    public enum CellTry { None, Seated, Reversed, DoorShut, Full }

    public sealed class RadioBenchLogic : BenchLogic
    {
        public const string BenchId = "radio";
        public override string Id => BenchId;

        public const string StepLook = "look", StepBatteries = "batteries", StepPower = "power", StepBand = "band", StepAntenna = "antenna", StepTune = "tune", StepListen = "listen";
        public const string PartDoor = "door", PartAntenna = "antenna", PartDial = "dial", PartBand = "band", PartWheel = "wheel", PartCrank = "crank", PartScale = "scale";
        /// <summary>The parts the look-round finds (the battery door is on the back: the radio has to be turned over).</summary>
        public static readonly string[] LookParts = { PartDoor, PartAntenna, PartDial, PartBand };
        public const string BatteryOk = "ok", BatteryLow = "low", BatteryDead = "dead", BatteryNone = "none";
        public const string BandFm = "FM", BandAm = "AM";
        public const string SlipReversed = "cell_reversed";

        /// <summary>The story's broadcaster when no station list is given (StoryCommon.RadioFreq; a test pins them equal).</summary>
        public const double DefaultTarget = 102.1;
        public const double DefaultStart = 89.5;
        /// <summary>Clarity at which a station is locked (RadioLogic.Lock, the listening screen's own threshold).</summary>
        public const double Lock = 0.75;
        /// <summary>Seconds the needle must stay locked, turned slowly or still, before it counts as tuned.</summary>
        public const double LockHold = 0.6;
        /// <summary>A dial turning faster than this (MHz/s) smears the signal and never locks.</summary>
        public const double LockSpeed = 1.0;
        /// <summary>The station's window (MHz either side) where a fast pass counts as running past it.</summary>
        public const double Window = 0.15;
        /// <summary>The antenna's pull at which it counts as out; folded, only this share of a signal gets through.</summary>
        public const double AntennaOut = 0.95, AntennaFolded = 0.6;
        /// <summary>The share of the antenna's pull that raises it upright; the rest telescopes the sections out.</summary>
        public const double AntennaRaise = 0.3;
        /// <summary>The power wheel's click (share of its travel): past it the radio is switched on. The key turns it to WheelOn.</summary>
        public const double WheelClick = 0.15, WheelOn = 0.55;
        /// <summary>Flat cells: how bright the lamp comes on (0..1) and for how long before they die (seconds).</summary>
        public const double FlatGlowLevel = 0.3, FlatGlowSeconds = 1.4;
        /// <summary>Turns of the crank to fill the charge lamp, and the steady pace (turns per second) that charges best.</summary>
        public const double CrankTurns = 6, CrankSteadyMin = 0.6, CrankSteadyMax = 3.0;
        /// <summary>Seconds the broadcast plays before the listen step is done by itself.</summary>
        public const double ListenSeconds = 2.0;
        /// <summary>The story's charge (percent) at or under which the radio's cells count as low (three listens of RadioDrain).</summary>
        public const double LowCharge = 12;

        public const string NoCellsLine = "건전지가 없어 켜지지 않는다.";
        public const string FlatLine = "불이 희미하게 들어왔다가 꺼진다. 건전지가 거의 다 닳았다.";
        public const string CrankHint = "뒷면 손잡이를 펴서 꾸준히 돌려 충전한다.";
        public const string NoCellsCrankHint = "건전지가 없다. 뒷면 손잡이를 펴서 꾸준히 돌려 충전한다.";
        public const string PowerHint = "옆면 전원 바퀴를 딸깍 걸릴 때까지 위로 굴린다.";
        public const string ReversedLine = "들어가지 않는다. 칸에 새겨진 +, - 표시에 맞춰 뒤집는다.";
        public const string OvershootLine = "지나쳤다. 천천히 되돌린다.";

        public string Battery { get; }
        public bool Shelter { get; }
        public IReadOnlyList<RadioStation> Stations => _stations;
        /// <summary>The station to tune: the first official one of the list, else the first.</summary>
        public RadioStation Target { get; }
        public RadioBenchDial Dial { get; }

        readonly List<RadioStation> _stations = new();
        readonly HashSet<string> _seen = new();
        readonly HashSet<RadioStation> _toldOther = new();

        public RadioBenchLogic(string mode = Learn, IEnumerable<RadioStation> stations = null, string battery = BatteryOk, bool shelter = false,
            double start = DefaultStart, string band = null) : base(mode)
        {
            // a learn bench always has its two cells on the table: "none" there means cells that are flat
            var b = NormalBattery(battery);
            Battery = b == BatteryNone && Mode != Recall ? BatteryDead : b;
            Shelter = shelter;
            foreach (var s in stations ?? Enumerable.Empty<RadioStation>())
                if (s != null && !double.IsNaN(s.Freq) && s.Freq >= RadioBenchDial.FmMin && s.Freq <= RadioBenchDial.FmMax) _stations.Add(s);
            if (_stations.Count == 0) _stations.AddRange(DefaultStations());
            Target = _stations.FirstOrDefault(s => s.Kind == "official") ?? _stations[0];
            Dial = new RadioBenchDial(double.IsNaN(start) || start == 0 ? DefaultStart : start);
            bool recall = Mode == Recall;
            // learn: the radio is found as it was put away (cells out, set to AM); recall: the story has the cells in
            Band = band == BandFm || band == BandAm ? band : recall ? BandFm : BandAm;
            if (recall && Battery != BatteryNone) { _cellIn[0] = 0; _cellIn[1] = 1; }

            if (!recall)
            {
                StepList.Add(new BenchStep(StepLook, "둘러보기", "돌려 보며 네 부품을 찾는다. 건전지 덮개는 뒷면에 있다.", icon: "look"));
                StepList.Add(new BenchStep(StepBatteries, "건전지 넣기",
                    FlatCells ? "덮개를 열고 건전지 두 개를 + 표시에 맞춰 넣는다. 거의 다 닳은 건전지다." : "덮개를 열고 건전지 두 개를 + 표시에 맞춰 넣는다.",
                    FactsHandsOn.RadioBatteries, "pad"));
            }
            StepList.Add(new BenchStep(StepPower, "전원 켜기", Battery == BatteryNone ? NoCellsCrankHint : PowerHint, null, "power"));
            if (!recall) StepList.Add(new BenchStep(StepBand, "FM으로", "밴드 스위치를 FM 쪽으로 민다.", FactsHandsOn.RadioFm, "switch"));
            StepList.Add(new BenchStep(StepAntenna, "안테나 뽑기", "안테나 끝을 잡고 위로 끝까지 뽑는다.", null, "pin"));
            // recall has no listen step: the tuning carries why (listen at once on an alert; in a shelter, keep listening)
            StepList.Add(new BenchStep(StepTune, "주파수 맞추기", $"다이얼을 천천히 돌려 {MhzText(Target.Freq)}MHz에 맞춘다.", recall ? ListenFact : null, "dial"));
            if (!recall) StepList.Add(new BenchStep(StepListen, "방송 확인", "잡음이 걷히면 안내 방송을 잠시 들어 본다.", ListenFact, "listen"));
        }

        /// <summary>The bench from the screen's options: { stations: [{ freq, name, kind }], battery, shelter, start, band }.</summary>
        public static RadioBenchLogic From(string mode, JObject o)
        {
            o ??= new JObject();
            var start = Num(o["start"]);
            return new RadioBenchLogic(mode, ParseStations(o["stations"]), Str(o["battery"]), o["shelter"]?.Type == JTokenType.Boolean && (bool)o["shelter"],
                start ?? DefaultStart, Str(o["band"]));
        }

        public static string NormalBattery(string b) => b == BatteryLow ? BatteryLow : b == BatteryDead ? BatteryDead : b == BatteryNone ? BatteryNone : BatteryOk;

        /// <summary>The fact the broadcast carries: keep listening in a shelter, else listen at once on an alert.</summary>
        public string ListenFact => Shelter ? FactsHandsOn.RadioShelter : FactsHandsOn.RadioListen;

        /// <summary>The story's battery state for a radio: fresh cells just put in are ok; a charge at or under LowCharge is low; 0 is dead.</summary>
        public static string BatteryFor(double? charge, bool fresh)
        {
            if (fresh || charge == null || double.IsNaN(charge.Value)) return BatteryOk;
            if (charge.Value <= 0) return BatteryDead;
            return charge.Value <= LowCharge ? BatteryLow : BatteryOk;
        }

        public static List<RadioStation> DefaultStations() => new()
        {
            new RadioStation { Freq = 95.1, Name = "음악 방송", Kind = "music" },
            new RadioStation { Freq = DefaultTarget, Name = "재난방송 주관방송사 라디오 (가상)", Kind = "official" },
        };

        public static List<RadioStation> ParseStations(JToken t)
        {
            var r = new List<RadioStation>();
            if (!(t is JArray a)) return r;
            foreach (var x in a)
            {
                if (!(x is JObject s)) continue;
                var f = Num(s["freq"]);
                if (f == null) continue;
                r.Add(new RadioStation { Freq = f.Value, Name = Str(s["name"]) ?? "", Kind = Str(s["kind"]) ?? "" });
            }
            return r;
        }

        static double? Num(JToken t) => t != null && (t.Type == JTokenType.Float || t.Type == JTokenType.Integer) ? (double)t : (double?)null;
        static string Str(JToken t) => t?.Type == JTokenType.String ? (string)t : null;
        public static string MhzText(double mhz) => (Math.Round(mhz * 10) / 10).ToString("0.0", CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ state

        /// <summary>The look-round is behind us (or this mode has none): the parts can be handled.</summary>
        public bool Ready => Past(StepLook);
        public IReadOnlyCollection<string> Seen => _seen;
        public bool HasSeen(string part) => _seen.Contains(part);

        public bool DoorOpen { get; private set; }
        /// <summary>A drag on the door that has not decided yet (0 shut .. 1 open).</summary>
        public double DoorProgress { get; private set; }

        // which cell sits in each slot (-1: empty); each cell's way round (+1: its + end where the cell lay, -1 turned over)
        readonly int[] _cellIn = { -1, -1 };
        readonly int[] _facing = { 1, 1 };
        /// <summary>The slot markers' ways round as the model has them: slot 0 takes a cell as it lies, slot 1 a turned one.</summary>
        public int[] SlotSign = { 1, -1 };
        public int Held { get; private set; } = -1;
        public int Reversals { get; private set; }

        public double Wheel { get; private set; }
        public bool SwitchOn => Wheel >= WheelClick;
        public bool CellsIn => _cellIn[0] >= 0 && _cellIn[1] >= 0;
        public bool FlatCells => Battery != BatteryOk;
        public bool CellsSpent { get; private set; }
        double _glow = -1;

        public bool HandleOut { get; private set; }
        public double CrankDegrees { get; private set; }
        public double Charge { get; private set; }
        public bool ChargeFull => Charge >= 1;
        /// <summary>The crank's pace now (turns per second, smoothed): the view's ratchet and the status read it.</summary>
        public double CrankRate { get; private set; }
        double _crankFrame;
        bool _toldFold;

        public string Band { get; private set; }
        public double Antenna { get; private set; }
        public double Raise => Math.Min(1, Antenna / AntennaRaise);
        public double Extend => Math.Max(0, (Antenna - AntennaRaise) / (1 - AntennaRaise));
        public bool AntennaUp => Antenna >= AntennaOut;

        /// <summary>The radio plays: switched on, and running on good cells or on a full crank charge.</summary>
        public bool Powered => SwitchOn && ((CellsIn && !FlatCells) || ChargeFull);
        /// <summary>How bright the power lamp is (0..1): full while it plays, dim while flat cells give their last.</summary>
        public double PowerLamp => Powered ? 1 : _glow >= 0 && !CellsSpent ? FlatGlowLevel * Math.Max(0, 1 - _glow / FlatGlowSeconds) : 0;

        /// <summary>The station nearest the needle and its clarity before the antenna and the speed (0 off or on AM).</summary>
        public RadioSignalResult Raw => Powered && Band == BandFm ? Drills.RadioSignal(Dial.Mhz, _stations) : new RadioSignalResult(null, 0);
        public double AntennaFactor => AntennaFolded + (1 - AntennaFolded) * (0.25 * Raise + 0.75 * Extend);
        public static double SpeedFactor(double speed) => speed <= LockSpeed ? 1 : Math.Max(0.4, 1 - (speed - LockSpeed) / 5);
        /// <summary>What reaches the speaker, 0..1: the station's signal through the antenna, smeared by a fast turn.</summary>
        public double Clarity => Raw.Clarity * AntennaFactor * SpeedFactor(Dial.Speed);
        /// <summary>The needle is on the target, clear: the broadcast is coming through.</summary>
        public bool OnStation { get { var r = Raw; return r.Station == Target && r.Clarity * AntennaFactor >= Lock; } }
        /// <summary>MHz from the needle to the nearest station (the whistle's pitch); large on AM or with no station.</summary>
        public double Offset => Band != BandFm || _stations.Count == 0 ? 9 : _stations.Min(s => Math.Abs(s.Freq - Dial.Mhz));

        public bool Tuned { get; private set; }
        public bool Heard { get; private set; }
        public int Overshoots { get; private set; }
        /// <summary>Seconds the needle has stayed locked (LockHold tunes it).</summary>
        public double LockTime { get; private set; }
        double _listen, _otherT, _lastOvershoot = -10;
        bool _inWindow, _fastInWindow, _wasPowered, _toldAm, _toldWeak, _toldNoCells;
        double _weakT;

        // ------------------------------------------------------------------ the look-round

        public bool See(string part)
        {
            if (!IsCurrent(StepLook) || Array.IndexOf(LookParts, part) < 0 || !_seen.Add(part)) return false;
            if (LookParts.All(_seen.Contains)) { Complete(StepLook); Say("부품을 모두 찾았다. 이제 직접 다뤄 본다."); }
            return true;
        }

        // ------------------------------------------------------------------ the battery door and the cells

        bool CellsWanted => Ready && Has(StepBatteries) && !CellsIn;

        public void PullDoor(double along)
        {
            if (!CellsWanted && !DoorOpen) return;
            DoorProgress = Math.Max(0, Math.Min(1, DoorProgress + along));
            if (DoorProgress >= 1 && !DoorOpen) OpenDoor(); // pulled all the way down: it is open without waiting for the hand to let go
        }

        /// <summary>The drag on the door ends: past half way it falls open, else it shuts again.</summary>
        public void ReleaseDoor()
        {
            if (DoorProgress >= 0.5) OpenDoor(); else if (!DoorOpen) DoorProgress = 0; else DoorProgress = 1;
        }

        public bool OpenDoor()
        {
            if (DoorOpen || !CellsWanted) { if (DoorOpen) DoorProgress = 1; return false; }
            DoorOpen = true; DoorProgress = 1;
            Say("덮개를 열었다. 칸 바닥에 +, - 표시가 있다.");
            return true;
        }

        public bool CloseDoor()
        {
            if (!DoorOpen || Held >= 0) return false;
            DoorOpen = false; DoorProgress = 0;
            return true;
        }

        public bool CellSeated(int cell) => _cellIn[0] == cell || _cellIn[1] == cell;
        /// <summary>The slot a cell sits in (-1: loose).</summary>
        public int SlotOf(int cell) => _cellIn[0] == cell ? 0 : _cellIn[1] == cell ? 1 : -1;
        public int CellIn(int slot) => slot >= 0 && slot < 2 ? _cellIn[slot] : -1;
        /// <summary>The first free slot (-1: both full).</summary>
        public int NextSlot => _cellIn[0] < 0 ? 0 : _cellIn[1] < 0 ? 1 : -1;
        public int Facing(int cell) => cell >= 0 && cell < 2 ? _facing[cell] : 1;
        /// <summary>The cell would go into the next free slot the way it is held now.</summary>
        public bool Fits(int cell) { int s = NextSlot; return s >= 0 && cell >= 0 && cell < 2 && _facing[cell] == SlotSign[s]; }

        /// <summary>The hand takes a loose cell off the table.</summary>
        public bool TakeCell(int cell)
        {
            if (cell < 0 || cell > 1 || !CellsWanted || CellSeated(cell)) return false;
            Held = cell;
            return true;
        }

        /// <summary>The held cell is turned end for end.</summary>
        public bool FlipCell(int cell = -1)
        {
            if (cell < 0) cell = Held;
            if (cell < 0 || cell > 1 || CellSeated(cell)) return false;
            _facing[cell] = -_facing[cell];
            return true;
        }

        /// <summary>The cell is put back on the table.</summary>
        public void PutBack(int cell) { if (Held == cell) Held = -1; }

        /// <summary>The cell is pushed into the next free slot: it seats only with its + end on the moulded + mark.</summary>
        public CellTry Insert(int cell)
        {
            if (cell < 0 || cell > 1 || !Ready || CellSeated(cell)) return CellTry.None;
            if (!DoorOpen) { Say("덮개부터 연다."); return CellTry.DoorShut; }
            int slot = NextSlot;
            if (slot < 0) return CellTry.Full;
            if (_facing[cell] != SlotSign[slot])
            {
                Reversals++;
                if (Held == cell) Held = -1;
                Mistake(SlipReversed, ReversedLine);
                return CellTry.Reversed;
            }
            _cellIn[slot] = cell;
            if (Held == cell) Held = -1;
            if (CellsIn)
            {
                Say("건전지 두 개를 넣었다.", FactsHandsOn.RadioBatteries);
                if (SwitchOn) Switched(true); // the wheel was left on: the cells take over now
                Evaluate();
            }
            else Say("딸깍 들어갔다. 다음 칸은 방향이 반대다.");
            return CellTry.Seated;
        }

        // ------------------------------------------------------------------ the power wheel and the crank

        /// <summary>The wheel is rolled to a share of its travel (0 off .. 1 loudest); crossing the click switches it.</summary>
        public void SetWheel(double w)
        {
            if (!Ready || double.IsNaN(w)) return;
            bool was = SwitchOn;
            Wheel = Math.Max(0, Math.Min(1, w));
            if (SwitchOn != was) Switched(SwitchOn);
            Evaluate();
        }

        public void RollWheel(double delta) => SetWheel(Wheel + delta);

        /// <summary>The key and the click: off to WheelOn, on to off.</summary>
        public void ToggleWheel() => SetWheel(SwitchOn ? 0 : WheelOn);

        void Switched(bool on)
        {
            if (!on) return;
            if (!CellsIn && !ChargeFull) { if (!_toldNoCells) { _toldNoCells = true; Say(NoCellsLine); } return; }
            if (CellsIn && FlatCells && !ChargeFull)
            {
                if (CellsSpent) Say("불이 들어오지 않는다. 손잡이로 충전한다.");
                else _glow = 0;
            }
        }

        public bool CrankWanted => Ready && FlatCells;
        /// <summary>No cells in the bay at all (battery "none" in recall): only the crank can run it.</summary>
        public bool NoCells => Battery == BatteryNone && !CellsIn;
        /// <summary>The crank is what the radio needs now: the cells died (or there are none) and the charge is not full.</summary>
        public bool CrankNow => CrankWanted && (CellsSpent || NoCells) && !ChargeFull;

        public bool UnfoldCrank(bool out_)
        {
            if (!CrankWanted || HandleOut == out_) return false;
            HandleOut = out_;
            return true;
        }

        /// <summary>The crank is turned by degrees (either way charges; a steady pace charges best).</summary>
        public void TurnCrank(double degrees)
        {
            if (!CrankWanted || double.IsNaN(degrees) || degrees == 0) return;
            if (!HandleOut) { if (!_toldFold) { _toldFold = true; Say("손잡이를 먼저 펴야 돌릴 수 있다."); } return; }
            CrankDegrees += degrees;
            _crankFrame += Math.Abs(degrees);
        }

        /// <summary>How much a turn counts at a pace (turns per second): 1 inside the steady band, less when slower or much faster (pure; tested).</summary>
        public static double Steadiness(double rate)
        {
            if (rate <= 0) return 0;
            if (rate < CrankSteadyMin) return rate / CrankSteadyMin;
            if (rate > CrankSteadyMax) return Math.Max(0.3, CrankSteadyMax / rate);
            return 1;
        }

        // ------------------------------------------------------------------ band, antenna, dial

        public bool SetBand(string band)
        {
            if (!Ready || (band != BandFm && band != BandAm) || band == Band) return false;
            Band = band;
            if (band == BandFm) Say("FM 눈금으로 바꿨다.", FactsHandsOn.RadioFm);
            else Say("AM 눈금으로 바꿨다.", FactsHandsOn.RadioAm);
            Evaluate();
            return true;
        }

        public void ToggleBand() => SetBand(Band == BandFm ? BandAm : BandFm);

        public void PullAntenna(double along) => SetAntenna(Antenna + along);

        public void SetAntenna(double pull)
        {
            if (!Ready || double.IsNaN(pull)) return;
            bool was = AntennaUp;
            Antenna = Math.Max(0, Math.Min(1, pull));
            if (AntennaUp && !was && !IsDone(StepAntenna)) Say("안테나를 끝까지 뽑았다. 잡음이 줄었다.");
            Evaluate();
        }

        public void GrabDial() { if (Ready) Dial.Grab(); }
        public void TurnDial(double degrees) { if (Ready) Dial.Turn(degrees); }
        public void ReleaseDial() => Dial.Release();
        /// <summary>A still step of the dial (keys, clicks): 0.1 MHz is one detent.</summary>
        public void NudgeDial(double mhz) { if (Ready) Dial.Nudge(mhz); }

        /// <summary>The listen key: the broadcast is heard to the end now (only once it is coming through).</summary>
        public bool Listen()
        {
            if (!Has(StepListen) || Heard || !Tuned || !OnStation) return false;
            HearIt();
            return true;
        }

        void HearIt()
        {
            Heard = true;
            Say("안내 방송이 또렷하게 들린다.", ListenFact);
            Evaluate();
        }

        // ------------------------------------------------------------------ time

        public override void Tick(double dt)
        {
            base.Tick(dt);
            if (dt <= 0) return;
            Dial.Tick(dt);

            // the crank's pace and the charge it gives
            double rate = _crankFrame / 360.0 / dt;
            CrankRate += (rate - CrankRate) * (1 - Math.Exp(-dt / 0.25));
            if (_crankFrame > 0 && !ChargeFull)
            {
                Charge = Math.Min(1, Charge + _crankFrame / 360.0 / CrankTurns * Steadiness(CrankRate));
                if (ChargeFull) Say(SwitchOn ? "충전 표시등이 가득 찼다. 불이 들어온다." : "충전 표시등이 가득 찼다. 이제 전원을 켠다.");
            }
            _crankFrame = 0;

            // flat cells give their last
            if (_glow >= 0 && !CellsSpent)
            {
                if (!SwitchOn || ChargeFull) _glow = -1;
                else
                {
                    _glow += dt;
                    if (_glow >= FlatGlowSeconds)
                    {
                        CellsSpent = true;
                        Say(FlatLine);
                        var p = Step(StepPower);
                        if (p != null) p.Hint = CrankHint;
                    }
                }
            }

            Tuning(dt);
            Evaluate();
        }

        void Tuning(double dt)
        {
            var raw = Raw;
            double speed = Dial.Speed;
            bool near = Powered && Band == BandFm && Math.Abs(Dial.Mhz - Target.Freq) <= Window;
            if (near && !_inWindow) _fastInWindow = speed > LockSpeed;
            else if (near && speed > LockSpeed) _fastInWindow = true;
            if (!near && _inWindow && _fastInWindow && !Tuned)
            {
                Overshoots++;
                if (Seconds - _lastOvershoot > 2.5) { _lastOvershoot = Seconds; Say(OvershootLine); }
            }
            if (!near) _fastInWindow = false;
            _inWindow = near;

            bool locked = raw.Station == Target && raw.Clarity * AntennaFactor >= Lock && speed <= LockSpeed;
            LockTime = locked ? LockTime + dt : 0;
            if (locked && LockTime >= LockHold && !Tuned && Ready)
            {
                Tuned = true;
                Say($"{MhzText(Target.Freq)}MHz에 맞췄다. 잡음이 걷혔다.", Mode == Recall ? ListenFact : null);
            }

            // a clear station that is not the one wanted
            bool other = raw.Station != null && raw.Station != Target && raw.Clarity * AntennaFactor >= Lock && speed <= LockSpeed;
            _otherT = other ? _otherT + dt : 0;
            if (other && _otherT >= LockHold && _toldOther.Add(raw.Station))
                Say(raw.Station.Kind == "rumor" ? "출처를 밝히지 않는 방송이다. 찾는 방송이 아니다." : raw.Station.Kind == "music" ? "음악이 나온다. 찾는 방송이 아니다." : "찾는 방송이 아니다.");

            // on the station but the antenna is down: the voice stays mixed with noise
            bool weak = raw.Station == Target && raw.Clarity >= Lock && raw.Clarity * AntennaFactor < Lock && speed <= LockSpeed;
            _weakT = weak ? _weakT + dt : 0;
            if (weak && _weakT >= LockHold && !_toldWeak) { _toldWeak = true; Say("말소리가 섞여 들린다. 안테나를 뽑으면 또렷해진다."); }

            // turning the dial on the AM scale for an FM station
            if (Powered && Band == BandAm && speed > 0.3 && !_toldAm && Has(StepTune) && !Tuned)
            {
                _toldAm = true;
                Say("AM 눈금에는 찾는 방송이 없다. 밴드를 FM으로 바꾼다.");
            }

            if (Has(StepListen) && Tuned && !Heard)
            {
                _listen = OnStation && Powered ? _listen + dt : 0;
                if (_listen >= ListenSeconds) HearIt();
            }
        }

        /// <summary>Marks every step whose state is reached, in whatever order the hand got there (power, band, antenna are free).</summary>
        void Evaluate()
        {
            if (!Ready) return;
            if (CellsIn) Achieve(StepBatteries);
            if (Powered && !_wasPowered)
            {
                _wasPowered = true;
                if (!IsDone(StepPower)) Say(ChargeFull && FlatCells ? "충전한 힘으로 켜졌다. 잡음이 난다." : "초록 불이 켜지고 잡음이 난다.");
            }
            if (!Powered) _wasPowered = false;
            if (Powered) Achieve(StepPower);
            if (Band == BandFm) Achieve(StepBand);
            if (AntennaUp) Achieve(StepAntenna);
            if (Tuned) Achieve(StepTune);
            if (Heard) Achieve(StepListen);
        }

        bool Achieve(string id)
        {
            var s = Step(id);
            if (s == null || s.Done) return false;
            s.Done = true;
            return true;
        }

        // ------------------------------------------------------------------ result

        public override IEnumerable<string> FactIds => base.FactIds.Concat(new[] { FactsHandsOn.RadioAm }).Distinct();

        /// <summary>The base result plus battery, cranked, powered, band, antenna, freq, tuned, target, overshoots, reversed.</summary>
        public override JObject Result()
        {
            var r = base.Result();
            r["battery"] = Battery;
            r["cranked"] = ChargeFull;
            r["powered"] = Powered;
            r["band"] = Band;
            r["antenna"] = AntennaUp;
            r["freq"] = Math.Round(Dial.Mhz * 10) / 10;
            r["tuned"] = Tuned;
            r["target"] = Target.Freq;
            r["overshoots"] = Overshoots;
            r["reversed"] = Reversals;
            return r;
        }

        /// <summary>
        /// The listening screen's options after the bench ran: adds powered / antenna / start where the bench left the
        /// radio (only what is true: powered and tuned on FM, the antenna out). Nothing is added for a null result, one
        /// that says the bench failed, or a radio left off. Returns the same options (pure; tested).
        /// </summary>
        public static JObject Carry(JObject screen, JObject bench)
        {
            if (screen == null || bench == null || Flag(bench, "error")) return screen;
            bool powered = Flag(bench, "powered");
            if (powered) screen["powered"] = true;
            if (Flag(bench, "antenna")) screen["antenna"] = true;
            var f = Num(bench["freq"]);
            if (powered && Str(bench["band"]) == BandFm && f != null && f.Value >= RadioBenchDial.FmMin && f.Value <= RadioBenchDial.FmMax) screen["start"] = f.Value;
            return screen;
        }

        /// <summary>The bench's options from the story: { mode, stations (copied), battery, shelter, start }.</summary>
        public static JObject Extra(string mode, JArray stations, string battery = BatteryOk, bool shelter = false, double start = DefaultStart) => new()
        {
            ["mode"] = NormalMode(mode),
            ["stations"] = stations != null ? (JArray)stations.DeepClone() : new JArray(),
            ["battery"] = NormalBattery(battery),
            ["shelter"] = shelter,
            ["start"] = start,
        };

        static bool Flag(JObject o, string key) => o[key]?.Type == JTokenType.Boolean && (bool)o[key];
    }
}

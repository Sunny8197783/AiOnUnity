// 손으로 익히기, the flashlight bench ("flashlight"): getting a two-cell torch from the kit ready for a blackout. The
// Unity bench (UI/HandsOn/FlashlightBench) feeds it turns of the tail cap (a rotating drag, a key or a click), the cells
// taken, turned and put in, and the switch; it answers with the cap's turns, where each cell is, notes and steps.
//
// What is modelled: the cap unscrews in turns and comes free; the cells go in from the tail, the one for the head end
// first, each with its + end the way the body's printed + mark points (the Polarity rule and words, which use the
// radio bench's verbs: "+ 표시에 맞춰 넣는다", "뒤집는다"); a cell offered the wrong way round comes back into the hand (a
// plain line, not a slip: no source names it); the cap screws back; the switch lights the lamp. The reason a torch is in the kit is the one verified
// fact here (ho_light_blackout: 정전 때 양초 대신 손전등이나 휴대폰), shown softly when the lamp comes on.
// Pure (no UnityEngine); tested in HandsOnUtilitiesFlashlightTests.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.HandsOn
{
    /// <summary>Where a cell is: on the table, in the hand, or seated in the tube.</summary>
    public enum CellPlace { Table, Hand, Seated }

    /// <summary>What offering the cell in the hand to the tube did.</summary>
    public enum CellInsert { None, Seated, Refused }

    public sealed class FlashlightBenchLogic : BenchLogic
    {
        public const string BenchId = "flashlight";
        public override string Id => BenchId;

        public const string StepCap = "cap", StepCells = "cells", StepClose = "close", StepSwitch = "switch";
        public const string PartCap = "cap", PartCellA = "cellA", PartCellB = "cellB", PartTube = "tube", PartSwitch = "switch";
        public static readonly string[] Cells = { PartCellA, PartCellB };

        /// <summary>Turns of the cap before it comes off the thread (and back on).</summary>
        public const double TurnsToFree = 1.5;
        /// <summary>The same "the other way" line is not repeated more often than this (seconds).</summary>
        public const double SayEvery = 2.6;

        public const string CapOffLine = "뒷마개가 빠졌다. 안쪽에 건전지 자리가 보인다.";
        public const string CapOnLine = "뒷마개를 끝까지 잠갔다.";
        public const string LoosenWayLine = "그쪽으로는 더 조여진다. 반대로 돌린다.";
        public const string TightenWayLine = "그쪽으로는 풀린다. 반대로 돌린다.";
        public const string LitLine = "불이 켜졌다. 앞이 밝게 보인다.";
        public const string NoCellsLine = "아직 건전지를 넣지 않았다.";
        public const string OneCellLine = "건전지가 하나 더 들어가야 켜진다.";
        public const string CapOpenLine = "뒷마개가 열려 있어 켜지지 않는다.";
        public const string OffLine = "불을 껐다.";
        public const string AgainLine = "다시 켰다.";
        /// <summary>The switch step's "지금" line: the room goes dark first.</summary>
        public const string SwitchHint = "정전이 되었다고 해 보자. 스위치를 밀어 켠다.";

        sealed class Cell
        {
            public string Id;
            public bool PlusToHead;
            public CellPlace Place;
            public int Slot = -1;
        }

        readonly Cell[] _cells;
        double _clock, _saidWayAt = double.NegativeInfinity;

        /// <summary>How far the cap is unscrewed (0 tight .. TurnsToFree at the end of the thread).</summary>
        public double CapTurns { get; private set; }
        /// <summary>The cap is off the tube.</summary>
        public bool CapOff { get; private set; }
        /// <summary>The lamp is lit.</summary>
        public bool Lit { get; private set; }
        /// <summary>Cells offered the wrong way round.</summary>
        public int Reversed { get; private set; }

        /// <param name="firstReversed">The cell for the head end lies on the table the wrong way round (true: the player meets both cases).</param>
        public FlashlightBenchLogic(string mode = Learn, bool firstReversed = true) : base(mode)
        {
            _cells = new[]
            {
                new Cell { Id = PartCellA, PlusToHead = !firstReversed },
                new Cell { Id = PartCellB, PlusToHead = true },
            };
            StepList.Add(new BenchStep(StepCap, "뒷마개 열기", "꼬리 쪽 뒷마개를 돌려서 푼다.", icon: "dial"));
            StepList.Add(new BenchStep(StepCells, "건전지 넣기", Polarity.Hint, icon: "power"));
            StepList.Add(new BenchStep(StepClose, "뒷마개 닫기", "뒷마개를 다시 끼우고 돌려 잠근다.", icon: "dial"));
            StepList.Add(new BenchStep(StepSwitch, "켜 보기", SwitchHint, FactsHandsOn.LightBlackout, icon: "light"));
        }

        Cell CellOf(string id) => _cells.FirstOrDefault(c => c.Id == id);

        public CellPlace PlaceOf(string cell) => CellOf(cell)?.Place ?? CellPlace.Table;
        /// <summary>The cell's + end points toward the head (the way the body's mark points).</summary>
        public bool PlusToHead(string cell) => CellOf(cell)?.PlusToHead ?? true;
        /// <summary>The slot a seated cell is in (0 next to the head, 1 next to the tail), or -1.</summary>
        public int SlotOf(string cell) => CellOf(cell)?.Slot ?? -1;
        /// <summary>The cell in the hand, or null.</summary>
        public string Held => _cells.FirstOrDefault(c => c.Place == CellPlace.Hand)?.Id;
        public int Seated => _cells.Count(c => c.Place == CellPlace.Seated);

        /// <summary>
        /// Turns the cap (turns, positive unscrews). While opening it comes off at TurnsToFree; while closing it is put
        /// on the thread first and is done at zero. A turn the wrong way only says which way it goes.
        /// </summary>
        public bool TurnCap(double turns)
        {
            if (Skipped) return false;
            if (IsCurrent(StepCap))
            {
                if (turns < 0 && CapTurns <= 0) { SayWay(LoosenWayLine); return false; }
                CapTurns = Clamp(CapTurns + turns, 0, TurnsToFree);
                if (CapTurns < TurnsToFree) return false;
                CapOff = true;
                Complete(StepCap);
                Say(CapOffLine);
                return true;
            }
            if (IsCurrent(StepClose))
            {
                CapOff = false; // the hand has put it back on the thread
                if (turns > 0 && CapTurns >= TurnsToFree) { SayWay(TightenWayLine); return false; }
                CapTurns = Clamp(CapTurns + turns, 0, TurnsToFree);
                if (CapTurns > 0) return false;
                Complete(StepClose);
                Say(CapOnLine);
                return true;
            }
            return false;
        }

        void SayWay(string line)
        {
            if (_clock - _saidWayAt < SayEvery) return;
            _saidWayAt = _clock;
            Say(line);
        }

        /// <summary>Takes a cell from the table into the hand (one at a time: a cell already in the hand goes back to the table).</summary>
        public bool TakeCell(string id)
        {
            var c = CellOf(id);
            if (c == null || c.Place != CellPlace.Table || !IsCurrent(StepCells)) return false;
            foreach (var o in _cells) if (o.Place == CellPlace.Hand) o.Place = CellPlace.Table;
            c.Place = CellPlace.Hand;
            return true;
        }

        /// <summary>The cell in the hand is turned end for end.</summary>
        public bool FlipCell()
        {
            var c = _cells.FirstOrDefault(x => x.Place == CellPlace.Hand);
            if (c == null) return false;
            c.PlusToHead = Polarity.Flip(c.PlusToHead);
            Say(Polarity.Turned);
            return true;
        }

        /// <summary>
        /// Offers the cell in the hand to the tube: the right way round it slides into the next slot (the head end
        /// first); the wrong way round it comes back into the hand.
        /// </summary>
        public CellInsert InsertCell()
        {
            var c = _cells.FirstOrDefault(x => x.Place == CellPlace.Hand);
            if (c == null || !IsCurrent(StepCells)) return CellInsert.None;
            Say(Polarity.Line(c.PlusToHead));
            if (!Polarity.Fits(c.PlusToHead)) { Reversed++; return CellInsert.Refused; }
            c.Slot = Seated;
            c.Place = CellPlace.Seated;
            if (Seated == _cells.Length) Complete(StepCells);
            return CellInsert.Seated;
        }

        /// <summary>The switch: lights the lamp at the last step (the fact behind the kit comes with it); afterwards it toggles.</summary>
        public bool PressSwitch()
        {
            if (Skipped) return false;
            if (IsCurrent(StepSwitch))
            {
                Lit = true;
                Complete(StepSwitch);
                Say(LitLine, FactsHandsOn.LightBlackout);
                return true;
            }
            if (Done)
            {
                Lit = !Lit;
                Say(Lit ? AgainLine : OffLine);
                return true;
            }
            Say(Seated == 0 ? NoCellsLine : Seated < _cells.Length ? OneCellLine : CapOpenLine);
            return false;
        }

        public override void Tick(double dt)
        {
            base.Tick(dt);
            if (dt > 0) _clock += dt;
        }

        public override IEnumerable<string> FactIds => base.FactIds.Concat(new[] { FactsHandsOn.LightBlackout }).Distinct();

        public override JObject Result()
        {
            var r = base.Result();
            r["reversed"] = Reversed;
            r["cells"] = Seated;
            r["lit"] = Lit;
            return r;
        }

        static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    }
}

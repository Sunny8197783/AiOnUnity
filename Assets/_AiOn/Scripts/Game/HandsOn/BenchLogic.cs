// 손으로 익히기 (hands-on benches): the rules every bench shares. A bench is one object the player handles for real (an
// extinguisher, a radio, a gas valve): a short ordered list of steps, each done by a physical action in the 3D view. The
// logic owns the order, the feedback lines, the mistakes and the result; the Unity bench (UI/HandsOn/Bench) turns pointer
// and key input into calls on it and draws what it says. Pure (no UnityEngine), so every rule is EditMode-tested.
//
// Feedback is a queue of notes: one short line each, optionally with the verified fact behind it (shown under the line by
// the screen through the Facts system) and a warn flag (amber: a slip, never a modal). Safety wording lives in the
// facts; a note's own text only says what just happened on the bench.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.HandsOn
{
    /// <summary>One step on the rail: an icon, a title of at most 12 Hangul, one short line of what to do now.</summary>
    public sealed class BenchStep
    {
        public const int MaxTitle = 12;

        public string Id;
        /// <summary>The rail's label (at most MaxTitle characters).</summary>
        public string Title;
        /// <summary>The "지금" line while this step is the current one: one short sentence.</summary>
        public string Hint;
        /// <summary>The verified fact shown with this step (optional).</summary>
        public string FactId;
        /// <summary>The rail icon's key (HandsOnIcons); an unknown key draws the step's number.</summary>
        public string Icon;
        public bool Done;

        public BenchStep(string id, string title, string hint, string factId = null, string icon = null)
        {
            Id = id; Title = title; Hint = hint; FactId = factId; Icon = icon ?? id;
        }
    }

    /// <summary>One feedback line: what happened, the fact behind it, and whether it was a slip (amber).</summary>
    public sealed class BenchNote
    {
        public string Text, FactId;
        public bool Warn;
    }

    public abstract class BenchLogic
    {
        public const string Learn = "learn", Recall = "recall", FreeMode = "free";

        /// <summary>The bench's id (the catalog key, the know flag's suffix, the event's object).</summary>
        public abstract string Id { get; }

        /// <summary>learn: the unhurried first meeting, every step. recall: an emergency is running, the essential steps. free: the gallery.</summary>
        public string Mode { get; }

        protected readonly List<BenchStep> StepList = new();
        readonly List<BenchNote> _notes = new();
        readonly List<string> _mistakes = new();

        protected BenchLogic(string mode)
        {
            Mode = NormalMode(mode);
        }

        /// <summary>learn unless the text is exactly recall or free.</summary>
        public static string NormalMode(string mode) => mode == Recall ? Recall : mode == FreeMode ? FreeMode : Learn;

        public IReadOnlyList<BenchStep> Steps => StepList;
        /// <summary>Slips made, by id, each once, in the order they first happened.</summary>
        public IReadOnlyList<string> Mistakes => _mistakes;
        /// <summary>Every step done.</summary>
        public bool Done => StepList.Count > 0 && StepList.All(s => s.Done);
        /// <summary>The player left before the end (the result says so).</summary>
        public bool Skipped { get; private set; }
        /// <summary>Seconds on the bench until it was done or left.</summary>
        public double Seconds { get; private set; }

        /// <summary>The index of the step to do now (Steps.Count when all are done).</summary>
        public int CurrentIndex
        {
            get
            {
                for (int i = 0; i < StepList.Count; i++) if (!StepList[i].Done) return i;
                return StepList.Count;
            }
        }

        /// <summary>The step to do now; null when all are done.</summary>
        public BenchStep Current { get { int i = CurrentIndex; return i < StepList.Count ? StepList[i] : null; } }

        public BenchStep Step(string id) => StepList.FirstOrDefault(s => s.Id == id);
        public bool Has(string stepId) => Step(stepId) != null;
        public bool IsDone(string stepId) { var s = Step(stepId); return s != null && s.Done; }
        public bool IsCurrent(string stepId) { var c = Current; return c != null && c.Id == stepId; }

        /// <summary>The step is the current one or already done (its part can be handled); false for a step this mode leaves out.</summary>
        public bool Reached(string stepId)
        {
            int i = StepList.FindIndex(s => s.Id == stepId);
            return i >= 0 && i <= CurrentIndex;
        }

        /// <summary>The step is behind us, or this mode does not have it at all (nothing is waiting on it).</summary>
        public bool Past(string stepId) { var s = Step(stepId); return s == null || s.Done; }

        /// <summary>Marks the current step done. Steps are done in order: false (and nothing changes) for any other step.</summary>
        protected bool Complete(string stepId)
        {
            var c = Current;
            if (c == null || c.Id != stepId) return false;
            c.Done = true;
            return true;
        }

        protected void Say(string text, string factId = null, bool warn = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            _notes.Add(new BenchNote { Text = text, FactId = factId, Warn = warn });
        }

        /// <summary>How many times a slip was told (a repeated one counts again), and the id of the last: the view flashes on each.</summary>
        public int Slips { get; private set; }
        public string LastSlip { get; private set; }

        /// <summary>Records a slip (once per id) and says its line in amber with the fact behind it.</summary>
        protected void Mistake(string id, string text, string factId = null)
        {
            if (!string.IsNullOrEmpty(id) && !_mistakes.Contains(id)) _mistakes.Add(id);
            Slips++; LastSlip = id;
            Say(text, factId, true);
        }

        /// <summary>The feedback notes since the last call (null when none), oldest first.</summary>
        public List<BenchNote> TakeNotes()
        {
            if (_notes.Count == 0) return null;
            var r = new List<BenchNote>(_notes);
            _notes.Clear();
            return r;
        }

        /// <summary>The feedback lines since the last call (null when none): TakeNotes without the facts.</summary>
        public List<string> TakeSaid() => TakeNotes()?.Select(n => n.Text).ToList();

        /// <summary>One frame of bench time (unscaled seconds). The clock stops once the bench is done or left.</summary>
        public virtual void Tick(double dt)
        {
            if (dt > 0 && !Done && !Skipped) Seconds += dt;
        }

        /// <summary>The player leaves the bench as it is (the skip button, "바로 든다").</summary>
        public void Skip() { if (!Done) Skipped = true; }

        /// <summary>Every fact this bench can show (the screen looks their text and source up).</summary>
        public virtual IEnumerable<string> FactIds => StepList.Select(s => s.FactId).Where(f => !string.IsNullOrEmpty(f)).Distinct();

        /// <summary>{ id, mode, done, skipped, seconds, mistakes[], steps[{ id, done }] }; a bench adds its own details.</summary>
        public virtual JObject Result() => new JObject
        {
            ["id"] = Id,
            ["mode"] = Mode,
            ["done"] = Done,
            ["skipped"] = Skipped && !Done,
            ["seconds"] = Math.Round(Seconds, 1),
            ["mistakes"] = new JArray(_mistakes),
            ["steps"] = new JArray(StepList.Select(s => new JObject { ["id"] = s.Id, ["done"] = s.Done })),
        };
    }
}

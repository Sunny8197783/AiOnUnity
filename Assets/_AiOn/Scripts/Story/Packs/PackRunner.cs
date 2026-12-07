// Plays a scenario pack's beats (contract §3) with the story's own UI primitives only: ctx.Card, ctx.Ui.Talk inside
// ctx.Modal, StoryCommon.FactCard and ctx.Toast. No new screen. Deterministic: options keep the authored order (sequence
// shows the remaining steps sorted by label, so the answer order is never the display order).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Game.Packs;
using Newtonsoft.Json.Linq;

namespace AiOn.Story.Packs
{
    public static class PackRunner
    {
        /// <summary>Event of a talk beat's choice: { pack, beat, choice, kind }.</summary>
        public const string ChoiceEvent = "pack_choice";
        /// <summary>Event of every minigame: { pack, id, template, score, total, grade }.</summary>
        public const string MinigameEvent = "pack_minigame";

        /// <summary>The summary card's word for each grade.</summary>
        public static readonly IReadOnlyDictionary<string, string> GradeWord = new Dictionary<string, string>
        {
            ["good"] = "잘했습니다", ["ok"] = "절반은 맞았습니다", ["rethink"] = "다시 생각해 볼 부분이 있습니다",
        };

        /// <summary>
        /// Set by the game (StoryRunner): a pack that throws while it plays is logged here and the story goes on. Null (the
        /// tests): the exception is thrown.
        /// </summary>
        public static Action<string, Exception> OnError;

        /// <summary>The grade of a score (contract §3.1): good at pass or more, ok at half or more, else rethink.</summary>
        public static string Grade(int score, int total, int pass) => score >= pass ? "good" : score * 2 >= total ? "ok" : "rethink";

        /// <summary>Plays the pack's beats in order, then marks it played (know pk.&lt;id&gt;.played).</summary>
        public static async Task Run(StoryContext ctx, ScenarioPack pack)
        {
            if (ctx == null || pack == null) return;
            int generation = AiOn.Settings.TitleReturn.Generation; // a return to the title mid-pack is the old scene's teardown, not a pack error
            try
            {
                foreach (var b in pack.Beats ?? new List<PackBeat>()) await Beat(ctx, pack, b);
                ctx.G.SetKnow(ScenarioPacks.KnowKey(pack.Id, "played"), true);
                ctx.Refresh();
            }
            catch (Exception e) when (OnError != null && generation == AiOn.Settings.TitleReturn.Generation && e is not StoryFail && e is not StoryDirector.MomentDone && e is not OperationCanceledException)
            {
                OnError(pack.Id, e);
            }
        }

        static async Task Beat(StoryContext ctx, ScenarioPack pack, PackBeat b)
        {
            switch (b.Kind)
            {
                case PackBeat.Card:
                    await ctx.Card(new CardOptions
                    {
                        Kind = "info", Title = b.Title ?? "", Meta = b.Meta ?? "", Body = (b.Body ?? new List<string>()).ToList(),
                        Actions = new List<CardAction> { new("ok", string.IsNullOrEmpty(b.Button) ? "계속" : b.Button, true) },
                    });
                    break;
                case PackBeat.Talk:
                    await TalkBeat(ctx, pack, b);
                    break;
                case PackBeat.Facts:
                    await StoryCommon.FactCard(ctx, b.Title ?? "", b.Ids ?? new List<string>());
                    break;
                case PackBeat.Minigame:
                    await Minigame(ctx, pack, b);
                    break;
            }
        }

        // ------------------------------------------------------------------ talk and choices

        static Task<string> Talk(StoryContext ctx, string speaker, string role, IEnumerable<string> lines, List<TalkChoice> choices = null, string tone = "normal", string progress = null) =>
            ctx.Modal(() => ctx.Ui.Talk(new TalkOptions
            {
                Speaker = speaker ?? "", Role = role ?? "", Lines = (lines ?? Enumerable.Empty<string>()).Where(l => !string.IsNullOrEmpty(l)).ToList(),
                Choices = choices, Tone = tone, Progress = progress,
            }));

        static PackChoice Picked(List<PackChoice> choices, string id) => choices.FirstOrDefault(c => c.Id == id) ?? choices[0];

        static async Task TalkBeat(StoryContext ctx, ScenarioPack pack, PackBeat b)
        {
            var choices = b.Choices ?? new List<PackChoice>();
            if (choices.Count == 0) { await Talk(ctx, b.Speaker, b.Role, b.Lines); return; }
            var id = await Talk(ctx, b.Speaker, b.Role, b.Lines, choices.Select(c => new TalkChoice(c.Id, c.Label)).ToList());
            var pick = Picked(choices, id);
            ctx.Event(ChoiceEvent, new JObject { ["pack"] = pack.Id, ["beat"] = b.Id, ["choice"] = pick.Id, ["kind"] = pick.Kind });
            await Apply(ctx, pack, b.Speaker, b.Role, pick);
        }

        /// <summary>A picked choice: its feedback, then its deed, know keys and stats.</summary>
        static async Task Apply(StoryContext ctx, ScenarioPack pack, string speaker, string role, PackChoice c)
        {
            if (c.Feedback != null && c.Feedback.Count > 0) await Talk(ctx, speaker, role, c.Feedback, tone: c.Kind == "rethink" ? "miss" : "normal");
            Effects(ctx, pack, c.Deed, c.Know, c.Stat);
            ctx.Refresh(); // the deed's "will remember" cue
        }

        static void Effects(StoryContext ctx, ScenarioPack pack, string deed, Dictionary<string, JToken> know, Dictionary<string, int> stat)
        {
            var g = ctx.G;
            if (!string.IsNullOrEmpty(deed)) ctx.Remember(deed, new JObject { ["pack"] = pack.Id });
            if (know != null) foreach (var kv in know) g.SetKnow(ScenarioPacks.KnowKey(pack.Id, kv.Key), kv.Value?.DeepClone());
            if (stat != null) foreach (var kv in stat) GameRules.Adjust(g, kv.Key, kv.Value);
        }

        // ------------------------------------------------------------------ minigames

        static async Task Minigame(StoryContext ctx, ScenarioPack pack, PackBeat b)
        {
            if (b.Intro != null && b.Intro.Count > 0)
                await ctx.Card(new CardOptions { Kind = "notice", Title = b.Title ?? "", Body = b.Intro.ToList(), Actions = new List<CardAction> { new("ok", "시작", true) } });
            var facts = new List<string>();
            int score;
            switch (b.Template)
            {
                case "classify": score = await Classify(ctx, b); break;
                case "quiz": score = await Quiz(ctx, b, facts); break;
                case "sequence": score = await Sequence(ctx, b, facts); break;
                case "spot": score = await Spot(ctx, b, facts); break;
                case "judgement": score = await Judgement(ctx, pack, b); break;
                case "timed": score = await Timed(ctx, b); break;
                default: return;
            }
            int total = PackValidator.Total(b);
            string grade = Grade(score, total, b.Pass);
            ctx.Event(MinigameEvent, new JObject { ["pack"] = pack.Id, ["id"] = b.Id, ["template"] = b.Template, ["score"] = score, ["total"] = total, ["grade"] = grade });
            var effect = b.Outcomes?.Of(grade);
            if (effect != null)
            {
                Effects(ctx, pack, effect.Deed, effect.Know, effect.Stat);
                if (!string.IsNullOrEmpty(effect.Toast)) ctx.Toast(effect.Toast, "self", 3600);
            }
            await ctx.Card(new CardOptions
            {
                Kind = "record", Title = $"{b.Title} — {score}/{total}", Meta = pack.Title ?? "", Body = { GradeWord[grade] },
                Actions = new List<CardAction> { new("ok", "계속", true) },
            });
            facts.AddRange(b.MinigameFacts ?? new List<string>());
            var cite = facts.Where(f => !string.IsNullOrEmpty(f)).Distinct().ToList();
            if (cite.Count > 0) await StoryCommon.FactCard(ctx, b.Title ?? "", cite);
        }

        static void Right(StoryContext ctx, string what) => ctx.Toast($"맞았습니다 · {what}", "self", 2200);

        /// <summary>classify: each item sorted under one label (the Prologue's signal sort). Score: right picks.</summary>
        static async Task<int> Classify(StoryContext ctx, PackBeat b)
        {
            string LabelOf(string id) => b.Labels.FirstOrDefault(l => l.Id == id)?.Label ?? id;
            int right = 0;
            for (int i = 0; i < b.Items.Count; i++)
            {
                var it = b.Items[i];
                bool from = !string.IsNullOrEmpty(it.From);
                var pick = await Talk(ctx, from ? it.From : b.Title, from ? b.Title : "", new[] { it.Text },
                    b.Labels.Select(l => new TalkChoice(l.Id, l.Label)).ToList(), progress: $"{i + 1}/{b.Items.Count}");
                if (pick == it.Answer) { right++; Right(ctx, LabelOf(it.Answer)); }
                else await Talk(ctx, $"\"{LabelOf(it.Answer)}\"에 가깝습니다", LabelOf(it.Answer), new[] { it.Why }, tone: "miss");
            }
            return right;
        }

        /// <summary>quiz: one question per item. Score: right answers.</summary>
        static async Task<int> Quiz(StoryContext ctx, PackBeat b, List<string> facts)
        {
            int right = 0;
            for (int i = 0; i < b.Items.Count; i++)
            {
                var it = b.Items[i];
                var pick = await Talk(ctx, b.Title, "", new[] { it.Prompt }, it.Options.Select(o => new TalkChoice(o.Id, o.Text)).ToList(), progress: $"{i + 1}/{b.Items.Count}");
                var correct = it.Options.FirstOrDefault(o => o.Id == it.Correct)?.Text ?? "";
                if (pick == it.Correct) { right++; Right(ctx, correct); }
                else await Talk(ctx, $"정답: {correct}", b.Title, new[] { it.Why }, tone: "miss");
                facts.Add(it.Fact);
            }
            return right;
        }

        /// <summary>
        /// sequence: the steps in order, the remaining ones shown sorted by label. A wrong pick shows the step that comes next
        /// (its why) and puts it in place. Score: steps picked right the first time.
        /// </summary>
        static async Task<int> Sequence(StoryContext ctx, PackBeat b, List<string> facts)
        {
            var remaining = b.Steps.ToList();
            int right = 0;
            for (int n = 0; n < b.Steps.Count; n++)
            {
                var expected = b.Steps[n];
                var shown = remaining.OrderBy(s => s.Label ?? "", StringComparer.Ordinal).Select(s => new TalkChoice(s.Id, s.Label)).ToList();
                var pick = await Talk(ctx, b.Title, "", new[] { b.Prompt }, shown, progress: $"{n + 1}/{b.Steps.Count}");
                if (pick == expected.Id) { right++; Right(ctx, expected.Label); }
                else await Talk(ctx, $"먼저 할 일: {expected.Label}", b.Title, new[] { expected.Why }, tone: "miss");
                remaining.Remove(expected);
                facts.Add(expected.Fact);
            }
            return right;
        }

        /// <summary>spot: <c>need</c> picks among the hotspots; a non-hazard costs a pick and shows its why. Score: hazards found.</summary>
        static async Task<int> Spot(StoryContext ctx, PackBeat b, List<string> facts)
        {
            var taken = new HashSet<string>();
            int found = 0;
            for (int k = 0; k < b.Need; k++)
            {
                var choices = b.Hotspots.Select(h => new TalkChoice(h.Id, h.Label, taken.Contains(h.Id)) { Taken = taken.Contains(h.Id) }).ToList();
                var pick = await Talk(ctx, b.Title, "", new[] { b.Scene, $"위험한 곳을 고르세요. 남은 기회는 {b.Need - k}번입니다." }, choices, progress: $"{k + 1}/{b.Need}");
                var h = b.Hotspots.FirstOrDefault(x => x.Id == pick && !taken.Contains(x.Id)) ?? b.Hotspots.First(x => !taken.Contains(x.Id));
                taken.Add(h.Id);
                if (h.Hazard) { found++; Right(ctx, h.Label); }
                else await Talk(ctx, h.Label, "위험한 곳이 아닙니다", new[] { h.Why }, tone: "miss");
            }
            foreach (var h in b.Hotspots) facts.Add(h.Fact);
            return found;
        }

        /// <summary>judgement: one choice per round, applied like a talk choice. Score: rounds with a good pick.</summary>
        static async Task<int> Judgement(StoryContext ctx, ScenarioPack pack, PackBeat b)
        {
            int good = 0;
            for (int i = 0; i < b.Rounds.Count; i++)
            {
                var r = b.Rounds[i];
                var id = await Talk(ctx, r.Speaker, r.Role, r.Lines, r.Choices.Select(c => new TalkChoice(c.Id, c.Label)).ToList(), progress: $"{i + 1}/{b.Rounds.Count}");
                var pick = Picked(r.Choices, id);
                if (pick.Kind == "good") good++;
                await Apply(ctx, pack, r.Speaker, r.Role, pick);
            }
            return good;
        }

        /// <summary>
        /// timed: actions spend minutes of the budget until none of the rest fits (the clock itself is not moved: the planner
        /// slot's end does that). Score: good actions taken.
        /// </summary>
        static async Task<int> Timed(StoryContext ctx, PackBeat b)
        {
            // "12 분" (unit spaced, 한글 맞춤법 제43항): minutes built here never read as the banned "2분" (contract §5)
            static string Min(int n) => $"{n} 분";
            int left = b.Minutes, good = 0;
            var remaining = b.Actions.ToList();
            while (remaining.Any(a => a.Minutes <= left))
            {
                var choices = remaining.Select(a => new TalkChoice(a.Id, $"{a.Label} · {Min(a.Minutes)}", a.Minutes > left, a.Minutes > left ? "남은 시간이 모자랍니다." : null)).ToList();
                var pick = await Talk(ctx, b.Title, "", new[] { $"남은 시간은 {Min(left)}입니다. 먼저 할 일을 고르세요." }, choices);
                var a = remaining.FirstOrDefault(x => x.Id == pick && x.Minutes <= left) ?? remaining.First(x => x.Minutes <= left);
                left -= a.Minutes;
                remaining.Remove(a);
                if (a.Kind == "good") good++;
                if (a.Feedback != null && a.Feedback.Count > 0) await Talk(ctx, b.Title, a.Label, a.Feedback, tone: a.Kind == "rethink" ? "miss" : "normal");
            }
            return good;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace AiOn.Game.Packs
{
    /// <summary>
    /// The contract's §5 rules (the studio applies the same ones before it writes a pack): shape and lengths, id patterns,
    /// duplicate ids, references to facts / deeds / axes / endings, and the text rules on every string the player sees.
    /// <see cref="Problems"/> lists what rejects the pack (empty = fine); <see cref="Warnings"/> what only the studio shows.
    /// </summary>
    public static class PackValidator
    {
        public static readonly Regex PackId = new(@"^pk_[a-z0-9_]{2,40}$");
        public static readonly Regex DeedId = new(@"^pk_[a-z0-9_]{2,50}$");
        public static readonly Regex EndingId = new(@"^pk_[a-z0-9_]{2,50}$");
        public static readonly Regex BeatId = new(@"^[a-z0-9_]{1,40}$");
        static readonly Regex Day = new(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}$");

        // ---------- the text rules (contract §5; the same guards as EndingsTests and FactsExtTests) ----------

        /// <summary>Map labels (C 경사로) and day counters (D+14) are the game's own notation; any other Latin is a leak.</summary>
        public static readonly Regex LatinOk = new(@"D[+-][0-9]+|[ABC](?= ?(경사로|계단|진출입로|출입구))");
        /// <summary>Unverified or grim wording (EndingsTests.Banned).</summary>
        public static readonly string[] Banned = { "활성탄", "입을 벌", "무조건 높은", "지하철로", "마트로 대피", "터널", "생김새", "수상해 보이는", "날고기", "죽었", "사망" };
        static readonly Regex BadNumber = new(@"(?<!\d)(1337|111|113)(?!\d)");

        /// <summary>What breaks the text rules in one player-visible string (empty = fine).</summary>
        public static List<string> TextProblems(string text)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (var s in EasyKorean.Sentences(text))
                if (s.Trim().Length > EasyKorean.MaxSentence) list.Add($"sentence over {EasyKorean.MaxSentence} chars ({s.Trim().Length})");
            foreach (var w in EasyKorean.HardWords)
            {
                // contract §5 (and the studio's packrules): every use is glossed, e.g. 명부(이름 적는 종이)
                for (int at = text.IndexOf(w, StringComparison.Ordinal); at >= 0; at = text.IndexOf(w, at + 1, StringComparison.Ordinal))
                    if (at + w.Length >= text.Length || text[at + w.Length] != '(') { list.Add("hard word without a gloss: " + w); break; }
            }
            foreach (var b in Banned) if (text.Contains(b)) list.Add("banned wording: " + b);
            if (HasLatin(LatinOk.Replace(text, ""))) list.Add("Latin letters (only D+n, D-n or A/B/C before 경사로/계단/진출입로/출입구)");
            var m = BadNumber.Match(text);
            if (m.Success) list.Add("unverified number: " + m.Value);
            if (text.Contains("2분")) list.Add("\"2분\" is not allowed");
            return list;
        }

        static bool HasLatin(string s) => s.Any(c => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'));

        // ---------- entry points ----------

        /// <summary>Problems with fact ids checked against the merged facts the game runs on.</summary>
        public static List<string> Problems(ScenarioPack pack, Facts facts, IEnumerable<string> existingDeedIds = null, IEnumerable<string> existingEndingIds = null) =>
            Problems(pack, id => facts?.Fact(id) != null, existingDeedIds, existingEndingIds);

        /// <summary>Problems with fact ids checked against a list of ids.</summary>
        public static List<string> Problems(ScenarioPack pack, IEnumerable<string> factIds, IEnumerable<string> existingDeedIds = null, IEnumerable<string> existingEndingIds = null)
        {
            var set = new HashSet<string>(factIds ?? Enumerable.Empty<string>());
            return Problems(pack, set.Contains, existingDeedIds, existingEndingIds);
        }

        /// <summary>
        /// Everything that rejects the pack (empty = valid). existingDeedIds / existingEndingIds: ids already taken by packs
        /// accepted before this one (the game's own deeds and 13 endings are always taken).
        /// </summary>
        public static List<string> Problems(ScenarioPack pack, Func<string, bool> factExists, IEnumerable<string> existingDeedIds = null, IEnumerable<string> existingEndingIds = null)
        {
            var v = new Check(factExists ?? (_ => false));
            if (pack == null) { v.Add("pack", "missing"); return v.List; }
            v.Run(pack, new HashSet<string>(existingDeedIds ?? Enumerable.Empty<string>()), new HashSet<string>(existingEndingIds ?? Enumerable.Empty<string>()));
            return v.List;
        }

        /// <summary>The score total of a minigame beat (contract §3.1), or 0 when its fields cannot give one.</summary>
        public static int Total(PackBeat b)
        {
            if (b == null) return 0;
            switch (b.Template)
            {
                case "classify": case "quiz": return b.Items?.Count ?? 0;
                case "sequence": return b.Steps?.Count ?? 0;
                case "spot": return b.Need;
                case "judgement": return b.Rounds?.Count ?? 0;
                case "timed": return TimedTotal(b.Minutes, b.Actions);
                default: return 0;
            }
        }

        /// <summary>How many good actions fit the budget at most (the shortest first).</summary>
        public static int TimedTotal(int budget, IEnumerable<PackAction> actions)
        {
            int n = 0, used = 0;
            foreach (var m in (actions ?? Enumerable.Empty<PackAction>()).Where(a => a != null && a.Kind == "good" && a.Minutes > 0).Select(a => a.Minutes).OrderBy(x => x))
            {
                if (used + m > budget) break;
                used += m; n++;
            }
            return n;
        }

        /// <summary>What the studio shows but the game accepts: a minigame without any fact; more than 2 sentences over 50 chars.</summary>
        public static List<string> Warnings(ScenarioPack pack)
        {
            var list = new List<string>();
            if (pack == null) return list;
            foreach (var b in pack.Beats ?? new List<PackBeat>())
            {
                if (b?.Kind != PackBeat.Minigame) continue;
                bool any = (b.Items ?? new List<PackItem>()).Any(i => !string.IsNullOrEmpty(i?.Fact)) || (b.Steps ?? new List<PackStep>()).Any(s => !string.IsNullOrEmpty(s?.Fact))
                    || (b.Hotspots ?? new List<PackHotspot>()).Any(h => !string.IsNullOrEmpty(h?.Fact))
                    || (b.MinigameFacts ?? new List<string>()).Any(x => !string.IsNullOrEmpty(x));
                if (!any) list.Add($"beats[{b.Id}]: the minigame cites no fact");
            }
            int longOnes = VisibleStrings(pack).SelectMany(EasyKorean.Sentences).Count(s => s.Trim().Length > 50);
            if (longOnes > 2) list.Add($"{longOnes} sentences are over 50 chars");
            return list;
        }

        /// <summary>Every player-visible string of the pack (what the text rules apply to).</summary>
        public static IEnumerable<string> VisibleStrings(ScenarioPack p)
        {
            var c = new Check(_ => true) { Collect = true };
            c.Run(p ?? new ScenarioPack(), new HashSet<string>(), new HashSet<string>());
            return c.Seen;
        }

        // ------------------------------------------------------------------ the checker

        sealed class Check
        {
            public readonly List<string> List = new();
            public readonly List<string> Seen = new();
            public bool Collect;
            readonly Func<string, bool> _fact;
            ScenarioPack _p;
            HashSet<string> _ownDeeds = new();
            HashSet<string> _anyDeeds = new();

            public Check(Func<string, bool> fact) { _fact = fact; }

            public void Add(string where, string what) { if (!Collect) List.Add($"{where}: {what}"); }

            // ---- primitives

            void Text(string where, string s, int min, int max, bool visible = true)
            {
                int n = s?.Length ?? 0;
                if (n < min || n > max) Add(where, max == int.MaxValue ? (min > 0 ? "required" : "bad length") : $"must be {min}..{max} chars (is {n})");
                if (visible && !string.IsNullOrEmpty(s)) { Seen.Add(s); foreach (var t in TextProblems(s)) Add(where, t); }
            }

            void Lines(string where, List<string> lines, int min, int max, int lineMax = int.MaxValue)
            {
                int n = lines?.Count ?? 0;
                if (n < min || n > max) Add(where, $"must have {min}..{max} lines (has {n})");
                if (lines == null) return;
                for (int i = 0; i < lines.Count; i++) Text($"{where}[{i}]", lines[i], 1, lineMax);
            }

            void Count<T>(string where, List<T> list, int min, int max)
            {
                int n = list?.Count ?? 0;
                if (n < min || n > max) Add(where, $"must have {min}..{max} entries (has {n})");
            }

            void Fact(string where, string id, bool optional = true)
            {
                if (string.IsNullOrEmpty(id)) { if (!optional) Add(where, "fact id required"); return; }
                if (!_fact(id)) Add(where, "unknown fact id: " + id);
            }

            void Facts(string where, List<string> ids, int max)
            {
                Count(where, ids, 0, max);
                if (ids == null) return;
                for (int i = 0; i < ids.Count; i++) Fact($"{where}[{i}]", ids[i], optional: false);
            }

            /// <summary>Ids of a list: non-empty and unique.</summary>
            void Ids(string where, IEnumerable<string> ids)
            {
                var seen = new HashSet<string>();
                int i = 0;
                foreach (var id in ids)
                {
                    if (string.IsNullOrEmpty(id)) Add($"{where}[{i}].id", "required");
                    else if (!seen.Add(id)) Add($"{where}[{i}].id", "duplicate id: " + id);
                    i++;
                }
            }

            void Kind(string where, string kind)
            {
                if (Array.IndexOf(PackChoice.KindNames, kind) < 0) Add(where, "kind must be good, ok or rethink");
            }

            void OwnDeed(string where, string id)
            {
                if (string.IsNullOrEmpty(id)) return;
                if (!_ownDeeds.Contains(id)) Add(where, "deed must be a pk_ deed of this pack: " + id);
            }

            void Know(string where, Dictionary<string, JToken> know)
            {
                if (know == null) return;
                foreach (var kv in know)
                {
                    if (string.IsNullOrWhiteSpace(kv.Key)) Add(where, "empty know key");
                    var t = kv.Value?.Type;
                    if (t != JTokenType.String && t != JTokenType.Integer && t != JTokenType.Float && t != JTokenType.Boolean)
                        Add($"{where}.{kv.Key}", "know value must be a string, number or bool");
                }
            }

            void Stat(string where, Dictionary<string, int> stat)
            {
                if (stat == null) return;
                foreach (var kv in stat)
                {
                    if (kv.Key != "tension" && kv.Key != "fatigue") Add(where, "stat must be tension or fatigue: " + kv.Key);
                    if (kv.Value < -20 || kv.Value > 20) Add($"{where}.{kv.Key}", "must be -20..20");
                }
            }

            void Choice(string where, PackChoice c, bool kindRequired = true)
            {
                Text($"{where}.label", c.Label, 1, 24);
                if (kindRequired || c.Kind != null) Kind($"{where}.kind", c.Kind);
                Lines($"{where}.feedback", c.Feedback, 0, 2);
                OwnDeed($"{where}.deed", c.Deed);
                Know($"{where}.know", c.Know);
                Stat($"{where}.stat", c.Stat);
            }

            void Effect(string where, PackEffect e)
            {
                if (e == null) return;
                OwnDeed($"{where}.deed", e.Deed);
                Know($"{where}.know", e.Know);
                Stat($"{where}.stat", e.Stat);
                if (e.Toast != null) Text($"{where}.toast", e.Toast, 1, 40);
            }

            // ---- the pack

            public void Run(ScenarioPack p, HashSet<string> takenDeeds, HashSet<string> takenEndings)
            {
                _p = p;
                if (p.Format != ScenarioPack.FormatName) Add("format", $"must be \"{ScenarioPack.FormatName}\"");
                if (p.Version != ScenarioPack.FormatVersion) Add("version", $"must be {ScenarioPack.FormatVersion}");
                if (p.Id == null || !PackId.IsMatch(p.Id)) Add("id", "must match ^pk_[a-z0-9_]{2,40}$");
                Text("title", p.Title, 1, 30);
                Text("summary", p.Summary, 1, 200, visible: false);
                if (p.CreatedAt == null || !Day.IsMatch(p.CreatedAt)) Add("createdAt", "must be yyyy-MM-dd");
                Hook(p.Hook);

                var gameDeeds = new HashSet<string>(Deeds.Table.Select(d => d.Id));
                var deeds = p.Deeds ?? new List<PackDeed>();
                Count("deeds", deeds, 0, 8);
                _ownDeeds = new HashSet<string>();
                for (int i = 0; i < deeds.Count; i++)
                {
                    var d = deeds[i]; string w = $"deeds[{i}]";
                    if (d.Id == null || !DeedId.IsMatch(d.Id)) Add($"{w}.id", "must match ^pk_[a-z0-9_]{2,50}$");
                    else if (gameDeeds.Contains(d.Id) || takenDeeds.Contains(d.Id) || !_ownDeeds.Add(d.Id)) Add($"{w}.id", "duplicate deed id: " + d.Id);
                    foreach (var kv in d.W ?? new Dictionary<string, int>())
                    {
                        if (Array.IndexOf(Deeds.AxisNames, kv.Key) < 0) Add($"{w}.w", "unknown axis: " + kv.Key);
                        if (kv.Value < -3 || kv.Value > 4) Add($"{w}.w.{kv.Key}", "must be -3..4");
                    }
                    Text($"{w}.short", d.Short, 1, 40);
                    Text($"{w}.line", d.Line, 1, 64);
                    if (!string.IsNullOrEmpty(d.Cue)) Text($"{w}.cue", d.Cue, 1, 40);
                    Facts($"{w}.facts", d.Facts, 3);
                }
                // references (addon if, ending requires, line if): the game's deeds or this pack's, never another pack's (contract §2)
                _anyDeeds = new HashSet<string>(gameDeeds.Concat(_ownDeeds));

                var beats = p.Beats ?? new List<PackBeat>();
                Count("beats", beats, 1, 12);
                var beatIds = new HashSet<string>();
                for (int i = 0; i < beats.Count; i++)
                {
                    var b = beats[i]; string w = $"beats[{i}]";
                    if (b.Id == null || !BeatId.IsMatch(b.Id)) Add($"{w}.id", "must match ^[a-z0-9_]{1,40}$");
                    else if (!beatIds.Add(b.Id)) Add($"{w}.id", "duplicate beat id: " + b.Id);
                    Beat(w, b);
                }

                var endings = p.Endings ?? new List<PackEnding>();
                Count("endings", endings, 0, 4);
                var builtIn = new HashSet<string>(AiOn.Game.Endings.BuiltIn.Select(e => e.Id));
                var own = new HashSet<string>();
                for (int i = 0; i < endings.Count; i++)
                {
                    var e = endings[i]; string w = $"endings[{i}]";
                    if (e.Id == null || !EndingId.IsMatch(e.Id)) Add($"{w}.id", "must match ^pk_[a-z0-9_]{2,50}$");
                    else if (builtIn.Contains(e.Id) || takenEndings.Contains(e.Id) || !own.Add(e.Id)) Add($"{w}.id", "duplicate ending id: " + e.Id);
                    Ending(w, e);
                }

                var addons = p.EndingAddons ?? new List<PackAddon>();
                Count("endingAddons", addons, 0, 8);
                for (int i = 0; i < addons.Count; i++)
                {
                    var a = addons[i]; string w = $"endingAddons[{i}]";
                    if (a.Ending == null || (!builtIn.Contains(a.Ending) && !own.Contains(a.Ending))) Add($"{w}.ending", "must be one of the 13 endings or this pack's: " + a.Ending);
                    if (a.If == null || !_anyDeeds.Contains(a.If)) Add($"{w}.if", "unknown deed: " + a.If);
                    Sentences($"{w}.text", a.Text, 2);
                }

                foreach (var kv in p.Plain ?? new Dictionary<string, string>())
                {
                    if (string.IsNullOrEmpty(kv.Key)) Add("plain", "empty key");
                    Text($"plain[{kv.Key}]", kv.Value, 1, int.MaxValue);
                }
            }

            /// <summary>1..max sentences, each 1..64 chars, and the text rules.</summary>
            void Sentences(string where, string text, int max)
            {
                Text(where, text, 1, int.MaxValue);
                int n = EasyKorean.Sentences(text ?? "").Count();
                if (n > max) Add(where, $"at most {max} sentences (has {n})");
            }

            void Hook(PackHook h)
            {
                if (h == null) { Add("hook", "required"); return; }
                if (h.Kind == PackHook.PrepAction)
                {
                    Text("hook.label", h.Label, 1, 14);
                    Text("hook.desc", h.Desc, 1, 80);
                    if (string.IsNullOrEmpty(h.Icon) || h.Icon.Length > 8 || h.Icon.Any(char.IsLetterOrDigit) || h.Icon.Any(char.IsWhiteSpace)) Add("hook.icon", "must be one emoji");
                    if (h.Cost != 1 && h.Cost != 2) Add("hook.cost", "must be 1 or 2");
                }
                else if (h.Kind != PackHook.EveInterlude) Add("hook.kind", "must be prep_action or eve_interlude");
            }

            void Beat(string w, PackBeat b)
            {
                switch (b.Kind)
                {
                    case PackBeat.Card:
                        Text($"{w}.title", b.Title, 1, 30);
                        Text($"{w}.meta", b.Meta, 0, 30);
                        Lines($"{w}.body", b.Body, 1, 4);
                        if (b.Button != null) Text($"{w}.button", b.Button, 1, 10);
                        break;
                    case PackBeat.Talk:
                        Text($"{w}.speaker", b.Speaker, 1, int.MaxValue);
                        Text($"{w}.role", b.Role, 0, int.MaxValue);
                        Lines($"{w}.lines", b.Lines, 1, 6);
                        Count($"{w}.choices", b.Choices, 0, 4);
                        Ids($"{w}.choices", (b.Choices ?? new List<PackChoice>()).Select(c => c.Id));
                        for (int i = 0; i < (b.Choices?.Count ?? 0); i++) Choice($"{w}.choices[{i}]", b.Choices[i]);
                        break;
                    case PackBeat.Facts:
                        Text($"{w}.title", b.Title, 1, 30);
                        Count($"{w}.ids", b.Ids, 1, 4);
                        for (int i = 0; i < (b.Ids?.Count ?? 0); i++) Fact($"{w}.ids[{i}]", b.Ids[i], optional: false);
                        break;
                    case PackBeat.Minigame:
                        Minigame(w, b);
                        break;
                    default:
                        Add($"{w}.kind", "must be card, talk, facts or minigame");
                        break;
                }
            }

            void Minigame(string w, PackBeat b)
            {
                if (Array.IndexOf(PackBeat.Templates, b.Template) < 0) { Add($"{w}.template", "must be classify, quiz, sequence, spot, judgement or timed"); return; }
                Text($"{w}.title", b.Title, 1, 20);
                Facts($"{w}.facts", b.MinigameFacts, 3);
                Lines($"{w}.intro", b.Intro, 0, 2);
                switch (b.Template)
                {
                    case "classify":
                    {
                        Count($"{w}.labels", b.Labels, 2, 4);
                        Ids($"{w}.labels", b.Labels.Select(l => l.Id));
                        for (int i = 0; i < b.Labels.Count; i++) Text($"{w}.labels[{i}].label", b.Labels[i].Label, 1, int.MaxValue);
                        var labelIds = new HashSet<string>(b.Labels.Select(l => l.Id).Where(x => x != null));
                        Count($"{w}.items", b.Items, 2, 6);
                        Ids($"{w}.items", b.Items.Select(x => x.Id));
                        for (int i = 0; i < b.Items.Count; i++)
                        {
                            var it = b.Items[i]; string iw = $"{w}.items[{i}]";
                            if (it.From != null) Text($"{iw}.from", it.From, 1, int.MaxValue);
                            Text($"{iw}.text", it.Text, 1, 64);
                            if (it.Answer == null || !labelIds.Contains(it.Answer)) Add($"{iw}.answer", "must be a label id: " + it.Answer);
                            Text($"{iw}.why", it.Why, 1, 64);
                        }
                        break;
                    }
                    case "quiz":
                        Count($"{w}.items", b.Items, 1, 5);
                        Ids($"{w}.items", b.Items.Select(x => x.Id));
                        for (int i = 0; i < b.Items.Count; i++)
                        {
                            var it = b.Items[i]; string iw = $"{w}.items[{i}]";
                            Text($"{iw}.prompt", it.Prompt, 1, 64);
                            Count($"{iw}.options", it.Options, 2, 4);
                            Ids($"{iw}.options", it.Options.Select(o => o.Id));
                            for (int k = 0; k < it.Options.Count; k++) Text($"{iw}.options[{k}].text", it.Options[k].Text, 1, 24);
                            if (it.Correct == null || it.Options.All(o => o.Id != it.Correct)) Add($"{iw}.correct", "must be an option id: " + it.Correct);
                            Text($"{iw}.why", it.Why, 1, 64);
                            Fact($"{iw}.fact", it.Fact);
                        }
                        break;
                    case "sequence":
                        Text($"{w}.prompt", b.Prompt, 1, 40);
                        Count($"{w}.steps", b.Steps, 3, 6);
                        Ids($"{w}.steps", b.Steps.Select(s => s.Id));
                        for (int i = 0; i < b.Steps.Count; i++)
                        {
                            var s = b.Steps[i]; string sw = $"{w}.steps[{i}]";
                            Text($"{sw}.label", s.Label, 1, 24);
                            Text($"{sw}.why", s.Why, 1, 64);
                            Fact($"{sw}.fact", s.Fact);
                        }
                        if (b.Steps.Select(s => s.Label).Where(l => l != null).Distinct().Count() != b.Steps.Count(s => s.Label != null)) Add($"{w}.steps", "labels must differ");
                        break;
                    case "spot":
                    {
                        Text($"{w}.scene", b.Scene, 1, 64);
                        Count($"{w}.hotspots", b.Hotspots, 3, 8);
                        Ids($"{w}.hotspots", b.Hotspots.Select(h => h.Id));
                        for (int i = 0; i < b.Hotspots.Count; i++)
                        {
                            var h = b.Hotspots[i]; string hw = $"{w}.hotspots[{i}]";
                            Text($"{hw}.label", h.Label, 1, 24);
                            Text($"{hw}.why", h.Why, 1, 64);
                            Fact($"{hw}.fact", h.Fact);
                        }
                        int hazards = b.Hotspots.Count(h => h.Hazard);
                        if (b.Need < 1 || b.Need > hazards) Add($"{w}.need", $"must be 1..{hazards} (the hazards)");
                        break;
                    }
                    case "judgement":
                        Count($"{w}.rounds", b.Rounds, 1, 4);
                        for (int i = 0; i < b.Rounds.Count; i++)
                        {
                            var r = b.Rounds[i]; string rw = $"{w}.rounds[{i}]";
                            Text($"{rw}.speaker", r.Speaker, 1, int.MaxValue);
                            Text($"{rw}.role", r.Role, 0, int.MaxValue);
                            Lines($"{rw}.lines", r.Lines, 1, 3);
                            Count($"{rw}.choices", r.Choices, 2, 4);
                            Ids($"{rw}.choices", r.Choices.Select(c => c.Id));
                            for (int k = 0; k < r.Choices.Count; k++) Choice($"{rw}.choices[{k}]", r.Choices[k]);
                        }
                        break;
                    case "timed":
                        if (b.Minutes < 3 || b.Minutes > 30) Add($"{w}.minutes", "must be 3..30");
                        Count($"{w}.actions", b.Actions, 3, 6);
                        Ids($"{w}.actions", b.Actions.Select(a => a.Id));
                        for (int i = 0; i < b.Actions.Count; i++)
                        {
                            var a = b.Actions[i]; string aw = $"{w}.actions[{i}]";
                            Text($"{aw}.label", a.Label, 1, 24);
                            if (a.Minutes < 1 || a.Minutes > 15) Add($"{aw}.minutes", "must be 1..15");
                            Kind($"{aw}.kind", a.Kind);
                            Lines($"{aw}.feedback", a.Feedback, 0, 1);
                        }
                        break;
                }
                int total = Total(b);
                if (total < 1) Add($"{w}", "the minigame has no score total");
                else if (b.Pass < 1 || b.Pass > total) Add($"{w}.pass", $"must be 1..{total}");
                if (b.Outcomes != null)
                {
                    Effect($"{w}.outcomes.good", b.Outcomes.Good);
                    Effect($"{w}.outcomes.ok", b.Outcomes.Ok);
                    Effect($"{w}.outcomes.rethink", b.Outcomes.Rethink);
                }
            }

            void Ending(string w, PackEnding e)
            {
                Text($"{w}.title", e.Title, 1, 20);
                Text($"{w}.place", e.Place, 1, 20);
                Text($"{w}.hint", e.Hint, 1, 60);
                var paths = e.Paths ?? new List<string>();
                if (paths.Count == 0) Add($"{w}.paths", "required");
                foreach (var path in paths) if (Array.IndexOf(Fates.Paths, path) < 0) Add($"{w}.paths", "unknown path: " + path);
                if (paths.Distinct().Count() != paths.Count) Add($"{w}.paths", "duplicate path");
                var req = e.Requires ?? new List<string>();
                Count($"{w}.requires", req, 1, 4);
                foreach (var r in req) if (r == null || !_anyDeeds.Contains(r)) Add($"{w}.requires", "unknown deed: " + r);
                if (!req.Any(r => r != null && r.StartsWith("pk_", StringComparison.Ordinal) && _ownDeeds.Contains(r))) Add($"{w}.requires", "needs at least one pk_ deed of this pack");
                var need = e.Need ?? new List<PackNeed>();
                Count($"{w}.need", need, 0, 3);
                foreach (var n in need)
                {
                    if (n.Axis == null || (Array.IndexOf(Deeds.AxisNames, n.Axis) < 0 && Array.IndexOf(Deeds.PortAxisNames, n.Axis) < 0)) Add($"{w}.need", "unknown axis: " + n.Axis);
                    if (n.Min < 1 || n.Min > 20) Add($"{w}.need.{n.Axis}", "min must be 1..20");
                }
                var lines = e.Lines ?? new List<PackLine>();
                Count($"{w}.lines", lines, 2, 6);
                for (int i = 0; i < lines.Count; i++)
                {
                    Sentences($"{w}.lines[{i}]", lines[i].Text, 2);
                    if (lines[i].If != null && !_anyDeeds.Contains(lines[i].If)) Add($"{w}.lines[{i}].if", "unknown deed: " + lines[i].If);
                }
                Facts($"{w}.facts", e.Facts, 3);
                if (e.Epilogue == null) Add($"{w}.epilogue", "required");
                else
                {
                    var card = e.Epilogue.Card ?? new List<string>();
                    if (card.Count != 2) Add($"{w}.epilogue.card", $"must have exactly 2 lines (has {card.Count})");
                    for (int i = 0; i < card.Count; i++) Text($"{w}.epilogue.card[{i}]", card[i], 1, 30);
                }
            }
        }
    }
}

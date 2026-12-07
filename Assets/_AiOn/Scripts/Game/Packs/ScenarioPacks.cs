using System;
using System.Collections.Generic;
using System.Linq;

namespace AiOn.Game.Packs
{
    /// <summary>
    /// The active scenario packs (contract §6). <see cref="Register"/> puts their deeds into <see cref="Deeds"/> (its custom
    /// table: Deeds.Table stays the original rows), their endings and addon lines into <see cref="Endings"/> and their plain
    /// wordings into <see cref="EasyKorean"/>; the Prep hooks read <see cref="Registered"/>. Only StoryRunner.Start (and the
    /// pack tests, which <see cref="Reset"/> after) registers anything: without it the game is exactly the original.
    /// </summary>
    public static class ScenarioPacks
    {
        /// <summary>The chapter pack deeds belong to: every hook plays before the alarm, in 1장 준비.</summary>
        public const string DeedChapter = "prep";

        /// <summary>The Resources folder the game loads packs from (Assets/_AiOn/Resources/ScenarioPacks/&lt;packId&gt;.json).</summary>
        public const string ResourceFolder = "ScenarioPacks";

        static List<ScenarioPack> s_packs = new();

        /// <summary>The active packs, sorted by id (ordinal).</summary>
        public static IReadOnlyList<ScenarioPack> Registered => s_packs;

        /// <summary>The active pack with this id, or null.</summary>
        public static ScenarioPack Get(string id) => id == null ? null : s_packs.FirstOrDefault(p => p.Id == id);

        /// <summary>Packs that add a planner row (after the built-in ones), in pack order.</summary>
        public static IEnumerable<ScenarioPack> PrepActions => s_packs.Where(p => p.IsPrepAction);

        /// <summary>Packs that play at the start of the evening before the alarm, in pack order.</summary>
        public static IEnumerable<ScenarioPack> EveInterludes => s_packs.Where(p => p.IsEveInterlude);

        /// <summary>The know key a pack's key is stored under: pk.&lt;packId&gt;.&lt;key&gt;.</summary>
        public static string KnowKey(string packId, string key) => $"pk.{packId}.{key}";

        /// <summary>
        /// Replaces the active packs with these (already validated: see <see cref="LoadAll"/>). A pack id, deed id or ending id
        /// given twice, or taken by the game, throws ArgumentException and leaves no pack registered.
        /// </summary>
        public static void Register(IEnumerable<ScenarioPack> packs)
        {
            Reset();
            var list = (packs ?? Enumerable.Empty<ScenarioPack>()).Where(p => p != null).OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
            var dup = list.GroupBy(p => p.Id).FirstOrDefault(g => g.Count() > 1);
            if (dup != null) throw new ArgumentException($"pack id given twice: {dup.Key}");
            try
            {
                Deeds.SetCustom(list.SelectMany(p => p.Deeds ?? new List<PackDeed>()).Select(d =>
                    Deeds.PackRow(d.Id, DeedChapter, d.W, d.Cue, (d.Facts ?? new List<string>()).ToArray(), d.Short, d.Line)));
                Endings.SetCustom(list.SelectMany(p => (p.Endings ?? new List<PackEnding>()).Select(e => EndingOf(p, e))),
                    list.SelectMany(p => (p.EndingAddons ?? new List<PackAddon>()).Select(a => (a.Ending, a.If, a.Text))));
                EasyKorean.UsePackPlain(list.SelectMany(p => p.Plain ?? new Dictionary<string, string>()));
                s_packs = list;
            }
            catch
            {
                Reset();
                throw;
            }
        }

        /// <summary>No pack active: the original deed table, the 13 endings, no addons, no pack plains.</summary>
        public static void Reset()
        {
            s_packs = new List<ScenarioPack>();
            Deeds.SetCustom(null);
            Endings.SetCustom(null, null);
            EasyKorean.UsePackPlain(null);
        }

        /// <summary>
        /// The game's loader (StoryRunner.Start): parses every (name, json) file, sorts the packs by id, validates each against
        /// the facts and the ids taken so far, registers the valid ones and warns once per rejected file
        /// ("[packs] &lt;id&gt;: &lt;reason&gt;"). Never throws for a bad pack. Returns the registered ids.
        /// </summary>
        public static List<string> LoadAll(IEnumerable<(string name, string json)> files, Facts facts, Action<string> warn)
        {
            var parsed = new List<ScenarioPack>();
            foreach (var (name, json) in files ?? Enumerable.Empty<(string, string)>())
            {
                try { parsed.Add(ScenarioPackParser.Parse(json)); }
                catch (PackException e) { warn?.Invoke($"[packs] {name}: {e.Message}"); }
                catch (Exception e) { warn?.Invoke($"[packs] {name}: unreadable ({e.GetType().Name}: {e.Message})"); } // one bad file never drops the others
            }
            var deedIds = new HashSet<string>();
            var endingIds = new HashSet<string>();
            var packIds = new HashSet<string>();
            var ok = new List<ScenarioPack>();
            foreach (var p in parsed.OrderBy(p => p.Id ?? "", StringComparer.Ordinal))
            {
                List<string> problems;
                try { problems = PackValidator.Problems(p, facts, deedIds, endingIds); }
                catch (Exception e) { problems = new List<string> { $"validation failed ({e.GetType().Name}: {e.Message})" }; }
                if (p.Id != null && !packIds.Add(p.Id)) problems.Insert(0, "id: another pack has this id");
                if (problems.Count > 0) { warn?.Invoke($"[packs] {p.Id ?? "?"}: {problems[0]}{(problems.Count > 1 ? $" (+{problems.Count - 1} more)" : "")}"); continue; }
                foreach (var d in p.Deeds ?? new List<PackDeed>()) deedIds.Add(d.Id);
                foreach (var e in p.Endings ?? new List<PackEnding>()) endingIds.Add(e.Id);
                ok.Add(p);
            }
            try { Register(ok); }
            catch (ArgumentException e) { warn?.Invoke($"[packs] registration failed: {e.Message}"); return new List<string>(); }
            return ok.Select(p => p.Id).ToList();
        }

        /// <summary>The ending a pack ending becomes (No is set by Endings when it is registered).</summary>
        static EndingDef EndingOf(ScenarioPack p, PackEnding e)
        {
            var paths = (e.Paths ?? new List<string>()).ToArray();
            var need = (e.Need ?? new List<PackNeed>()).Select(n => (n.Axis, n.Min)).ToArray();
            var lines = (e.Lines ?? new List<PackLine>()).ToList();
            var requires = (e.Requires ?? new List<string>()).ToArray();
            // leave / base endings score their trace on Axes: the needs' axes, else the axes the required deeds weigh on
            var axes = need.Length > 0 ? need.Select(n => n.Axis).Distinct().ToArray()
                : requires.Select(Deeds.Get).Where(d => d != null).SelectMany(d => d.W.Keys).Distinct().ToArray();
            return new EndingDef
            {
                Id = e.Id, Kind = paths.Length > 0 && paths.All(Fates.Town.Contains) ? "world" : "leave",
                Title = e.Title, Place = e.Place, Hint = e.Hint, Need = need, Axes = axes,
                Facts = (e.Facts ?? new List<string>()).ToArray(),
                Lines = (g, a, has) => lines.Where(l => string.IsNullOrEmpty(l.If) || has(l.If)).Select(l => l.Text).ToArray(),
                PackId = p.Id, Paths = paths, Requires = requires, Card = (e.Epilogue?.Card ?? new List<string>()).ToArray(),
            };
        }
    }
}

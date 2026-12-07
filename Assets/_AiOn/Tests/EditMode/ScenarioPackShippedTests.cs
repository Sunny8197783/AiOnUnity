// Scenario packs shipped with the game (Resources/ScenarioPacks/*.json, written by the studio): every one parses, passes
// the contract's rules against the facts the game runs on (ids taken by the packs before it, in id order, count) and
// registers, and plays to its end on FakeStoryHost twice (always the first choice, always the last) without throwing,
// grading every minigame and marking itself played. Passes trivially while none is shipped.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AiOn.Game;
using AiOn.Game.Packs;
using AiOn.Story;
using AiOn.Story.Packs;
using AiOn.Story.Testing;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class ScenarioPackShippedTests
    {
        static string Folder => Path.Combine(UnityEngine.Application.dataPath, "_AiOn", "Resources", ScenarioPacks.ResourceFolder);

        [TearDown] public void Restore() { ScenarioPacks.Reset(); PackRunner.OnError = null; }

        static string[] ShippedFiles() => Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.json").OrderBy(f => f, System.StringComparer.Ordinal).ToArray() : new string[0];

        [Test]
        public void EveryShippedPack_ParsesValidatesAndRegisters()
        {
            var files = Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.json").OrderBy(f => f, System.StringComparer.Ordinal).ToArray() : new string[0];
            if (files.Length == 0) Assert.Pass("no scenario pack is shipped");
            var facts = FakeStoryHost.LoadFacts();
            var packs = new List<ScenarioPack>();
            foreach (var f in files)
            {
                ScenarioPack p = null;
                Assert.DoesNotThrow(() => p = ScenarioPackParser.Parse(File.ReadAllText(f)), Path.GetFileName(f));
                Assert.That(Path.GetFileNameWithoutExtension(f), Is.EqualTo(p.Id), "one file per pack, named after its id");
                Assert.That(File.Exists(f + ".meta"), Is.True, Path.GetFileName(f) + " needs its .meta (the studio writes it)");
                packs.Add(p);
            }
            var deeds = new HashSet<string>();
            var endings = new HashSet<string>();
            foreach (var p in packs.OrderBy(p => p.Id, System.StringComparer.Ordinal))
            {
                CollectionAssert.IsEmpty(PackValidator.Problems(p, facts, deeds, endings), p.Id);
                foreach (var d in p.Deeds) deeds.Add(d.Id);
                foreach (var e in p.Endings) endings.Add(e.Id);
            }
            var warnings = new List<string>();
            var ids = ScenarioPacks.LoadAll(files.Select(f => (Path.GetFileNameWithoutExtension(f), File.ReadAllText(f))), facts, warnings.Add);
            CollectionAssert.IsEmpty(warnings);
            Assert.That(ids, Is.EquivalentTo(packs.Select(p => p.Id)));
        }

        [Test]
        public void EveryShippedPack_PlaysToItsEnd_WithTheFirstOrTheLastChoiceEveryTime()
        {
            var files = ShippedFiles();
            if (files.Length == 0) Assert.Pass("no scenario pack is shipped");
            var facts = FakeStoryHost.LoadFacts();
            var ids = ScenarioPacks.LoadAll(files.Select(f => (Path.GetFileNameWithoutExtension(f), File.ReadAllText(f))), facts, w => Assert.Fail(w));
            PackRunner.OnError = null; // a pack that throws fails the test
            foreach (var id in ids)
            {
                var pack = ScenarioPacks.Get(id);
                int minigames = pack.Beats.Count(b => b.Kind == PackBeat.Minigame);
                foreach (var last in new[] { false, true })
                {
                    var host = new FakeStoryHost();
                    host.TalkPolicy = o => (last ? o.Choices.LastOrDefault(c => !c.Disabled) : o.Choices.FirstOrDefault(c => !c.Disabled))?.Id;
                    var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
                    ctx.G.Chapter = "prep"; ctx.G.Day = -1; ctx.G.Minute = 9 * 60;
                    Assert.DoesNotThrow(() => host.Run(() => PackRunner.Run(ctx, pack)), $"{id} ({(last ? "last" : "first")} choices): " + host.LogText());
                    var graded = ctx.G.Events.Where(e => e.Type == PackRunner.MinigameEvent && (string)e.Details["pack"] == id).ToList();
                    Assert.That(graded.Count, Is.EqualTo(minigames), $"{id}: every minigame is graded once");
                    Assert.That(graded.All(e => new[] { "good", "ok", "rethink" }.Contains((string)e.Details["grade"])), Is.True, id);
                    Assert.That(ctx.G.Know.ContainsKey(ScenarioPacks.KnowKey(id, "played")), Is.True, $"{id} marks itself played");
                }
            }
        }
    }
}

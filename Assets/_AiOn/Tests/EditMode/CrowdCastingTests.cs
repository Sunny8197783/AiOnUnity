using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AiOn.Levels.Crowd;
using AiOn.People;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AiOn.Tests
{
    /// <summary>
    /// The casting director (People/CrowdCasting.cs): who plays whom in a crowd or a cutscene shot, so the same face does
    /// not show twice in sight (competition feedback). Pure logic, plus the offline outfit maps and the built wardrobe.
    /// </summary>
    public class CrowdCastingTests
    {
        [TearDown]
        public void Tier() => CrowdTier.Set("high");

        static CrowdCasting.Board NewBoard() => new(CrowdCasting.DefaultPool(3));

        static (double x, double z) At(CrowdBody b) => (b.X, b.Z);

        /// <summary>Casts the bodies in seed order on the board, as CrowdView.Prewarm does; returns body -> look.</summary>
        static Dictionary<CrowdBody, CrowdLook> CastAll(CrowdCasting.Board board, IEnumerable<CrowdBody> bodies)
        {
            var looks = new Dictionary<CrowdBody, CrowdLook>();
            foreach (var b in bodies.OrderBy(b => b.Seed))
            {
                var body = b;
                looks[b] = board.CastAndAdd(b.Seed, b.X, b.Z, CrowdCasting.Kind.Crowd, () => At(body), null, () => body.Visible);
            }
            return looks;
        }

        static void AssertNoCloneNear(Dictionary<CrowdBody, CrowdLook> looks, string what)
        {
            var list = looks.Where(kv => kv.Key.Visible).ToList();
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                {
                    var (a, la) = (list[i].Key, list[i].Value);
                    var (b, lb) = (list[j].Key, list[j].Value);
                    double d = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
                    if (d < CrowdCasting.NearM)
                        Assert.IsFalse(la.SameKey(lb), $"{what}: {la.Key} twice {d:0.0} m apart (seeds {a.Seed}, {b.Seed})");
                }
        }

        [Test]
        public void PoolIsTheTwentyCrowdAvatarsAndNeverAHero()
        {
            var pool = CrowdCasting.DefaultPool(3);
            Assert.AreEqual(20, pool.Count);
            Assert.AreEqual(60, pool.Sum(a => a.Outfits), "20 avatars x (own clothes + 2 colourways)");
            foreach (var a in pool)
            {
                Assert.AreEqual(RocketboxCast.Tier.Crowd, RocketboxCast.ForPreset(a.Preset).Tier, a.Preset);
                Assert.IsFalse(RocketboxCast.IsHero(a.Preset), a.Preset);
            }
            foreach (var hero in new[] { "jeongmin", "seoyeon", "elder", "manager", "coworker", "clerk", "guide", RocketboxCast.Patient })
            {
                Assert.IsTrue(RocketboxCast.IsHero(hero), hero);
                Assert.IsFalse(pool.Any(a => a.Preset == hero), hero + " is never a crowd extra");
                Assert.IsFalse(CrowdCasting.IsCrowdRow(hero), hero);
            }
            Assert.AreEqual(10, pool.Count(a => a.Female), "as many women as men");
            Assert.IsTrue(CrowdCasting.IsCrowdRow("crowd20"));
            Assert.IsFalse(CrowdCasting.IsCrowdRow("crowd"), "\"crowd\" is anyone, not a row");
        }

        [Test]
        public void CastingIsDeterministic()
        {
            var t1 = new TownCrowd(null, null); t1.Apply("crowd", "evacuating");
            var t2 = new TownCrowd(null, null); t2.Apply("crowd", "evacuating");
            var l1 = CastAll(NewBoard(), t1.Bodies).Values.ToList();
            var l2 = CastAll(NewBoard(), t2.Bodies).Values.ToList();
            Assert.AreEqual(l1.Count, l2.Count);
            for (int i = 0; i < l1.Count; i++) Assert.AreEqual(l1[i], l2[i], $"body {i}");
            // the same seed on the same board state gives the same look; a different seed may differ
            var b = NewBoard();
            Assert.AreEqual(b.Cast(4242, 3, 4), b.Cast(4242, 3, 4));
            Assert.AreEqual(CrowdCasting.SeedAt(36, 8.6), CrowdCasting.SeedAt(36, 8.6));
            Assert.AreNotEqual(CrowdCasting.SeedAt(36, 8.6), CrowdCasting.SeedAt(39, 9.8));
        }

        [Test]
        public void TownCrowdsHaveNoCloneWithinTwelveMetres()
        {
            foreach (var mode in new[] { "normal", "busy", "evacuating", "queue", "assembly", "boarded" })
            {
                var t = new TownCrowd(null, null);
                t.Apply("crowd", mode);
                var looks = CastAll(NewBoard(), t.Bodies.Where(b => b.Visible));
                AssertNoCloneNear(looks, mode);
            }
        }

        /// <summary>
        /// A level entered in one mode and switched mid-level (Evac.cs: "assembly"; DDay: "evacuating"): the town reuses its
        /// groups, so prewarmed bodies show up somewhere else. CrowdView recasts a body with a twin within 12 m when it
        /// shows again, and every shown body after a state change (CrowdView.Moved); this replays that on one board.
        /// </summary>
        [Test]
        public void TownModeSwitchKeepsTwinsApart()
        {
            // every mode in turn on one board, from every start (the casting at placement alone left 3-4 twin pairs in
            // "assembly" after a few switches)
            string[] modes = { "normal", "busy", "evacuating", "queue", "assembly", "boarded", "sparse" };
            int recasts = 0;
            foreach (var start in modes)
            {
                var t = new TownCrowd(null, null);
                t.Apply("crowd", start);
                var board = NewBoard();
                var members = new Dictionary<CrowdBody, CrowdCasting.Member>();
                var active = new HashSet<CrowdBody>();
                void Make(CrowdBody b)
                {
                    var body = b;
                    members[b] = board.Add(board.Cast(b.Seed, b.X, b.Z), CrowdCasting.Kind.Crowd, () => At(body), null, () => body.Visible);
                }
                void Sync(bool all) // CrowdView.Sync: new bodies cast, showing (or, after a state change, all) rechecked
                {
                    foreach (var b in t.Bodies.ToList())
                    {
                        if (!b.Visible) { active.Remove(b); continue; }
                        if (!members.ContainsKey(b)) Make(b);
                        else if ((all || !active.Contains(b)) && board.Recast(members[b])) recasts++;
                        active.Add(b);
                    }
                }
                foreach (var b in t.Bodies.OrderBy(b => b.Seed)) Make(b); // Prewarm, at the start mode's places
                Sync(false);
                foreach (var next in modes)
                {
                    t.Apply("crowd", next);
                    Sync(true);
                    AssertNoCloneNear(members.ToDictionary(kv => kv.Key, kv => kv.Value.Look), start + " -> " + next);
                }
            }
            Assert.Greater(recasts, 0, "the switches did move bodies next to their twins (else this test proves nothing)");
        }

        [Test]
        public void RecastKeepsTheSeedAndOnlyMovesTwins()
        {
            var board = NewBoard();
            double ax = 0, bx = 40;
            var a = board.Add(board.Cast(5, ax, 0), CrowdCasting.Kind.Crowd, () => (ax, 0));
            var b = board.Add(a.Look, CrowdCasting.Kind.Crowd, () => (bx, 0)); // the same look, far away: fine
            Assert.IsFalse(board.HasTwinNear(a));
            Assert.IsFalse(board.Recast(b));
            bx = 3; // walked up to it (a mode switch)
            Assert.IsTrue(board.HasTwinNear(b));
            var was = b.Look;
            Assert.IsTrue(board.Recast(b));
            Assert.IsFalse(b.Look.SameKey(was));
            Assert.AreEqual(was.Seed, b.Look.Seed, "the same person: seed, height and build stay");
            Assert.AreEqual(was.Height, b.Look.Height);
            Assert.IsFalse(board.HasTwinNear(a));
            Assert.AreEqual(2, board.Members.Count);
        }

        /// <summary>
        /// The cutscene tables name crowd1..6 only to get different faces (Cutscenes.StreetWalkers); while the letterbox is
        /// on, CrowdSpawn casts them as extras of the shot, so the newer avatars and the colourways reach the cutscenes.
        /// </summary>
        [Test]
        public void CutsceneTablesReachTheWholeWardrobe()
        {
            var board = NewBoard();
            var shot = new List<CrowdLook>();
            foreach (var w in AiOn.Story.Cutscenes.StreetWalkers)
            {
                if (!CrowdCasting.IsCrowdRow(w.preset)) continue; // the elder is a hero, spawned as himself
                double x = w.x, z = w.z;
                var look = board.CastShotNamed(w.preset, CrowdCasting.SeedAt(x, z, w.preset), x, z);
                Assert.IsTrue(look.IsValid, w.preset);
                Assert.AreEqual(RocketboxCast.ForPreset(w.preset).Female, RocketboxCast.ForPreset(look.Preset).Female, w.preset + ": same sex as written");
                board.Add(look, CrowdSpawn.Classify(false, true, false), () => (x, z));
                shot.Add(look);
            }
            Assert.AreEqual(shot.Count, shot.Select(l => l.Preset).Distinct().Count(), "one face each: " + string.Join(", ", shot));
            var original = new HashSet<string> { "crowd1", "crowd2", "crowd3", "crowd4", "crowd5", "crowd6" };
            Assert.IsTrue(shot.Any(l => !original.Contains(l.Preset)), "some of the newer avatars: " + string.Join(", ", shot));
            Assert.IsTrue(shot.Any(l => l.Outfit > 0), "some colourways: " + string.Join(", ", shot));
            // and the kinds: anyone in a cutscene is an extra of the shot; outside it a named person is the story's own
            Assert.AreEqual(CrowdCasting.Kind.Shot, CrowdSpawn.Classify(true, false, false), "the looter");
            Assert.AreEqual(CrowdCasting.Kind.Shot, CrowdSpawn.Classify(false, true, false), "a table's crowd3");
            Assert.AreEqual(CrowdCasting.Kind.Named, CrowdSpawn.Classify(false, false, false), "the 203호 neighbour");
            Assert.AreEqual(CrowdCasting.Kind.Named, CrowdSpawn.Classify(true, true, true), "the guardian");
        }

        /// <summary>The guardian (지체 장애 mode) is respawned in every level and must stay the same person.</summary>
        [Test]
        public void TheGuardianIsTheSamePersonEverywhere()
        {
            var pool = CrowdCasting.DefaultPool(3);
            var g = CrowdCasting.CompanionLook(pool);
            Assert.IsTrue(g.IsValid);
            Assert.AreEqual(g, CrowdCasting.CompanionLook(CrowdCasting.DefaultPool(3)), "a pure function of the pool");
            Assert.AreEqual(1, g.Outfit, "a colourway, not the original six's own clothes");
            // StoryDirector.GuardianFrame: 1.3 m behind and 0.6 m right of the player, whatever the heading
            for (int i = 0; i < 36; i++)
            {
                double yaw = i * Math.PI / 18, s = Math.Sin(yaw), c = Math.Cos(yaw);
                Assert.IsTrue(CrowdCasting.IsCompanionSpot(s * 1.3 + c * 0.6, c * 1.3 - s * 0.6), $"yaw {yaw:0.00}");
            }
            Assert.IsFalse(CrowdCasting.IsCompanionSpot(14, 0), "the looter, 14 m out");
            Assert.IsFalse(CrowdCasting.IsCompanionSpot(0, 0));
            Assert.IsFalse(CrowdCasting.IsCompanionSpot(3, 1));
            // reserved: a packed crowd of 59 never wears it
            var board = NewBoard();
            board.Reserve(g);
            for (int i = 0; i < 59; i++)
            {
                double a = i * 2.39996, r = 8 * Math.Sqrt((i + 0.5) / 59), x = r * Math.Cos(a), z = r * Math.Sin(a);
                var l = board.CastAndAdd(2000 + i, x, z, CrowdCasting.Kind.Crowd, () => (x, z));
                Assert.IsFalse(l.SameKey(g), $"body {i} wears the guardian's look");
            }
        }

        [Test]
        public void ShelterAndMartHaveNoCloneWithinTwelveMetres()
        {
            var s = new ShelterPeople(null);
            s.Apply("crowd", "settled");
            AssertNoCloneNear(CastAll(NewBoard(), s.Bodies), "shelter");
            var m = new MartShoppers(null);
            m.Apply("crowd", "busy");
            AssertNoCloneNear(CastAll(NewBoard(), m.Bodies), "mart");
        }

        [Test]
        public void DenseGatheringUsesEveryLookBeforeRepeating()
        {
            // 60 people within 8 m (a packed assembly): every avatar + outfit once, no avatar more than three times
            var board = NewBoard();
            var looks = new List<CrowdLook>();
            for (int i = 0; i < 60; i++)
            {
                double a = i * 2.39996, r = 8 * Math.Sqrt((i + 0.5) / 60);
                double x = r * Math.Cos(a), z = r * Math.Sin(a);
                looks.Add(board.CastAndAdd(1000 + i, x, z, CrowdCasting.Kind.Crowd, () => (x, z)));
            }
            Assert.AreEqual(60, looks.Select(l => l.Key).Distinct().Count(), "60 distinct looks");
            Assert.LessOrEqual(looks.GroupBy(l => l.Preset).Max(g => g.Count()), 3);
            // the first twenty are twenty different faces
            Assert.AreEqual(20, looks.Take(20).Select(l => l.Preset).Distinct().Count(), "a face repeats only once every face is in");
        }

        [Test]
        public void ShotExtrasNeverShareAFace()
        {
            var board = NewBoard();
            // the crowd already in the street, then the seven extras of one cutscene shot (StreetWalkers, 36..55 m along)
            var t = new TownCrowd(null, null); t.Apply("crowd", "evacuating");
            CastAll(board, t.Bodies.Where(b => b.Visible));
            var xs = new[] { 36.0, 39, 42, 45, 49, 52, 55 };
            var zs = new[] { 8.6, 9.8, 8.9, 10.4, 9.2, 8.7, 10.1 };
            var shot = new List<CrowdLook>();
            for (int i = 0; i < xs.Length; i++)
            {
                double x = xs[i], z = zs[i];
                shot.Add(board.CastAndAdd(CrowdCasting.SeedAt(x, z), x, z, CrowdCasting.Kind.Shot, () => (x, z)));
            }
            Assert.AreEqual(xs.Length, shot.Select(l => l.Preset).Distinct().Count(), string.Join(", ", shot));
            // and none wears what a visible crowd member within 12 m wears
            foreach (var (l, i) in shot.Select((l, i) => (l, i)))
                foreach (var m in board.Members.Where(m => m.Kind == CrowdCasting.Kind.Crowd && m.IsShown))
                {
                    var (mx, mz) = m.Position;
                    if (Math.Sqrt((mx - xs[i]) * (mx - xs[i]) + (mz - zs[i]) * (mz - zs[i])) < CrowdCasting.NearM)
                        Assert.IsFalse(l.SameKey(m.Look), $"extra {i} {l.Key} beside a crowd member in the same clothes");
                }
        }

        [Test]
        public void TwelveShotExtrasStillTwelveFaces()
        {
            var board = NewBoard();
            var shot = Enumerable.Range(0, 12).Select(i => board.CastAndAdd(CrowdCasting.SeedAt(i, 0), i, 0, CrowdCasting.Kind.Shot, () => (i, 0))).ToList();
            Assert.AreEqual(12, shot.Select(l => l.Preset).Distinct().Count());
        }

        [Test]
        public void NamedCrowdPeopleKeepTheirFaceUnlessItIsTaken()
        {
            var board = NewBoard();
            var n = board.CastNamed("crowd3", 1, 0, 0);
            Assert.AreEqual("crowd3", n.Preset);
            Assert.AreEqual(0, n.Outfit, "the story's own look");
            Assert.IsFalse(n.DarkHair);
            board.Add(n, CrowdCasting.Kind.Named, () => (0, 0));
            // the same preset named again while the first plays: a different person
            var again = board.CastNamed("crowd3", 2, 1, 0);
            Assert.AreNotEqual("crowd3", again.Preset);
            // crowd extras do not displace a named person; they avoid its face near it
            var extra = board.Cast(3, 0.5, 0.5);
            Assert.AreNotEqual("crowd3", extra.Preset);
            Assert.IsFalse(board.CastNamed("jeongmin", 1, 0, 0).IsValid, "a hero is never cast from the pool");
        }

        [Test]
        public void GoneMembersLeaveTheBoard()
        {
            var board = NewBoard();
            bool alive = true;
            var first = board.CastAndAdd(7, 0, 0, CrowdCasting.Kind.Shot, () => (0, 0), () => alive);
            Assert.AreEqual(1, board.Members.Count);
            alive = false; // the cutscene removed its actor
            var next = board.Cast(7, 0, 0, CrowdCasting.Kind.Shot);
            Assert.AreEqual(0, board.Members.Count);
            Assert.AreEqual(first, next, "with the board empty again, the same seed gets the same look");
        }

        [Test]
        public void HiddenBodiesOnlyCountAsARepeat()
        {
            var board = NewBoard();
            var hidden = board.CastAndAdd(11, 0, 0, CrowdCasting.Kind.Crowd, () => (0, 0), null, () => false);
            var a = board.Find(hidden.Preset);
            Assert.Less(board.Cost(a, hidden.Outfit, 0, 0, CrowdCasting.Kind.Crowd), 10, "a hidden body is not 'in sight'");
            var shown = board.CastAndAdd(12, 50, 0, CrowdCasting.Kind.Crowd, () => (50, 0));
            Assert.Greater(board.Cost(board.Find(shown.Preset), shown.Outfit, 51, 0, CrowdCasting.Kind.Crowd), 1000);
        }

        [Test]
        public void VariationStaysInItsRanges()
        {
            var pool = CrowdCasting.DefaultPool(3);
            var light = pool.First(a => a.HasDarkHair);
            var dark = pool.First(a => !a.HasDarkHair);
            int darkened = 0;
            for (int seed = 0; seed < 2000; seed++)
            {
                var l = CrowdCasting.Dress(light, 1, seed);
                Assert.That(l.Height, Is.InRange(1 - CrowdCasting.HeightJitter, 1 + CrowdCasting.HeightJitter));
                Assert.That(l.Build, Is.InRange(1 - CrowdCasting.BuildJitter, 1 + CrowdCasting.BuildJitter));
                if (l.DarkHair) darkened++;
                Assert.IsFalse(CrowdCasting.Dress(dark, 0, seed).DarkHair, "no dark variant, no dark hair");
            }
            Assert.That(darkened / 2000.0, Is.InRange(0.58, 0.72), "about two in three with dark hair");
            Assert.AreEqual(CrowdCasting.Dress(light, 2, 77), CrowdCasting.Dress(light, 2, 77));
            // heights spread over the whole range, not a few steps
            var hs = Enumerable.Range(0, 200).Select(s => CrowdCasting.Dress(light, 0, s).Height).ToList();
            Assert.Less(hs.Min(), 0.965f); Assert.Greater(hs.Max(), 1.035f);
        }

        [Test]
        public void FallbackPrefabNameKeepsTheOriginalPick()
        {
            Assert.AreEqual("crowd" + (1 + 900001u % 6), CrowdView.PrefabName(new CrowdBody(900001)));
            Assert.AreEqual("elder", CrowdView.PrefabName(new CrowdBody(5, "elder")));
        }

        [Test]
        public void BackpacksVaryByTheCrowdSeed()
        {
            var named = new GameObject("named");
            var extra = new GameObject("extra");
            try
            {
                Assert.AreEqual(("#2b3242", "#232937"), PersonProps.BackpackColours(named.transform), "named people keep the original bag");
                var tag = extra.AddComponent<CastLook>();
                var seen = new HashSet<string>();
                for (int s = 0; s < 200; s++) { tag.seed = s; seen.Add(PersonProps.BackpackColours(extra.transform).bag); }
                Assert.GreaterOrEqual(seen.Count, 6, "several bag colours in a crowd");
            }
            finally { UnityEngine.Object.DestroyImmediate(named); UnityEngine.Object.DestroyImmediate(extra); }
        }

        // ---------- assets (offline maps; the wardrobe after AiOn → Build People) ----------

        [Test]
        public void EveryCrowdAvatarHasTwoColourways()
        {
            foreach (var e in RocketboxCast.Crowd)
            {
                var tex = RocketboxCast.Folder(e.Avatar) + "/Textures/";
                for (int k = 1; k <= 2; k++)
                {
                    var p = $"{tex}{e.Prefix}_body_o{k}_color.jpg";
                    Assert.IsTrue(File.Exists(p), p);
                    var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                    Assert.IsNotNull(imp, p + " imported");
                    imp.GetSourceTextureWidthAndHeight(out int w, out int h);
                    Assert.AreEqual(1024, Mathf.Max(w, h), p);
                }
                bool hd = File.Exists($"{tex}{e.Prefix}_head_hd_color.jpg");
                Assert.AreEqual(e.DarkHair > 0, hd, $"{e.Avatar}: dark-hair head map exactly when the row has a factor");
                if (e.DarkHair > 0)
                {
                    Assert.That(e.DarkHair, Is.InRange(0.25f, 0.7f), e.Avatar);
                    Assert.IsTrue(File.Exists($"{tex}{e.Prefix}_opacity_color.png"), e.Avatar + ": hair cards to tint");
                }
            }
        }

        const string WardrobePath = "Assets/_AiOn/Resources/People/CrowdWardrobe.asset";

        [Test]
        public void WardrobeHoldsEveryCrowdAvatarWithSharedVariants()
        {
            var w = AssetDatabase.LoadAssetAtPath<CrowdWardrobe>(WardrobePath);
            Assert.IsNotNull(w, "AiOn → Build People writes " + WardrobePath);
            Assert.AreSame(w, Resources.Load<CrowdWardrobe>(CrowdWardrobe.ResourcePath));
            CollectionAssert.AreEquivalent(RocketboxCast.Crowd.Select(e => e.Preset), w.avatars.Select(a => a.preset));
            foreach (var a in w.avatars)
            {
                var e = RocketboxCast.ForPreset(a.preset);
                Assert.IsNotNull(a.prefab, a.preset);
                Assert.AreEqual(a.preset, a.prefab.name);
                Assert.AreEqual(3, a.OutfitCount, a.preset + ": own clothes + 2 colourways");
                var smr = a.prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                CollectionAssert.Contains(smr.sharedMaterials, a.body, a.preset + ": the body material the prefab wears");
                for (int k = 0; k < a.outfits.Length; k++)
                {
                    var m = a.outfits[k];
                    Assert.IsNotNull(m, $"{a.preset} o{k + 1}");
                    Assert.AreEqual(a.body.shader, m.shader, m.name);
                    Assert.AreEqual(a.body.GetTexture("_BumpMap"), m.GetTexture("_BumpMap"), m.name + ": only the base map changes");
                    StringAssert.EndsWith($"_body_o{k + 1}_color.jpg", AssetDatabase.GetAssetPath(m.GetTexture("_BaseMap")), m.name);
                    Assert.IsTrue(AssetDatabase.GetAssetPath(m).EndsWith(".mat"), m.name + " is a shared asset");
                }
                Assert.AreEqual(e.DarkHair > 0, a.HasDarkHair, a.preset);
                if (a.hairDark)
                {
                    // SetColor took the factor as an sRGB colour; depending on the colour space GetColor gives it back as set
                    // or linearised
                    var c = a.hairDark.GetColor("_BaseColor");
                    Assert.IsTrue(Mathf.Abs(c.r - e.DarkHair) < 0.01f || Mathf.Abs(c.gamma.r - e.DarkHair) < 0.01f,
                        $"{a.preset}: tint {c.r:0.000} is the factor the scalp map used ({e.DarkHair})");
                    Assert.IsTrue(a.hairDark.IsKeywordEnabled("_ALPHATEST_ON"), a.preset + ": still cut-out cards");
                    StringAssert.EndsWith("_head_hd_color.jpg", AssetDatabase.GetAssetPath(a.headDark.GetTexture("_BaseMap")));
                }
            }
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using AiOn.Levels.Realism;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    /// <summary>
    /// "소품 사실화" props realism pass: the town's placement table (Tools/props/extract_realism.py) against the level
    /// layout, the hide rules' matching, and the model list the prefab builder works from.
    /// </summary>
    public class PropsRealismTests
    {
        static string TableJson => File.ReadAllText(Path.Combine(Application.dataPath, "_AiOn/Resources/Props/Realism/realism_town.json"));
        static RealismTable Town => s_town ??= RealismTable.Parse(TableJson);
        static RealismTable s_town;
        static JObject Layout => s_layout ??= JObject.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "_AiOn/Data/Source/town-level.json")));
        static JObject s_layout;

        static IEnumerable<JObject> Solids(string idPrefix) =>
            ((JArray)Layout["solids"]).Cast<JObject>().Where(s => ((string)s["id"] ?? "").StartsWith(idPrefix));

        /// <summary>Is a Unity-space point (x, -z of the original) inside the footprint of a layout solid?</summary>
        static bool InsideAny(IEnumerable<JObject> solids, Vector3 p, float pad = 0.1f)
        {
            float ox = p.x, oz = -p.z;
            return solids.Any(s => ox >= (float)s["x0"] - pad && ox <= (float)s["x1"] + pad && oz >= (float)s["z0"] - pad && oz <= (float)s["z1"] + pad);
        }

        [Test]
        public void Table_ParsesTheTownAndEveryKindHasAModel()
        {
            var t = Town;
            Assert.That(t.Level, Is.EqualTo("town"));
            Assert.That(t.Version, Is.EqualTo(1));
            foreach (var kind in t.Props.Keys)
            {
                var k = RealismKinds.Find(kind);
                Assert.That(k, Is.Not.Null, $"{kind} has no entry in RealismKinds (no prefab would be built)");
                Assert.That(File.Exists(RealismKinds.GlbPath(kind)), $"{RealismKinds.GlbPath(kind)} missing");
                Assert.That(k.Lods, Is.Not.Empty);
                for (int i = 1; i < k.Lods.Length; i++) Assert.That(k.Lods[i], Is.LessThan(k.Lods[i - 1]), $"{kind} LOD heights must fall");
            }
            foreach (var kind in t.HiddenKinds())
                Assert.That(t.Props.ContainsKey(kind) && t.Props[kind].Count > 0, $"hiding {kind} without a replacement would leave holes");
        }

        [Test]
        public void Table_ReplacesEveryHydrantBenchAndTheGroundCondensers()
        {
            var t = Town;
            Assert.That(t.Props["hydrant"].Count, Is.EqualTo(Solids("hydrant").Count()), "one hydrant per hydrant solid");
            Assert.That(t.Props["bench"].Count, Is.EqualTo(Solids("bench").Count()), "one bench per bench solid");
            int groundAc = t.Props["ac_unit"].Count(p => p.Position.y < 0.5f);
            Assert.That(groundAc, Is.EqualTo(Solids("ac").Count()), "one ground condenser per AC solid");
            Assert.That(t.Props["ac_unit"].Count, Is.GreaterThan(400), "the villa walls' units too");
            Assert.That(t.Props["bin"].Count, Is.InRange(1, Solids("bin").Count()));
        }

        [Test]
        public void Table_SwappedPropsStandInsideTheirOwnCollisionBoxes()
        {
            // No new colliders: a swapped prop must stand where the layout already blocks the player, or it could be
            // walked through (the pass adds no collider of its own).
            var t = Town;
            foreach (var (kind, id) in new[] { ("hydrant", "hydrant"), ("bench", "bench"), ("bin", "bin"), ("ac_unit", "ac") })
                foreach (var p in t.Props[kind].Where(p => p.Position.y < 0.5f))
                    Assert.That(InsideAny(Solids(id), p.Position), $"{kind} at {p.Position} is outside every '{id}' solid");
        }

        [Test]
        public void Table_RooftopClutterStaysOnTheRoofsOutOfReach()
        {
            var t = Town;
            var walkTop = ((JArray)Layout["walk"]).Max(w => (float?)w["y"] ?? 0f);
            foreach (var kind in new[] { "water_tank", "antenna", "roof_vent" })
            {
                Assert.That(t.Props[kind], Is.Not.Empty, kind);
                foreach (var p in t.Props[kind])
                    Assert.That(p.Position.y, Is.GreaterThan(walkTop + 2.5f), $"{kind} at {p.Position} is not on a roof");
            }
            Assert.That(t.Props["ac_unit"].Count(p => p.Position.y > 8f), Is.GreaterThan(20), "rooftop condensers on the blocks");
        }

        [Test]
        public void Table_PlacementsAreSaneAndDeterministicallyOrdered()
        {
            var t = Town;
            foreach (var kv in t.Props)
                foreach (var p in kv.Value)
                {
                    Assert.That(Mathf.Abs(p.Position.x), Is.LessThan(140f), $"{kv.Key} {p.Position}");
                    Assert.That(Mathf.Abs(p.Position.z), Is.LessThan(125f), $"{kv.Key} {p.Position}");
                    Assert.That(p.Scale, Is.InRange(0.8f, 2.2f), kv.Key);
                    Assert.That(p.Yaw, Is.InRange(0f, 360f), kv.Key);
                }
            // two parses give the same rows in the same order (the runtime names props by index)
            var again = RealismTable.Parse(TableJson);
            Assert.That(again.Count, Is.EqualTo(t.Count));
            Assert.That(again.Props["ac_unit"][17].Position, Is.EqualTo(t.Props["ac_unit"][17].Position));
        }

        [Test]
        public void Table_NoTwoCondensersShareASpot()
        {
            var ac = Town.Props["ac_unit"];
            var seen = new HashSet<Vector3Int>();
            foreach (var p in ac)
                Assert.That(seen.Add(Vector3Int.RoundToInt(p.Position * 20f)), $"two condensers at {p.Position}");
        }

        [Test]
        public void HideRule_MatchesOnlyTheExportedMesh()
        {
            var r = new RealismTable.HideRule { Kind = "hydrant", Material = "m~m120", Triangles = 3300, Center = new Vector3(-7.8f, 0.55f, 1.6f), Size = new Vector3(224.9f, 0.86f, 171.7f) };
            var b = new Bounds(new Vector3(-7.8f, 0.55f, 1.6f), new Vector3(224.9f, 0.86f, 171.7f));
            Assert.That(r.Matches("m~m120", 3300, b));
            Assert.That(r.Matches("m~m120 (state)", 3300, b), "runtime copies keep their glTF name before the bracket");
            Assert.That(r.Matches("m~m120 (Instance)", 3300, b));
            Assert.That(r.Matches("m~m120", 3299, b), Is.False, "a rebaked mesh with other triangles is left alone");
            Assert.That(r.Matches("m~m12", 3300, b), Is.False);
            Assert.That(r.Matches("m~m1200", 3300, b), Is.False);
            var moved = new Bounds(b.center + new Vector3(0, 0, 9f), b.size);
            Assert.That(r.Matches("m~m120", 3300, moved), Is.False, "same material and count elsewhere is another mesh");
        }

        [Test]
        public void HideRule_EveryRuleIsUniqueInTheTable()
        {
            var keys = Town.Hide.Select(h => $"{h.Material}|{h.Triangles}").ToList();
            Assert.That(keys.Distinct().Count(), Is.EqualTo(keys.Count));
            foreach (var h in Town.Hide)
            {
                Assert.That(h.Triangles, Is.GreaterThan(0));
                Assert.That(h.Size.x + h.Size.z, Is.GreaterThan(0.5f), h.Material);
            }
        }

        [Test]
        public void Placement_YawTurnsTheModelsFront()
        {
            Assert.That(new RealismTable.Placement(Vector3.zero, 0f, 1f).Front, Is.EqualTo(Vector3.forward));
            var east = new RealismTable.Placement(Vector3.zero, 90f, 1f).Front;
            Assert.That(east.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(east.z, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void Placement_HydrantsOnTheMainRoadFaceIt()
        {
            // the outlets face the kerb of 연무로 (the original's z = 0 road): front points toward z = 0 in Unity space too
            foreach (var p in Town.Props["hydrant"].Where(p => Mathf.Abs(p.Position.z) < 12f))
                Assert.That(p.Front.z * p.Position.z, Is.LessThan(0f), $"hydrant at {p.Position} faces away from the road");
        }

        [Test]
        public void Table_ParseIsTolerant()
        {
            Assert.That(RealismTable.Parse(null).Count, Is.Zero);
            Assert.That(RealismTable.Parse("{}").Count, Is.Zero);
            var t = RealismTable.Parse("{\"level\":\"x\",\"props\":{\"bin\":[[1,2,3,90,1],[1,2]]}}");
            Assert.That(t.Props["bin"].Count, Is.EqualTo(1), "short rows are skipped");
            Assert.That(RealismTable.KeyOf("m~m5 (glass)"), Is.EqualTo("m~m5"));
            Assert.That(RealismTable.TablePath("town"), Is.EqualTo("Props/Realism/realism_town"));
        }

        [Test]
        public void Models_CreditedAndBudgeted()
        {
            foreach (var k in RealismKinds.All)
            {
                Assert.That(k.Credit, Is.Not.Empty, k.Name);
                var glb = RealismKinds.GlbPath(k.Name);
                Assert.That(File.Exists(glb), glb);
                Assert.That(new FileInfo(glb).Length, Is.LessThan(8 * 1024 * 1024), $"{glb}: 1K textures keep each model small");
            }
        }

        // ---- review fixes: the strike villa, wall facing, bench ends, tiers, shadows, batching, the AC grille

        static IEnumerable<JObject> Buildings() =>
            ((JArray)Layout["solids"]).Cast<JObject>().Where(s => (float)s["y1"] - (float)s["y0"] > 3f && ((float)s["x1"] - (float)s["x0"]) * ((float)s["z1"] - (float)s["z0"]) > 20f);

        static bool InBuilding(List<JObject> b, float ox, float y, float oz) =>
            b.Any(s => ox >= (float)s["x0"] && ox <= (float)s["x1"] && oz >= (float)s["z0"] && oz <= (float)s["z1"] && y >= (float)s["y0"] && y <= (float)s["y1"]);

        [Test]
        public void Table_StrikeVillaUnitsAreSwappedAndHideWithTheVilla()
        {
            var t = Town;
            var rule = t.Hide.SingleOrDefault(h => h.Parent.Length > 0);
            Assert.That(rule, Is.Not.Null, "the strike villa's own AC boxes need a hide rule");
            Assert.That(rule.Parent, Does.StartWith("strikeVilla"));
            Assert.That(rule.Kind, Is.EqualTo("ac_unit"));
            var parented = t.Props.SelectMany(kv => kv.Value).Where(p => p.Parent.Length > 0).ToList();
            Assert.That(parented.Count, Is.EqualTo(2), "two wall units on the strike villa");
            foreach (var p in parented)
            {
                Assert.That(p.Parent, Is.EqualTo(rule.Parent), "a parented prop goes with the node its primitive belonged to");
                Assert.That(t.Props["ac_unit"].Contains(p));
            }
        }

        [Test]
        public void Table_CondensersTurnTheirBacksToTheWall()
        {
            // a condenser against a building has its coil (back) to the wall and its fan to the street
            var b = Buildings().ToList();
            int against = 0;
            foreach (var p in Town.Props["ac_unit"])
            {
                float d = 0.374f * p.Scale / 2f + 0.3f;
                var f = p.Front; // Unity space; the original frame is (x, -z)
                float ox = p.Position.x, oz = -p.Position.z, fx = f.x, fz = -f.z, y = p.Position.y + 0.3f;
                bool back = InBuilding(b, ox - fx * d, y, oz - fz * d), ahead = InBuilding(b, ox + fx * d, y, oz + fz * d);
                Assert.That(ahead && !back, Is.False, $"condenser at {p.Position} faces into the wall behind it");
                if (back && !ahead) against++;
            }
            Assert.That(against, Is.GreaterThan(400), "most units stand against a wall");
        }

        [Test]
        public void Table_BenchEndsStayWithinThePlayersReachOfTheirCollider()
        {
            // The scanned bench (1.766 m) is longer than its 1.2 m solid, like the original's 1.7 m bench was. Its ends must
            // stay closer to the solid than the player's capsule radius, so the capsule cannot stand inside a bench end.
            const float halfLength = 1.766f / 2f;
            var solids = Solids("bench").ToList();
            foreach (var p in Town.Props["bench"])
            {
                var right = p.Rotation * Vector3.right;
                foreach (var sg in new[] { -1f, 1f })
                {
                    var e = p.Position + right * (sg * halfLength * p.Scale);
                    Assert.That(InsideAny(solids, e, AiOn.Player.PlayerController.Radius), $"bench at {p.Position}: end {e} reaches past the capsule");
                }
            }
        }

        [Test]
        public void Placement_ParentColumnIsOptional()
        {
            var t = RealismTable.Parse("{\"hide\":[{\"kind\":\"ac_unit\",\"material\":\"m\",\"triangles\":24,\"parent\":\"strikeVilla~88\"}],"
                                       + "\"props\":{\"ac_unit\":[[1,2,3,90,1,\"strikeVilla~88\"],[1,2,3,90,1],[1,2,3,90,1,7]]}}");
            Assert.That(t.Props["ac_unit"][0].Parent, Is.EqualTo("strikeVilla~88"));
            Assert.That(t.Props["ac_unit"][1].Parent, Is.Empty);
            Assert.That(t.Props["ac_unit"][2].Parent, Is.Empty, "a non-string sixth element is not a node name");
            Assert.That(t.Hide[0].Parent, Is.EqualTo("strikeVilla~88"));
            Assert.That(RealismTable.Parse("{\"hide\":[{\"kind\":\"bin\"}]}").Hide[0].Parent, Is.Empty);
        }

        [Test]
        public void WorldBounds_MatchesTheRenderersHullForInactiveMeshes()
        {
            var local = new Bounds(new Vector3(1f, 0.5f, 2f), new Vector3(2f, 1f, 0.5f));
            // the level's Visual node: half a turn about y, at the origin
            var m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 180f, 0f), Vector3.one);
            var w = RealismTable.WorldBounds(local, m);
            Assert.That(Vector3.Distance(w.center, new Vector3(-1f, 0.5f, -2f)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(w.size, local.size), Is.LessThan(1e-4f));
            // a quarter turn swaps the x and z extents, the scale grows them
            var q = RealismTable.WorldBounds(local, Matrix4x4.TRS(new Vector3(5f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 2f));
            Assert.That(Vector3.Distance(q.size, new Vector3(1f, 2f, 4f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void Kinds_FollowTheQualityTier()
        {
            Assert.That(RealismKinds.PassAllowed("ultralow"), Is.False, "the lowest tier keeps the merged primitives");
            Assert.That(RealismKinds.PassAllowed("low"));
            Assert.That(RealismKinds.PassAllowed(null), "no story host (a level opened alone) counts as medium");
            Assert.That(RealismKinds.AllowedAt(RealismKinds.Find("ac_unit"), "low"));
            Assert.That(RealismKinds.AllowedAt(RealismKinds.Find("hydrant"), "ultralow"), Is.False);
            foreach (var roof in new[] { "water_tank", "antenna", "roof_vent", "jar_cluster", "drying_rack" })
            {
                Assert.That(RealismKinds.AllowedAt(RealismKinds.Find(roof), "low"), Is.False, roof);
                Assert.That(RealismKinds.AllowedAt(RealismKinds.Find(roof), "medium"), roof);
            }
            Assert.That(RealismKinds.AllowedAt(null, "ultra"), Is.False);
        }

        [Test]
        public void Kinds_ShadowsAndBatchingKeepTheTownCheap()
        {
            var ac = RealismKinds.Find("ac_unit");
            Assert.That(RealismKinds.CastsShadow(ac, 0));
            Assert.That(RealismKinds.CastsShadow(ac, 1), Is.False, "the condensers' far LOD casts no shadow");
            Assert.That(ac.BatchFromLod, Is.EqualTo(1), "the near LOD stays out of the static batch (memory)");
            Assert.That(ac.BatchFromLod, Is.LessThan(ac.Lods.Length), "the far LOD is batched");
            foreach (var thin in new[] { "roof_vent", "antenna", "drying_rack" })
                Assert.That(RealismKinds.CastsShadow(RealismKinds.Find(thin), 0), Is.False, thin);
            foreach (var k in RealismKinds.All.Where(k => k.Name != "ac_unit"))
                Assert.That(k.BatchFromLod, Is.Zero, k.Name);
        }

        [Test]
        public void Models_AcGrilleCutOutHasAnAlphaChannel()
        {
            // glTF takes a MASK material's alpha from its base colour's alpha: the grille's base colour must be an RGBA PNG
            // (colour type 6), not the bare greyscale opacity map
            var bytes = File.ReadAllBytes(RealismKinds.GlbPath("ac_unit"));
            int jl = System.BitConverter.ToInt32(bytes, 12);
            var g = JObject.Parse(System.Text.Encoding.UTF8.GetString(bytes, 20, jl));
            int binStart = 20 + jl + 8;
            var mat = ((JArray)g["materials"]).Cast<JObject>().Single(m => (string)m["name"] == "realism_exterior_aircon_unit_02");
            Assert.That((string)mat["alphaMode"], Is.EqualTo("MASK"));
            int tex = (int)mat["pbrMetallicRoughness"]["baseColorTexture"]["index"];
            var img = (JObject)g["images"][(int)g["textures"][tex]["source"]];
            Assert.That((string)img["mimeType"], Is.EqualTo("image/png"));
            var view = (JObject)g["bufferViews"][(int)img["bufferView"]];
            int at = binStart + ((int?)view["byteOffset"] ?? 0);
            Assert.That(bytes[at + 1], Is.EqualTo((byte)'P'));
            Assert.That(bytes[at + 25], Is.EqualTo((byte)6), "PNG colour type 6 = RGBA");
        }
    }
}

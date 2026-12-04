using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    /// <summary>
    /// The four hands-on bench models (Resources/HandsOn/*.glb, built by Tools/handson/build_models.py): the node names,
    /// parents and rest poses the bench code is written against, read straight from the JSON chunk of each file (no
    /// import needed). A rebuild that renames or re-parents a part, exports a lamp glowing, drops a print image or
    /// blows the budget fails here, not in front of a player.
    /// </summary>
    public class HandsOnModelsTests
    {
        // "Node:Parent" as documented in Tools/handson/README.md. The root of each file is named after the file.
        static readonly Dictionary<string, string[]> Api = new Dictionary<string, string[]>
        {
            { "Radio", new[] {
                "Body:Radio", "Grille:Body", "ScaleWindow:Body", "ScalePlate:ScaleWindow", "Needle:ScaleWindow", "NeedleMin:ScaleWindow",
                "NeedleMax:ScaleWindow", "Dial:Body", "PowerWheel:Body", "BandSlot:Body", "BandSwitch:BandSlot", "BandFM:BandSlot",
                "BandAM:BandSlot", "AntennaMount:Body", "Antenna:AntennaMount", "Ant1:Antenna", "Ant2:Ant1", "Ant3:Ant2", "Ant4:Ant3",
                "AntennaTip:Ant4", "Crank:Body", "CrankHandle:Crank", "BatteryDoor:Body", "BatteryBay:Body", "SlotA:BatteryBay",
                "SlotB:BatteryBay", "BatteryA:Radio", "BatteryB:Radio", "PowerLed:Body", "ChargeLed:Body", "Strap:Body" } },
            { "GasValve", new[] {
                "Wall:GasValve", "Pipe:Wall", "Meter:Wall", "MainValve:Wall", "MainValveHandle:MainValve", "MidValve:Wall",
                "MidValveHandle:MidValve", "FuseCock:Wall", "FuseCockHandle:FuseCock", "Hose:Wall", "Range:Wall", "RangeKnob:Range",
                "RangeKnob2:Range" } },
            { "Breaker", new[] {
                "Box:Breaker", "DeadFront:Box", "Cover:Breaker", "MainBreaker:Box", "MainLever:MainBreaker", "RcdBreaker:Box",
                "RcdLever:RcdBreaker", "TestButton:RcdBreaker", "BranchBreaker1:Box", "Branch1:BranchBreaker1", "BranchBreaker2:Box",
                "Branch2:BranchBreaker2", "BranchBreaker3:Box", "Branch3:BranchBreaker3", "BranchBreaker4:Box", "Branch4:BranchBreaker4" } },
            { "Flashlight", new[] {
                "Body:Flashlight", "Head:Body", "Lens:Head", "Bulb:Head", "Switch:Body", "SwitchOff:Body", "SwitchOn:Body",
                "TailCap:Flashlight", "TailCapOff:Flashlight", "Spring:TailCap", "SlotA:Body", "SlotB:Body", "BatteryA:Flashlight",
                "BatteryB:Flashlight" } },
        };

        // Nodes the benches rotate or slide: they must rest with no rotation of their own, so the code can write
        // localRotation = Quaternion.Euler(...) without a rest offset.
        static readonly Dictionary<string, string[]> Moving = new Dictionary<string, string[]>
        {
            { "Radio", new[] { "Dial", "Needle", "PowerWheel", "BandSwitch", "Antenna", "Ant1", "Ant2", "Ant3", "Ant4", "Crank", "CrankHandle", "BatteryDoor", "BatteryA", "BatteryB" } },
            { "GasValve", new[] { "MainValveHandle", "MidValveHandle", "FuseCockHandle", "RangeKnob", "RangeKnob2" } },
            { "Breaker", new[] { "Cover", "MainLever", "RcdLever", "TestButton", "Branch1", "Branch2", "Branch3", "Branch4" } },
            { "Flashlight", new[] { "Switch", "TailCap", "BatteryA", "BatteryB" } },
        };

        // The lamps are exported off: these materials, and nothing emissive anywhere in the files.
        static readonly Dictionary<string, string> Lamps = new Dictionary<string, string>
        {
            { "Radio/PowerLed", "HO_LedGreenOff" }, { "Radio/ChargeLed", "HO_LedAmberOff" }, { "Flashlight/Bulb", "HO_BulbOff" },
        };

        static string Dir => Path.Combine(Application.dataPath, "_AiOn", "Resources", "HandsOn");

        /// <summary>The JSON chunk of a .glb (header 12 bytes, then the first chunk: length, type "JSON", text).</summary>
        static JObject Gltf(string name)
        {
            var path = Path.Combine(Dir, name + ".glb");
            Assert.IsTrue(File.Exists(path), name + ".glb is shipped");
            var b = File.ReadAllBytes(path);
            Assert.AreEqual(0x46546C67u, BitConverter.ToUInt32(b, 0), name + ": glTF magic");
            Assert.AreEqual(2u, BitConverter.ToUInt32(b, 4), name + ": glTF 2");
            int len = (int)BitConverter.ToUInt32(b, 12);
            Assert.AreEqual(0x4E4F534Au, BitConverter.ToUInt32(b, 16), name + ": the first chunk is JSON");
            return JObject.Parse(Encoding.UTF8.GetString(b, 20, len));
        }

        static Dictionary<string, string> Parents(JObject g, string file)
        {
            var nodes = (JArray)g["nodes"];
            var parent = new Dictionary<int, int>();
            for (int i = 0; i < nodes.Count; i++)
                foreach (var c in nodes[i]["children"] as JArray ?? new JArray()) parent[(int)c] = i;
            var map = new Dictionary<string, string>();
            for (int i = 0; i < nodes.Count; i++)
            {
                string n = (string)nodes[i]["name"];
                Assert.IsFalse(map.ContainsKey(n), file + ": node name used twice: " + n);
                map[n] = parent.TryGetValue(i, out int p) ? (string)nodes[p]["name"] : "";
            }
            return map;
        }

        [Test]
        public void EveryDocumentedNodeIsThereUnderItsParent()
        {
            foreach (var kv in Api)
            {
                var g = Gltf(kv.Key);
                var map = Parents(g, kv.Key);
                var roots = (JArray)g["scenes"][(int?)g["scene"] ?? 0]["nodes"];
                Assert.AreEqual(1, roots.Count, kv.Key + ": one root");
                Assert.AreEqual(kv.Key, (string)g["nodes"][(int)roots[0]]["name"], "the root is named after the file");
                foreach (var pair in kv.Value)
                {
                    var s = pair.Split(':');
                    Assert.IsTrue(map.ContainsKey(s[0]), kv.Key + ": node " + s[0] + " is missing");
                    Assert.AreEqual(s[1], map[s[0]], kv.Key + ": parent of " + s[0]);
                }
                foreach (var n in map.Keys)
                    Assert.IsTrue(n.All(c => c < 128 && c != ' ' && c != '.'), kv.Key + ": plain node name expected, got '" + n + "'");
            }
        }

        [Test]
        public void MovingPartsRestWithoutRotationAndNothingIsScaled()
        {
            foreach (var kv in Moving)
            {
                var g = Gltf(kv.Key);
                var byName = ((JArray)g["nodes"]).ToDictionary(n => (string)n["name"], n => (JObject)n);
                foreach (var name in kv.Value)
                {
                    Assert.IsTrue(byName.ContainsKey(name), kv.Key + ": " + name);
                    var r = byName[name]["rotation"] as JArray;
                    if (r != null) Assert.AreEqual(1.0, Math.Abs((double)r[3]), 1e-5, kv.Key + "/" + name + " rests turned: the bench would have to keep an offset");
                }
                foreach (var n in byName.Values)
                {
                    var s = n["scale"] as JArray;
                    if (s != null) foreach (var v in s) Assert.AreEqual(1.0, (double)v, 1e-5, kv.Key + "/" + (string)n["name"] + " is scaled");
                }
            }
        }

        [Test]
        public void NothingGlowsAtRestAndTheLampsCarryTheirOffMaterial()
        {
            foreach (var file in Api.Keys)
            {
                var g = Gltf(file);
                Assert.IsNull(g["extensionsRequired"], file + " needs no glTF extension");
                var mats = (JArray)g["materials"];
                foreach (var m in mats)
                {
                    StringAssert.StartsWith("HO_", (string)m["name"], file + ": material names are the palette of Tools/handson");
                    Assert.IsNull(m["emissiveTexture"], file + "/" + (string)m["name"]);
                    foreach (var c in m["emissiveFactor"] as JArray ?? new JArray())
                        Assert.AreEqual(0.0, (double)c, 1e-6, file + "/" + (string)m["name"] + " is emissive: a lamp would shine with the power off");
                }
            }
            foreach (var kv in Lamps)
            {
                var s = kv.Key.Split('/');
                var g = Gltf(s[0]);
                var node = ((JArray)g["nodes"]).First(n => (string)n["name"] == s[1]);
                var prims = (JArray)g["meshes"][(int)node["mesh"]]["primitives"];
                Assert.AreEqual(1, prims.Count, kv.Key + ": one material");
                Assert.AreEqual(kv.Value, (string)g["materials"][(int)prims[0]["material"]]["name"], kv.Key);
            }
        }

        [Test]
        public void ThePrintsAreEmbeddedImagesAndEveryMeshHasOneMaterial()
        {
            foreach (var file in Api.Keys)
            {
                var g = Gltf(file);
                var mats = (JArray)g["materials"];
                int prints = 0;
                foreach (var m in mats)
                {
                    var tex = m["pbrMetallicRoughness"]?["baseColorTexture"];
                    bool print = ((string)m["name"]).StartsWith("HO_Tex", StringComparison.Ordinal);
                    Assert.AreEqual(print, tex != null, file + "/" + (string)m["name"] + ": only the HO_Tex prints carry an image, and every one does");
                    if (!print) continue;
                    prints++;
                    var img = g["images"][(int)g["textures"][(int)tex["index"]]["source"]];
                    Assert.AreEqual("image/png", (string)img["mimeType"], file + ": " + (string)m["name"]);
                    Assert.IsNotNull(img["bufferView"], file + ": the image is inside the file");
                }
                Assert.Greater(prints, 0, file + ": its lettering is printed");
                foreach (var mesh in (JArray)g["meshes"])
                {
                    var prims = (JArray)mesh["primitives"];
                    Assert.AreEqual(1, prims.Count, file + "/" + (string)mesh["name"] + ": one material per part");
                    Assert.IsNotNull(prims[0]["attributes"]["NORMAL"], file + "/" + (string)mesh["name"]);
                    Assert.IsNotNull(prims[0]["attributes"]["TEXCOORD_0"], file + "/" + (string)mesh["name"]);
                }
            }
        }

        [Test]
        public void TheModelsStayWithinBudget()
        {
            foreach (var file in Api.Keys)
            {
                long len = new FileInfo(Path.Combine(Dir, file + ".glb")).Length;
                Assert.Less(len, 1536 * 1024, file + ".glb stays small");
                var g = Gltf(file);
                long tris = 0;
                foreach (var mesh in (JArray)g["meshes"])
                    foreach (var p in (JArray)mesh["primitives"])
                        tris += (long)g["accessors"][(int)p["indices"]]["count"] / 3;
                Assert.Greater(tris, 5000, file + " is a real model");
                Assert.LessOrEqual(tris, 25000, file + " keeps to 25k triangles");
            }
            Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "..", "Tools", "handson", "build_models.py")), "the script that makes them");
        }
    }
}

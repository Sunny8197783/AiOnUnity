// 손으로 익히기, the Unity side's pure rules (UI/HandsOn): how a pointer movement becomes a share of a part's travel,
// picking a part by a ray against its box, how the callouts keep apart, the floor grid, the hover light's strength,
// the catalog, the bench's options, and where the extinguisher's nozzle, powder and practice boards are.
using System.Collections.Generic;
using System.Linq;
using AiOn.Game.HandsOn;
using AiOn.UI;
using AiOn.UI.HandsOn;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using L = AiOn.Game.HandsOn.ExtinguisherBenchLogic;
using M = AiOn.UI.HandsOn.ExtinguisherBenchModel;

namespace AiOn.Tests
{
    public class HandsOnViewTests
    {
        // ------------------------------------------------------------------ the screen

        [Test]
        public void ADrag_IsAShareOfThePartsTravelAsItLiesOnTheScreen()
        {
            Assert.That(HandsOnScreen.AlongAxis(new Vector2(50, 0), new Vector2(100, 0)), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(HandsOnScreen.AlongAxis(new Vector2(-50, 0), new Vector2(100, 0)), Is.EqualTo(-0.5f).Within(1e-5f), "back along it");
            Assert.That(HandsOnScreen.AlongAxis(new Vector2(0, 80), new Vector2(100, 0)), Is.EqualTo(0f).Within(1e-5f), "across it: nothing");
            Assert.That(HandsOnScreen.AlongAxis(new Vector2(30, 40), new Vector2(60, 80)), Is.EqualTo(0.5f).Within(1e-5f), "along a slanted travel");
            // a short travel on the screen never makes a twitch the whole pull
            Assert.That(HandsOnScreen.AlongAxis(new Vector2(45, 0), new Vector2(40, 0)), Is.EqualTo(0.5f).Within(1e-5f));
            // a travel that points at the camera: pulling down the screen is the pull
            Assert.That(HandsOnScreen.AlongAxis(new Vector2(0, -HandsOnScreen.BlindTravel), Vector2.zero), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(HandsOnScreen.AlongAxis(new Vector2(0, -17), new Vector2(5, 3)), Is.EqualTo(0.1f).Within(1e-5f));
            Assert.That(HandsOnScreen.OpenGuard, Is.GreaterThanOrEqualTo(0.22f), "the key that opened the screen is still down");

            // the guide drawn for a travel reads the same way: a drag from its start to its end is the whole travel
            foreach (var axis in new[] { new Vector2(100, 0), new Vector2(40, 0), new Vector2(60, 80), new Vector2(5, 3), Vector2.zero })
            {
                var a = new Vector2(300, 200);
                HandsOnScreen.DragGuide(a, a + axis, out var from, out var to);
                Assert.That(from, Is.EqualTo(a));
                Assert.That((to - from).magnitude, Is.GreaterThanOrEqualTo(HandsOnScreen.BlindTravel * 0.5f - 1e-3f), "long enough to see");
                Assert.That(HandsOnScreen.AlongAxis(to - from, axis), Is.GreaterThan(0.49f), axis + ": dragging along the guide pulls the part");
            }
        }

        [Test]
        public void ANote_StaysLongerForASlip_AndForALongFactUnderIt()
        {
            Assert.That(HandsOnScreen.HoldFor(false, null), Is.EqualTo(HandsOnScreen.NoteSeconds));
            Assert.That(HandsOnScreen.HoldFor(true, ""), Is.EqualTo(HandsOnScreen.SlipSeconds));
            Assert.That(HandsOnScreen.HoldFor(false, new string('가', 30)), Is.EqualTo(HandsOnScreen.NoteSeconds), "a short sentence needs no more");
            Assert.That(HandsOnScreen.HoldFor(false, new string('가', 100)), Is.EqualTo(HandsOnScreen.NoteSeconds + 3.6f).Within(1e-4f), "time to read the standard under a spring-back");
            Assert.That(HandsOnScreen.HoldFor(true, new string('가', 1000)), Is.EqualTo(HandsOnScreen.SlipSeconds + 6f), "but never for ever");
        }

        [Test]
        public void TheWindow_FitsANarrowCanvas_AndTheKeysAreSpokenAndNamed()
        {
            Assert.That(HandsOnScreen.FitScale(1920, 1080), Is.EqualTo(1f).Within(1e-4f), "16:9 fits as it is");
            float k = HandsOnScreen.FitScale(1662, 1247); // a 4:3 display under the 0.5 width/height match
            Assert.That(k, Is.LessThan(1f));
            Assert.That(HandsOnScreen.Width * k, Is.LessThanOrEqualTo(1662 - 2 * HandsOnScreen.FitMargin + 0.01f), "the finish button stays on screen");
            Assert.That(HandsOnScreen.FitScale(0, 0), Is.EqualTo(1f));
            Assert.That(HandsOnScreen.FitScale(100, 100), Is.EqualTo(0.5f), "never smaller than half");

            Assert.That(HandsOnScreen.KeySpoken(BenchAction.KeySpace), Is.EqualTo("스페이스"));
            Assert.That(HandsOnScreen.KeySpoken(BenchAction.Axis), Is.EqualTo("A와 D"));
            Assert.That(HandsOnScreen.KeySpoken(BenchAction.KeyF), Is.EqualTo("F"));
            Assert.That(HandsOnScreen.SpokenActions(null), Is.Null);
            Assert.That(HandsOnScreen.SpokenActions(new List<BenchAction>
                { new("body", "몸통 잡기", BenchAction.KeyF), new("lever", "손잡이 쥐기", BenchAction.KeySpace, true) }),
                Is.EqualTo("F, 몸통 잡기. 스페이스, 손잡이 쥐기"));
            Assert.That(HandsOnScreen.KeysLine(false), Does.Contain("Esc 두 번"));
            Assert.That(HandsOnScreen.KeysLine(true), Does.Contain("Enter: 마치기"));
        }

        [Test]
        public void TheReadableLayout_FitsTheWindow_AtEveryTextSize()
        {
            // the picture keeps the benches' stage units (their pointer maths), the rail and footer fit round it
            Assert.That(new Vector2(HandsOnScreen.StageW, HandsOnScreen.StageH), Is.EqualTo(RadioBench.StageUnits));
            Assert.That(HandsOnScreen.StageW, Is.EqualTo(UtilityHandles.StageWidth));
            Assert.That(HandsOnScreen.RailX + HandsOnScreen.RailW, Is.LessThanOrEqualTo(HandsOnScreen.StageX - 12));
            Assert.That(HandsOnScreen.StageX + HandsOnScreen.StageW, Is.LessThanOrEqualTo(HandsOnScreen.Width - 24));
            Assert.That(HandsOnScreen.FooterY + HandsOnScreen.FooterButtonH, Is.LessThanOrEqualTo(HandsOnScreen.Height - 24), "the footer buttons stay inside the window");
            // the header (kicker 20 over title 36) ends above the picture at 글자 크기 아주 크게
            float head = 24 + Readability.BoxHeight(AiOn.Settings.SettingsMath.Scaled(Readability.Small, Readability.MaxTextScale), 1) + 2
                + Readability.BoxHeight(AiOn.Settings.SettingsMath.Scaled(36, Readability.MaxTextScale), 1);
            Assert.That(head, Is.LessThan(HandsOnScreen.StageY), "the header never runs into the picture");
            // the "지금" lines hold 30-42 Hangul of the 24 px note text
            float text = HandsOnScreen.NowWidth - HandsOnScreen.NowLeft - HandsOnScreen.NowPad;
            Assert.That(text, Is.InRange(Readability.LineWidth(24, Readability.LineCharsMin), Readability.LineWidth(24, Readability.LineCharsMax)));
        }

        [Test]
        public void TheRail_ScrollsToTheCurrentStep_NeverPastItsEnds()
        {
            Assert.That(HandsOnScreen.RailScroll(500, 64, 400, 500), Is.EqualTo(0f), "a list that fits never scrolls");
            Assert.That(HandsOnScreen.RailScroll(0, 64, 800, 500), Is.EqualTo(0f), "the first step: the top");
            Assert.That(HandsOnScreen.RailScroll(736, 64, 800, 500), Is.EqualTo(300f), "the last step: the bottom");
            Assert.That(HandsOnScreen.RailScroll(400, 60, 800, 500), Is.EqualTo(180f).Within(1e-3f), "a middle step: centred");
        }

        [Test]
        public void TheActionButtons_WrapIntoRowsNoWiderThanThePicture()
        {
            Assert.That(HandsOnScreen.ActionRows(null, 1000, 12), Is.Empty);
            Assert.That(HandsOnScreen.ActionRows(new List<float> { 200, 200, 200 }, 1000, 12), Is.EqualTo(new[] { 3 }));
            Assert.That(HandsOnScreen.ActionRows(new List<float> { 400, 400, 400 }, 1000, 12), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(HandsOnScreen.ActionRows(new List<float> { 1200, 100 }, 1000, 12), Is.EqualTo(new[] { 1, 1 }), "a button wider than the row still gets one");
        }

        [Test]
        public void TheNamePlates_GrowWithTheText_AndKeepAPlateApart()
        {
            float small = HandsOnOverlay.PlateHeight(HudTheme.Label);
            float large = HandsOnOverlay.PlateHeight(AiOn.Settings.SettingsMath.Scaled(HudTheme.Label, Readability.MaxTextScale));
            Assert.That(small, Is.GreaterThanOrEqualTo(Readability.BoxHeight(HudTheme.Label, 1)));
            Assert.That(large, Is.GreaterThan(small));
            Assert.That(HandsOnOverlay.SpacingFor(small), Is.GreaterThan(small).And.GreaterThanOrEqualTo(HandsOnOverlay.Spacing));
            Assert.That(HandsOnOverlay.SpacingFor(large), Is.GreaterThan(large), "at 아주 크게 plates still never touch");
        }

        [Test]
        public void TheCallouts_OnOneSideKeepApart()
        {
            var ys = new List<float> { 100, 90, 80 };
            HandsOnOverlay.Spread(ys, 36);
            Assert.That(ys, Is.EqualTo(new[] { 100f, 64f, 28f }));
            var apart = new List<float> { 300, 200, 100 };
            HandsOnOverlay.Spread(apart, 36);
            Assert.That(apart, Is.EqualTo(new[] { 300f, 200f, 100f }), "already apart: left where they want to be");
            var one = new List<float> { 5 };
            HandsOnOverlay.Spread(one, 36);
            Assert.That(one, Is.EqualTo(new[] { 5f }));
        }

        // ------------------------------------------------------------------ the studio

        [Test]
        public void TheFloorGrid_HasMinorAndMajorLines_AndFadesOutWithNoEdge()
        {
            float pixel = HandsOnStudio.FloorSize / 1024f;
            float major = HandsOnStudio.GridMinor * HandsOnStudio.GridMajor;
            float onMajor = HandsOnStudio.GridLevel(major, 0.03f, pixel);
            float onMinor = HandsOnStudio.GridLevel(HandsOnStudio.GridMinor, 0.03f, pixel);
            float between = HandsOnStudio.GridLevel(HandsOnStudio.GridMinor * 0.5f, HandsOnStudio.GridMinor * 0.5f, pixel);
            Assert.That(onMajor, Is.GreaterThan(onMinor));
            Assert.That(onMinor, Is.GreaterThan(0f));
            Assert.That(between, Is.EqualTo(0f));
            Assert.That(HandsOnStudio.GridLevel(3f, 0f, pixel), Is.EqualTo(0f), "faded out before the floor ends");
            Assert.That(HandsOnStudio.GridLevel(0f, 0f, pixel), Is.GreaterThan(HandsOnStudio.GridLevel(2f, 0f, pixel)), "brightest under the object");
        }

        [Test]
        public void TheHoverLight_IsWorkedBackFromItsDistance()
        {
            Assert.That(HandsOnStudio.GlowIntensity(1f, 0.1f), Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(HandsOnStudio.GlowIntensity(1f, 0.2f), Is.EqualTo(0.04f).Within(1e-6f), "twice as far: four times the lamp");
            Assert.That(HandsOnStudio.GlowIntensity(-1f, 0.2f), Is.EqualTo(0f));
            Assert.That(HandsOnStudio.GlowIntensity(HandsOnStudio.GlowLux, 0.065f), Is.LessThan(0.01f), "a lamp this near is a small one");
        }

        [Test]
        public void APart_IsPickedByARayAgainstItsBox()
        {
            var go = new GameObject("HandsOnViewTests_Anchor");
            try
            {
                var t = go.transform;
                var box = new Bounds(Vector3.zero, Vector3.one * 0.2f);
                var ray = new Ray(new Vector3(0, 0, -1), Vector3.forward);
                Assert.That(HandsOnStudio.RayBox(ray, t, box, 0f, out var d), Is.True);
                Assert.That(d, Is.EqualTo(0.9f).Within(1e-4f));
                Assert.That(HandsOnStudio.RayBox(new Ray(new Vector3(0.15f, 0, -1), Vector3.forward), t, box, 0f, out _), Is.False, "beside it");
                Assert.That(HandsOnStudio.RayBox(new Ray(new Vector3(0.15f, 0, -1), Vector3.forward), t, box, 0.06f, out _), Is.True, "the pad makes a small part easy to catch");
                Assert.That(HandsOnStudio.RayBox(new Ray(new Vector3(0, 0, -1), Vector3.back), t, box, 0f, out _), Is.False, "behind the ray");
                // the box moves with its anchor, and the distance stays in metres when the anchor is scaled
                t.position = new Vector3(2, 0, 0);
                Assert.That(HandsOnStudio.RayBox(ray, t, box, 0f, out _), Is.False);
                t.localScale = Vector3.one * 2f;
                Assert.That(HandsOnStudio.RayBox(new Ray(new Vector3(2, 0, -1), Vector3.forward), t, box, 0f, out d), Is.True);
                Assert.That(d, Is.EqualTo(0.8f).Within(1e-4f));
                Assert.That(HandsOnStudio.RayBox(ray, null, box, 0f, out _), Is.False);

                var part = new HandsOnPart { Id = "p", Anchor = t, Box = box };
                Assert.That(part.Alive, Is.True);
                part.Enabled = false;
                Assert.That(part.Alive, Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------ catalog, options, icons

        [Test]
        public void TheCatalog_ListsBenchesInOrder_AndABenchReplacesItsOwnEntry()
        {
            const string a = "test_handson_a", b = "test_handson_b";
            try
            {
                HandsOnCatalog.Register(b, "나중", "두 번째", () => null, 9002);
                HandsOnCatalog.Register(a, "먼저", "첫 번째", () => null, 9001);
                Assert.That(HandsOnCatalog.Has(a) && HandsOnCatalog.Has(b), Is.True);
                var ids = HandsOnCatalog.All.Select(e => e.Id).Where(id => id == a || id == b).ToList();
                Assert.That(ids, Is.EqualTo(new[] { a, b }), "by order, low first");
                HandsOnCatalog.Register(a, "다시", "바꿈", () => null, 9003);
                Assert.That(HandsOnCatalog.All.Count(e => e.Id == a), Is.EqualTo(1));
                Assert.That(HandsOnCatalog.Find(a).Title, Is.EqualTo("다시"));
                Assert.That(HandsOnCatalog.All.Select(e => e.Id).Where(id => id == a || id == b), Is.EqualTo(new[] { b, a }));
                HandsOnCatalog.Register(null, "x", "x", () => null);
                HandsOnCatalog.Register("test_handson_c", "x", "x", null);
                Assert.That(HandsOnCatalog.Has("test_handson_c"), Is.False, "no factory: not a bench");
                Assert.That(HandsOnCatalog.Find("no such bench"), Is.Null);
            }
            finally
            {
                HandsOnCatalog.Remove(a);
                HandsOnCatalog.Remove(b);
            }
            Assert.That(HandsOnCatalog.Has(a), Is.False);
            Assert.That(HandsOnCatalog.Remove(a), Is.False);
            Assert.That(ExtinguisherBench.Title.Length, Is.GreaterThan(0));
            Assert.That(ExtinguisherBench.Blurb, Does.Not.Contain("\n"));
        }

        [Test]
        public void TheOptions_CarryTheModeAndThePlayersSettings()
        {
            var o = BenchOptions.From(new JObject { ["mode"] = "recall", ["profile"] = "wheelchair", ["reduceMotion"] = true, ["low"] = true, ["n"] = 3 }, null);
            Assert.That(o.Mode, Is.EqualTo(BenchLogic.Recall));
            Assert.That(o.Toggle, Is.True, "nothing held, nothing dragged");
            Assert.That(o.ReduceMotion, Is.True);
            Assert.That(o.Flag("low"), Is.True);
            Assert.That(o.Flag("n"), Is.False);
            Assert.That(o.Flag("missing"), Is.False);
            foreach (var p in new[] { "mobility", "wheelchair", "guardian" }) Assert.That(BenchOptions.From(new JObject { ["profile"] = p }, null).Toggle, Is.True, p);
            foreach (var p in new[] { "", "none", "lowvision", "deaf" }) Assert.That(BenchOptions.From(new JObject { ["profile"] = p }, null).Toggle, Is.False, p);
            Assert.That(BenchOptions.From(new JObject { ["profile"] = "lowvision" }, null).LowVision, Is.True);
            Assert.That(BenchOptions.From(new JObject { ["profile"] = "deaf" }, null).Deaf, Is.True);
            var plain = BenchOptions.From(null, null);
            Assert.That(plain.Mode, Is.EqualTo(BenchLogic.Learn));
            Assert.That(plain.Profile, Is.EqualTo(""));
            Assert.That(plain.ReduceMotion, Is.False);
            Assert.That(BenchOptions.From(new JObject { ["mode"] = 7 }, null).Mode, Is.EqualTo(BenchLogic.Learn));
        }

        [Test]
        public void EveryExtinguisherStep_HasARailIcon_AndAnUnknownKeyFallsBackToItsNumber()
        {
            foreach (var step in new L().Steps)
            {
                var shape = HandsOnIcons.Shape(step.Icon);
                Assert.That(shape, Is.Not.Null, step.Icon);
                int ink = 0, paper = 0;
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                        if (shape((x + 0.5f) / 32f, (y + 0.5f) / 32f) <= 0f) ink++; else paper++;
                Assert.That(ink, Is.GreaterThan(20), step.Icon + ": something is drawn");
                Assert.That(paper, Is.GreaterThan(ink), step.Icon + ": a line drawing, not a blot");
            }
            foreach (var key in HandsOnIcons.Keys) Assert.That(HandsOnIcons.Shape(key), Is.Not.Null, key);
            Assert.That(HandsOnIcons.Shape("no such icon"), Is.Null);
            Assert.That(HandsOnIcons.For(null), Is.Null);
        }

        // ------------------------------------------------------------------ the extinguisher on the plate

        [Test]
        public void TheTank_StandsOnThePlatesCentre_AndTheNozzleSitsOutsideIt()
        {
            Assert.That(M.BaseY + M.Offset.y, Is.EqualTo(M.PlateTop).Within(1e-6f), "its bottom on the plate");
            Assert.That(M.TankAxisZ + M.Offset.z, Is.EqualTo(0f).Within(1e-6f), "its axis on the plate's centre");
            Assert.That(M.ClipOutlet.x - M.TankRadius, Is.GreaterThan(0.0138f), "the horn clears the tank's wall");
            M.NozzlePose(0f, 0f, 0f, out var pos, out var rot);
            Assert.That(Vector3.Distance(pos, M.ClipOutlet), Is.LessThan(1e-5f));
            Assert.That(Vector3.Dot(rot * Vector3.forward, Vector3.down), Is.GreaterThan(0.999f), "in its clip it points down the tank");
            M.NozzlePose(1f, 0f, 0f, out var lifted, out _);
            Assert.That(Vector3.Distance(lifted, M.ClipOutlet + M.LiftDir * M.LiftTravel), Is.LessThan(1e-5f));
            Assert.That(lifted.y, Is.GreaterThan(pos.y), "a drag draws it up out of the clip");
        }

        [Test]
        public void TheNozzleInTheHand_PointsAtWhereThePowderLands_AcrossTheThreeBoards()
        {
            foreach (float aim in new[] { -0.9f, -0.6f, -0.4f, -0.3f, 0f, 0.3f, 0.4f, 0.6f, 0.9f })
            {
                Assert.That(M.BoardAt(M.LandTable(aim).x), Is.EqualTo(L.Zone(aim)), "aim " + aim + ": the board that whitens is the one the rules count");
                M.NozzlePose(1f, 1f, aim, out var pos, out var rot);
                Assert.That(Vector3.Distance(pos, M.HeldOutletTable - M.Offset), Is.LessThan(1e-5f));
                var toLand = (M.LandTable(aim) - M.Offset - pos).normalized;
                Assert.That(Vector3.Dot(rot * Vector3.forward, toLand), Is.GreaterThan(0.999f));
            }
            // left and right are the holder's (at +z, facing the boards at -z): their left, and the picture's, is +x
            Assert.That(M.LandTable(-1f).x, Is.GreaterThan(M.LandTable(1f).x));
            Assert.That(M.BoardX(0), Is.GreaterThan(M.BoardX(2)), "board 0 is the left one, as the rules count them");
            Assert.That(M.BoardAt(M.TargetAt.x + M.BoardX(0)), Is.EqualTo(0));
            Assert.That(M.BoardAt(M.TargetAt.x + M.BoardX(1)), Is.EqualTo(1));
            Assert.That(M.BoardAt(M.TargetAt.x + M.BoardX(2)), Is.EqualTo(2));
            foreach (float aim in new[] { -1f, -0.5f, 0f, 0.25f, 1f })
                Assert.That(M.AimOf(M.LandTable(aim).x), Is.EqualTo(aim).Within(1e-5f), "the pointer's place on the boards is the aim that lands there");
            Assert.That(M.AimOf(M.TargetAt.x + 5f), Is.EqualTo(-1f));
            Assert.That(M.GripY + M.GripHeight / 2f, Is.LessThan(0.46f), "the grip band lies on the straight part of the tank, under its shoulder");
            Assert.That(M.LandTable(5f), Is.EqualTo(M.LandTable(1f)), "never beside the target");
            Assert.That(M.BoardAt(M.TargetAt.x - M.TargetHalf - 0.01f), Is.EqualTo(-1));
            Assert.That(M.BoardAt(M.TargetAt.x + M.TargetHalf + 0.01f), Is.EqualTo(-1));
            Assert.That(M.LandTable(0f).z, Is.LessThan(M.HeldOutletTable.z), "the powder goes away from the holder");
            float reach = Vector3.Distance(M.HeldOutletTable, M.LandTable(0f));
            Assert.That(BenchPowder.Lifetime(reach) * BenchPowder.Speed, Is.EqualTo(reach).Within(1e-3f), "the jet ends on the boards");
            Assert.That(BenchPowder.Lifetime(0f), Is.EqualTo(0.08f));
            Assert.That(BenchPowder.Lifetime(100f), Is.EqualTo(0.6f));
            // half way out of the clip the nozzle swings round the tank, not through it
            M.NozzlePose(1f, 0.5f, 0f, out var mid, out _);
            Assert.That(new Vector2(mid.x, mid.z - M.TankAxisZ).magnitude, Is.GreaterThan(M.TankRadius + 0.014f));
        }

        [Test]
        public void TheDateSticker_LiesOnTheTanksBack()
        {
            float r = M.TankRadius + 0.0012f;
            var mesh = M.StickerMesh(r, 0.3f, 0.36f, 22f, 8);
            try
            {
                var v = mesh.vertices;
                var n = mesh.normals;
                Assert.That(v.Length, Is.EqualTo(18));
                Assert.That(mesh.triangles.Length, Is.EqualTo(48));
                for (int i = 0; i < v.Length; i++)
                {
                    var flat = new Vector3(v[i].x, 0f, v[i].z - M.TankAxisZ);
                    Assert.That(flat.magnitude, Is.EqualTo(r).Within(1e-5f), "on the wall");
                    Assert.That(Vector3.Dot(n[i], flat.normalized), Is.GreaterThan(0.999f), "facing outward");
                    Assert.That(v[i].z, Is.LessThan(M.TankAxisZ), "on the back");
                    Assert.That(v[i].y, Is.InRange(0.3f, 0.36f));
                }
                // wound so that it is seen from outside
                var t = mesh.triangles;
                var face = Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).normalized;
                Assert.That(Vector3.Dot(face, n[t[0]]), Is.GreaterThan(0.9f));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void TheBenchsHandFeel_IsStifferThanTheBareGeometry()
        {
            Assert.That(ExtinguisherBench.PinDragScale, Is.InRange(0.3f, 0.8f), "the pin wants a real, continued drag");
            // the key pull is one steady motion: under a second, and it lets go of a bound pin after it has said why
            double travel = 0, t = 0;
            while (travel < 1 && t < 5) { travel += ExtinguisherBench.AutoPullRate / 60.0 * L.PinGain(travel); t += 1 / 60.0; }
            Assert.That(t, Is.InRange(0.3, 1.0));
            Assert.That(ExtinguisherBench.AutoPullRate * ExtinguisherBench.AutoPullGiveUp, Is.GreaterThan(L.StrainToSay));
            Assert.That(ExtinguisherBench.Dwell, Is.InRange(0.15f, 0.6f));
        }
    }
}

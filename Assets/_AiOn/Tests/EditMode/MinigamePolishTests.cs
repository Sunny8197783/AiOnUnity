using System.IO;
using System.Linq;
using AiOn.Game;
using AiOn.UI;
using AiOn.UI.Studio;
using AiOn.UI.Studio.Polish;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    /// <summary>
    /// The minigame polish (workstream minigames-a, UI/Studio/Polish): the gauge needle's spring, the code-made meshes
    /// (tube, lathe, needle) facing out, the gauge's bezel and glass fitting together, the sounds' levels and loops, the
    /// printed pictograms' shapes, the CPR count voice's schedule and the AED light, the camera's easing, the door
    /// framings, the reveal, and the Blender props shipped within budget.
    /// </summary>
    public class MinigamePolishTests
    {
        // ------------------------------------------------------------------ the needle

        [Test]
        public void ATappedNeedleOvershootsAndSettlesBackOnTheSameReading()
        {
            var n = new NeedleSpring(0.32f);
            n.Tap(0.55f);
            float far = 0;
            bool crossed = false;
            for (int i = 0; i < 60 * 3; i++)
            {
                n.Advance(1f / 60f);
                far = Mathf.Max(far, Mathf.Abs(n.Value - 0.32f));
                if (n.Value < 0.32f - 0.002f) crossed = true; // it swings back past the reading (under-damped)
            }
            Assert.Greater(far, 0.01f, "a knock visibly moves the needle");
            Assert.Less(far, 0.2f, "but not across the dial");
            Assert.IsTrue(crossed, "it overshoots on the way back");
            Assert.IsTrue(n.Settled, "and rests within three seconds");
            Assert.AreEqual(0.32f, n.Value, 0.001f, "on the same reading: the knock never changes what the gauge says");
            Assert.AreEqual(0.32f, n.Target, 0f);
        }

        [Test]
        public void TheNeedleSpringSurvivesAHitch()
        {
            var n = new NeedleSpring(0.5f);
            n.Tap(1f);
            n.Advance(5f); // a long frame: clamped, sub-stepped
            Assert.IsFalse(float.IsNaN(n.Value));
            Assert.Less(Mathf.Abs(n.Value - 0.5f), 0.3f);
            n.Rest();
            Assert.IsTrue(n.Settled);
        }

        [Test]
        public void TheGaugeAngleMatchesTheFlatDial()
        {
            Assert.AreEqual(-120f, GaugeStudio.Angle(0f), 1e-4f);
            Assert.AreEqual(0f, GaugeStudio.Angle(0.5f), 1e-4f);
            Assert.AreEqual(120f, GaugeStudio.Angle(1f), 1e-4f);
        }

        // ------------------------------------------------------------------ meshes face out

        static void AssertFacesOut(Mesh m, string what)
        {
            var v = m.vertices; var nrm = m.normals; var t = m.triangles;
            Assert.Greater(t.Length, 0, what + " has triangles");
            int bad = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                var face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (face.sqrMagnitude < 1e-20f) continue;
                var avg = nrm[t[i]] + nrm[t[i + 1]] + nrm[t[i + 2]];
                if (Vector3.Dot(face, avg) <= 0) bad++;
            }
            Assert.AreEqual(0, bad, what + ": every triangle winds toward its normals (Unity's front face)");
        }

        [Test]
        public void TheLeadTubeFacesOutAndFollowsItsPath()
        {
            var pts = new[] { new Vector3(0, 0, 0), new Vector3(0.1f, 0.02f, 0), new Vector3(0.2f, 0.02f, 0.1f), new Vector3(0.25f, 0.1f, 0.15f) };
            var path = MeshKit.Spline(pts, 8);
            Assert.AreEqual(pts[0], path[0]);
            Assert.AreEqual(pts[3], path[path.Count - 1]);
            var m = MeshKit.Tube(path, 0.004f, 10);
            AssertFacesOut(m, "tube");
            foreach (var p in m.vertices)
            {
                float d = path.Min(q => Vector3.Distance(p, q));
                Assert.LessOrEqual(d, 0.0041f + 0.01f, "every vertex near the path");
            }
            Object.DestroyImmediate(m);
        }

        [Test]
        public void LatheSolidsFaceOut()
        {
            var cyl = MeshKit.Lathe(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, 1) }, 24);
            AssertFacesOut(cyl, "closed cylinder");
            var bezel = MeshKit.Lathe(GaugeStudio.BezelProfile(0.0212f), 48);
            AssertFacesOut(bezel, "bezel");
            var glass = MeshKit.Lathe(GaugeStudio.GlassProfile(0.0212f), 48);
            AssertFacesOut(glass, "glass");
            foreach (var n in glass.normals) Assert.Greater(n.y, 0f, "the glass's dome faces up (toward the camera once turned)");
            Object.DestroyImmediate(cyl); Object.DestroyImmediate(bezel); Object.DestroyImmediate(glass);
        }

        [Test]
        public void TheGlassTucksUnderTheBezelLip()
        {
            const float r = 0.0212f;
            var bezel = GaugeStudio.BezelProfile(r);
            var glass = GaugeStudio.GlassProfile(r);
            float inner = bezel.Min(p => p.x), outer = bezel.Max(p => p.x);
            float rim = glass[0].x;
            Assert.Greater(rim, inner, "the glass's edge reaches under the bezel's inner lip");
            Assert.Less(rim, outer, "but stays inside the bezel");
            Assert.AreEqual(0f, glass[glass.Length - 1].x, 1e-6f, "the dome closes at the centre");
            Assert.Greater(glass[glass.Length - 1].y, glass[0].y, "and rises toward it");
        }

        [Test]
        public void TheNeedleFacesTheCameraAndStaysOnTheDial()
        {
            const float r = 0.0212f;
            var m = GaugeStudio.NeedleMesh(r);
            AssertFacesOut(m, "needle");
            var b = m.bounds;
            Assert.Less(b.max.y, r, "the tip stays inside the face");
            Assert.Greater(b.max.y, r * 0.8f, "and reaches the bands");
            Assert.Less(b.min.y, 0f, "the counterweight is behind the pivot");
            Object.DestroyImmediate(m);
        }

        // ------------------------------------------------------------------ sounds

        [Test]
        public void TheSoundsAreAudibleAndNeverClip()
        {
            var all = new (string name, float[] s)[]
            {
                ("press", PolishAudio.PressSamples()), ("count", PolishAudio.CountSamples(false)), ("count1", PolishAudio.CountSamples(true)),
                ("prompt", PolishAudio.AedSamples("prompt")), ("power", PolishAudio.AedSamples("power")), ("analyze", PolishAudio.AedSamples("analyze")),
                ("charge", PolishAudio.AedSamples("charge")), ("ready", PolishAudio.AedSamples("ready")), ("shock", PolishAudio.AedSamples("shock")),
                ("glass", PolishAudio.GlassTapSamples()), ("kick", PolishAudio.KickSamples(false)), ("break", PolishAudio.KickSamples(true)),
                ("resolve", PolishAudio.ResolveSamples()),
            };
            foreach (var (name, s) in all)
            {
                Assert.Greater(s.Length, PolishAudio.Rate / 20, name + " lasts");
                float peak = s.Max(x => Mathf.Abs(x));
                Assert.LessOrEqual(peak, 0.95f, name + " never clips");
                Assert.Greater(peak, 0.05f, name + " is heard");
                Assert.IsFalse(s.Any(float.IsNaN), name + " is a number");
            }
        }

        [Test]
        public void TheCountVoiceFitsInsideABeat()
        {
            // a syllable must end before the next beat at 110 BPM, or two would smear together
            Assert.Less(PolishAudio.CountSamples(true).Length / (float)PolishAudio.Rate, (float)CprLogic.Interval);
            Assert.Less(PolishAudio.CountSamples(false).Length / (float)PolishAudio.Rate, (float)CprLogic.Interval);
            Assert.Less(PolishAudio.PressSamples().Length / (float)PolishAudio.Rate, (float)CprLogic.Interval);
        }

        [Test]
        public void TheLoopingAedSoundsJoinWithoutAClick()
        {
            foreach (var kind in new[] { "analyze", "ready" })
            {
                var s = PolishAudio.AedSamples(kind);
                Assert.Less(Mathf.Abs(s[0]), 0.02f, kind + " starts at rest");
                Assert.Less(Mathf.Abs(s[s.Length - 1] - s[0]), 0.05f, kind + " ends where it starts");
            }
        }

        [Test]
        public void TheCoachCountsInThenMarksOnlyEveryTenth()
        {
            Assert.IsFalse(CprScreen.Voiced(-5, true), "not the early count-in");
            for (int k = -4; k < 0; k++) Assert.IsTrue(CprScreen.Voiced(k, true), "the last four of the count-in");
            Assert.IsTrue(CprScreen.Voiced(0, true), "the first press");
            for (int k = 1; k < 10; k++) Assert.IsFalse(CprScreen.Voiced(k, true), "no voice on every beat (the click keeps the pace)");
            Assert.IsFalse(CprScreen.Voiced(31, true));
            Assert.IsTrue(CprScreen.Voiced(10, true));
            Assert.IsTrue(CprScreen.Voiced(40, true));
            Assert.IsTrue(CprScreen.Voiced(120, true));
            Assert.IsFalse(CprScreen.Voiced(10, false), "never while someone else presses");
            int voiced = 0;
            for (int k = 0; k < 30; k++) if (CprScreen.Voiced(k, true)) voiced++;
            Assert.AreEqual(3, voiced, "three accents in a cycle of thirty (1, 11, 21)");
        }

        // ------------------------------------------------------------------ the AED light, the timing strip

        [Test]
        public void TheAedLightFollowsItsSteps()
        {
            Assert.AreEqual(Color.black, CprStudio.LedAt(CprPhase.AedPower, false, 0.5f), "off until the power is on");
            float shockMax = 0, shockMin = 99;
            for (float t = 0; t < 1f; t += 0.02f)
            {
                var c = CprStudio.LedAt(CprPhase.AedShock, false, t).maxColorComponent;
                shockMax = Mathf.Max(shockMax, c); shockMin = Mathf.Min(shockMin, c);
            }
            Assert.Greater(shockMax, shockMin * 4f, "it flashes while charged");
            var analyze = CprStudio.LedAt(CprPhase.AedAnalyze, false, 0.1f);
            Assert.Greater(analyze.r, analyze.b, "amber while it analyses");
            Assert.Greater(CprStudio.LedAt(CprPhase.Compress, true, 0.05f).g, 0.5f, "and blinks green between shocks");
        }

        [Test]
        public void TheTimingStripPutsEarlyLeftAndLateRight()
        {
            Assert.AreEqual(0f, TimingStrip.X(0, 320), 1e-4f);
            Assert.Less(TimingStrip.X(-0.05, 320), 0f);
            Assert.Greater(TimingStrip.X(0.05, 320), 0f);
            Assert.AreEqual(-TimingStrip.X(0.08, 320), TimingStrip.X(-0.08, 320), 1e-4f);
            Assert.LessOrEqual(Mathf.Abs(TimingStrip.X(5, 320)), 160f, "a wild press stays on the strip");
            Assert.Greater(TimingStrip.X(CprLogic.GoodWindow, 320), TimingStrip.X(CprLogic.PerfectWindow, 320));
        }

        // ------------------------------------------------------------------ camera, reveal, framings

        [Test]
        public void TheCameraEasesWithoutAJerk()
        {
            Assert.AreEqual(0f, StudioCam.Ease(0f), 1e-6f);
            Assert.AreEqual(1f, StudioCam.Ease(1f), 1e-6f);
            Assert.AreEqual(0.5f, StudioCam.Ease(0.5f), 1e-6f);
            float prev = 0;
            for (float x = 0.01f; x <= 1f; x += 0.01f) { float e = StudioCam.Ease(x); Assert.GreaterOrEqual(e, prev); prev = e; }
            Assert.Less(StudioCam.Ease(0.02f), 0.001f, "it starts gently");
            for (float t = 0; t < 30; t += 0.37f) Assert.LessOrEqual(Mathf.Abs(StudioCam.Wander(t, 1.3f)), 1f);
        }

        [Test]
        public void ThePictureFadesUpAfterTheWindow()
        {
            Assert.AreEqual(0f, StudioReveal.Level(0f, 0.12f, 0.55f));
            Assert.AreEqual(1f, StudioReveal.Level(1f, 0.12f, 0.55f));
            Assert.Less(StudioReveal.Level(0.2f, 0.12f, 0.55f), StudioReveal.Level(0.4f, 0.12f, 0.55f));
        }

        [Test]
        public void TheDoorCameraGoesToWhatIsChecked()
        {
            var door = LookStudio.Framing(null);
            var handle = LookStudio.Framing("handle");
            var gap = LookStudio.Framing("gap");
            Assert.AreEqual(door, LookStudio.Framing("broadcast"), "the checks away from the door stand back");
            Assert.Less(handle.eye.z, door.eye.z, "the handle: closer to the door");
            Assert.Less(Mathf.Abs(handle.at.y - 1.0f), 0.05f, "looking at the lever's height");
            Assert.Less(gap.eye.y, 0.6f, "the gap: crouched low");
            Assert.Less(gap.at.y, 0.1f, "looking at the slit");
        }

        // ------------------------------------------------------------------ pictograms

        [Test]
        public void ThePictogramShapesAreWhereTheyShouldBe()
        {
            Assert.Less(Pictograms.HeartDist(0.5f, 0.45f), 0f, "the heart's middle is inside");
            Assert.Greater(Pictograms.HeartDist(0.03f, 0.03f), 0f, "its corner is outside");
            Assert.Less(Pictograms.BoltDist(0.5f, 0.5f), 0f, "the bolt's waist is inside");
            Assert.Greater(Pictograms.BoltDist(0.1f, 0.9f), 0f);
            Assert.Less(Pictograms.PowerDist(0.5f, 0.17f), 0f, "the power ring's bottom is drawn");
            Assert.Greater(Pictograms.PowerDist(0.65f, 0.47f), 0f, "inside the ring beside the bar is open");
            Assert.Less(Pictograms.PowerDist(0.5f, 0.75f), 0f, "the bar runs up through the gap");
            Assert.Less(Pictograms.Box(0, 0, 1, 1), 0f);
            Assert.AreEqual(1f, Pictograms.Box(2, 0, 1, 1), 1e-5f);
        }

        [Test]
        public void ThePadPrintHasInkAndClearPaper()
        {
            var t = Pictograms.PadPrint(true);
            var px = t.GetPixels();
            Assert.IsTrue(px.Any(c => c.a > 0.9f && c.r > 0.6f && c.g < 0.3f), "the pad's place in red");
            Assert.IsTrue(px.Any(c => c.a < 0.05f), "and the foam showing round the drawing");
        }

        // ------------------------------------------------------------------ components really added (editor fake-null)

        [Test]
        public void TheRevealAddsARealComponentOnceAndStartsDark()
        {
            var go = new GameObject("RevealTest", typeof(RectTransform));
            try
            {
                var img = go.AddComponent<UnityEngine.UI.RawImage>();
                var r = StudioReveal.On(img, false, 0.5f, 0.1f);
                Assert.IsTrue(r != null, "a live component comes back (Unity's null test)");
                Assert.IsTrue(go.GetComponent<StudioReveal>() != null, "the component is on the picture: Update will lift it");
                var again = StudioReveal.On(img, true);
                Assert.AreSame(r, again, "opening again reuses it");
                Assert.AreEqual(1, go.GetComponents<StudioReveal>().Length);
                Assert.Less(img.color.r, 0.05f, "it starts from the dark");
                Assert.AreEqual(1f, StudioReveal.Level(10f, 0.1f, 0.5f), 1e-5f, "and reaches full white once settled");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheStudioCameraIsReallyAddedAndEases()
        {
            var go = new GameObject("CamTest");
            try
            {
                var s = go.AddComponent<MiniStudio>();
                var c = StudioCam.On(s, false);
                Assert.IsTrue(c != null && go.GetComponent<StudioCam>() != null, "a live StudioCam (its LateUpdate runs the moves)");
                Assert.AreSame(c, StudioCam.On(s, false), "no second camera rig");
                Assert.AreEqual(1, go.GetComponents<StudioCam>().Length);
                Assert.IsFalse(c.Moving);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------ the AED's lid print, the CPR overlay

        [Test]
        public void TheInsideOfTheOpenLidFacesTheCameraUprightAndUnmirrored()
        {
            // the pressing camera relative to the AED (CprStudio: the box at the notch - 0.6 toward his head and 0.34 toward
            // the rescuer, turned 18 degrees; the eye at the chest + EyeOffset). The lid's free edge lies toward +z.
            var eye = CprStudio.EyeOffset + new Vector3(0.6f, 0f, 0.34f);
            var toCam = (Quaternion.Euler(0, -18f, 0) * eye).normalized;
            var open = CprStudio.LidOpenTurn(0.08f);
            var print = open * CprStudio.InnerFacing(0.08f);
            var face = print * Vector3.back; // a quad's (and a world canvas's) readable side
            Assert.Greater(Vector3.Dot(face, toCam), 0.5f, "the print inside the open lid faces the camera");
            Assert.Greater((print * Vector3.up).y, 0.8f, "its top is up the open lid (not upside down)");
            var camRight = Vector3.Cross(Vector3.up, -toCam).normalized;
            Assert.Greater(Vector3.Dot(print * Vector3.right, camRight), 0.5f, "its right is the camera's right (not mirrored)");
            // the outer label (on the lid's top) is what turns away once open: why the print is inside
            var outer = open * Vector3.up;
            Assert.Less(Vector3.Dot(outer, toCam), Vector3.Dot(face, toCam));
        }

        [Test]
        public void TheLidGuideFillsBothPadPlaces()
        {
            var a = Pictograms.PadAt(0.4f, 0.44f, true, true);
            var b = Pictograms.PadAt(0.65f, 0.62f, true, true);
            Assert.Greater(a.a, 0.9f); Assert.Greater(a.r, a.g + 0.4f, "the right-chest pad's place is filled red");
            Assert.Greater(b.a, 0.9f); Assert.Greater(b.r, b.g + 0.4f, "and so is the left-side pad's");
            var only = Pictograms.PadAt(0.65f, 0.62f, true, false);
            Assert.Less(only.a, 0.5f, "a single pad's print keeps the other place an outline");
        }

        [Test]
        public void TheChestOverlayFadesInOnlyOnceTheCameraLands()
        {
            Assert.AreEqual(0f, CprScreen.OverlayLevel(0f));
            Assert.AreEqual(1f, CprScreen.OverlayLevel(1f));
            Assert.AreEqual(1f, CprScreen.OverlayLevel(3f), "clamped");
            float prev = -1;
            for (int i = 0; i <= 20; i++) { float v = CprScreen.OverlayLevel(i / 20f); Assert.GreaterOrEqual(v, prev); prev = v; }
            Assert.Less(CprScreen.OverlayLevel(0.1f), 0.1f, "eases in, no pop");
        }

        // ------------------------------------------------------------------ the props

        [Test]
        public void PartNamesLoseOnlyTheirDuplicateSuffix()
        {
            Assert.AreEqual("Body", PropKit.Bare("Body.001"));
            Assert.AreEqual("Strap1", PropKit.Bare("Strap1"));
            Assert.AreEqual("v.1a", PropKit.Bare("v.1a"));
            Assert.AreEqual("Lid", PropKit.Bare("Lid"));
        }

        [Test]
        public void TheBlenderPropsShipWithinBudget()
        {
            var dir = Path.Combine(Application.dataPath, "_AiOn", "Resources", "Minigames", "A");
            foreach (var f in new[] { "Aed.glb", "AedPad.glb", "DoorHardware.glb", "Backpack.glb" })
            {
                var p = Path.Combine(dir, f);
                Assert.IsTrue(File.Exists(p), f + " is shipped");
                long len = new FileInfo(p).Length;
                Assert.Greater(len, 1000, f + " has content");
                Assert.Less(len, 400 * 1024, f + " stays small (no textures inside: the studios dress the parts)");
            }
            Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "..", "Tools", "minigames-a", "build_models.py")), "the script that makes them");
        }
    }
}

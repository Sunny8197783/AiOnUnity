// Staging, the parts around the facade: the geometry the QA runner judges a shot with (StageCheck), the pure layout of
// the staged line (UnityStageFx statics), the hint handed to the readable UI (StagePresentLink -> AiOn.UI.StagePresentation),
// and the wiring rules that keep staging out of every FakeStoryHost log.
using System;
using System.IO;
using System.Reflection;
using AiOn.Player;
using AiOn.Story;
using AiOn.Story.Testing;
using AiOn.UI;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    public class StagingCheckTests
    {
        static readonly StageCheck.Box Wall = new StageCheck.Box(4, 6, 0, 2, -1, 1);

        // ------------------------------------------------------------------ StageCheck

        [Test]
        public void Box_OrdersItsCorners_AndKnowsWhenItIsEmpty()
        {
            var b = new StageCheck.Box(6, 4, 2, 0, 1, -1);
            Assert.That((b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1), Is.EqualTo((4.0, 6.0, 0.0, 2.0, -1.0, 1.0)));
            Assert.That(b.IsEmpty, Is.False);
            Assert.That(new StageCheck.Box(1, 1, 0, 2, 0, 2).IsEmpty, Is.True);
            Assert.That(default(StageCheck.Box).IsEmpty, Is.True);
        }

        [Test]
        public void Inside_IsThePointInTheBox_WithTheLensRoomAsAMargin()
        {
            Assert.That(StageCheck.Inside(new[] { 5.0, 1, 0 }, Wall), Is.True);
            Assert.That(StageCheck.Inside(new[] { 4.0, 0, -1 }, Wall), Is.True, "on the face");
            Assert.That(StageCheck.Inside(new[] { 3.95, 1, 0 }, Wall), Is.False);
            Assert.That(StageCheck.Inside(new[] { 3.95, 1, 0 }, Wall, StageCheck.LensRoom), Is.True, "closer than the lens needs");
            Assert.That(StageCheck.Inside(new[] { 5.0, 2.5, 0 }, Wall), Is.False, "above it");
            Assert.That(StageCheck.LensRoom, Is.GreaterThan(0.05).And.LessThan(0.3));
            Assert.That(StageCheck.SubjectRoom, Is.GreaterThan(StageCheck.LensRoom));
        }

        [Test]
        public void Enters_IsWhereTheLineOfSightMeetsTheBox()
        {
            var eye = new[] { 0.0, 1, 0 };
            Assert.That(StageCheck.Enters(eye, new[] { 10.0, 1, 0 }, Wall), Is.EqualTo(0.4).Within(1e-9), "at x = 4 of 10");
            Assert.That(StageCheck.Enters(new[] { 10.0, 1, 0 }, eye, Wall), Is.EqualTo(0.4).Within(1e-9), "from the other side: x = 6");
            Assert.That(StageCheck.Enters(eye, new[] { 10.0, 1, 3 }, Wall), Is.Null, "passes beside it");
            Assert.That(StageCheck.Enters(eye, new[] { 3.0, 1, 0 }, Wall), Is.Null, "stops short of it");
            Assert.That(StageCheck.Enters(eye, new[] { 0.0, 1, 9 }, Wall), Is.Null, "runs along it, outside");
            Assert.That(StageCheck.Enters(new[] { 5.0, 1, 0 }, new[] { 10.0, 1, 0 }, Wall), Is.Null, "an eye inside is Inside's finding");
            Assert.That(StageCheck.Enters(eye, new[] { 10.0, 5, 0 }, Wall), Is.Null, "over the top");
            Assert.That(StageCheck.Enters(eye, new[] { 10.0, 1, 0 }, new StageCheck.Box(4, 4, 0, 2, -1, 1)), Is.Null, "an empty box hides nothing");
            // a slanted line: through the box's side face
            Assert.That(StageCheck.Enters(new[] { 5.0, 1, -5 }, new[] { 5.0, 1, 5 }, Wall), Is.EqualTo(0.4).Within(1e-9));
        }

        [Test]
        public void Blocks_ForgivesWhatTheSubjectStandsOnOrAgainst()
        {
            Assert.That(StageCheck.Blocks(0.4, 10), Is.True, "a wall six metres before the subject");
            Assert.That(StageCheck.Blocks(0.97, 10), Is.False, "the shelf the subject stands at");
            Assert.That(StageCheck.Blocks(null, 10), Is.False);
            Assert.That(StageCheck.Blocks(0.5, 0.6), Is.False, "a close-up: everything near is the subject");
        }

        [Test]
        public void Verdict_IsTheWorstFinding()
        {
            Assert.That(StageCheck.Verdict(false, true, true, true, true, true), Is.EqualTo("SKIP"), "not resolved: nothing was looked at");
            Assert.That(StageCheck.Verdict(true, true, false, false, false, false), Is.EqualTo("FAIL"), "the eye in geometry");
            Assert.That(StageCheck.Verdict(true, false, true, false, false, false), Is.EqualTo("FAIL"), "the target hidden");
            Assert.That(StageCheck.Verdict(true, false, false, true, false, false), Is.EqualTo("WARN"));
            Assert.That(StageCheck.Verdict(true, false, false, false, true, false), Is.EqualTo("WARN"));
            Assert.That(StageCheck.Verdict(true, false, false, false, false, true), Is.EqualTo("WARN"));
            Assert.That(StageCheck.Verdict(true, false, false, false, false, false), Is.EqualTo("OK"));
        }

        [Test]
        public void OddLens_CatchesTypos()
        {
            Assert.That(StageCheck.OddLens(40, 3), Is.False);
            Assert.That(StageCheck.OddLens(28, 1.2), Is.False, "a face");
            Assert.That(StageCheck.OddLens(10, 3), Is.True);
            Assert.That(StageCheck.OddLens(80, 3), Is.True);
            Assert.That(StageCheck.OddLens(40, 0.5), Is.True, "the lens on the subject");
            Assert.That(StageCheck.OddLens(40, 61), Is.True, "x and z swapped, probably");
        }

        // ------------------------------------------------------------------ the staged line's layout

        [Test]
        public void TheLine_SitsLow_AndMovesUnderTheTopBarWhileATalkOrAStagedChoiceOwnsTheLowerHalf()
        {
            var (top, y) = UnityStageFx.LinePlace(false, false);
            Assert.That(top, Is.False);
            Assert.That(y, Is.GreaterThan(UnityStageFx.Bar), "clear of the bottom letterbox bar");
            (top, y) = UnityStageFx.LinePlace(true, false);
            Assert.That(top, Is.True);
            Assert.That(y, Is.GreaterThan(UnityStageFx.Bar), "clear of the top bar");
            Assert.That(UnityStageFx.LinePlace(false, true).top, Is.True);
            Assert.That(UnityStageFx.LinePlace(true, true).top, Is.True);
        }

        [Test]
        public void TheLine_IsNotDrawnOverAFullScreenCard_ButStaysBesideAStagedOne()
        {
            Assert.That(UnityStageFx.LineShown(2f, 0, false), Is.True);
            Assert.That(UnityStageFx.LineShown(0f, 0, false), Is.False, "its time is up");
            Assert.That(UnityStageFx.LineShown(2f, 1, false), Is.False, "a card or a screen covers the picture");
            Assert.That(UnityStageFx.LineShown(2f, 1, true), Is.True, "a staged card is a lower-third plate");
            Assert.That(UnityStageFx.LineShown(-1f, 1, true), Is.False);
        }

        [Test]
        public void TheLinePlate_GrowsWithItsText_AndWithASpeaker()
        {
            float bare = UnityStageFx.LineHeight(0, 30);
            float named = UnityStageFx.LineHeight(28, 30);
            Assert.That(bare, Is.EqualTo(UnityStageFx.LinePad * 1.6f + 30).Within(1e-3));
            Assert.That(named - bare, Is.EqualTo(32).Within(1e-3), "the speaker's line and its gap");
            Assert.That(UnityStageFx.LineHeight(0, 90) - bare, Is.EqualTo(60).Within(1e-3), "a larger text size pushes the plate, it does not clip");
            Assert.That(UnityStageFx.LineHeight(0, 0), Is.GreaterThan(UnityStageFx.LinePad), "never a collapsed plate");
            Assert.That(UnityStageFx.LineWidth, Is.LessThan(1920 - 2 * 200), "well inside a 16:9 frame");
        }

        [Test]
        public void TheLine_ReadsAtTheReadingSize_And_WrapsAtAbout30To42Hangul()
        {
            Assert.That(UnityStageFx.LineTextSize, Is.InRange(24, 26), "a talk line is primary reading text");
            Assert.That(UnityStageFx.LineSpeakerSize, Is.InRange(AiOn.UI.Readability.Floor, UnityStageFx.LineTextSize - 1), "the name under the words");
            Assert.That(UnityStageFx.LinePad, Is.InRange(AiOn.UI.Readability.PadMin, AiOn.UI.Readability.PadMax));
            float inner = UnityStageFx.LineWidth - 2 * UnityStageFx.LinePad;
            Assert.That(inner, Is.InRange(AiOn.UI.Readability.LineWidth(UnityStageFx.LineTextSize, AiOn.UI.Readability.LineCharsMin),
                                          AiOn.UI.Readability.LineWidth(UnityStageFx.LineTextSize, AiOn.UI.Readability.LineCharsMax)));
        }

        [Test]
        public void TheLine_IsReadAloudAsSpeakerThenText_WithoutTags()
        {
            Assert.That(UnityStageFx.LineSpeech("오서연", "잠깐만요."), Is.EqualTo("오서연. 잠깐만요."));
            Assert.That(UnityStageFx.LineSpeech(null, "복도 끝에서 발소리가 난다."), Is.EqualTo("복도 끝에서 발소리가 난다."));
            Assert.That(UnityStageFx.LineSpeech("", "<b>정전</b>이다."), Is.EqualTo("정전이다."));
        }

        // ------------------------------------------------------------------ the hint for the readable UI

        [Test]
        public void StagePresentLink_WritesTheHintTheOverlayReads_AndClearsIt()
        {
            try
            {
                StagePresentLink.Apply(true, "night", new[] { 1.0, 2, 3 }, "right");
                Assert.That(StagePresentation.Active, Is.True);
                Assert.That(StagePresentation.Skin, Is.EqualTo("night"));
                Assert.That(StagePresentation.Anchor.HasValue, Is.True);
                Assert.That(StagePresentation.Anchor.Value, Is.EqualTo(new Vector3(1, 2, -3)), "the story frame's south is Unity's -z");
                Assert.That(StagePresentation.Side, Is.EqualTo("right"));
                Assert.That(StagePresentLink.Active, Is.True);

                StagePresentLink.Apply(true, null, null, null);
                Assert.That(StagePresentation.Active, Is.True, "no skin is the plain slate: still a staged presentation");
                Assert.That(StagePresentation.Skin, Is.Null);
                Assert.That(StagePresentation.Anchor.HasValue, Is.False);
                Assert.That(StagePresentation.Side, Is.Null);

                StagePresentLink.Apply(true, "phone", new[] { 1.0, 2 }, "left");
                Assert.That(StagePresentation.Anchor.HasValue, Is.False, "a broken point is no anchor");

                StagePresentLink.Apply(false, "phone", new[] { 1.0, 2, 3 }, "left");
                Assert.That(StagePresentation.Active, Is.False);
                Assert.That((StagePresentation.Skin, StagePresentation.Side), Is.EqualTo(((string)null, (string)null)));
                Assert.That(StagePresentation.Anchor.HasValue, Is.False);
                Assert.That(StagePresentLink.Active, Is.False);
            }
            finally { StagePresentLink.Apply(false, null, null, null); }
        }

        [Test]
        public void TheFacadesPresentation_ReachesTheOverlayThroughTheLink()
        {
            var provider = Stage.Provider; var sink = Stage.PresentSink; var log = Stage.Log;
            try
            {
                Stage.ResetStatics();
                var host = new FakeStoryHost();
                var rules = TestSupport.Rules;
                var ctx = host.CreateContext(rules, rules.CreateGame(7));
                host.Run(() => ctx.Goto("apartment", "corridor3F"));
                var door = host.Point("seoyeonDoor");
                Stage.PresentSink = StagePresentLink.Apply; // as UnityStageFx installs it
                StagePresentLink.Apply(false, null, null, null);

                Stage.Provider = null; // FakeStoryHost: nothing may be written
                using (Stage.Presenting(ctx, "night", "seoyeonDoor", "right")) Assert.That(StagePresentation.Active, Is.False);

                var fx = new Still();
                Stage.Provider = _ => fx;
                using (Stage.Presenting(ctx, "night", StageRef.Of("seoyeonDoor").Up(1.2), "right"))
                {
                    Assert.That(StagePresentation.Active, Is.True);
                    Assert.That(StagePresentation.Skin, Is.EqualTo("night"));
                    var at = StagePresentation.Anchor.Value;
                    Assert.That(at.x, Is.EqualTo((float)door.X).Within(1e-4));
                    Assert.That(at.y, Is.EqualTo((float)(door.Y + 1.2)).Within(1e-4));
                    Assert.That(at.z, Is.EqualTo((float)-door.Z).Within(1e-4));
                }
                Assert.That(StagePresentation.Active, Is.False);
            }
            finally
            {
                StagePresentLink.Apply(false, null, null, null);
                Stage.ResetStatics();
                Stage.Provider = provider; Stage.PresentSink = sink; Stage.Log = log;
            }
        }

        /// <summary>A host that draws stages and does nothing (only Ready matters here).</summary>
        sealed class Still : IStageFx
        {
            public bool Ready => true;
            public int Epoch => 0;
            public bool TryResolve(string id, out StageFrame frame) { frame = default; return false; }
            public void Begin(StageBegin options) { }
            public void End() { }
            public void Camera(StageCam cam, double blendSeconds, string ease) { }
            public StagePose Now => null;
            public void HidePlayer(bool hidden) { }
            public void PlacePlayer(double x, double y, double z, double yaw) { }
            public IStageActorFx Spawn(string preset, double x, double y, double z, double yaw) => null;
            public IStageActorFx Npc(string name) => null;
            public void Light(int slot, double x, double y, double z, double intensity, string color, double range, double seconds) { }
            public void Line(string speaker, string text, double seconds) { }
            public void Focus(Func<double[]> at, double aperture, double seconds) { }
            public void State(string key, Newtonsoft.Json.Linq.JToken value) { }
            public void StateBack(string key, Newtonsoft.Json.Linq.JToken truth) { }
            public System.Threading.Tasks.Task Wait(double seconds) => System.Threading.Tasks.Task.CompletedTask;
            public System.Threading.Tasks.Task WaitLine(double seconds) => System.Threading.Tasks.Task.CompletedTask;
        }

        // ------------------------------------------------------------------ wiring rules

        [Test]
        public void StagingIsSilent_TheFakeHostDrawsNoStages_TheUnityHostsComponentDoes()
        {
            Assert.That(typeof(IStageFx).IsAssignableFrom(typeof(FakeStoryHost)), Is.False, "FakeStoryHost must never implement IStageFx: its logs are golden");
            Assert.That(typeof(IStageFx).IsAssignableFrom(typeof(UnityStageFx)), Is.True);
            Assert.That(typeof(IStageFx).IsAssignableFrom(typeof(UnityStoryHost)), Is.False, "the host's stage effects are their own component, found through Stage.Provider");
            Assert.That(typeof(IStageFx).GetMethod("Caption"), Is.Null, "a staged line is never the HUD's caption");
        }

        [Test]
        public void TheStageWritesTheCameraBeforeTheRigReadsIt()
        {
            var stage = typeof(UnityStageFx).GetCustomAttribute<DefaultExecutionOrder>();
            Assert.That(stage, Is.Not.Null);
            var rig = typeof(PlayerCameraRig).GetCustomAttribute<DefaultExecutionOrder>();
            Assert.That(stage.order, Is.LessThan(rig != null ? rig.order : 0), "LateUpdate order: the held shot is on the rig before the rig places the camera");
            var host = typeof(UnityStoryHost).GetCustomAttribute<DefaultExecutionOrder>();
            if (host != null) Assert.That(stage.order, Is.GreaterThan(host.order), "after the host's frame (a cutscene's camera, the story's own steps)");
        }

        [Test]
        public void TalkFacingStillNamesItsStandInsTheWayTheStageLooksForThem()
        {
            string path = Path.Combine("Assets", "_AiOn", "Scripts", "Story", "TalkFacing.cs");
            if (!File.Exists(path)) Assert.Ignore("source not found from " + Directory.GetCurrentDirectory());
            StringAssert.Contains("\"" + UnityStageFx.TalkStandInPrefix + "\"", File.ReadAllText(path),
                "UnityStageFx takes TalkFacing's stand-in out of a held frame by this name prefix");
        }

        [Test]
        public void TheOverlayStillNamesItsToastListTheWayTheStageLooksForIt()
        {
            string path = Path.Combine("Assets", "_AiOn", "Scripts", "UI", "StoryOverlay.cs");
            if (!File.Exists(path)) Assert.Ignore("source not found from " + Directory.GetCurrentDirectory());
            StringAssert.Contains("UiKit.Rect(\"" + UnityStageFx.OverlayToasts + "\"", File.ReadAllText(path),
                "UnityStageFx keeps the toast list on during a hold (the letterbox hides it) and finds it by this name");
        }
    }
}

// The readability foundation (final update): the size floor and its lift table, the rich-text passes, the contrast
// colours, UiKit's labels made readable centrally (world-space prints left alone), and the readability audit.
using System.Linq;
using AiOn.Settings;
using AiOn.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.Tests
{
    public class ReadabilityTests
    {
        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root) Object.DestroyImmediate(_root);
            _root = null;
        }

        // a screen-space canvas built by hand (UiKit.ScreenCanvas adds a DontDestroyOnLoad event system: play mode only)
        RectTransform Canvas(RenderMode mode = RenderMode.ScreenSpaceOverlay)
        {
            _root = new GameObject("AuditCanvas", typeof(RectTransform));
            var c = _root.AddComponent<Canvas>();
            c.renderMode = mode;
            var rt = (RectTransform)_root.transform;
            if (mode == RenderMode.WorldSpace) rt.sizeDelta = new Vector2(1920, 1080);
            return rt;
        }

        // ------------------------------------------------------------------ the lift table

        [TestCase(8, 18), TestCase(12, 18), TestCase(14, 18), TestCase(15, 18), TestCase(16, 19), TestCase(17, 20), TestCase(18, 20),
         TestCase(19, 21), TestCase(20, 22), TestCase(21, 22), TestCase(22, 23), TestCase(23, 24), TestCase(24, 24), TestCase(26, 26),
         TestCase(40, 40), TestCase(92, 92)]
        public void Size_LiftsSmallSizesIntoTheSpec(int authored, int drawn) => Assert.That(Readability.Size(authored), Is.EqualTo(drawn));

        [Test]
        public void Size_NeverShrinksNeverDipsUnderTheFloorAndKeepsTheOrder()
        {
            for (int n = 1; n <= 120; n++)
            {
                int s = Readability.Size(n);
                Assert.That(s, Is.GreaterThanOrEqualTo(n), $"{n} never shrinks");
                Assert.That(s, Is.GreaterThanOrEqualTo(Readability.Floor), $"{n} at least the floor");
                if (n > 1) Assert.That(s, Is.GreaterThanOrEqualTo(Readability.Size(n - 1)), $"{n} keeps the order");
            }
            Assert.That(Readability.Size(0), Is.EqualTo(0), "0 (no size) is left alone");
        }

        [Test]
        public void SpecConstants_FollowTheRoles()
        {
            Assert.That(Readability.Floor, Is.EqualTo(18));
            Assert.That(Readability.Meta, Is.GreaterThanOrEqualTo(Readability.Floor));
            Assert.That(Readability.Body, Is.InRange(21, 22));
            Assert.That(Readability.Read, Is.InRange(24, 26));
            Assert.That(Readability.Button, Is.InRange(22, 26));
            Assert.That(Readability.Heading, Is.InRange(26, 30));
            Assert.That(Readability.Title, Is.InRange(36, 44));
            Assert.That(Readability.LineSpacing, Is.EqualTo(1.15f));
            foreach (var hud in new[] { HudTheme.Eyebrow, HudTheme.Label, HudTheme.Value, HudTheme.Body, HudTheme.Title })
                Assert.That(hud, Is.GreaterThanOrEqualTo(Readability.Floor), "the HUD type scale is at the floor or above");
            Assert.That(HudTheme.Value, Is.InRange(20, 22), "HUD values");
            Assert.That(HudTheme.Title, Is.InRange(26, 30), "the objective title is a section heading");
        }

        // ------------------------------------------------------------------ rich text

        [Test]
        public void FloorRichSizes_LiftsTagsLikeTheLabelSize()
        {
            Assert.That(Readability.FloorRichSizes("가 <size=15>나</size>", 1f), Is.EqualTo("가 <size=18>나</size>"));
            Assert.That(Readability.FloorRichSizes("<size=16>a</size><size=17>b</size>", 1f), Is.EqualTo("<size=19>a</size><size=20>b</size>"));
            Assert.That(Readability.FloorRichSizes("<size=26><b>질문</b></size>", 1f), Is.EqualTo("<size=26><b>질문</b></size>"), "big tags stay");
            Assert.That(Readability.FloorRichSizes("태그 없음", 1f), Is.EqualTo("태그 없음"));
            Assert.That(Readability.FloorRichSizes(null, 1f), Is.Null);
        }

        [Test]
        public void FloorRichSizes_DoesNotScaleAScaledTagTwice()
        {
            int scaled = SettingsMath.Scaled(17, 1.5f); // 26: the caller already applied 글자 크기
            Assert.That(Readability.FloorRichSizes($"<size={scaled}>x</size>", 1.5f), Is.EqualTo($"<size={SettingsMath.Scaled(20, 1.5f)}>x</size>"));
            // an unscaled tag at 1.5 is raised at least to the floor at that scale, never shrunk
            string s = Readability.FloorRichSizes("<size=16>x</size>", 1.5f);
            int n = int.Parse(s.Substring(6, s.IndexOf('>') - 6));
            Assert.That(n, Is.GreaterThanOrEqualTo(SettingsMath.Scaled(Readability.Floor, 1.5f)));
        }

        [Test]
        public void ClampRichSizes_IsIdempotent()
        {
            string once = Readability.ClampRichSizes("<size=13>a</size> <size=30>b</size>", 1f);
            Assert.That(once, Is.EqualTo("<size=18>a</size> <size=30>b</size>"));
            Assert.That(Readability.ClampRichSizes(once, 1f), Is.EqualTo(once));
        }

        [Test]
        public void TextScaler_SizeTagsComeBackExactlyAfterSeveralScales()
        {
            var c = Canvas();
            var t = UiKit.LabelPx("Tagged", c, "본문 <size=22>작은 글</size> <size=18>메모</size>", 24, UiKit.Ink);
            float start = TextScaler.Scale;
            try
            {
                TextScaler.Apply(1f);
                string authored = t.text;
                foreach (float s in new[] { 0.9f, 1.3f, 1.15f, 1f }) TextScaler.Apply(s);
                Assert.That(t.text, Is.EqualTo(authored), "1 -> 0.9 -> 1.3 -> 1.15 -> 1 gives back the identical string");
                for (int i = 0; i < 5; i++) { TextScaler.Apply(0.9f); TextScaler.Apply(1f); }
                Assert.That(t.text, Is.EqualTo(authored), "repeated toggling does not drift");
            }
            finally { TextScaler.Apply(start); }
        }

        [Test]
        public void RescaleRichSizes_FollowsTheTextScale()
        {
            Assert.That(Readability.RescaleRichSizes("<size=18>a</size>", 1.5f), Is.EqualTo("<size=27>a</size>"));
            Assert.That(Readability.RescaleRichSizes("<size=18>a</size>", 1f), Is.EqualTo("<size=18>a</size>"));
            Assert.That(Readability.SmallestRichSize("<size=22>a</size><size=19>b</size>"), Is.EqualTo(19));
            Assert.That(Readability.SmallestRichSize("plain"), Is.EqualTo(0));
        }

        [Test]
        public void Rich_BrightensOldGreysOnlyOnDarkPlates()
        {
            const string src = "본문 <color=#9aa6ad>출처</color> <color=#94a3b8>메모</color> <color=#F2B33D>강조</color>";
            string dark = Readability.Rich(src, Readability.Ink);
            Assert.That(dark, Does.Contain("<color=#B8C4D0>출처").And.Contain("<color=#B8C4D0>메모").And.Contain("<color=#F2B33D>강조"));
            Assert.That(Readability.Rich(src, Readability.PaperInk), Is.EqualTo(src), "dark ink is on paper: its greys stay");
        }

        // ------------------------------------------------------------------ contrast

        [Test]
        public void Colours_MeetTheContrastTargets()
        {
            var plate = (Color)new Color32(0x0F, 0x17, 0x2A, 255);
            var paper = (Color)new Color32(0xF4, 0xEF, 0xE3, 255);
            Assert.That(Readability.Contrast(Readability.Ink, plate), Is.GreaterThanOrEqualTo(7f), "body on a dark plate");
            Assert.That(Readability.Contrast(Readability.InkMuted, plate), Is.GreaterThanOrEqualTo(4.5f), "muted on a dark plate");
            Assert.That(Readability.Contrast(Readability.PaperInk, paper), Is.GreaterThanOrEqualTo(7f), "ink on paper");
            Assert.That(Readability.Contrast(Readability.PaperDim, paper), Is.GreaterThanOrEqualTo(4.5f), "dim on paper");
            Assert.That(HudTheme.Muted, Is.EqualTo(Readability.InkMuted));
            Assert.That(UiKit.Dim, Is.EqualTo(Readability.InkMuted));
            Assert.That(HudTheme.Slate.a, Is.GreaterThanOrEqualTo(Readability.PlateAlpha - 0.005f), "HUD plates behind text are near-opaque");
            Assert.That(Readability.IsMidGrey(new Color32(0x9A, 0xA6, 0xAD, 255)), Is.True, "the old dim grey is grey on grey");
            Assert.That(Readability.IsMidGrey(Readability.InkMuted), Is.False);
            Assert.That(Readability.IsMidGrey(Readability.PaperDim), Is.False);
        }

        [Test]
        public void BoxHeight_LeavesRoomForMoreLinesAndTheLargestScale()
        {
            Assert.That(Readability.BoxHeight(25, 2), Is.GreaterThan(Readability.BoxHeight(25, 1)));
            Assert.That(Readability.RoomFor(25, 2), Is.GreaterThan(Readability.BoxHeight(25, 2)));
            Assert.That(Readability.LineWidth(25), Is.InRange(700f, 1000f), "about 36 Hangul at the reading size");
        }

        // ------------------------------------------------------------------ UiKit

        [Test]
        public void Label_LiftsSizeTagsAndSpacing()
        {
            var c = Canvas();
            var t = UiKit.Label("L", c, "본문 <size=15>작은 글</size>", 16, UiKit.Ink);
            Assert.That(t.fontSize, Is.EqualTo(Readability.Px(16)), "16 is drawn as 19 (times 글자 크기)");
            Assert.That(t.lineSpacing, Is.EqualTo(Readability.LineSpacing));
            Assert.That(Readability.SmallestRichSize(t.text), Is.GreaterThanOrEqualTo(SettingsMath.Scaled(Readability.Floor, Mathf.Min(1f, TextScaler.Scale))));
            Assert.That(t.text, Does.StartWith("본문 "), "the words are untouched");
        }

        [Test]
        public void LabelPx_KeepsAnExactSpecSize()
        {
            var c = Canvas();
            Assert.That(UiKit.LabelPx("A", c, "가", Readability.Body, UiKit.Ink).fontSize, Is.EqualTo(SettingsMath.Scaled(Readability.Body, TextScaler.Scale)));
            Assert.That(UiKit.LabelPx("B", c, "가", 12, UiKit.Ink).fontSize, Is.EqualTo(SettingsMath.Scaled(Readability.Floor, TextScaler.Scale)), "never under the floor");
            var b = UiKit.ButtonPx("Btn", c, "확인", Readability.Button, UiKit.Panel, UiKit.Ink);
            Assert.That(b.GetComponentInChildren<Text>().fontSize, Is.EqualTo(SettingsMath.Scaled(Readability.Button, TextScaler.Scale)));
        }

        [Test]
        public void Print_AndWorldSpaceLabels_KeepTheirSize()
        {
            var c = Canvas();
            var tick = UiKit.Print("Tick", c, "5", 14, UiKit.Ink);
            Assert.That(tick.fontSize, Is.EqualTo(SettingsMath.Scaled(14, TextScaler.Scale)));
            Assert.That(Readability.IsExempt(tick), Is.True);
            Object.DestroyImmediate(_root);

            var world = Canvas(RenderMode.WorldSpace);
            var print = UiKit.Label("Name", world, "자동심장충격기", 54, Color.black);
            Assert.That(print.fontSize, Is.EqualTo(54), "a print on a prop: as authored, no 글자 크기");
            var small = UiKit.Label("Small", world, "<size=12>소</size>", 12, Color.black);
            Assert.That(small.fontSize, Is.EqualTo(12));
            Assert.That(small.text, Is.EqualTo("<size=12>소</size>"));
            Assert.That(TextScaler.InWorld(print), Is.True);
        }

        // ------------------------------------------------------------------ audit

        [Test]
        public void Audit_FindsClippedTinyAndOverlappingText()
        {
            var c = Canvas();
            c.sizeDelta = new Vector2(1920, 1080);
            var panel = UiKit.Box("Panel", c, UiKit.Panel).rectTransform;
            UiKit.At(panel, 100, 100, 600, 400);

            var clipped = UiKit.Label("Clipped", panel, string.Concat(Enumerable.Repeat("읽기 편한 글자는 줄 사이가 넉넉합니다. ", 12)), 22, UiKit.Ink);
            clipped.verticalOverflow = VerticalWrapMode.Truncate;
            UiKit.At(clipped.rectTransform, 20, 20, 300, 40);

            var tinyGo = new GameObject("Tiny", typeof(RectTransform));
            tinyGo.transform.SetParent(panel, false);
            var tiny = tinyGo.AddComponent<Text>();
            tiny.font = UiKit.Font; tiny.fontSize = 12; tiny.text = "작은 글씨"; tiny.color = UiKit.Ink;
            UiKit.At(tiny.rectTransform, 20, 300, 200, 30);

            UiKit.At(UiKit.Label("A", panel, "겹치는 글", 22, UiKit.Ink).rectTransform, 20, 200, 300, 40);
            UiKit.At(UiKit.Label("B", panel, "겹치는 글", 22, UiKit.Ink).rectTransform, 30, 205, 300, 40);

            var tick = UiKit.Print("Tick", panel, "5", 14, UiKit.Ink);
            UiKit.At(tick.rectTransform, 500, 300, 40, 30);

            var problems = ReadabilityAudit.Scan(c);
            Assert.That(problems.Any(p => p.Contains("/Clipped") && p.Contains("clipped")), Is.True, string.Join("\n", problems));
            Assert.That(problems.Any(p => p.Contains("/Tiny") && p.Contains("floor")), Is.True, string.Join("\n", problems));
            Assert.That(problems.Any(p => p.Contains("overlaps")), Is.True, string.Join("\n", problems));
            Assert.That(problems.Any(p => p.Contains("/Tick") && p.Contains("floor")), Is.False, "a marked print may be 14");
            Assert.That(problems.All(p => p.StartsWith("AuditCanvas/")), Is.True, "every line names its path");
            Assert.That(ReadabilityAudit.Report(c), Does.StartWith("Readability audit:"));
        }

        [Test]
        public void Audit_PassesATidyPanelAndSkipsWorldSpace()
        {
            var c = Canvas();
            c.sizeDelta = new Vector2(1920, 1080);
            var panel = UiKit.Box("Panel", c, UiKit.Panel).rectTransform;
            UiKit.At(panel, 100, 100, 900, 400);
            UiKit.At(UiKit.LabelPx("Title", panel, "제목", Readability.Heading, UiKit.Ink).rectTransform, 32, 32, 836, Readability.RoomFor(Readability.Heading, 1));
            UiKit.At(UiKit.LabelPx("Body", panel, "짧은 본문입니다.", Readability.Read, UiKit.Ink).rectTransform, 32, 100, 836, Readability.RoomFor(Readability.Read, 2));
            // (an overlay canvas in edit mode takes the game view's size, so "off the screen" depends on that window)
            var found = ReadabilityAudit.Scan(panel).Where(p => !p.Contains("off the screen")).ToList();
            Assert.That(found, Is.Empty, string.Join("\n", found));
            Object.DestroyImmediate(_root);

            var w = Canvas(RenderMode.WorldSpace);
            UiKit.At(UiKit.Label("Sign", w, "작은 표지", 10, Color.black).rectTransform, 0, 0, 10, 10);
            Assert.That(ReadabilityAudit.Scan(w), Is.Empty, "world-space prints are not HUD text");
        }
    }
}

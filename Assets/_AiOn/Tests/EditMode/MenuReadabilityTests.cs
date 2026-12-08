// The menu / archive / docs / lounge screens' readability helpers (MenuBits, final update): spec sizes at the floor,
// size tags that LabelPx keeps as written, line heights from the box rule, and a column that is never scaled down at
// 글자 크기 보통 (only a larger 글자 크기 may shrink a too-tall column, and never under the 18 px floor).
using AiOn.Settings;
using AiOn.UI;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    public class MenuReadabilityTests
    {
        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root) Object.DestroyImmediate(_root);
            _root = null;
        }

        [Test]
        public void Spec_sizes_never_go_under_the_floor()
        {
            Assert.AreEqual(SettingsMath.Scaled(Readability.Floor, TextScaler.Scale), MenuBits.Sc(12));
            Assert.AreEqual(SettingsMath.Scaled(Readability.Floor, TextScaler.Scale), MenuBits.Sc(Readability.Meta));
            Assert.AreEqual(SettingsMath.Scaled(Readability.Button, TextScaler.Scale), MenuBits.Sc(Readability.Button));
        }

        [Test]
        public void Size_tags_are_scaled_once_and_kept_by_LabelPx()
        {
            var tag = MenuBits.Sz(Readability.Meta);
            Assert.AreEqual("<size=" + MenuBits.Sc(Readability.Meta) + ">", tag);
            Assert.AreEqual(tag + "x</size>", Readability.ClampRichSizes(tag + "x</size>"), "the floor pass leaves a spec tag alone");
        }

        [Test]
        public void Line_height_follows_the_box_rule()
        {
            Assert.AreEqual(Readability.BoxHeight(MenuBits.Sc(Readability.Body), 1), MenuBits.LineH(Readability.Body));
            Assert.AreEqual(Readability.BoxHeight(MenuBits.Sc(Readability.Body), 2), MenuBits.LineH(Readability.Body, 2));
            Assert.Greater(MenuBits.LineH(Readability.Body, 2), 2 * MenuBits.Sc(Readability.Body) * Readability.LineHeightEm, "two lines have air between them");
        }

        [Test]
        public void A_column_is_scaled_down_only_when_it_runs_past_its_room_and_never_under_the_floor()
        {
            _root = new GameObject("Col", typeof(RectTransform));
            var col = (RectTransform)_root.transform;
            MenuBits.Stack(col, 0);
            var child = new GameObject("Child", typeof(RectTransform));
            child.transform.SetParent(col, false);
            MenuBits.Fixed(child.transform, h: 500);

            Assert.AreEqual(500, MenuBits.FitHeight(col, 600), 0.5f);
            Assert.AreEqual(1f, col.localScale.x, 1e-4f, "it fits: no scaling");

            float h = MenuBits.FitHeight(col, 400);
            float min = Mathf.Max(0.7f, 1f / Mathf.Max(1f, TextScaler.Scale));
            Assert.GreaterOrEqual(col.localScale.x, min - 1e-4f, "18 px x 글자 크기 x scale stays at 18 px or more");
            Assert.AreEqual(500 * col.localScale.x, h, 0.5f);
            if (TextScaler.Scale <= 1f) Assert.AreEqual(1f, col.localScale.x, 1e-4f, "at 글자 크기 보통 a column is never scaled down");
        }
    }
}

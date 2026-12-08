// 손으로 익히기 갤러리 (UI/HandsOn/HandsOnGalleryLogic.cs) and the player smoke tests' shared flag (Story/HandsOnSmoke.cs
// SmokeKit): the grid, the cursor, the window's fit, the words, the free-mode options, the title-level record of finished
// benches, the title's entry and the helper's tips.
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AiOn.Game;
using AiOn.Game.HandsOn;
using AiOn.Settings;
using AiOn.Story;
using AiOn.UI;
using AiOn.UI.HandsOn;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Mathf = UnityEngine.Mathf;
using G = AiOn.UI.HandsOn.HandsOnGalleryLogic;

namespace AiOn.Tests
{
    public class HandsOnGalleryTests
    {
        // ------------------------------------------------------------------ the grid

        [Test]
        public void Up_to_four_benches_share_one_row_then_three_and_four_a_row()
        {
            Assert.That(Enumerable.Range(1, 12).Select(G.Columns), Is.EqualTo(new[] { 1, 2, 3, 4, 3, 3, 4, 4, 4, 4, 4, 4 }));
            Assert.That(G.Columns(0), Is.EqualTo(1));
            Assert.That(G.Rows(0), Is.EqualTo(0));
            Assert.That(G.Rows(4), Is.EqualTo(1));
            Assert.That(G.Rows(5), Is.EqualTo(2));
            Assert.That(G.Rows(9), Is.EqualTo(3));
        }

        [Test]
        public void Tiles_stay_inside_the_area_never_overlap_and_are_centred()
        {
            Assert.That(G.Layout(0), Is.Empty);
            for (int n = 1; n <= 12; n++)
            {
                var cells = G.Layout(n);
                Assert.That(cells.Count, Is.EqualTo(n));
                foreach (var c in cells)
                {
                    Assert.That(c.X, Is.GreaterThanOrEqualTo(-0.01f), $"{n}: left");
                    Assert.That(c.Y, Is.GreaterThanOrEqualTo(-0.01f), $"{n}: top");
                    Assert.That(c.X + c.W, Is.LessThanOrEqualTo(G.GridW + 0.01f), $"{n}: right");
                    Assert.That(c.Y + c.H, Is.LessThanOrEqualTo(G.GridH + 0.01f), $"{n}: bottom");
                    Assert.That(c.W, Is.LessThanOrEqualTo(G.MaxTileW).And.GreaterThan(200f), $"{n}: width");
                    Assert.That(c.H, Is.LessThanOrEqualTo(G.MaxTileH).And.GreaterThan(150f), $"{n}: height");
                }
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        var a = cells[i]; var b = cells[j];
                        bool apart = a.X + a.W <= b.X + 0.01f || b.X + b.W <= a.X + 0.01f || a.Y + a.H <= b.Y + 0.01f || b.Y + b.H <= a.Y + 0.01f;
                        Assert.That(apart, Is.True, $"{n}: tiles {i} and {j} overlap");
                    }
                // the first row is centred in the area
                var row = cells.Where(c => c.Y == cells[0].Y).ToList();
                float left = row.Min(c => c.X), right = G.GridW - row.Max(c => c.X + c.W);
                Assert.That(left, Is.EqualTo(right).Within(0.5f), $"{n}: centred");
            }
        }

        [Test]
        public void One_bench_is_a_large_square_tile_with_a_big_picture()
        {
            var c = G.Layout(1).Single();
            Assert.That(c.W, Is.EqualTo(G.MaxTileW));
            Assert.That(c.H, Is.EqualTo(G.MaxTileH));
            Assert.That(G.Big(c.H), Is.True);
            Assert.That(G.PictureShare(c.H), Is.GreaterThan(G.PictureShare(250f)));
        }

        [Test]
        public void Six_benches_still_get_most_of_each_tile_for_the_picture()
        {
            var cells = G.Layout(6);
            Assert.That(cells.Select(c => c.Y).Distinct().Count(), Is.EqualTo(2), "two rows of three");
            var h = cells[0].H;
            Assert.That(G.Medium(h), Is.True, $"a tile {h} high is a medium one");
            Assert.That(G.PictureShare(h), Is.GreaterThan(G.PictureShare(250f)));
            Assert.That(h * G.PictureShare(h), Is.GreaterThan(170f), "the picture is no thin strip");
            Assert.That(G.Medium(250f), Is.False);
            Assert.That(G.Medium(G.MaxTileH), Is.False, "a big tile is not a medium one");
        }

        [Test]
        public void The_words_under_a_picture_get_their_room_and_the_picture_what_is_left()
        {
            float h = G.Layout(6)[0].H;
            Assert.That(G.PictureHeight(h, 100f), Is.EqualTo(Mathf.Round(h * G.PictureShare(h))), "short words: the picture keeps its share");
            Assert.That(G.PictureHeight(h, h * 0.6f), Is.EqualTo(Mathf.Round(h * 0.4f)).Within(0.5f), "long words: the picture gives way");
            Assert.That(G.PictureHeight(h, h), Is.EqualTo(Mathf.Round(h * G.MinPictureShare)), "never below its least share");
            // the six benches at 글자 크기 아주 크게 (name 26, a two-line blurb 22, foot 20 and their padding) still fit their
            // tile with the picture above its least share
            float s = Readability.MaxTextScale;
            float words = 12 + Readability.BoxHeight(SettingsMath.Scaled(26, s), 1) + 4 + Readability.BoxHeight(SettingsMath.Scaled(Readability.Body, s), 2)
                + 8 + Readability.BoxHeight(SettingsMath.Scaled(Readability.Small, s), 1) + 14;
            float tile = G.Layout(6, G.GridW, G.GridH - 48)[0].H; // the grid a little lower under the larger header
            Assert.That(tile - words, Is.GreaterThanOrEqualTo(tile * G.MinPictureShare), "the words fit under the least picture");
        }

        [Test]
        public void The_cursor_runs_through_the_list_and_keeps_its_column_up_and_down()
        {
            Assert.That(G.Move(0, 1, 0, 6), Is.EqualTo(1));
            Assert.That(G.Move(2, 1, 0, 6), Is.EqualTo(3), "right at a row's end goes on to the next row");
            Assert.That(G.Move(5, 1, 0, 6), Is.EqualTo(5), "never past the last");
            Assert.That(G.Move(0, -1, 0, 6), Is.EqualTo(0), "never before the first");
            Assert.That(G.Move(1, 0, 1, 6), Is.EqualTo(4), "down keeps the column (three a row)");
            Assert.That(G.Move(4, 0, -1, 6), Is.EqualTo(1));
            Assert.That(G.Move(1, 0, 1, 5), Is.EqualTo(4));
            Assert.That(G.Move(2, 0, 1, 5), Is.EqualTo(2), "no tile under it: stay");
            Assert.That(G.Move(0, 0, 1, 3), Is.EqualTo(0), "one row: down stays");
            Assert.That(G.Move(9, 0, 0, 3), Is.EqualTo(2), "a cursor past the end is brought back");
            Assert.That(G.Move(0, 1, 0, 0), Is.EqualTo(0));
        }

        [Test]
        public void The_window_fits_a_full_hd_canvas_and_shrinks_on_narrow_ones()
        {
            Assert.That(G.FitScale(1920, 1080), Is.EqualTo(1f));
            float k = G.FitScale(1440, 1080);
            Assert.That(k, Is.LessThan(1f).And.GreaterThanOrEqualTo(0.5f));
            Assert.That(G.Width * k, Is.LessThanOrEqualTo(1440 - 2 * G.FitMargin + 0.01f));
            Assert.That(G.FitScale(0, 0), Is.EqualTo(1f));
            Assert.That(G.FitScale(200, 200), Is.EqualTo(0.5f));
            Assert.That(G.GridY + G.GridH, Is.LessThan(G.Height - 100), "the grid ends above the footer");
        }

        // ------------------------------------------------------------------ words

        [Test]
        public void The_words_are_short_plain_korean()
        {
            Assert.That(G.CountLine(2, 5), Is.EqualTo("해 본 물건 2/5"));
            Assert.That(G.CountLine(9, 5), Is.EqualTo("해 본 물건 5/5"));
            Assert.That(G.Foot(6), Is.EqualTo("6단계 · 열기 ▶"));
            Assert.That(G.Foot(0), Is.EqualTo(G.OpenLabel));
            Assert.That(G.Kicker, Does.Not.Contain(AiOn.Game.Archive.Heading), "the gallery is its own title button, not part of the extras hub");
            foreach (var line in new[] { G.Heading, G.Kicker, G.Intro, G.Empty, G.DoneChip })
            {
                Assert.IsFalse(Regex.IsMatch(line, "[A-Za-z]"), "no English in body text: " + line);
                Assert.IsFalse(line.Contains("!"), "no exclamation: " + line);
                CollectionAssert.IsEmpty(EasyKorean.HardWords.Where(line.Contains), line);
                foreach (var s in EasyKorean.Sentences(line)) Assert.That(s.Length, Is.LessThanOrEqualTo(EasyKorean.MaxSentence), s);
            }
        }

        [Test]
        public void Low_vision_hears_every_tile_by_number_and_how_to_choose()
        {
            var line = G.Spoken(new List<(string, string, bool)> { ("분말 소화기", "안전핀을 뽑아 본다.", true), ("휴대용 라디오", "주파수를 맞춰 본다.", false) });
            Assert.That(line, Does.StartWith(G.Heading));
            Assert.That(line, Does.Contain("1번, 분말 소화기, 해 봄. 안전핀을 뽑아 본다."));
            Assert.That(line, Does.Contain("2번, 휴대용 라디오. 주파수를"));
            Assert.That(line, Does.EndWith("Enter로 엽니다."));
            Assert.That(G.Spoken(null), Does.Contain(G.Empty));
            Assert.That(G.SpokenTile(2, "손전등", "켜 본다.", false), Is.EqualTo("3번, 손전등. 켜 본다."));
        }

        [Test]
        public void A_tile_without_a_picture_shows_a_known_icon()
        {
            foreach (var id in new[] { "extinguisher", "radio", "gas", "breaker", "flashlight", "aed", "anything" })
                Assert.That(HandsOnIcons.Keys, Does.Contain(G.IconFor(id)), id);
            Assert.That(G.IconFor("radio", "power"), Is.EqualTo("power"), "the bench's own first icon wins");
            Assert.That(G.IconFor("radio", "look"), Is.EqualTo("dial"), "the look step is no picture of the object");
            Assert.That(G.IconFor("extinguisher"), Is.EqualTo("pin"));
        }

        // ------------------------------------------------------------------ opening a bench, the record

        [Test]
        public void A_bench_opens_in_free_mode_with_the_players_settings()
        {
            var o = G.FreeOptions("extinguisher", "wheelchair", true);
            Assert.That((string)o["id"], Is.EqualTo("extinguisher"));
            Assert.That((string)o["mode"], Is.EqualTo(BenchLogic.FreeMode));
            var b = BenchOptions.From(o, null);
            Assert.That(b.Mode, Is.EqualTo(BenchLogic.FreeMode));
            Assert.That(b.Profile, Is.EqualTo("wheelchair"));
            Assert.That(b.Toggle, Is.True, "no drag and no held key for the wheelchair profile");
            Assert.That(b.ReduceMotion, Is.True);
            Assert.That((string)G.FreeOptions(null, null, false)["profile"], Is.EqualTo(""));
            Assert.That(BenchOptions.From(G.FreeOptions("x", "lowvision", false), null).LowVision, Is.True);
        }

        [Test]
        public void Only_a_finished_bench_earns_its_mark()
        {
            Assert.That(G.Finished(null), Is.False);
            Assert.That(G.Finished(new JObject { ["done"] = true }), Is.True);
            Assert.That(G.Finished(new JObject { ["done"] = false, ["skipped"] = true }), Is.False);
            Assert.That(G.Finished(new JObject { ["done"] = true, ["error"] = true }), Is.False);
            Assert.That(G.Finished(new JObject { ["done"] = "true" }), Is.False);
        }

        [Test]
        public void The_record_keeps_each_finished_bench_once_and_survives_damage()
        {
            Assert.That(G.ReadDone(null), Is.Empty);
            Assert.That(G.ReadDone(""), Is.Empty);
            Assert.That(G.ReadDone("{not json"), Is.Empty);
            Assert.That(G.ReadDone("{\"a\":1}"), Is.Empty);
            Assert.That(G.ReadDone("[\"radio\",\"radio\",3,null,\"\"]"), Is.EqualTo(new[] { "radio" }));
            var s = G.WithDone(null, "radio");
            s = G.WithDone(s, "extinguisher");
            s = G.WithDone(s, "radio");
            Assert.That(s, Is.EqualTo("[\"extinguisher\",\"radio\"]"));
            Assert.That(G.WithDone("garbage", "aed"), Is.EqualTo("[\"aed\"]"));
            Assert.That(G.WithDone("[\"aed\"]", null), Is.EqualTo("[\"aed\"]"));
        }

        [Test]
        public void A_bench_finished_in_the_story_save_is_marked_too()
        {
            var save = new JObject
            {
                ["index"] = 3,
                ["G"] = new JObject
                {
                    ["know"] = new JObject
                    {
                        [HandsOn.KnowKey("extinguisher")] = HandsOn.Done,
                        [HandsOn.KnowKey("radio")] = HandsOn.Skipped,
                        [HandsOn.KnowKey("")] = HandsOn.Done,
                        ["handsOnX"] = HandsOn.Done,
                        ["gaugeSeen"] = true,
                    },
                },
            }.ToString();
            Assert.That(G.SavedDone(save), Is.EqualTo(new[] { "extinguisher" }), "a bench left in the story earns no mark");
            Assert.That(G.SavedDone(null), Is.Empty);
            Assert.That(G.SavedDone(""), Is.Empty);
            Assert.That(G.SavedDone("{broken"), Is.Empty);
            Assert.That(G.SavedDone("[1,2]"), Is.Empty);
            Assert.That(G.SavedDone("{\"G\":{\"know\":5}}"), Is.Empty);
        }

        // ------------------------------------------------------------------ the title, the helper, the smoke flag

        [Test]
        public void The_title_lists_the_gallery_right_after_more()
        {
            var b = MenuLogic.LandingButtons(false, 0, 0, 13);
            int more = b.FindIndex(x => x.Id == AiOn.Game.Archive.Screen);
            Assert.That(b[more + 1].Id, Is.EqualTo(G.MenuId));
            Assert.That(b[more + 1].Label, Is.EqualTo(G.Heading));
            Assert.That(G.MenuId, Is.EqualTo(HandsOn.Screen), "the same name as the bench screen, never a story pick");
        }

        [Test]
        public void The_helper_has_a_tip_for_the_bench_and_the_gallery()
        {
            Assert.That(Companion.ScreenTips.ContainsKey(HandsOn.Screen), Is.True);
            Assert.That(Companion.ScreenTips.ContainsKey(G.Screen), Is.True);
            Assert.That(Companion.ScreenTopic(HandsOn.Screen), Is.Null, "a bench is not always about fire: no topic fact");
            var h = Companion.Hint(G.Screen, null, null, null);
            Assert.That(h.Lines.Single(), Is.EqualTo(Companion.ScreenTips[G.Screen]));
        }

        [Test]
        public void The_smoke_flag_picks_one_test_and_the_bare_flag_is_the_extinguisher()
        {
            Assert.That(SmokeKit.Mode(new[] { "game.exe" }), Is.Null);
            Assert.That(SmokeKit.Mode(null), Is.Null);
            Assert.That(SmokeKit.Mode(new[] { "game.exe", "-aion-smoke" }), Is.EqualTo(SmokeKit.Extinguisher));
            Assert.That(SmokeKit.Mode(new[] { "game.exe", "-aion-smoke", "extinguisher" }), Is.EqualTo(SmokeKit.Extinguisher));
            Assert.That(SmokeKit.Mode(new[] { "game.exe", "-aion-smoke", "handson", "-logFile", "x.log" }), Is.EqualTo(SmokeKit.HandsOn));
            Assert.That(SmokeKit.Mode(new[] { "game.exe", "-screen-width", "1920", "-aion-smoke", "handson" }), Is.EqualTo("handson"));
            Assert.That(SmokeKit.Mode(new[] { "game.exe", "-aion-smoke", "other" }), Is.EqualTo("other"), "an unknown name runs neither test");
            Assert.That(SmokeKit.Mode(new[] { "game.exe", "-aion-smoke", "-logFile", "x.log" }), Is.EqualTo(SmokeKit.Extinguisher), "the bare flag before another option");
        }
    }
}

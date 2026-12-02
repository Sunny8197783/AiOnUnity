using System.IO;
using System.Linq;
using AiOn.UI;
using AiOn.UI.Polish;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    /// <summary>
    /// The minigames-b polish: the motion curves, the synthesized sounds, the radio's mix, the item photographs and the
    /// rendered plates (every bag item has one at its grid aspect; the phone's screen is cut out where the code puts it).
    /// </summary>
    public class MinigamesBPolishTests
    {
        const string ItemsDir = "Assets/_AiOn/Resources/Minigames/B/Items";
        const string PlatesDir = "Assets/_AiOn/Resources/Minigames/B/Plates";

        // ---------------------------------------------------------------- curves

        [Test]
        public void DropFallsFromTheTopAndRestsWithoutGoingThrough()
        {
            Assert.AreEqual(1f, Ease.Drop(0f), 1e-5f);
            Assert.AreEqual(0f, Ease.Drop(1f), 1e-5f);
            float prev = 1f;
            for (int i = 1; i <= 100; i++)
            {
                float v = Ease.Drop(i / 100f);
                Assert.GreaterOrEqual(v, 0f, "never below where it lands");
                if (i / 100f < 0.62f) Assert.LessOrEqual(v, prev, "falls during the fall");
                prev = v;
            }
            Assert.Greater(Ease.Drop(0.81f), 0f, "one small bounce");
            Assert.Less(Ease.Drop(0.81f), 0.2f);
        }

        [Test]
        public void CurvesEndWhereTheyShould()
        {
            Assert.AreEqual(1f, Ease.OutBack(1f), 1e-5f);
            Assert.Greater(Ease.OutBack(0.7f), 1f, "overshoots");
            Assert.AreEqual(1f, Ease.OutCubic(1f), 1e-5f);
            Assert.AreEqual(0f, Ease.OutCubic(0f), 1e-5f);
            Assert.AreEqual(0f, Ease.Squash(1f), 1e-5f);
            Assert.AreEqual(0f, Ease.Buzz(2f, 1f), 1e-5f, "a buzz stops at its length");
            Assert.AreEqual(0f, Ease.Buzz(-0.1f, 1f), 1e-5f);
        }

        [Test]
        public void BackpackLevelFollowsTheLoad()
        {
            Assert.AreEqual(0, Ease.PackLevel(0, 8, 0, 25, 0), "empty");
            Assert.AreEqual(1, Ease.PackLevel(1, 8, 2, 25, 2), "a little");
            Assert.AreEqual(2, Ease.PackLevel(4, 8, 5, 25, 6));
            Assert.AreEqual(3, Ease.PackLevel(7, 8, 10, 25, 9));
            Assert.AreEqual(3, Ease.PackLevel(1, 8, 22, 25, 9), "bulky but light still fills it");
            Assert.AreEqual(4, Ease.PackLevel(8.2, 8, 10, 25, 9), "over the weight limit");
            Assert.AreEqual(0f, Ease.Sag(0, 8), 1e-5f);
            Assert.Less(Ease.Sag(2, 8), Ease.Sag(6, 8), "heavier hangs lower");
            Assert.AreEqual(Ease.Sag(20, 8), Ease.Sag(30, 8), 1e-5f, "capped");
        }

        // ---------------------------------------------------------------- sounds

        [Test]
        public void EverySynthesizedSoundIsAudibleAndNeverClips()
        {
            foreach (var name in new[] { TactileAudio.Press, TactileAudio.Drop, TactileAudio.DropHeavy, TactileAudio.Lift, TactileAudio.Zip,
                         TactileAudio.Buzz, TactileAudio.Detent, TactileAudio.Settle, TactileAudio.Bell })
            {
                var d = TactileAudio.Samples(name);
                Assert.IsNotNull(d, name);
                Assert.Greater(d.Length, TactileAudio.Rate / 100, name + " is long enough to hear");
                float peak = d.Max(Mathf.Abs);
                Assert.That(peak, Is.InRange(0.05f, 1f), name + " peak");
                Assert.IsFalse(d.Any(float.IsNaN), name + " has no NaN");
            }
            Assert.IsNull(TactileAudio.Samples("nope"));
        }

        [Test]
        public void ZipRunsForItsLengthAndBuzzPausesBetweenPulses()
        {
            var zip = TactileAudio.ZipSamples(0.6f);
            Assert.AreEqual(0.66f, zip.Length / (float)TactileAudio.Rate, 0.01f);
            var buzz = TactileAudio.BuzzSamples(new[] { 0.3f, 0.2f, 0.3f });
            int gapFrom = (int)(0.32f * TactileAudio.Rate), gapTo = (int)(0.48f * TactileAudio.Rate);
            for (int i = gapFrom; i < gapTo; i++) Assert.AreEqual(0f, buzz[i], 1e-6f, "silent between the pulses");
            Assert.Greater(buzz.Skip((int)(0.1f * TactileAudio.Rate)).Take(2000).Max(Mathf.Abs), 0.1f, "buzzing in a pulse");
        }

        [Test]
        public void RadioClearsAsTheSignalComesIn()
        {
            Assert.Greater(RadioMix.Noise(0f), RadioMix.Noise(0.5f));
            Assert.Greater(RadioMix.Noise(0.5f), RadioMix.Noise(1f));
            Assert.AreEqual(0f, RadioMix.Voice(0.1f), 1e-5f, "no murmur in the noise");
            Assert.AreEqual(1f, RadioMix.Voice(1f), 1e-5f);
            Assert.AreEqual(0f, RadioMix.Whistle(2f, 0f), 1e-5f, "no whistle far from a station");
            Assert.Greater(RadioMix.Whistle(0.2f, 0.2f), 0f, "whistles near one");
            Assert.AreEqual(0f, RadioMix.Whistle(0f, 0.3f), 1e-5f, "gone on it");
            Assert.AreEqual(0f, RadioMix.Whistle(0.2f, 1f), 1e-5f, "gone once clear");
        }

        // ---------------------------------------------------------------- the phone

        [Test]
        public void AlertClockComesOutOfItsTime()
        {
            Assert.AreEqual("20:05", EmergencyAlertScreen.ClockOf("20:05"));
            Assert.AreEqual("08:10", EmergencyAlertScreen.ClockOf("D+2 08:10"));
            Assert.AreEqual("6:41", EmergencyAlertScreen.ClockOf("6:41"));
            Assert.IsNull(EmergencyAlertScreen.ClockOf(""));
            Assert.IsNull(EmergencyAlertScreen.ClockOf("오늘 아침"));
        }

        [Test]
        public void PhoneScreenIsCutOutWhereTheLayoutPutsIt()
        {
            var t = Load(Path.Combine(PlatesDir, "phone.png"));
            Assert.AreEqual((int)MinigameArt.PhonePixels.x, t.width);
            Assert.AreEqual((int)MinigameArt.PhonePixels.y, t.height);
            var c = new Vector2(t.width / 2f, t.height / 2f);
            var screen = MinigameArt.PhoneScreenPixels / 2f;
            var body = MinigameArt.PhoneBodyPixels / 2f;
            Assert.Less(t.GetPixel((int)c.x, (int)c.y).a, 0.05f, "the screen's middle is see-through");
            Assert.Less(t.GetPixel((int)(c.x - screen.x + 6), (int)c.y).a, 0.05f, "just inside the screen's left edge");
            Assert.Greater(t.GetPixel((int)(c.x - (screen.x + body.x) / 2), (int)c.y).a, 0.9f, "the bezel is solid");
            Assert.Less(t.GetPixel(3, (int)c.y).a, 0.05f, "outside the body is clear");
            var (pic, scr) = MinigameArt.PhoneLayout(500);
            Assert.AreEqual(500f / MinigameArt.PhoneBodyPixels.x * MinigameArt.PhonePixels.x, pic.x, 1e-3f);
            Assert.Less(scr.x, 500f);
            Object.DestroyImmediate(t);
        }

        // ---------------------------------------------------------------- the item photographs

        [Test]
        public void EveryBagItemIsPhotographedAtItsGridAspect()
        {
            var json = JObject.Parse(File.ReadAllText("Assets/_AiOn/Data/Source/items.json"));
            var cells = json["catalog"].Where(t => t["cells"] is JArray a && (int)a[0] * (int)a[1] > 0)
                .ToDictionary(t => (string)t["id"], t => ((int)t["cells"][0], (int)t["cells"][1]));
            foreach (var a in AiOn.Game.BagAids.All) cells[a.Id] = (a.W, a.H);
            Assert.Greater(cells.Count, 30);
            foreach (var kv in cells)
            {
                Assert.IsTrue(MinigameArt.Photographed.Contains(kv.Key), kv.Key + " has no photograph");
                Assert.AreEqual(MinigameArt.ItemPath(kv.Key), BagIcons.PathOf(kv.Key), kv.Key + ": the bag shows the photograph");
                var path = Path.Combine(ItemsDir, kv.Key + ".png");
                Assert.IsTrue(File.Exists(path), path);
                var t = Load(path);
                Assert.AreEqual(kv.Value.Item1 * 128, t.width, kv.Key + " width (128 px a cell)");
                Assert.AreEqual(kv.Value.Item2 * 128, t.height, kv.Key + " height");
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void EmojiStaysTheFallback()
        {
            Assert.AreEqual("Emoji/emoji_u1f4a7", BagIcons.EmojiPathOf("water_2l"));
            Assert.AreEqual("Minigames/B/Items/water_2l", BagIcons.PathOf("water_2l"));
            Assert.IsNull(BagIcons.PathOf("no_such_item"));
            Assert.IsNull(MinigameArt.ItemPath(null));
        }

        [Test]
        public void ThePlatesAreThere()
        {
            foreach (var name in new[] { "bag_interior", "bag_lid", "zip_teeth", "zip_pull", "radio_body", "radio_knob", "phone",
                         "backpack_0", "backpack_1", "backpack_2", "backpack_3", "backpack_4" })
            {
                var path = Path.Combine(PlatesDir, name + ".png");
                Assert.IsTrue(File.Exists(path), path);
                Assert.IsTrue(File.Exists(path + ".meta"), path + " imports with its settings");
            }
            var lining = Load(Path.Combine(PlatesDir, "bag_interior.png"));
            Assert.AreEqual(2f, lining.width / (float)lining.height, 1e-3f, "the lining has the grid's 10 x 5 aspect");
            Object.DestroyImmediate(lining);
        }

        // ---------------------------------------------------------------- review fixes

        /// <summary>Runs of sound (|s| over a floor) separated by at least 0.08 s of quiet: the pulses a listener hears.</summary>
        static int Pulses(float[] d)
        {
            int pulses = 0, quiet = int.MaxValue;
            int gap = (int)(0.08f * TactileAudio.Rate);
            foreach (var v in d)
            {
                if (Mathf.Abs(v) > 0.05f) { if (quiet >= gap) pulses++; quiet = 0; }
                else if (quiet < int.MaxValue) quiet++;
            }
            return pulses;
        }

        [Test]
        public void TheBuzzSoundsAsOftenAsTheHandsetShakes()
        {
            // the patterns EmergencyAlertScreen passes: 위급 three pulses, 긴급 two, 안전안내 one
            Assert.AreEqual(3, Pulses(TactileAudio.BuzzSamples(new[] { 0.42f, 0.14f, 0.42f, 0.14f, 0.42f })));
            Assert.AreEqual(2, Pulses(TactileAudio.BuzzSamples(new[] { 0.42f, 0.14f, 0.42f })));
            Assert.AreEqual(1, Pulses(TactileAudio.BuzzSamples(new[] { 0.5f })));
            var a = TactileAudio.BuzzClip(new[] { 0.42f, 0.14f, 0.42f, 0.14f, 0.42f });
            var b = TactileAudio.BuzzClip(new[] { 0.42f, 0.14f, 0.42f, 0.14f, 0.42f });
            var c = TactileAudio.BuzzClip(new[] { 0.5f });
            Assert.AreSame(a, b, "one clip per pattern, made once");
            Assert.Greater(a.length, c.length + 0.5f);
        }

        [Test]
        public void ItemPhotosHaveNoCardAroundThem()
        {
            // the shadow catcher's faint darkening of the whole frame is lifted off: the picture's border is clear, so a
            // piece in the bag shows the item and its contact shadow, not a dark rectangle the size of its cells
            foreach (var path in Directory.GetFiles(ItemsDir, "*.png"))
            {
                var t = Load(path);
                var border = new System.Collections.Generic.List<float>();
                for (int x = 0; x < t.width; x++) { border.Add(t.GetPixel(x, 0).a); border.Add(t.GetPixel(x, t.height - 1).a); }
                for (int y = 0; y < t.height; y++) { border.Add(t.GetPixel(0, y).a); border.Add(t.GetPixel(t.width - 1, y).a); }
                border.Sort();
                Assert.Less(border[border.Count / 2], 0.03f, Path.GetFileName(path) + ": its border is see-through");
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void ThePhoneHasRoundCorners()
        {
            var t = Load(Path.Combine(PlatesDir, "phone.png"));
            var c = new Vector2(t.width / 2f, t.height / 2f);
            var body = MinigameArt.PhoneBodyPixels / 2f;
            // just inside the body's bounding box at a corner: outside a rounded corner, so clear
            Assert.Less(t.GetPixel((int)(c.x - body.x + 6), (int)(c.y + body.y - 6)).a, 0.1f, "top-left corner is rounded");
            Assert.Less(t.GetPixel((int)(c.x + body.x - 6), (int)(c.y - body.y + 6)).a, 0.1f, "bottom-right corner is rounded");
            // and the bezel half way along the top edge is solid
            Assert.Greater(t.GetPixel((int)c.x - 200, (int)(c.y + body.y - 12)).a, 0.9f, "top bezel");
            Object.DestroyImmediate(t);
        }

        static Texture2D Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(t.LoadImage(File.ReadAllBytes(path)), path);
            return t;
        }
    }
}

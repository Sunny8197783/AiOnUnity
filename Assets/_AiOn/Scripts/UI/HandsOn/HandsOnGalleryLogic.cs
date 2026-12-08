// 손으로 익히기 갤러리 (the title's way to every hands-on bench without a story): the pure half. The words on the screen,
// the grid the tiles sit in, the cursor's moves, the options a bench is opened with ("free" mode plus the player's
// accessibility settings), and the title-level record of which benches were finished here (a JSON list of ids in the
// story store under StoreKey). No UnityEngine here: HandsOnGalleryTests runs all of it.
using System;
using System.Collections.Generic;
using System.Linq;
using AiOn.Game.HandsOn;
using Newtonsoft.Json.Linq;

namespace AiOn.UI.HandsOn
{
    /// <summary>One tile's place in the gallery's grid area (canvas units, from its top left).</summary>
    public readonly struct GalleryCell
    {
        public readonly float X, Y, W, H;
        public GalleryCell(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
    }

    public static class HandsOnGalleryLogic
    {
        /// <summary>The title button's id (LandingScreen opens the gallery itself; the pick never reaches the story).</summary>
        public const string MenuId = "handson";
        /// <summary>The gallery's name for 도우미 모드 (Companion.ScreenTips) and the logs.</summary>
        public const string Screen = "handsonGallery";
        /// <summary>The story store's key for the benches finished in the gallery (a JSON array of ids).</summary>
        public const string StoreKey = "handsOnGallery";

        public const string Heading = "손으로 익히기";
        public const string Kicker = "직접 다뤄 보기";
        public const string Intro = "평소에 잘 쓰지 않는 물건을 돌려 보고, 순서대로 직접 다뤄 봅니다.";
        public const string Keys = "숫자 또는 방향키 + Enter · 클릭 · 패드 A 열기   Esc·B 닫기";
        public const string CloseLabel = "닫기  ·  Esc";
        public const string OpenLabel = "열기 ▶";
        public const string DoneChip = "해 봄 ✓";
        public const string Empty = "지금은 다뤄 볼 물건이 없습니다.";

        /// <summary>The window and its grid area (canvas units).</summary>
        /// <remarks>
        /// Grown for the readability pass (larger type in the tiles): the window is as tall as a 16:9 canvas allows at
        /// scale 1, the grid keeps two rows of six benches medium tiles (Medium), and the footer has room for 64-unit buttons.
        /// </remarks>
        public const float Width = 1760, Height = 1000, GridX = 40, GridY = 176, GridW = 1680, GridH = 712, Gap = 24;
        /// <summary>The header's and footer's margin to the window's edge (the grid's own left edge).</summary>
        public const float Margin = 40;
        /// <summary>
        /// The picture never takes less than this share of a tile, even when the words under it need more room (글자 크기
        /// 아주 크게): the words win over the picture down to here, so they are never squeezed or shrunk.
        /// </summary>
        public const float MinPictureShare = 0.24f;
        /// <summary>A tile is never wider or taller than this (one bench does not fill the whole window).</summary>
        public const float MaxTileW = 560, MaxTileH = 560;
        /// <summary>The window's margin to the canvas edge when it is scaled down to fit a 4:3 or 5:4 display.</summary>
        public const float FitMargin = 24;
        /// <summary>Seconds after the screen opens, or after a bench closes, before keys count (the key that did it is still down).</summary>
        public const float InputGuard = 0.22f;
        /// <summary>The picture of the highlighted tile turns this many degrees a second (still under reduce motion).</summary>
        public const float TurnRate = 14f;
        /// <summary>Seconds the cursor rests on a tile before its picture starts to turn (moving through the grid builds nothing).</summary>
        public const float TurnDelay = 0.35f;

        // ------------------------------------------------------------------ the grid

        /// <summary>Columns for this many tiles: one row up to four, then three, then four a row.</summary>
        public static int Columns(int count)
        {
            if (count <= 0) return 1;
            if (count <= 4) return count;
            if (count <= 6) return 3;
            return 4;
        }

        public static int Rows(int count) => count <= 0 ? 0 : (count + Columns(count) - 1) / Columns(count);

        /// <summary>
        /// Where each tile goes in an area of w by h: equal tiles, at most MaxTileW by MaxTileH, the whole grid centred
        /// (a short last row is centred too).
        /// </summary>
        public static List<GalleryCell> Layout(int count, float w = GridW, float h = GridH, float gap = Gap)
        {
            var cells = new List<GalleryCell>();
            if (count <= 0) return cells;
            int cols = Columns(count), rows = Rows(count);
            float tw = Math.Min(MaxTileW, (w - gap * (cols - 1)) / cols);
            float th = Math.Min(MaxTileH, (h - gap * (rows - 1)) / rows);
            float gridH = rows * th + (rows - 1) * gap;
            float top = (h - gridH) / 2f;
            for (int i = 0; i < count; i++)
            {
                int row = i / cols, col = i % cols;
                int inRow = row < rows - 1 ? cols : count - row * cols;
                float rowW = inRow * tw + (inRow - 1) * gap;
                float left = (w - rowW) / 2f;
                cells.Add(new GalleryCell(left + col * (tw + gap), top + row * (th + gap), tw, th));
            }
            return cells;
        }

        /// <summary>A tile this tall is a big one (larger type, a taller picture).</summary>
        public static bool Big(float tileHeight) => tileHeight >= 400;

        /// <summary>A tile this tall (five or six benches, two rows) still gets most of its height for the picture.</summary>
        public static bool Medium(float tileHeight) => tileHeight >= 280 && !Big(tileHeight);

        /// <summary>The share of a tile's height the picture takes: the picture is what a judge looks at first.</summary>
        public static float PictureShare(float tileHeight) => Big(tileHeight) ? 0.62f : Medium(tileHeight) ? 0.58f : 0.5f;

        /// <summary>
        /// The picture's height in a tile whose words (name, line, foot and their padding) need wordsHeight: its share
        /// when the words fit under it, less when they do not, never under MinPictureShare (pure; tested).
        /// </summary>
        public static float PictureHeight(float tileHeight, float wordsHeight) =>
            (float)Math.Round(Math.Max(tileHeight * MinPictureShare, Math.Min(tileHeight * PictureShare(tileHeight), tileHeight - wordsHeight)));

        /// <summary>
        /// The cursor after an arrow (dx left/right, dy up/down) in a grid of count tiles: left and right run through the
        /// list, up and down keep the column when that row has it; it never leaves the list.
        /// </summary>
        public static int Move(int cursor, int dx, int dy, int count)
        {
            if (count <= 0) return 0;
            cursor = Math.Max(0, Math.Min(count - 1, cursor));
            int cols = Columns(count);
            int next = cursor + dx + dy * cols;
            if (dy != 0 && (next < 0 || next >= count)) return cursor; // no row there: stay
            return Math.Max(0, Math.Min(count - 1, next));
        }

        /// <summary>The window's scale on a canvas of this size: 1 when it fits, smaller when it does not.</summary>
        public static float FitScale(float canvasWidth, float canvasHeight)
        {
            if (canvasWidth <= 0 || canvasHeight <= 0) return 1f;
            float k = Math.Min((canvasWidth - 2 * FitMargin) / Width, (canvasHeight - 2 * FitMargin) / Height);
            return Math.Max(0.5f, Math.Min(1f, k));
        }

        // ------------------------------------------------------------------ words

        /// <summary>"해 본 물건 2/5".</summary>
        public static string CountLine(int done, int total) => $"해 본 물건 {Math.Max(0, Math.Min(done, total))}/{Math.Max(0, total)}";

        /// <summary>The tile's foot: "6단계 · 열기 ▶" (no count when the bench could not be built for its picture).</summary>
        public static string Foot(int steps) => steps > 0 ? $"{steps}단계 · {OpenLabel}" : OpenLabel;

        /// <summary>The icon of a tile without a picture: the bench's own first step icon, else one by object.</summary>
        public static string IconFor(string id, string firstStepIcon = null)
        {
            if (!string.IsNullOrEmpty(firstStepIcon) && firstStepIcon != "look") return firstStepIcon;
            return id switch
            {
                "extinguisher" => "pin",
                "radio" => "dial",
                "gas" or "gasvalve" or "gasValve" => "valve",
                "breaker" => "switch",
                "flashlight" => "light",
                "aed" => "pad",
                _ => "look",
            };
        }

        /// <summary>What low vision hears when the gallery opens: the heading, then each tile by number.</summary>
        public static string Spoken(IReadOnlyList<(string title, string blurb, bool done)> tiles)
        {
            if (tiles == null || tiles.Count == 0) return Heading + ". " + Empty;
            var parts = new List<string> { Heading + ". " + Intro };
            for (int i = 0; i < tiles.Count; i++)
                parts.Add($"{i + 1}번, {tiles[i].title}{(tiles[i].done ? ", 해 봄" : "")}. {tiles[i].blurb}");
            parts.Add("숫자나 방향키로 고르고 Enter로 엽니다.");
            return string.Join(" ", parts);
        }

        /// <summary>The line spoken when the cursor lands on a tile.</summary>
        public static string SpokenTile(int index, string title, string blurb, bool done) =>
            $"{index + 1}번, {title}{(done ? ", 해 봄" : "")}. {blurb}";

        // ------------------------------------------------------------------ opening a bench

        /// <summary>The bench's options from the gallery: free mode and the player's accessibility settings (HandsOn.Options' keys).</summary>
        public static JObject FreeOptions(string id, string profile, bool reduceMotion) => new()
        {
            ["id"] = id ?? "",
            ["mode"] = BenchLogic.FreeMode,
            ["profile"] = profile ?? "",
            ["reduceMotion"] = reduceMotion,
        };

        /// <summary>The bench was finished (every step), not left or failed to build.</summary>
        public static bool Finished(JObject result)
        {
            if (result == null) return false;
            bool Flag(string k) => result[k]?.Type == JTokenType.Boolean && (bool)result[k];
            return Flag("done") && !Flag("error");
        }

        // ------------------------------------------------------------------ the title-level record

        /// <summary>The ids in the stored record (an unreadable or empty record is none).</summary>
        public static List<string> ReadDone(string stored)
        {
            var ids = new List<string>();
            if (string.IsNullOrWhiteSpace(stored)) return ids;
            try
            {
                if (JToken.Parse(stored) is JArray a)
                    foreach (var t in a)
                        if (t.Type == JTokenType.String && !string.IsNullOrEmpty((string)t) && !ids.Contains((string)t)) ids.Add((string)t);
            }
            catch (Exception) { /* a damaged record is an empty one */ }
            return ids;
        }

        /// <summary>
        /// The benches the story save finished: its know flags "handsOn_&lt;id&gt;" set to "done" (a bench met in the
        /// story and left is "skipped": no mark). An unreadable or empty save is none.
        /// </summary>
        public static List<string> SavedDone(string save)
        {
            var ids = new List<string>();
            if (string.IsNullOrWhiteSpace(save)) return ids;
            try
            {
                if (JToken.Parse(save) is not JObject o || o["G"] is not JObject g || g["know"] is not JObject know) return ids;
                foreach (var p in know.Properties())
                {
                    if (!p.Name.StartsWith(AiOn.Story.HandsOn.KnowPrefix, StringComparison.Ordinal)) continue;
                    var id = p.Name.Substring(AiOn.Story.HandsOn.KnowPrefix.Length);
                    if (id.Length > 0 && p.Value.Type == JTokenType.String && (string)p.Value == AiOn.Story.HandsOn.Done && !ids.Contains(id)) ids.Add(id);
                }
            }
            catch (Exception) { /* a damaged save marks nothing */ }
            return ids;
        }

        /// <summary>The record with this id added (once; ids kept in ordinal order).</summary>
        public static string WithDone(string stored, string id)
        {
            var ids = ReadDone(stored);
            if (!string.IsNullOrEmpty(id) && !ids.Contains(id)) ids.Add(id);
            ids.Sort(StringComparer.Ordinal);
            return new JArray(ids.Cast<object>().ToArray()).ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}

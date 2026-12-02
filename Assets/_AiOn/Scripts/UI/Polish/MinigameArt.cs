// The minigame pictures rendered offline in Blender (competition polish, minigames-b; Tools/minigames-b): every bag
// item photographed lying down at its bag-grid aspect (128 px a cell, Resources/Minigames/B/Items/<id>.png), and the
// "plates" the screens draw their live parts on: the open bag's lining and its closing lid with the zipper, the
// backpack's side view at five fill levels, the phone, and the radio's body and knob (Resources/Minigames/B/Plates).
// Loaded once, kept for the app's life (they are small and shared by every screen).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AiOn.UI.Polish
{
    public static class MinigameArt
    {
        public const string ItemFolder = "Minigames/B/Items";
        public const string PlateFolder = "Minigames/B/Plates";

        /// <summary>The items with a photograph (every bag item and the experience-mode aids).</summary>
        public static readonly IReadOnlyCollection<string> Photographed = new HashSet<string>
        {
            "water_2l", "water_500", "rice_instant", "canned", "ramen", "bars", "old_bars", "radio", "batteries_aa",
            "batteries_old", "flashlight", "powerbank", "first_aid", "meds", "masks", "wipes", "tissue", "trash_bags",
            "blanket", "raincoat", "clothes", "hygiene_kit", "whistle", "tape", "water_jug", "candles", "gas_stove", "butane",
            "cash", "contact_card", "doc_copies", "id_card", "fridge_food", "cooked_meat", "towel", "photo_album",
            "aid_chair_batt", "aid_hearing_batt", "aid_memo", "aid_glasses",
        };

        /// <summary>Resources path of an item's photograph, or null.</summary>
        public static string ItemPath(string id) => id != null && Photographed.Contains(id) ? ItemFolder + "/" + id : null;

        public static string PlatePath(string name) => PlateFolder + "/" + name;

        static readonly Dictionary<string, Texture2D> _tex = new();
        static readonly Dictionary<string, Sprite> _sprites = new();

        public static Texture2D Texture(string path)
        {
            if (path == null) return null;
            if (_tex.TryGetValue(path, out var t) && t) return t;
            t = Resources.Load<Texture2D>(path);
            _tex[path] = t;
            return t;
        }

        public static Sprite Sprite(string path)
        {
            if (path == null) return null;
            if (_sprites.TryGetValue(path, out var s) && s) return s;
            var t = Texture(path);
            s = t ? UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100) : null;
            if (s) s.name = "mg_" + t.name;
            _sprites[path] = s;
            return s;
        }

        public static Sprite Item(string id) => Sprite(ItemPath(id));
        public static Texture2D ItemTexture(string id) => Texture(ItemPath(id));
        public static Sprite Plate(string name) => Sprite(PlatePath(name));

        /// <summary>The backpack's side view for a fill level (0 empty .. 3 full, 4 over the weight limit).</summary>
        public static Sprite Backpack(int level) => Plate("backpack_" + Mathf.Clamp(level, 0, 4));

        // ---------------------------------------------------------------- the phone plate's geometry

        /// <summary>The phone picture's size in its own pixels and the screen's cut-out inside it (centred).</summary>
        public static readonly Vector2 PhonePixels = new(900, 1540);
        public static readonly Vector2 PhoneBodyPixels = new(868, 1500);
        public static readonly Vector2 PhoneScreenPixels = new(813, 1445);

        /// <summary>For a phone whose body is <paramref name="bodyWidth"/> UI units wide: the picture's size and the screen's.</summary>
        public static (Vector2 picture, Vector2 screen) PhoneLayout(float bodyWidth)
        {
            float k = bodyWidth / PhoneBodyPixels.x;
            return (PhonePixels * k, PhoneScreenPixels * k);
        }
    }
}

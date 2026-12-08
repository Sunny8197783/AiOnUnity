using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Story;
using AiOn.UI.Polish;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// The mart shelf (original ui/grab3d.js shop3d, contract of ui/shop.js), as a 2D screen for now: the products
    /// stand in a row of cards on shelf planks (rows like grab-layout.js: over 5 items two rows, over 10 three), each
    /// with its price tag ('1,200원 · 적음' / '품절'), the copies still standing (up to four) and how many are in the
    /// basket. Below: the basket chips (click one to put it back), 합계 / 가진 돈, the weight, 그만두기 and
    /// 계산대로 가져가기. Keys: ←/→ choose, Enter/Space take, Backspace/Delete put back, Esc leave (null).
    /// Mouse: click a card to take, right-click to put back, hover selects. The 3D grab room is a later upgrade.
    /// options { title, money, items: [{ id, name, price, unit, weightKg, volumeL, stock: ok|low|out, note, label }], info: [{ text, label }] }
    /// -> { cart: { id: n }, total } | null
    /// Competition polish (minigames-b): the copies still standing are the product's photograph (MinigameArt), one
    /// behind another, so the shelf thins out as people take them; taking one lifts the card, putting one back drops it.
    /// </summary>
    public class ShopScreen : UiScreen
    {
        public static async Task<JToken> Open(JObject options)
        {
            var state = new ShopState(ShopOptions.Parse(options));
            var r = await Show<ShopScreen>(s => s._s = state, W, H);
            return r as JToken;
        }

        public static void Register(UnityStoryHost host)
        {
            host.Screens["shop"] = Open;
        }

        // Product colours (grab3d.js LOOK), so a card reads like the thing on the shelf.
        static readonly Dictionary<string, int> Look = new()
        {
            ["water_2l"] = 0x8cc8e6, ["water_500"] = 0xa9d8ef, ["rice_instant"] = 0xf2ede3, ["canned"] = 0xc8a13c, ["ramen"] = 0xcf3b2c,
            ["bars"] = 0xe2ad38, ["radio"] = 0x3b4046, ["batteries_aa"] = 0xd6a21e, ["flashlight"] = 0x2e3338, ["powerbank"] = 0xe7ebee,
            ["candles"] = 0xf3eee2, ["first_aid"] = 0xf2f4f3, ["masks"] = 0xdbe7f1, ["wipes"] = 0x58b29e, ["tissue"] = 0xf6f6f2,
            ["trash_bags"] = 0x3f6c4e, ["tape"] = 0x8a8e93, ["raincoat"] = 0xe5d04a, ["blanket"] = 0xc3c9d0, ["water_jug"] = 0x4a8fd4,
            ["gas_stove"] = 0xc3352d, ["butane"] = 0xebe5db, ["whistle"] = 0xef8a25, ["blackout_curtain"] = 0x262a33,
        };
        static Color LookColor(string id)
        {
            int c = Look.TryGetValue(id ?? "", out var v) ? v : 0xb9a27f;
            return new Color(((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f);
        }
        static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }
        static readonly Color TagAmber = Hex("#ffc04d");
        static readonly Color ToastBg = new(140 / 255f, 30 / 255f, 20 / 255f, 0.9f);
        static readonly Color FootBg = new(16 / 255f, 18 / 255f, 22 / 255f, 0.84f);
        static readonly Color Plank = new(0.36f, 0.29f, 0.2f, 1f);

        // Readability pass: a wider window, the shelf on the left and the basket as its own panel on the right (a list of
        // what is held, the sums and the two answers), so the shelf keeps its full height and nothing is squeezed.
        const float W = 1800, H = 1010, Margin = 40, BasketW = 460, Gap = 16, MaxCardW = 300;

        ShopState _s;
        RectTransform _shelf, _chips, _toast;
        Text _toastText, _sum, _weight, _status;
        float _toastUntil;
        float _shelfTop, _shelfW, _shelfH;

        static float Ph(Text t) => Mathf.Ceil(t.preferredHeight) + 2; // the text's wrapped height at its box width

        // ---------- layout ----------

        protected override void Build()
        {
            Title("", _s.Header);
            float y = Mathf.Max(128, HeaderBottom + 8); // under the measured heading block
            foreach (var line in _s.Options.Info)
            {
                var info = UiKit.LabelPx("Info", Window, line, Readability.Body, new Color(0.8f, 0.84f, 0.86f));
                UiKit.At(info.rectTransform, Margin, y, W - 2 * Margin, 30);
                float ih = Ph(info);
                info.rectTransform.sizeDelta = new Vector2(W - 2 * Margin, ih);
                y += ih + 6;
            }
            _shelfTop = y + 12;

            // keys under the shelf, the shelf above them
            _shelfW = W - 2 * Margin - BasketW - 24;
            var keys = UiKit.LabelPx("Keys", Window, ShopState.Words.Keys, Readability.Meta, UiKit.Dim);
            UiKit.At(keys.rectTransform, Margin, 0, _shelfW, 30);
            float keysH = Ph(keys);
            UiKit.At(keys.rectTransform, Margin, H - Margin - keysH, _shelfW, keysH);
            _shelfH = H - Margin - keysH - 14 - _shelfTop;
            var board = UiKit.Box("Shelf", Window, new Color(0, 0, 0, 0.22f)).rectTransform;
            UiKit.At(board, Margin, _shelfTop, _shelfW, _shelfH);
            _shelf = UiKit.Rect("Cards", Window);
            UiKit.At(_shelf, Margin, _shelfTop, _shelfW, _shelfH);

            // the basket (right): heading, what is held (a scrolling list of put-back buttons), sums, status, answers
            var foot = UiKit.Box("Foot", Window, FootBg).rectTransform;
            UiKit.At(foot, W - Margin - BasketW, _shelfTop, BasketW, H - Margin - _shelfTop);
            var fv = UiKit.Padded(foot.gameObject.AddComponent<VerticalLayoutGroup>(), 24);
            fv.spacing = 12;
            fv.childControlWidth = true; fv.childForceExpandWidth = true; fv.childControlHeight = true; fv.childForceExpandHeight = false;
            UiKit.LabelPx("Heading", foot, ShopState.Words.HeldLabel, 26, UiKit.Ink, style: FontStyle.Bold);
            var listBox = UiKit.Rect("HeldBox", foot);
            var lle = listBox.gameObject.AddComponent<LayoutElement>();
            lle.flexibleHeight = 1; lle.minHeight = 90;
            _chips = UiKit.ScrollList("Held", listBox, 8);
            _chips.parent.GetComponent<Image>().color = new Color(1, 1, 1, 0.03f);
            _sum = UiKit.LabelPx("Sum", foot, "", Readability.Button, UiKit.Ink, style: FontStyle.Bold);
            _weight = UiKit.LabelPx("Weight", foot, "", Readability.Body, UiKit.Ink, style: FontStyle.Bold);
            _status = UiKit.LabelPx("Status", foot, "", Readability.Body, UiKit.Teal);
            var take = Action(foot, ShopState.Words.Checkout, true, () => Finish(_s.Result()), 0, 0, BasketW - 48, 64);
            UiKit.Height(take, 64);
            var quit = Action(foot, ShopState.Words.Quit, false, () => Finish(null), 0, 0, BasketW - 48, 56);
            UiKit.Height(quit, 56);
            NoNav(quit); NoNav(take);
            PressFeel.On(quit); PressFeel.On(take);

            _toast = UiKit.Box("Toast", Window, ToastBg).rectTransform;
            _toastText = UiKit.LabelPx("Text", _toast, "", Readability.Button, Color.white, TextAnchor.MiddleCenter);
            UiKit.Fill(_toastText.rectTransform, 24, 10);
            _toast.gameObject.SetActive(false);

            Render();
        }

        static void NoNav(Button b) => b.navigation = new Navigation { mode = Navigation.Mode.None }; // Enter takes; it never presses a button

        // ---------- render ----------

        void Render()
        {
            Clear(_shelf);
            int n = _s.Items.Count;
            var (rows, perRow) = ShopState.Shelf(n);
            float cardW = Mathf.Min(MaxCardW, Mathf.Floor((_shelfW - 24 - (perRow - 1) * Gap) / Mathf.Max(1, perRow)));
            float rowH = (_shelfH - 16) / rows;
            for (int r = 0; r < rows; r++) // the planks the cards stand on
                UiKit.At(UiKit.Box("Plank", _shelf, Plank).rectTransform, 12, 8 + (r + 1) * rowH - 10, _shelfW - 24, 8);
            for (int i = 0; i < n; i++)
            {
                var (row, col, cols) = ShopState.Slot(i, n);
                float x = _shelfW / 2 + (col - (cols - 1) / 2f) * (cardW + Gap) - cardW / 2;
                Card(i, x, 8 + row * rowH + 6, cardW, rowH - 22);
            }

            Clear(_chips);
            var held = _s.Held();
            float chipH = Readability.BoxHeight(AiOn.Settings.SettingsMath.Scaled(22, TextScaler.Scale), 1) + 18;
            if (held.Count == 0)
            {
                var empty = UiKit.LabelPx("Empty", _chips, ShopState.Words.Empty, Readability.Body, UiKit.Dim);
                empty.alignment = TextAnchor.MiddleLeft;
                UiKit.Height(empty, chipH);
            }
            foreach (var (index, text) in held)
            {
                var b = UiKit.ButtonPx("Chip", _chips, text, 22, new Color(1, 1, 1, 0.08f), UiKit.Ink);
                var t = b.GetComponentInChildren<Text>();
                t.alignment = TextAnchor.MiddleLeft;
                UiKit.Fill(t.rectTransform, 16, 4);
                UiKit.Height(b, chipH);
                NoNav(b);
                int k = index;
                b.onClick.AddListener(() => PutBack(k));
            }

            Readability.SetExact(_sum, _s.SumText);
            Readability.SetExact(_weight, _s.WeightText);
        }

        void Card(int i, float x, float y, float cw, float h)
        {
            var it = _s.Items[i];
            bool sel = i == _s.Sel;
            var bg = UiKit.Box("Card_" + it.Id, _shelf, sel ? UiKit.RowSelected : UiKit.Row, raycast: true);
            var rt = bg.rectTransform;
            UiKit.At(rt, x, y, cw, h);
            if (_s.Faded(i)) rt.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f; // the shelf emptied by hand

            // the words at the card's foot (name, price, note), growing upward with 글자 크기
            var info = UiKit.Rect("Info", rt);
            info.anchorMin = new Vector2(0, 0); info.anchorMax = new Vector2(1, 0); info.pivot = new Vector2(0.5f, 0);
            info.offsetMin = new Vector2(16, 14); info.offsetMax = new Vector2(-16, 14);
            var iv = info.gameObject.AddComponent<VerticalLayoutGroup>();
            iv.spacing = 4; iv.childAlignment = TextAnchor.LowerLeft;
            iv.childControlWidth = true; iv.childForceExpandWidth = true; iv.childControlHeight = true; iv.childForceExpandHeight = false;
            info.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UiKit.LabelPx("Name", info, it.Name, Readability.Button, UiKit.Ink, style: FontStyle.Bold);
            UiKit.LabelPx("Sub", info, ShopState.Sub(it), Readability.Body, it.Out ? Hex("#ff6b6b") : TagAmber, style: FontStyle.Bold);
            Text note = string.IsNullOrEmpty(it.Note) ? null : UiKit.LabelPx("Note", info, it.Note, Readability.Small, UiKit.Dim);
            LayoutRebuilder.ForceRebuildLayoutImmediate(info);
            const float top = 12, stack = 15; // the photo's top and the room its back copies take
            float ps = Mathf.Min(104, h - info.rect.height - 14 - top - stack - 8);
            if (note && ps < 48) // a short card keeps the product's photograph over its note
            {
                note.gameObject.SetActive(false);
                LayoutRebuilder.ForceRebuildLayoutImmediate(info);
                ps = Mathf.Min(104, h - info.rect.height - 14 - top - stack - 8);
            }

            if (sel) // amber frame like the original's glow on the chosen product
            {
                UiKit.At(UiKit.Box("Top", rt, TagAmber).rectTransform, 0, 0, cw, 3);
                UiKit.At(UiKit.Box("Bottom", rt, TagAmber).rectTransform, 0, h - 3, cw, 3);
                UiKit.At(UiKit.Box("Left", rt, TagAmber).rectTransform, 0, 0, 3, h);
                UiKit.At(UiKit.Box("Right", rt, TagAmber).rectTransform, cw - 3, 0, 3, h);
            }

            // The copies still standing, one behind the other in the 3D room: the product's photograph stacked (the back
            // ones darker), or up to four small blocks without one. A sold-out shelf keeps a faint outline of it.
            var look = LookColor(it.Id);
            int shown = _s.Shown(i);
            var photo = MinigameArt.Item(it.Id);
            if (photo && ps >= 28)
            {
                int copies = Mathf.Max(1, Mathf.Min(4, shown));
                for (int k = copies - 1; k >= 0; k--)
                {
                    float shade = shown == 0 ? 0.18f : 1f - k * 0.16f;
                    var img = UiKit.Box("Copy", rt, new Color(shade, shade, shade, shown == 0 ? 0.35f : 1f));
                    img.sprite = photo; img.preserveAspect = true;
                    UiKit.At(img.rectTransform, cw - ps - 14 - k * 10, top + (3 - k) * 5, ps, ps);
                }
            }
            else
                for (int k = 0; k < 4; k++)
                {
                    var c = k < shown ? look : new Color(1, 1, 1, 0.06f);
                    UiKit.At(UiKit.Box("Copy", rt, c).rectTransform, cw - 20 - (4 - k) * 20, 14, 14, 36);
                }
            info.SetAsLastSibling(); // the words over the photo's edge, never under it
            int dst = _s.Dst(it.Id);
            if (dst > 0)
                UiKit.At(UiKit.LabelPx("Held", rt, $"×{dst}", 26, UiKit.Teal, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform, 16, 12, 90, 40);

            var click = rt.gameObject.AddComponent<ShopCardInput>();
            int idx = i;
            click.OnEnter = () => { if (_s.Pick(idx)) Render(); };
            click.OnClick = right => { _s.Pick(idx); if (right) PutBack(idx); else Take(idx); };
        }

        // ---------- actions ----------

        void Take(int i)
        {
            var (ok, say) = _s.Take(i);
            if (!ok) { if (say != null) { Toast(say); Say(say); } Render(); return; }
            Say(say);
            TactileAudio.Play(TactileAudio.Lift, 0.5f);
            Render();
            Bump(i, true);
        }

        void PutBack(int i)
        {
            var (ok, say) = _s.PutBack(i);
            if (!ok) return;
            Say(say);
            TactileAudio.Play(TactileAudio.Drop, 0.45f);
            Render();
            Bump(i, false);
        }

        /// <summary>The card a copy was taken from lifts and settles; the one it went back to drops and settles.</summary>
        void Bump(int i, bool up)
        {
            if (AiOn.Rendering.AtmosphereDirector.ReduceMotion || i < 0 || i >= _s.Items.Count) return;
            var card = _shelf.Find("Card_" + _s.Items[i].Id) as RectTransform;
            if (!card) return;
            var basePos = card.anchoredPosition;
            Tween.Run(card.gameObject, 0.3f, k =>
            {
                if (!card) return;
                float off = (up ? 8f : -6f) * Mathf.Sin(k * Mathf.PI) * (1 - k * 0.4f);
                card.anchoredPosition = basePos + new Vector2(0, off);
            }, () => { if (card) card.anchoredPosition = basePos; }, "bump");
        }

        void Say(string text) { if (_status) Readability.SetExact(_status, text ?? ""); } // the original's live-region announcement, shown

        void Toast(string text)
        {
            Readability.SetExact(_toastText, text);
            float w = Mathf.Min(1000, Mathf.Ceil(_toastText.preferredWidth) + 52);
            _toast.anchorMin = _toast.anchorMax = new Vector2(0.5f, 1);
            _toast.pivot = new Vector2(0.5f, 0.5f);
            _toast.anchoredPosition = new Vector2(-(BasketW + 24) / 2f, -H * 0.42f); // over the shelf, not the basket
            _toast.sizeDelta = new Vector2(w, 60);
            _toast.sizeDelta = new Vector2(w, Mathf.Max(60, Ph(_toastText) + 20));
            _toast.SetAsLastSibling();
            _toast.gameObject.SetActive(true);
            _toastUntil = Time.unscaledTime + 1.6f;
        }

        // ---------- keys ----------

        protected override void Update()
        {
            if (_s == null) return;
            if (_toast && _toast.gameObject.activeSelf && Time.unscaledTime > _toastUntil) _toast.gameObject.SetActive(false);
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject) EventSystem.current.SetSelectedGameObject(null);
            if (Time.unscaledTime - OpenedAt < 0.2f) return; // the key that opened the shelf
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { Finish(null); return; }
            if (kb.rightArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            {
                var say = _s.Step(kb.rightArrowKey.wasPressedThisFrame ? 1 : -1);
                if (say != null) Say(say);
                Render();
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Take(_s.Sel);
            else if (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) PutBack(_s.Sel);
        }
    }

    /// <summary>Hover selects a card; left click takes, right click puts back (grab3d.js pointer handling).</summary>
    public class ShopCardInput : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler
    {
        public Action OnEnter;
        public Action<bool> OnClick;

        public void OnPointerEnter(PointerEventData e) => OnEnter?.Invoke();

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) OnClick?.Invoke(false);
            else if (e.button == PointerEventData.InputButton.Right) OnClick?.Invoke(true);
        }
    }
}

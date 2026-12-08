// The story card's frame: header band (icon, kind, a short meta or a stamp), title, the body blocks (CardBody), and the
// actions pinned under them. A body taller than the screen allows scrolls inside the card (wheel, arrows, page keys,
// the pad's right stick, the "더 보기 ▼" button) while the actions stay where they are. The blocks stagger in; under
// 움직임 줄이기 they are simply there. StoryOverlay.Card owns the flow (keys, speech, the result); this class only builds.
using System.Collections.Generic;
using AiOn.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI.Readable
{
    sealed class CardView
    {
        /// <summary>The card's width, its side padding, and the row its actions are laid out in (Width - 2 * PadX).</summary>
        public const float Width = 900, PadX = 40, RowWidth = Width - PadX * 2;
        /// <summary>The tallest a body is drawn before it scrolls; in a staged scene the card is a lower-third plate.</summary>
        public const float MaxBody = 860, MaxBodyStaged = 400, MinBody = 180, ScreenMargin = 40;
        public const string MoreText = "더 보기 ▼";

        public CardSkin Skin;
        public RectTransform Shade, Box, Content, Actions;
        RectTransform _wrap, _view;
        LayoutElement _wrapSize;
        ScrollRect _scroll;
        RevealGroup _reveal;
        bool _hasBody;
        float _bottom = -1, _maxBody = MaxBody;

        /// <summary>The blocks are still coming in: the confirm key shows them all first.</summary>
        public bool RevealPending => _reveal && !_reveal.Done;
        public void CompleteReveal() { if (_reveal) _reveal.Complete(); }
        public bool Scrolls => _scroll;

        /// <summary>
        /// Builds the card. Nothing half-built is ever left on screen: if the frame cannot be built, what was made of it
        /// (the shade that takes every click) is destroyed before the error goes on to the caller.
        /// </summary>
        public static CardView Build(RectTransform root, CardOptions o, string kindLabel, bool staged, bool cinematic, bool reduceMotion)
        {
            var v = new CardView { Skin = CardSkins.Of(o.Kind) };
            try { v.Frame(root, o, kindLabel, staged, cinematic, reduceMotion); }
            catch { v.Destroy(); throw; }
            return v;
        }

        /// <summary>A decoration that fails is logged and left out: the card's words and buttons matter more.</summary>
        static void Safe(System.Action draw)
        {
            try { draw(); } catch (System.Exception e) { Debug.LogException(e); }
        }

        void Frame(RectTransform root, CardOptions o, string kindLabel, bool staged, bool cinematic, bool reduceMotion)
        {
            var skin = Skin;
            var v = this;
            bool decision = o.Kind == "decision";

            // a staged scene shows through: no dim, but the plate still takes the clicks meant for it and nothing behind
            var shade = UiKit.Box("CardShade", root, staged ? new Color(0, 0, 0, 0) : UiKit.ModalShade, raycast: true);
            v.Shade = shade.rectTransform; UiKit.Fill(v.Shade);

            var boxImg = UiKit.Box("Card", v.Shade, skin.Bg);
            var box = v.Box = boxImg.rectTransform;
            if (staged || skin.LowerThird)
            {
                v._bottom = staged ? (cinematic ? 126 : 70) : 104;
                box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0);
                box.anchoredPosition = new Vector2(0, v._bottom);
                if (staged) v._maxBody = MaxBodyStaged;
            }
            else box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(Width, 10);
            ReadableUi.Col(box, 0, 0, 0, 0, 0);
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UiAppear.On(box.gameObject, 0f, slide: true, duration: decision ? 0.3f : 0.22f); // every card fades and slides up

            ReadableUi.Fixed(UiKit.Box("Edge", box, skin.Accent), -1, 3); // the kind's colour along the top edge
            bool metaShown = false;
            Safe(() => v.Header(box, o, kindLabel, out metaShown));

            var head = UiKit.Rect("Head", box);
            // one clear heading (the skin's title size), then the meta as a quieter secondary line under it
            ReadableUi.Col(head, (int)PadX, (int)PadX, 22, 4, 10);
            UiKit.LabelPx("Title", head, o.Title ?? "", skin.TitleSize, skin.Ink, style: FontStyle.Bold).lineSpacing = 1.1f;
            if (!metaShown && !string.IsNullOrEmpty(o.Meta)) UiKit.LabelPx("Meta", head, o.Meta, Readability.Body, skin.Dim);

            // the body: a column inside a viewport, so it can scroll without moving the header or the actions
            v._wrap = UiKit.Rect("Body", box);
            v._wrapSize = ReadableUi.Element(v._wrap);
            v._view = UiKit.Rect("View", v._wrap); UiKit.Fill(v._view, 0, 0);
            v.Content = UiKit.Rect("Content", v._view);
            v.Content.anchorMin = new Vector2(0, 1); v.Content.anchorMax = new Vector2(1, 1); v.Content.pivot = new Vector2(0.5f, 1);
            v.Content.offsetMin = new Vector2(PadX, 0); v.Content.offsetMax = new Vector2(-PadX, 0);
            float inner = RowWidth;
            int pad = 0;
            if (skin.Bubble)
            {
                var bubble = v.Content.gameObject.AddComponent<Image>();
                bubble.color = skin.BubbleBg; bubble.raycastTarget = false; HudTheme.Round(bubble);
                pad = 24; inner -= pad * 2;
            }
            ReadableUi.Col(v.Content, pad, pad, skin.Bubble ? 20 : 18, skin.Bubble ? 22 : 8, CardBody.BlockGap);
            v.Content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // only 루머 해부 writes its size tags at the 글자 크기 setting (RumorAnatomy.Px): for every other card small print
            // is 20 px or under as written, whatever the setting
            bool prescaled = o.Kind == "anatomy";
            var items = new List<GameObject>();
            try
            {
                CardBody.Build(v.Content, ReadableText.Classify(o.Body, prescaled ? TextScaler.Scale : 1f), skin, inner, prescaled, items);
            }
            catch (System.Exception e)
            {
                // the blocks could not be drawn: the paragraphs as the story wrote them, one under another
                Debug.LogException(e);
                for (int i = v.Content.childCount - 1; i >= 0; i--)
                {
                    var half = v.Content.GetChild(i).gameObject;
                    half.SetActive(false); // out of this frame's layout too (Destroy waits for the end of the frame)
                    Object.Destroy(half);
                }
                items.Clear();
                foreach (var p in o.Body ?? new List<string>())
                    if (!string.IsNullOrWhiteSpace(p))
                    {
                        string text = skin.Paper ? ReadableText.StripColor(p) : p;
                        items.Add(ReadableUi.RawPx("Body", v.Content, prescaled ? text : ReadableText.ScaleSizes(text, TextScaler.Scale), CardBody.BodySize, skin.Ink).gameObject);
                    }
            }
            v._hasBody = items.Count > 0;
            v._wrap.gameObject.SetActive(v._hasBody);
            if (v._hasBody && !reduceMotion && items.Count > 1) v._reveal = RevealGroup.On(v.Content.gameObject, items, 0.08f);

            v.Actions = UiKit.Rect("ActionsWrap", box);
            ReadableUi.Col(v.Actions, (int)PadX, (int)PadX, 20, 30, 10);

            if (skin.Pin) Safe(() => Pin(box));
        }

        void Header(RectTransform box, CardOptions o, string kindLabel, out bool metaShown)
        {
            var skin = Skin;
            var band = UiKit.Box("Header", box, skin.HeaderBg).rectTransform;
            ReadableUi.Row(band, (int)PadX, (int)PadX, 12, 12, 12, TextAnchor.MiddleLeft);
            float iconSize = Mathf.Round(24 * ReadableUi.Grow);
            ReadableUi.Fixed(IconView.Make("Icon", band, skin.Icon, iconSize, skin.Accent), iconSize, iconSize);
            if (!string.IsNullOrEmpty(kindLabel))
            {
                if (skin.RedTag)
                {
                    // the broadcast's tag: the kind in white on a red deep enough for white letters
                    var tag = ReadableUi.Rounded("KindTag", band, Color.Lerp(skin.Accent, Color.black, 0.18f));
                    ReadableUi.Row(tag, 12, 12, 4, 5, 0, TextAnchor.MiddleCenter);
                    UiKit.LabelPx("Kind", tag.transform, kindLabel, Readability.Small, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                }
                else UiKit.LabelPx("Kind", band, kindLabel, Readability.Small, skin.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            ReadableUi.Flex(UiKit.Rect("Space", band));
            metaShown = skin.MetaInHeader && !string.IsNullOrEmpty(o.Meta) && ReadableText.VisibleLength(o.Meta) <= CardSkins.HeaderMetaMax;
            if (metaShown) UiKit.LabelPx("Meta", band, o.Meta, Readability.Small, skin.Dim, TextAnchor.MiddleRight);
            if (skin.Stamp) Stamp(band, CardSkins.StampWord, skin);
        }

        /// <summary>A rubber stamp: an outlined word, a little askew.</summary>
        static void Stamp(Transform parent, string word, CardSkin skin)
        {
            var outer = ReadableUi.Rounded("Stamp", parent, skin.Accent);
            var inner = ReadableUi.Rounded("In", outer.transform, skin.HeaderBg);
            UiKit.Fill(inner.rectTransform, 2, 2);
            var label = ReadableUi.RawPx("Word", outer.transform, word, Readability.Meta, skin.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Fill(label.rectTransform);
            ReadableUi.Fixed(outer, Mathf.Ceil(label.preferredWidth) + 28, Mathf.Max(28, Mathf.Ceil(label.preferredHeight) + 8));
            outer.rectTransform.localRotation = Quaternion.Euler(0, 0, -5f);
        }

        /// <summary>The pin that holds the paper sheet: a red head over the top edge.</summary>
        static void Pin(RectTransform box)
        {
            var shadow = UiKit.Box("PinShadow", box, new Color(0, 0, 0, 0.25f));
            var head = UiKit.Box("Pin", box, UiKit.Red);
            var shine = UiKit.Box("Shine", head.transform, new Color(1, 1, 1, 0.45f));
            foreach (var (img, y, d) in new[] { (shadow, 2f, 24f), (head, 5f, 22f) })
            {
                img.sprite = HudDraw.DiscSprite;
                ReadableUi.Element(img).ignoreLayout = true;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0, y); rt.sizeDelta = new Vector2(d, d);
            }
            shine.sprite = HudDraw.DiscSprite;
            var sr = shine.rectTransform;
            sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(0.5f, 0.5f); sr.anchoredPosition = new Vector2(-4, 4); sr.sizeDelta = new Vector2(7, 7);
        }

        // ------------------------------------------------------------------ height: fit, or scroll inside the card

        /// <summary>
        /// Sizes the body to its text; when the card would be taller than the screen leaves room for (rootHeight: the
        /// canvas height), the body takes what room there is and scrolls. Safe to call again (the next frame, after a
        /// text-size change).
        /// </summary>
        public void Fit(float rootHeight)
        {
            if (!Box) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(Box);
            float contentH = 0;
            if (_hasBody)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(Content);
                contentH = Mathf.Ceil(LayoutUtility.GetPreferredHeight(Content));
            }
            SetBody(contentH);
            LayoutRebuilder.ForceRebuildLayoutImmediate(Box);
            float other = LayoutUtility.GetPreferredHeight(Box) - contentH;
            float room = rootHeight - other - (_bottom >= 0 ? _bottom + ScreenMargin : ScreenMargin * 2);
            float max = Mathf.Max(MinBody, Mathf.Min(_maxBody, room));
            if (_hasBody && contentH > max + 1f)
            {
                EnsureScroll();
                SetBody(max);
                LayoutRebuilder.ForceRebuildLayoutImmediate(Box);
            }
        }

        void SetBody(float h) { _wrapSize.minHeight = h; _wrapSize.preferredHeight = h; _wrapSize.flexibleHeight = 0; }

        void EnsureScroll()
        {
            if (_scroll) return;
            var catcher = _view.gameObject.AddComponent<Image>(); // the wheel needs something under the pointer
            catcher.color = new Color(0, 0, 0, 0); catcher.raycastTarget = true;
            _view.gameObject.AddComponent<RectMask2D>();
            _scroll = _view.gameObject.AddComponent<ScrollRect>();
            _scroll.content = Content; _scroll.viewport = _view; _scroll.horizontal = false;
            _scroll.scrollSensitivity = 36; _scroll.movementType = ScrollRect.MovementType.Clamped;
            ScrollCue.Attach(_scroll, Skin.Flat, 56); // thin scrollbar and a fade at the bottom edge
            if (Skin.Paper && _scroll.verticalScrollbar)
            {
                // the cue's white bar is made for dark panels: on the paper sheet it is drawn in ink
                var bar = _scroll.verticalScrollbar;
                if (bar.targetGraphic) bar.targetGraphic.color = new Color(0, 0, 0, 0.4f);
                if (bar.TryGetComponent(out Image track)) track.color = new Color(0, 0, 0, 0.08f);
            }

            // "더 보기 ▼": says there is more, and pages down when clicked
            var plate = ReadableUi.Rounded("More", _wrap, Skin.Paper ? Skin.Ink : HudTheme.SlateDense, raycast: true);
            var label = ReadableUi.RawPx("Text", plate.transform, MoreText, Readability.Small, Skin.Paper ? Skin.Bg : HudTheme.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Fill(label.rectTransform);
            var pr = plate.rectTransform;
            pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 0);
            pr.anchoredPosition = new Vector2(0, 8);
            pr.sizeDelta = new Vector2(Mathf.Ceil(label.preferredWidth) + 36, Mathf.Max(36, Mathf.Ceil(label.preferredHeight) + 14));
            var button = plate.gameObject.AddComponent<Button>();
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            button.onClick.AddListener(() => ScrollBy(_view.rect.height * 0.8f));
            var cue = _wrap.gameObject.AddComponent<MoreCue>();
            cue.Scroll = _scroll; cue.Plate = plate.gameObject;
        }

        /// <summary>Scrolls the body down by px (up when negative), within its ends.</summary>
        public void ScrollBy(float px)
        {
            if (!_scroll || !Content) return;
            float max = Mathf.Max(0, Content.rect.height - _view.rect.height);
            var p = Content.anchoredPosition;
            p.y = Mathf.Clamp(p.y + px, 0, max);
            Content.anchoredPosition = p;
            _scroll.velocity = Vector2.zero;
        }

        /// <summary>
        /// Keyboard and pad scrolling for a body that scrolls: Page Up / Page Down and the pad's right stick always; the
        /// up and down arrows and the d-pad too, unless the card's buttons use them for focus (a decision whose body
        /// does not scroll).
        /// </summary>
        public void ScrollInput(Keyboard kb, Gamepad pad, bool arrowsTaken, float dt)
        {
            if (!_scroll) return;
            float page = _view.rect.height * 0.85f, held = 0;
            if (kb != null)
            {
                if (kb.pageDownKey.wasPressedThisFrame) ScrollBy(page);
                if (kb.pageUpKey.wasPressedThisFrame) ScrollBy(-page);
                if (!arrowsTaken) held += (kb.downArrowKey.isPressed ? 1 : 0) - (kb.upArrowKey.isPressed ? 1 : 0);
            }
            if (pad != null)
            {
                held -= pad.rightStick.ReadValue().y;
                if (!arrowsTaken) held += (pad.dpad.down.isPressed ? 1 : 0) - (pad.dpad.up.isPressed ? 1 : 0);
            }
            if (Mathf.Abs(held) > 0.2f) ScrollBy(Mathf.Clamp(held, -1, 1) * 720f * dt);
        }

        public void Destroy() { if (Shade) Object.Destroy(Shade.gameObject); }
    }

    /// <summary>Shows the "더 보기 ▼" plate while the body has more below the view.</summary>
    sealed class MoreCue : MonoBehaviour
    {
        public ScrollRect Scroll;
        public GameObject Plate;

        void LateUpdate()
        {
            if (!Scroll || !Plate || !Scroll.content || !Scroll.viewport) return;
            float rest = Scroll.content.rect.height - Scroll.viewport.rect.height - Scroll.content.anchoredPosition.y;
            bool on = rest > 12f;
            if (Plate.activeSelf != on) Plate.SetActive(on);
        }
    }

    /// <summary>
    /// A card's action buttons, in rows that wrap inside the card: one right-aligned line when they fit, otherwise an even
    /// grid; a decision is one row of equal halves that light up under focus. An action's Hint is a consequence tag under
    /// its label. Buttons grow with their text (a long label at 글자 크기 150 % wraps, it is never cut).
    /// </summary>
    sealed class CardActions
    {
        sealed class Entry
        {
            public Image Bg, TagBg;
            public GameObject Ring;
            public Text Label, Tag;
            public RectTransform Rt, Col;
        }

        readonly List<Entry> _buttons = new();
        readonly List<RectTransform> _rows = new();
        CardSkin _skin;
        bool _decision;
        Color _idle;
        static readonly Color DarkInk = new(0.04f, 0.08f, 0.08f);

        /// <summary>The focused action of a decision (-1: none yet, so Enter does nothing).</summary>
        public int Focus = -1;

        public static CardActions Build(RectTransform host, List<CardAction> actions, CardSkin skin, bool decision, System.Action<int> onClick, System.Action<int> onHover)
        {
            var v = new CardActions { _skin = skin, _decision = decision, _idle = ScreenDecor.Over(skin.Flat, UiKit.Teal, 0.16f) };
            bool hints = actions.Exists(a => !string.IsNullOrEmpty(a.Hint));
            if (decision) UiKit.Height(UiKit.Rect("Gap", host), 4); // a clear breath before the choice
            const float rowWidth = CardView.RowWidth, gap = 12;
            float grow = ReadableUi.Grow;
            // a label at Readability.Button (24 px: about 24 px a syllable), a hint at Small (20 px)
            float Natural(CardAction a) => Mathf.Min(rowWidth, Mathf.Max(160, 48 + Mathf.Max(a.Label.Length, (a.Hint?.Length ?? 0) * 0.85f) * 26 * grow));
            float total = -gap; foreach (var a in actions) total += gap + Natural(a);
            bool grid = decision || total > rowWidth;
            int perRow = actions.Count;
            if (grid && !decision) { int rows = Mathf.CeilToInt(total / rowWidth); perRow = Mathf.CeilToInt(actions.Count / (float)rows); }
            float cellW = grid ? (rowWidth - gap * (perRow - 1)) / perRow : 0;
            RectTransform row = null; int inRow = 0;
            for (int i = 0; i < actions.Count; i++)
            {
                var a = actions[i];
                float w = grid ? cellW : Natural(a);
                if (!row || inRow >= perRow)
                {
                    row = UiKit.Rect("Actions", host);
                    var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                    h.spacing = gap; h.childAlignment = grid ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight; h.childControlWidth = false; h.childControlHeight = false;
                    h.childForceExpandWidth = false; h.childForceExpandHeight = false;
                    v._rows.Add(row);
                    inRow = 0;
                }
                inRow++;
                bool primary = a.Primary && !decision;
                var ink = primary ? DarkInk : skin.GhostInk;
                var bg = UiKit.Box("Action", row, primary ? UiKit.Teal : decision ? v._idle : skin.Ghost, raycast: true);
                var b = bg.gameObject.AddComponent<Button>();
                var colors = b.colors; colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f); colors.pressedColor = new Color(0.85f, 0.85f, 0.85f); b.colors = colors;
                bg.rectTransform.sizeDelta = new Vector2(w, 60);
                var col = UiKit.Rect("Col", bg.transform); UiKit.Fill(col, 14, 8);
                var cv = ReadableUi.Col(col, 0, 0, 0, 0, 6, stretch: false);
                cv.childAlignment = TextAnchor.MiddleCenter;
                var e = new Entry { Bg = bg, Rt = bg.rectTransform, Col = col };
                // the keyboard's or the pad's focus on a card that is not a decision: a bar along the button's foot
                var ring = UiKit.Box("Focus", bg.transform, primary ? DarkInk : skin.Accent).rectTransform;
                ring.anchorMin = new Vector2(0, 0); ring.anchorMax = new Vector2(1, 0); ring.pivot = new Vector2(0.5f, 0);
                ring.offsetMin = new Vector2(10, 4); ring.offsetMax = new Vector2(-10, 8);
                e.Ring = ring.gameObject; e.Ring.SetActive(false);
                e.Label = UiKit.LabelPx("Text", col, a.Label, Readability.Button, decision && !skin.Paper ? UiKit.Ink : ink, TextAnchor.MiddleCenter, hints ? FontStyle.Bold : FontStyle.Normal);
                e.Label.lineSpacing = 1.1f;
                if (!string.IsNullOrEmpty(a.Hint))
                {
                    // the consequence, as a small tag under the label
                    e.TagBg = ReadableUi.Rounded("Hint", col, primary ? new Color(0, 0, 0, 0.16f) : ScreenDecor.Over(skin.Flat, skin.Paper ? Color.black : Color.white, 0.10f));
                    ReadableUi.Row(e.TagBg, 12, 12, 4, 5, 0, TextAnchor.MiddleCenter);
                    e.Tag = UiKit.LabelPx("Text", e.TagBg.transform, a.Hint, Readability.Small, primary ? new Color(0.07f, 0.23f, 0.21f) : skin.Dim, TextAnchor.MiddleCenter);
                }
                int index = i;
                b.onClick.AddListener(() => onClick(index));
                var trig = bg.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var entry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                entry.callback.AddListener(_ => onHover(index)); // the pointer focuses too, so the button about to be clicked lights up
                trig.triggers.Add(entry);
                v._buttons.Add(e);
            }
            // every button as tall as the tallest needs (60 plain, 70 a decision, 92 with a hint line, more when text wraps)
            float need = hints ? 92 : decision ? 70 : 60;
            foreach (var e in v._buttons)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(e.Col);
                need = Mathf.Max(need, Mathf.Ceil(LayoutUtility.GetPreferredHeight(e.Col)) + 24);
            }
            foreach (var e in v._buttons) e.Rt.sizeDelta = new Vector2(e.Rt.sizeDelta.x, need);
            foreach (var r in v._rows) UiKit.Height(r, need + 6);
            v.Paint();
            return v;
        }

        /// <summary>
        /// A decision's focus: the focused button fills with teal, the others wait in a faint tint. Any other card: a bar
        /// along the foot of the focused button (moved by Tab, the left and right arrows or the pad; until it is moved,
        /// the keyboard's Enter takes the primary one as before).
        /// </summary>
        public void Paint()
        {
            if (!_decision)
            {
                for (int i = 0; i < _buttons.Count; i++)
                    if (_buttons[i].Ring && _buttons[i].Ring.activeSelf != (i == Focus)) _buttons[i].Ring.SetActive(i == Focus);
                return;
            }
            for (int i = 0; i < _buttons.Count; i++)
            {
                var e = _buttons[i];
                bool on = i == Focus;
                e.Bg.color = on ? UiKit.Teal : _idle;
                e.Label.color = on ? DarkInk : _skin.Paper ? _skin.GhostInk : UiKit.Ink;
                if (e.TagBg)
                {
                    e.TagBg.color = on ? new Color(0, 0, 0, 0.16f) : ScreenDecor.Over(_skin.Flat, Color.white, 0.10f);
                    e.Tag.color = on ? new Color(0.07f, 0.23f, 0.21f) : _skin.Dim;
                }
            }
        }
    }
}

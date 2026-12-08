// The talk box and the choice list as views. The talk box: a speaker plate tinted by whose voice it is (TalkLook), the
// line typed out a letter at a time (TalkTyper; the box is sized from the whole line first, so nothing jumps), the
// "i / n" counter as pips. The choices: rows with a key cap (the number that picks it), an icon chosen from the label's
// words, and the note (TalkChoice.Why) as a consequence tag. In a staged scene (StagePresentation) the box is a slim
// subtitle plate and the choices are chips beside the thing they are about. StoryOverlay owns the flow and the keys.
using System.Collections.Generic;
using AiOn.Story;
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI.Readable
{
    /// <summary>Types a Text's line out on unscaled time (TalkReveal); Complete() shows the rest at once.</summary>
    public sealed class TalkTyper : MonoBehaviour
    {
        Text _text;
        string _full, _seen;
        float _t;
        int _shown;

        public bool Typing { get; private set; }

        public void Begin(Text text, string full)
        {
            _text = text; _full = full ?? ""; _seen = ReadableText.Strip(_full);
            _t = 0; _shown = 0;
            Typing = _seen.Length > 1;
            _text.text = Typing ? ReadableText.Reveal(_full, 0) : _full;
        }

        public void Complete()
        {
            if (!Typing) return;
            Typing = false;
            if (_text) _text.text = _full;
        }

        void Update()
        {
            if (!Typing) return;
            _t += Time.unscaledDeltaTime;
            int n = TalkReveal.Count(_seen, _t);
            if (n >= _seen.Length) { Complete(); return; }
            if (n == _shown) return;
            _shown = n;
            if (_text) _text.text = ReadableText.Reveal(_full, n);
        }
    }

    sealed class TalkView
    {
        /// <summary>
        /// The box: 1080 wide at the bottom of the screen, as tall as its line needs (never under 140). With 40 px sides the
        /// line is 1000 px: about 41 syllables at 26 px (primary reading size), inside the 30-42 a line reads comfortably at.
        /// </summary>
        public const float Width = 1080, Bottom = 50, MinH = 140, MaxH = 600, PadX = 40;
        /// <summary>The talk line, the speaker and the role (px, UiKit.LabelPx); the staged plate's line and name.</summary>
        public const int LineSize = Readability.Read + 1, SpeakerSize = 30, RoleSize = Readability.Body, StagedLineSize = 26, StagedSpeakerSize = Readability.Read - 1;
        /// <summary>The staged plate: narrower, lower, lighter.</summary>
        public const float StagedWidth = 1040, StagedBottom = 64, StagedBottomCinematic = 124, StagedMinH = 96;
        static readonly Color BoxBg = new(0.04f, 0.06f, 0.07f, 0.97f);

        public RectTransform Box;
        public Text Line, Cue;
        public TalkTyper Typer;
        /// <summary>The accent that numbers and units in a line are set in (#rrggbb): amber, or the paper skin's dark ink.</summary>
        public string EmphasisHex = "#f2b33d";
        Text _count;
        readonly List<Image> _pips = new();
        Color _accent;
        float _width, _minH, _lineTop, _lineW;

        /// <summary>
        /// The talk box. If the full view cannot be built, what was made of it is destroyed, the error is logged and the
        /// bare box (name, line, counter) takes its place: the story goes on.
        /// </summary>
        public static TalkView Build(RectTransform root, TalkOptions o, int lines, bool staged, bool cinematic)
        {
            var v = new TalkView();
            try { v.Full(root, o, lines, staged, cinematic); return v; }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                if (v.Box) { v.Box.gameObject.SetActive(false); Object.Destroy(v.Box.gameObject); }
            }
            v = new TalkView();
            v.Plain(root, o);
            return v;
        }

        void Plain(RectTransform root, TalkOptions o)
        {
            _accent = UiKit.Teal; _width = Width; _minH = MinH; _lineTop = 76; _lineW = Width - PadX * 2;
            Box = UiKit.Box("Talk", root, BoxBg).rectTransform;
            Box.anchorMin = Box.anchorMax = Box.pivot = new Vector2(0.5f, 0);
            Box.anchoredPosition = new Vector2(0, Bottom);
            Box.sizeDelta = new Vector2(Width, MinH);
            UiKit.At(UiKit.LabelPx("Speaker", Box, o.Speaker ?? "", SpeakerSize, UiKit.Teal, style: FontStyle.Bold).rectTransform, PadX, 22, Width - 300, 44);
            _count = UiKit.LabelPx("Count", Box, "", Readability.Small, UiKit.Dim, TextAnchor.UpperRight);
            UiKit.At(_count.rectTransform, Width - PadX - 210, 24, 210, 30);
            Tail(PadX, LineSize, UiKit.Ink, UiKit.Dim);
        }

        /// <summary>The "계속" mark and the line with its typer: the parts StoryOverlay drives.</summary>
        void Tail(float padX, int lineSize, Color ink, Color dim)
        {
            // the "계속" mark, bottom right, while the box waits for the advance key (StoryOverlay.Advance shows and blinks it)
            Cue = UiKit.LabelPx("Continue", Box, ContinueCue.Text, Readability.Small, dim, TextAnchor.LowerRight);
            var cueRt = Cue.rectTransform;
            cueRt.anchorMin = cueRt.anchorMax = cueRt.pivot = new Vector2(1, 0); cueRt.anchoredPosition = new Vector2(-padX, CueBottom); cueRt.sizeDelta = new Vector2(260, 26);
            Cue.raycastTarget = false;
            Cue.horizontalOverflow = HorizontalWrapMode.Overflow; Cue.verticalOverflow = VerticalWrapMode.Overflow; // a larger 글자 크기 grows it up and left
            Cue.gameObject.SetActive(false);

            Line = UiKit.LabelPx("Line", Box, "", lineSize, ink); // wrapped at 1.15 line spacing
            UiKit.At(Line.rectTransform, padX, _lineTop, _lineW, 40);
            Typer = Line.gameObject.AddComponent<TalkTyper>();
        }

        void Full(RectTransform root, TalkOptions o, int lines, bool staged, bool cinematic)
        {
            var v = this;
            var voice = TalkLook.Voice(o.Speaker, o.Role, o.Tone);
            var look = staged ? StageLook.Of(StagePresentation.ShownSkin) : null;
            // on a light plate every voice takes the skin's own dark accent: the pale voice colours do not hold on paper
            v._accent = staged && (look.Light || voice == TalkVoice.Person) ? look.Accent : ReadableUi.Rgb(TalkLook.Hex(voice), UiKit.Teal);
            v._width = staged ? StagedWidth : Width;
            v._minH = staged ? StagedMinH : MinH;
            if (staged && look.Light) v.EmphasisHex = ReadableUi.Hex(look.Accent);
            float padX = staged ? 32 : PadX, top = staged ? 16 : 22;
            Color ink = staged ? look.Ink : UiKit.Ink, dim = staged ? look.Dim : UiKit.Dim;

            var bg = UiKit.Box("Talk", root, staged ? look.Plate : BoxBg);
            if (staged) HudTheme.Round(bg);
            var box = v.Box = bg.rectTransform;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0);
            box.anchoredPosition = new Vector2(0, staged ? (cinematic ? StagedBottomCinematic : StagedBottom) : Bottom);
            box.sizeDelta = new Vector2(v._width, v._minH);

            if (!staged)
            {
                // whose voice: a bar of its colour down the left edge
                var bar = UiKit.Box("Accent", box, v._accent).rectTransform;
                bar.anchorMin = new Vector2(0, 0); bar.anchorMax = new Vector2(0, 1); bar.pivot = new Vector2(0, 0.5f);
                bar.offsetMin = Vector2.zero; bar.offsetMax = new Vector2(5, 0);
            }

            // A miss (the explanation after a wrong pick) is amber with a △.
            bool miss = o.Tone == "miss";
            float nameW = v._width - 300;
            // the speaker plate: the name on a chip tinted with the voice's colour
            Color under = staged ? look.Plate : BoxBg; under.a = 1;
            Image plate = string.IsNullOrEmpty(o.Speaker) ? null : ReadableUi.Rounded("SpeakerPlate", box, ScreenDecor.Over(under, v._accent, 0.16f));
            var speaker = UiKit.LabelPx("Speaker", box, (miss ? "△ " : "") + (o.Speaker ?? ""), staged ? StagedSpeakerSize : SpeakerSize, v._accent, style: FontStyle.Bold);
            UiKit.At(speaker.rectTransform, padX, top, nameW, 40);
            float sh = Mathf.Max(staged ? 32 : 40, Mathf.Ceil(speaker.preferredHeight)); // a larger 글자 크기 pushes the rest down, it does not overlap it
            UiKit.At(speaker.rectTransform, padX, top, nameW, sh);
            float plateW = plate ? Mathf.Min(nameW, Mathf.Ceil(speaker.preferredWidth)) + 24 : 0;
            if (plate) UiKit.At(plate.rectTransform, padX - 12, top - 3, plateW, sh + 4);
            bool hasRole = !string.IsNullOrEmpty(o.Role);
            var role = UiKit.LabelPx("Role", box, o.Role ?? "", staged ? Readability.Small : RoleSize, dim);
            role.gameObject.SetActive(hasRole);
            float rh = 0;
            if (staged)
            {
                // one row: the role sits after the name
                float x = padX + Mathf.Min(nameW * 0.6f, Mathf.Ceil(speaker.preferredWidth)) + (plate ? 26 : 14);
                UiKit.At(role.rectTransform, x, top + 3, v._width - x - 240, sh);
                role.alignment = TextAnchor.UpperLeft;
            }
            else
            {
                UiKit.At(role.rectTransform, padX, top + sh + 4, nameW, 30);
                rh = hasRole ? Mathf.Max(30, Mathf.Ceil(role.preferredHeight)) : 0;
                UiKit.At(role.rectTransform, padX, top + sh + 4, nameW, Mathf.Max(30, rh));
            }
            v._lineTop = staged ? top + sh + 10 : hasRole ? top + sh + rh + 14 : top + sh + 14; // 110 with a role, 76 without (at 글자 크기 100 %)
            v._lineW = v._width - padX * 2;

            v._count = UiKit.LabelPx("Count", box, "", staged ? Readability.Meta : Readability.Small, dim, TextAnchor.UpperRight);
            UiKit.At(v._count.rectTransform, v._width - padX - 210, top + 2, 210, 30);
            if (TalkLook.Pips(lines))
            {
                const float d = 8, step = 15;
                var row = UiKit.Rect("Pips", box);
                float w = (lines - 1) * step + d;
                UiKit.At(row, v._width - padX - w, top + 10, w, d);
                for (int i = 0; i < lines; i++)
                {
                    var pip = UiKit.Box("Pip", row, new Color(1, 1, 1, 0.18f));
                    pip.sprite = HudDraw.DiscSprite;
                    UiKit.At(pip.rectTransform, i * step, 0, d, d);
                    v._pips.Add(pip);
                }
            }

            Tail(padX, staged ? StagedLineSize : LineSize, ink, dim);
        }

        /// <summary>
        /// Shows line index of count: the box is sized from the whole line, the counter moves on, and with type the line
        /// then types itself out. progress: TalkOptions.Progress, shown when the talk has one line.
        /// </summary>
        /// <summary>The "계속" mark's distance from the box's bottom edge.</summary>
        const float CueBottom = 14;

        public void Show(int index, int count, string text, bool waits, string progress, bool type)
        {
            Typer.Complete();
            text = Readability.Rich(text ?? "", Line.color); // its own size tags lifted, old greys brightened (once, on the line as given)
            Line.text = text;
            float lh = Mathf.Ceil(Line.preferredHeight);
            Line.rectTransform.sizeDelta = new Vector2(_lineW, lh);
            // the mark sized to its words (it grows with 글자 크기); the box keeps a clear row for it under the line
            float cueH = 26;
            if (Cue)
            {
                cueH = Mathf.Max(26, Mathf.Ceil(Cue.preferredHeight));
                Cue.rectTransform.sizeDelta = new Vector2(Mathf.Max(200, Mathf.Ceil(Cue.preferredWidth) + 4), cueH);
            }
            float under = waits ? CueBottom + cueH + 12 : 32;
            Box.sizeDelta = new Vector2(_width, Mathf.Clamp(_lineTop + lh + under, _minH, MaxH)); // room under the line for the mark
            if (_pips.Count > 0)
            {
                for (int i = 0; i < _pips.Count; i++)
                    _pips[i].color = i == index ? _accent : i < index ? new Color(_accent.r, _accent.g, _accent.b, 0.45f) : new Color(1, 1, 1, 0.18f);
                _count.text = "";
            }
            else _count.text = count > 1 ? $"{index + 1} / {count}" : progress ?? "";
            if (type) Typer.Begin(Line, text);
        }
    }

    sealed class ChoiceListView
    {
        public const float MinW = 560, MaxW = 1000, StagedMinW = 360, StagedMaxW = 760, Gap = 10;
        /// <summary>A choice's label (Readability.Button) and the note under it (Readability.Small), px.</summary>
        public const int LabelSize = Readability.Button, NoteSize = Readability.Small;
        static readonly Color RowBg = new(0.12f, 0.17f, 0.19f, 0.98f), RowOffBg = new(0.07f, 0.09f, 0.1f, 0.98f);
        // a choice that cannot be picked reads dimmer than the open ones, but never as grey on grey: the spec's muted ink
        // for one already taken, a touch below it for a locked one (its mark and darker row say the rest)
        static readonly Color Taken = Readability.InkMuted, Locked = new Color32(0xAE, 0xB9, 0xC4, 255);
        static readonly Color CapInk = new(0.04f, 0.08f, 0.08f);

        sealed class Row
        {
            public Image Bg, Cap;
            public Text Num;
            public GameObject Edge;
            public bool Open;
        }

        public RectTransform List;
        readonly List<Row> _rows = new();
        readonly List<bool> _open = new();
        RectTransform _leader, _dot;
        Color _bg, _offBg, _capBg, _accent, _ink, _capInk;

        public int Focus { get; private set; } = -1;
        public IReadOnlyList<bool> Open => _open;

        /// <summary>
        /// Builds the list (its position is the caller's: Dock or Place). onClick(i): row i was clicked. onHover(i, on):
        /// the pointer came over or left row i (open rows only).
        /// </summary>
        public static ChoiceListView Build(RectTransform root, IReadOnlyList<TalkChoice> choices, bool staged, System.Action<int> onClick, System.Action<int, bool> onHover)
        {
            var v = new ChoiceListView();
            try { v.Full(root, choices, staged, onClick, onHover); return v; }
            catch (System.Exception e)
            {
                // the rows could not be built: nothing half-made stays, and the choices come up as plain numbered buttons
                // (a click or 1-9 picks, as always), so the story goes on
                Debug.LogException(e);
                if (v.List) v.List.gameObject.SetActive(false);
                v.Destroy();
            }
            v = new ChoiceListView();
            v.Plain(root, choices, onClick);
            return v;
        }

        void Plain(RectTransform root, IReadOnlyList<TalkChoice> choices, System.Action<int> onClick)
        {
            List = UiKit.Rect("Choices", root);
            ReadableUi.Col(List, 0, 0, 0, 0, Gap);
            List.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            for (int i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                var b = UiKit.ButtonPx("Choice" + i, List, (i + 1) + ". " + (c.Label ?? ""), LabelSize, c.Disabled ? RowOffBg : RowBg, c.Disabled ? Locked : UiKit.Ink);
                b.interactable = !c.Disabled;
                UiKit.Height(b, Mathf.Round(64 * ReadableUi.Grow));
                int index = i;
                b.onClick.AddListener(() => onClick(index));
            }
            List.sizeDelta = new Vector2(820, 10);
            LayoutRebuilder.ForceRebuildLayoutImmediate(List);
        }

        void Full(RectTransform root, IReadOnlyList<TalkChoice> choices, bool staged, System.Action<int> onClick, System.Action<int, bool> onHover)
        {
            var v = this;
            var look = staged ? StageLook.Of(StagePresentation.ShownSkin) : null;
            v._bg = staged ? look.Chip : RowBg; v._offBg = staged ? look.ChipOff : RowOffBg;
            v._accent = staged ? look.Accent : UiKit.Amber;
            v._capBg = staged ? look.Cap : ScreenDecor.Over(new Color(0.12f, 0.17f, 0.19f), Color.white, 0.12f);
            Color ink = v._ink = staged ? look.Ink : UiKit.Ink, dim = staged ? look.Dim : UiKit.Dim;
            bool light = staged && look.Light;
            v._capInk = light ? look.Plate : CapInk; // the number on a focused key cap: against the accent that fills it
            Color takenInk = light ? look.Dim : Taken, lockedInk = light ? look.Dim : Locked;

            if (staged)
            {
                // the thin line from the thing in the scene to its choices, and the dot on the thing (under the list)
                v._leader = UiKit.Box("ChoiceLeader", root, new Color(v._accent.r, v._accent.g, v._accent.b, 0.75f)).rectTransform;
                v._dot = UiKit.Box("ChoiceAnchor", root, v._accent).rectTransform;
                v._dot.GetComponent<Image>().sprite = HudDraw.DiscSprite;
                v._leader.gameObject.SetActive(false); v._dot.gameObject.SetActive(false);
            }

            var list = v.List = UiKit.Rect("Choices", root);
            ReadableUi.Col(list, 0, 0, 0, 0, Gap);
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            float grow = ReadableUi.Grow, cap = Mathf.Round(38 * grow), iconSize = Mathf.Round(28 * grow), widest = 0;
            // one icon column for the whole list: a row whose words match no icon keeps its cell empty, so every label
            // starts on the same line. A choice that cannot be picked keeps its text mark ("✓", "⊘") and gets no second one.
            var heads = new string[choices.Count];
            var shut = new bool[choices.Count];
            for (int i = 0; i < choices.Count; i++) { heads[i] = StoryOverlay.ChoiceParts(choices[i]).head; shut[i] = choices[i].Disabled; }
            var glyphs = ChoiceIcons.ForList(heads, shut);
            bool iconColumn = System.Array.Exists(glyphs, g => g != null);
            for (int i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                var (head, why) = StoryOverlay.ChoiceParts(c);
                bool taken = c.Disabled && c.Taken, locked = c.Disabled && !c.Taken;
                var row = new Row { Open = !c.Disabled };
                row.Bg = UiKit.Box("Choice" + i, list, c.Disabled ? v._offBg : v._bg, raycast: true);
                HudTheme.Round(row.Bg);
                var b = row.Bg.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None; // the focus paint below is the row's whole hover / focus look
                var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
                b.interactable = !c.Disabled;
                ReadableUi.Row(row.Bg, 14, 22, 12, 12, 16, TextAnchor.MiddleLeft);
                ReadableUi.Element(row.Bg).minHeight = staged ? 58 : 64;

                // the key that picks it
                row.Cap = ReadableUi.Rounded("Key", row.Bg.transform, c.Disabled ? ScreenDecor.Over(v._offBg, Color.white, 0.06f) : v._capBg);
                ReadableUi.Fixed(row.Cap, cap, cap);
                row.Num = UiKit.LabelPx("N", row.Cap.transform, (i + 1).ToString(), Readability.Body, c.Disabled ? lockedInk : ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                UiKit.Fill(row.Num.rectTransform);
                row.Num.horizontalOverflow = HorizontalWrapMode.Overflow;

                float fixedW = 14 + cap + 16 + 22;
                if (iconColumn)
                {
                    if (glyphs[i] != null) ReadableUi.Fixed(IconView.Make("Icon", row.Bg.transform, glyphs[i], iconSize, v._accent), iconSize, iconSize);
                    else ReadableUi.Fixed(UiKit.Rect("Icon", row.Bg.transform), iconSize, iconSize);
                    fixedW += iconSize + 16;
                }

                var body = UiKit.Rect("Body", row.Bg.transform);
                ReadableUi.Col(body, 0, 0, 0, 0, 6, stretch: false);
                ReadableUi.Flex(body);
                // taken: "✓" and dim; locked: "⊘", dimmer, its reason (if any) under it; open: the note (if any) under it
                string shown = taken ? "✓ " + head : locked ? "⊘ " + head : head;
                var label = UiKit.LabelPx("Text", body, shown, LabelSize, taken ? takenInk : locked ? lockedInk : ink);
                label.lineSpacing = 1.1f;
                float textW = label.preferredWidth;
                if (why != null)
                {
                    // what picking it means, or why it cannot be picked: a tag under the label
                    var tag = ReadableUi.Rounded("Why", body, ScreenDecor.Over(c.Disabled ? v._offBg : v._bg, c.Disabled ? Color.white : v._accent, c.Disabled ? 0.07f : 0.16f));
                    ReadableUi.Row(tag, 12, 12, 4, 5, 0, TextAnchor.MiddleLeft);
                    var note = UiKit.LabelPx("Text", tag.transform, why, NoteSize, c.Disabled ? lockedInk : dim);
                    textW = Mathf.Max(textW, note.preferredWidth + 24);
                }
                widest = Mathf.Max(widest, fixedW + textW);

                // a thin bar on the left while focused or hovered
                row.Edge = ReadableUi.Bar(row.Bg.transform, v._accent, 4, 0).gameObject;
                row.Edge.SetActive(false);

                int index = i;
                b.onClick.AddListener(() => onClick(index));
                if (!c.Disabled)
                {
                    var trig = row.Bg.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                    var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                    enter.callback.AddListener(_ => onHover(index, true));
                    trig.triggers.Add(enter);
                    var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                    exit.callback.AddListener(_ => onHover(index, false));
                    trig.triggers.Add(exit);
                }
                v._rows.Add(row); v._open.Add(row.Open);
                UiAppear.On(row.Bg.gameObject, 0.05f + i * 0.06f, slide: false, duration: 0.2f); // the choices come in one after another
            }
            float colW = Mathf.Clamp(Mathf.Ceil(widest) + 8, staged ? StagedMinW : MinW, staged ? StagedMaxW : MaxW);
            list.sizeDelta = new Vector2(colW, 10);
            LayoutRebuilder.ForceRebuildLayoutImmediate(list);
        }

        /// <summary>The list's size after layout.</summary>
        public Vector2 Size => List ? List.rect.size : Vector2.zero;

        /// <summary>The list stacked above a point at the bottom centre of the screen (x from the centre, y up from the bottom), sliding in.</summary>
        public void Dock(Vector2 at)
        {
            List.anchorMin = List.anchorMax = List.pivot = new Vector2(0.5f, 0);
            List.anchoredPosition = at;
            UiAppear.On(List.gameObject, 0f, slide: true, duration: 0.28f).from = new Vector2(0, -18);
        }

        /// <summary>
        /// The list centred on a point (canvas units from the screen centre), with a leader to anchor when there is one.
        /// Called every frame in a staged scene: the camera may move.
        /// </summary>
        public void Place(Vector2 centre, Vector2? anchor, Vector2 leaderEnd)
        {
            List.anchorMin = List.anchorMax = List.pivot = new Vector2(0.5f, 0.5f);
            List.anchoredPosition = centre;
            if (!_leader) return;
            bool on = anchor.HasValue;
            if (_leader.gameObject.activeSelf != on) { _leader.gameObject.SetActive(on); _dot.gameObject.SetActive(on); }
            if (!on) return;
            var (length, angle) = StagePlacement.Leader(anchor.Value, leaderEnd);
            _leader.anchorMin = _leader.anchorMax = new Vector2(0.5f, 0.5f); _leader.pivot = new Vector2(0, 0.5f);
            _leader.anchoredPosition = anchor.Value; _leader.sizeDelta = new Vector2(length, 2);
            _leader.localRotation = Quaternion.Euler(0, 0, angle);
            _dot.anchorMin = _dot.anchorMax = _dot.pivot = new Vector2(0.5f, 0.5f);
            _dot.anchoredPosition = anchor.Value; _dot.sizeDelta = new Vector2(12, 12);
        }

        /// <summary>
        /// A staged scene's choices: beside StagePresentation.Anchor as the camera sees it now (kept inside the safe area
        /// and above the subtitle plate), or in the lower third when there is no anchor, it is behind the camera or off
        /// screen. root: the overlay's canvas rect. talkTop: the top of the talk plate, from the bottom of the screen.
        /// </summary>
        public void PlaceStaged(RectTransform root, float talkTop)
        {
            if (!root || !List) return;
            Vector2 canvas = root.rect.size, size = Size;
            Rect bounds = StagePlacement.SafeBounds(Screen.safeArea, new Vector2(Screen.width, Screen.height), canvas);
            float floor = -canvas.y * 0.5f + talkTop + 12; // the lowest the chips' bottom edge may sit
            Vector2? anchor = null;
            var cam = Camera.main;
            if (StagePresentation.Active && StagePresentation.Anchor.HasValue && cam)
            {
                Vector3 vp = cam.WorldToViewportPoint(StagePresentation.Anchor.Value);
                if (vp.z > 0.05f)
                {
                    var at = StagePlacement.ToCanvas(vp, canvas);
                    if (StagePlacement.InView(at, bounds)) anchor = at;
                }
            }
            if (anchor.HasValue)
            {
                var centre = StagePlacement.Place(anchor.Value, size, StagePlacement.Above(bounds, floor), StagePresentation.Side);
                Place(centre, anchor, StagePlacement.LeaderEnd(anchor.Value, centre, size));
            }
            else Place(StagePlacement.LowerThird(size, bounds, floor - bounds.yMin), null, default);
        }

        /// <summary>Focus on row i (-1: none): the row warms, its key cap fills, the edge bar shows.</summary>
        public void SetFocus(int i)
        {
            if (i >= 0 && (i >= _rows.Count || !_rows[i].Open)) i = -1;
            Focus = i;
            for (int k = 0; k < _rows.Count; k++)
            {
                var r = _rows[k];
                if (!r.Open || !r.Bg) continue;
                bool on = k == i;
                r.Bg.color = on ? ScreenDecor.Over(_bg, _accent, 0.2f) : _bg; // warmed toward the accent, as the original's .choice:hover
                r.Cap.color = on ? _accent : _capBg;
                r.Num.color = on ? _capInk : _ink;
                if (r.Edge.activeSelf != on) r.Edge.SetActive(on);
            }
        }

        public void Destroy()
        {
            if (List) Object.Destroy(List.gameObject);
            if (_leader) Object.Destroy(_leader.gameObject);
            if (_dot) Object.Destroy(_dot.gameObject);
        }
    }
}

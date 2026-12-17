// The judge entry's "장면 바로가기" screen (competition upgrade): the signature moments (SceneSelect.Moments) as rows;
// a ready one starts from its prepared state, a slot a later package fills shows "준비 중". Returns the moment id, or
// null (닫기 / Esc). Texts and the list are in Story/SceneSelect.cs; this file only draws and handles input.
using System.Threading.Tasks;
using AiOn.Story;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    public class SceneSelectScreen : UiScreen
    {
        JArray _moments, _epilogues;
        readonly MenuFocusRing _ring = new() { ArrowsMove = false };
        // the preview picker opens on top of this screen: while it is up (and on the frame it closes) this ring must not
        // see the same Enter / Space / arrows, or one key would start a moment here as well
        bool _child;
        int _childFrame = -1;
        const float W = 1500, H = 1010; // twelve moments in a scrolling list above the buttons (focus scrolls it into view)

        public static void Register(UnityStoryHost host) => host.Screens["sceneSelect"] = Open;

        public static async Task<JToken> Open(JObject o)
        {
            var list = o?["moments"] as JArray ?? new JArray();
            var epis = o?["epilogues"] as JArray ?? new JArray();
            var r = await Show<SceneSelectScreen>(s => { s._moments = list; s._epilogues = epis; }, W, H);
            return r == null ? null : new JValue((string)r);
        }

        protected override object EscapeResult() => "";

        protected override void Build()
        {
            float y = Rows.Intro(Window, SceneSelect.Eyebrow, SceneSelect.Title, SceneSelect.Note, W);
            float btnH = Mathf.Max(60, MenuBits.LineH(Readability.Button) + 18), btnY = H - 36 - btnH;
            var list = Rows.List(Window, 40, y, W - 80, btnY - 20 - y);

            Button first = null;
            for (int i = 0; i < _moments.Count; i++)
            {
                var m = (JObject)_moments[i];
                bool ready = m["ready"]?.Type == JTokenType.Boolean && (bool)m["ready"];
                string id = (string)m["id"];
                var b = Rows.Row(list, "Moment_" + id, ready, (string)m["no"], (string)m["when"] ?? "", (string)m["title"], (string)m["line"] ?? "",
                    UiKit.Teal, 190, ready ? "시작 ▶" : SceneSelect.SoonLabel);
                if (!ready) continue;
                b.onClick.AddListener(() => { MenuBits.Cue(); Finish(id); });
                _ring.Add(b);
                if (first == null) first = b;
            }

            // 손으로 익히기: the six hands-on benches in 3D, opened over this screen (the list stays when it closes)
            var hands = Rows.Row(list, "Moment_" + SceneSelect.HandsOnId, true, SceneSelect.HandsOnNo, SceneSelect.HandsOnMeta,
                SceneSelect.HandsOnTitle, SceneSelect.HandsOnLine, UiKit.Teal, 190, SceneSelect.HandsOnChip);
            hands.onClick.AddListener(OpenHandsOn);
            _ring.Add(hands);
            if (first == null) first = hands;

            // the ending epilogues (competition upgrade): their own list, one per last-day path
            if (_epilogues != null && _epilogues.Count > 0)
            {
                string label = SceneSelect.EpilogueTitle + "  ▶";
                var epi = MenuBits.BtnPx(Window, label, false, false, async () =>
                {
                    if (_child) return;
                    MenuBits.Cue();
                    string picked;
                    _child = true;
                    try { picked = await EpiloguePickScreen.Open(_epilogues); }
                    finally { _child = false; _childFrame = Time.frameCount; }
                    if (!string.IsNullOrEmpty(picked)) Finish(picked);
                });
                float ew = Mathf.Max(460, MenuBits.Measure(label, MenuBits.Sc(Readability.Button)) + 48);
                UiKit.At((RectTransform)epi.transform, 40, btnY, ew, btnH);
                _ring.Add(epi);
            }

            var close = MenuBits.BtnPx(Window, "닫기", false, true, () => Finish(""));
            UiKit.At((RectTransform)close.transform, W - 40 - 240, btnY, 240, btnH);
            _ring.Add(close);
            if (first) _ring.Focus((RectTransform)first.transform); else _ring.Focus((RectTransform)close.transform);
        }

        async void OpenHandsOn()
        {
            if (_child) return;
            MenuBits.Cue();
            _child = true;
            try { await AiOn.UI.HandsOn.HandsOnGalleryScreen.Open(); }
            catch (System.Exception e) { Debug.LogException(e); }
            finally { _child = false; _childFrame = Time.frameCount; }
        }

        protected override void Update()
        {
            base.Update();
            if (_child || !IsTop || Time.frameCount == _childFrame || Time.unscaledTime - OpenedAt < 0.2f) return;
            _ring.Tick(Keyboard.current);
        }

        /// <summary>
        /// The pick rows of 장면 바로가기 and the epilogue picker: a scrolling list (a thin bar and a fade while more
        /// follows; the focus ring scrolls the focused row into view), each row as tall as its wrapped text.
        /// </summary>
        internal static class Rows
        {
            /// <summary>Kicker, title and the note under them; returns the y where the list starts.</summary>
            public static float Intro(RectTransform window, string kicker, string title, string note, float w)
            {
                float y = MenuBits.Header(window, kicker, title, w: w - 80) + 8;
                var t = MenuBits.LabelPx(window, "Note", note, Readability.Body, UiKit.Dim, 40, y, w - 80, 10);
                float nh = MenuBits.HeightAt(t, w - 80);
                t.rectTransform.sizeDelta = new Vector2(w - 80, nh);
                return y + nh + 18;
            }

            public static RectTransform List(RectTransform parent, float x, float y, float w, float h)
            {
                var area = UiKit.Rect("Moments", parent);
                UiKit.At(area, x, y, w, h);
                var list = UiKit.ScrollList("List", area, 8);
                list.parent.GetComponent<Image>().color = new Color(0, 0, 0, 0);
                list.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 16, 4, 12); // room for the scrollbar
                ScrollCue.Attach(list.parent.GetComponent<ScrollRect>(), UiKit.Panel, 56, 2);
                return list;
            }

            /// <summary>
            /// One row: a lead column (number or chapter in the tone colour over a muted meta line), the title and its
            /// line, and the start chip on the right. A slot that is not ready is drawn muted at full opacity (no faded
            /// grey text) and cannot be pressed.
            /// </summary>
            public static Button Row(RectTransform list, string name, bool ready, string no, string meta, string title, string line,
                Color tone, float leadW, string chipText)
            {
                var bg = ready ? new Color(0.06f, 0.09f, 0.1f, 1) : new Color(0.05f, 0.065f, 0.07f, 1);
                var b = UiKit.ButtonPx(name, list, "", Readability.Body, bg, UiKit.Ink);
                b.interactable = ready;
                var empty = b.GetComponentInChildren<Text>();
                if (empty) { empty.text = ""; MenuBits.Float(empty); }
                var h = b.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(28, 24, 16, 16); h.spacing = 24; h.childAlignment = TextAnchor.MiddleLeft;
                h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
                Color ink = ready ? UiKit.Ink : UiKit.Dim, accent = ready ? tone : UiKit.Dim;

                var lead = UiKit.Rect("Lead", b.transform);
                MenuBits.Stack(lead, 2);
                MenuBits.Fixed(lead, w: leadW);
                UiKit.LabelPx("No", lead, no ?? "", Readability.Button, accent, style: FontStyle.Bold);
                if (!string.IsNullOrEmpty(meta)) UiKit.LabelPx("When", lead, meta, Readability.Meta, UiKit.Dim);

                var body = UiKit.Rect("Body", b.transform);
                MenuBits.Stack(body, 4);
                MenuBits.Fixed(body, w: 100, flexW: 1);
                UiKit.LabelPx("Title", body, title ?? "", 26, ink, style: FontStyle.Bold);
                if (!string.IsNullOrEmpty(line)) UiKit.LabelPx("Line", body, line, 21, UiKit.Dim);

                var chip = UiKit.Box("Chip", b.transform, ready ? tone : ScreenDecor.Over(UiKit.Panel, Color.white, 0.06f));
                HudTheme.Round(chip);
                var ct = UiKit.LabelPx("Text", chip.transform, chipText, 21, ready ? MenuBits.DarkInk : UiKit.Dim, TextAnchor.MiddleCenter, ready ? FontStyle.Bold : FontStyle.Normal);
                UiKit.Fill(ct.rectTransform);
                MenuBits.Fixed(chip, Mathf.Max(150, Mathf.Ceil(ct.preferredWidth) + 40), MenuBits.LineH(21) + 18);
                return b;
            }
        }
    }

    /// <summary>
    /// 「엔딩 시네마틱 미리보기」: the six last-day paths, each starting the ending chapter from a prepared state with that
    /// path chosen (SceneSelect.Epilogues): the epilogue film, then the ending document. Returns the preview id, or "".
    /// </summary>
    public class EpiloguePickScreen : UiScreen
    {
        JArray _rows;
        readonly MenuFocusRing _ring = new() { ArrowsMove = false };
        const float W = 1320, H = 900;

        public static async Task<string> Open(JArray rows)
        {
            var r = await Show<EpiloguePickScreen>(s => s._rows = rows ?? new JArray(), W, H);
            return r as string ?? "";
        }

        protected override object EscapeResult() => "";

        protected override void Build()
        {
            float y = SceneSelectScreen.Rows.Intro(Window, SceneSelect.Eyebrow, SceneSelect.EpilogueTitle, SceneSelect.EpilogueNote, W);
            float btnH = Mathf.Max(60, MenuBits.LineH(Readability.Button) + 18), btnY = H - 36 - btnH;
            var list = SceneSelectScreen.Rows.List(Window, 40, y, W - 80, btnY - 20 - y);
            Button first = null;
            for (int i = 0; i < _rows.Count; i++)
            {
                var m = (JObject)_rows[i];
                bool ready = m["ready"]?.Type == JTokenType.Boolean && (bool)m["ready"];
                string id = (string)m["id"];
                var b = SceneSelectScreen.Rows.Row(list, "Epilogue_" + id, ready, (i + 1).ToString(), null, (string)m["title"], (string)m["line"] ?? "",
                    UiKit.Amber, 44, ready ? "보기 ▶" : SceneSelect.SoonLabel);
                if (!ready) continue;
                b.onClick.AddListener(() => { MenuBits.Cue(); Finish(id); });
                _ring.Add(b);
                if (first == null) first = b;
            }
            var close = MenuBits.BtnPx(Window, "뒤로", false, true, () => Finish(""));
            UiKit.At((RectTransform)close.transform, W - 40 - 240, btnY, 240, btnH);
            _ring.Add(close);
            if (first) _ring.Focus((RectTransform)first.transform); else _ring.Focus((RectTransform)close.transform);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsTop || Time.unscaledTime - OpenedAt < 0.2f) return;
            _ring.Tick(Keyboard.current);
        }
    }
}

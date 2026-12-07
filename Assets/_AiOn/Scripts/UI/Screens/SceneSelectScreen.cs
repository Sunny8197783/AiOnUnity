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
        const float W = 1500, H = 1010, RowH = 58, RowGap = 4, Top = 144; // twelve moments (「임시 거처의 하루」 added) above the close button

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
            Title(SceneSelect.Eyebrow, SceneSelect.Title);
            MenuBits.Label(Window, "Note", SceneSelect.Note, 21, UiKit.Dim, 40, 108, W - 80, 30);

            Button first = null;
            for (int i = 0; i < _moments.Count; i++)
            {
                var m = (JObject)_moments[i];
                bool ready = m["ready"]?.Type == JTokenType.Boolean && (bool)m["ready"];
                string id = (string)m["id"];
                float y = Top + i * (RowH + RowGap);
                var bg = ready ? new Color(0.06f, 0.09f, 0.1f, 1) : new Color(0.05f, 0.065f, 0.07f, 1);
                var b = UiKit.Button("Moment_" + id, Window, "", 22, bg, UiKit.Ink);
                var rt = (RectTransform)b.transform;
                UiKit.At(rt, 40, y, W - 80, RowH);
                b.interactable = ready;
                var label = b.GetComponentInChildren<Text>();
                if (label) label.text = "";
                var dim = ready ? 1f : 0.45f;
                Color Fade(Color c) => new(c.r, c.g, c.b, c.a * dim);
                // left: chapter tag and when
                MenuBits.Label(rt, "No", (string)m["no"], 24, Fade(UiKit.Teal), 28, 2, 110, 32, style: FontStyle.Bold);
                MenuBits.Label(rt, "When", (string)m["when"] ?? "", 17, Fade(UiKit.Dim), 28, 33, 190, 22);
                // middle: title and line
                MenuBits.Label(rt, "Title", (string)m["title"], 26, Fade(UiKit.Ink), 230, 1, 900, 32, style: FontStyle.Bold);
                var line = MenuBits.Label(rt, "Line", (string)m["line"], 19, Fade(UiKit.Dim), 230, 32, 1000, 24);
                // one line in the 58 px row: at 글자 크기 크게/아주 크게 the long 3장 lines wrapped and lost their tail under
                // the next row, so the text shrinks to fit instead
                line.resizeTextForBestFit = true; line.resizeTextMinSize = 13; line.resizeTextMaxSize = line.fontSize;
                line.verticalOverflow = VerticalWrapMode.Truncate;
                // right: start, or the slot's "준비 중"
                var chipBg = ready ? UiKit.Teal : new Color(1, 1, 1, 0.06f);
                var chip = UiKit.Box("Chip", rt, chipBg).rectTransform;
                UiKit.At(chip, W - 80 - 28 - 150, (RowH - 44) / 2, 150, 44);
                UiKit.Fill(UiKit.Label("Text", chip, ready ? "시작 ▶" : SceneSelect.SoonLabel, 21, ready ? MenuBits.DarkInk : UiKit.Dim, TextAnchor.MiddleCenter, ready ? FontStyle.Bold : FontStyle.Normal).rectTransform);
                if (!ready) continue;
                b.onClick.AddListener(() => { MenuBits.Cue(); Finish(id); });
                _ring.Add(b);
                if (first == null) first = b;
            }

            // the ending epilogues (competition upgrade): their own list, one per last-day path
            if (_epilogues != null && _epilogues.Count > 0)
            {
                var epi = MenuBits.Btn(Window, SceneSelect.EpilogueTitle + "  ▶", false, false, async () =>
                {
                    if (_child) return;
                    MenuBits.Cue();
                    string picked;
                    _child = true;
                    try { picked = await EpiloguePickScreen.Open(_epilogues); }
                    finally { _child = false; _childFrame = Time.frameCount; }
                    if (!string.IsNullOrEmpty(picked)) Finish(picked);
                }, 24);
                UiKit.At((RectTransform)epi.transform, 40, H - 40 - 60, 460, 60);
                _ring.Add(epi);
            }

            var close = MenuBits.Btn(Window, "닫기", false, true, () => Finish(""), 24);
            UiKit.At((RectTransform)close.transform, W - 40 - 240, H - 40 - 60, 240, 60);
            _ring.Add(close);
            if (first) _ring.Focus((RectTransform)first.transform); else _ring.Focus((RectTransform)close.transform);
        }

        protected override void Update()
        {
            base.Update();
            if (_child || !IsTop || Time.frameCount == _childFrame || Time.unscaledTime - OpenedAt < 0.2f) return;
            _ring.Tick(Keyboard.current);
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
        const float W = 1320, H = 720, RowH = 70, RowGap = 6, Top = 150;

        public static async Task<string> Open(JArray rows)
        {
            var r = await Show<EpiloguePickScreen>(s => s._rows = rows ?? new JArray(), W, H);
            return r as string ?? "";
        }

        protected override object EscapeResult() => "";

        protected override void Build()
        {
            Title(SceneSelect.Eyebrow, SceneSelect.EpilogueTitle);
            MenuBits.Label(Window, "Note", SceneSelect.EpilogueNote, 20, UiKit.Dim, 40, 106, W - 80, 30);
            Button first = null;
            for (int i = 0; i < _rows.Count; i++)
            {
                var m = (JObject)_rows[i];
                bool ready = m["ready"]?.Type == JTokenType.Boolean && (bool)m["ready"];
                string id = (string)m["id"];
                float y = Top + i * (RowH + RowGap);
                var b = UiKit.Button("Epilogue_" + id, Window, "", 22, ready ? new Color(0.06f, 0.09f, 0.1f, 1) : new Color(0.05f, 0.065f, 0.07f, 1), UiKit.Ink);
                var rt = (RectTransform)b.transform;
                UiKit.At(rt, 40, y, W - 80, RowH);
                b.interactable = ready;
                var label = b.GetComponentInChildren<Text>();
                if (label) label.text = "";
                float dim = ready ? 1f : 0.45f;
                Color Fade(Color c) => new(c.r, c.g, c.b, c.a * dim);
                MenuBits.Label(rt, "No", (i + 1).ToString(), 26, Fade(UiKit.Amber), 26, 18, 40, 34, style: FontStyle.Bold);
                MenuBits.Label(rt, "Title", (string)m["title"], 26, Fade(UiKit.Ink), 80, 6, 700, 32, style: FontStyle.Bold);
                MenuBits.Label(rt, "Line", (string)m["line"] ?? "", 18, Fade(UiKit.Dim), 80, 40, 900, 24);
                var chip = UiKit.Box("Chip", rt, ready ? UiKit.Amber : new Color(1, 1, 1, 0.06f)).rectTransform;
                UiKit.At(chip, W - 80 - 24 - 150, (RowH - 44) / 2, 150, 44);
                UiKit.Fill(UiKit.Label("Text", chip, ready ? "보기 ▶" : SceneSelect.SoonLabel, 21, ready ? MenuBits.DarkInk : UiKit.Dim, TextAnchor.MiddleCenter, ready ? FontStyle.Bold : FontStyle.Normal).rectTransform);
                if (!ready) continue;
                b.onClick.AddListener(() => { MenuBits.Cue(); Finish(id); });
                _ring.Add(b);
                if (first == null) first = b;
            }
            var close = MenuBits.Btn(Window, "뒤로", false, true, () => Finish(""), 24);
            UiKit.At((RectTransform)close.transform, W - 40 - 240, H - 40 - 60, 240, 60);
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

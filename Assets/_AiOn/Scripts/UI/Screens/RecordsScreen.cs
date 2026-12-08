using System.Threading.Tasks;
using AiOn.Game;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AiOn.UI
{
    /// <summary>
    /// records(rec: readRecords(...)) -> null (original ui/records.js). Options: the records object { done, best, runs }
    /// (read through Challenges.ReadRecords). Every challenge with the day it was first done (or how to do it), the
    /// top-5 runs and the best time per chapter. Keys: ↑ ↓ PageUp PageDown scroll, Enter = 닫기, Esc closes.
    /// </summary>
    public class RecordsScreen : DebriefScreenBase
    {
        RecordsViewModel _v;
        protected override bool EscCloses => true;

        public static async Task<JToken> Open(JObject options)
        {
            var view = DebriefLogic.Records(Challenges.ReadRecords((JToken)(options ?? new JObject())));
            await Show<RecordsScreen>(s => s._v = view, DebriefListRows.W, DebriefListRows.H);
            return null;
        }

        protected override void Build()
        {
            float y = DebriefListRows.Head(Window, _v.Eyebrow, _v.Title, 48, WindowW - 96) + 18;
            var col = DebriefListRows.List(Window, y, WindowW, WindowH, out var scroll);
            Keys.Scroll = scroll;
            foreach (var r in _v.Challenges) DebriefListRows.Add(col, r);

            // each section: a clear gap, its heading (28), then its rows
            MenuBits.Gap(col, Readability.GroupGap - 10);
            UiKit.LabelPx("P", col, _v.RankTitle ?? "", Readability.Heading, UiKit.Ink, style: FontStyle.Bold);
            if (_v.Ranks.Count == 0) UiKit.LabelPx("P", col, _v.RankEmpty ?? "", Readability.Body, UiKit.Dim);
            foreach (var r in _v.Ranks) Line(col, r);

            MenuBits.Gap(col, Readability.GroupGap - 10);
            UiKit.LabelPx("P", col, _v.BestTitle ?? "", Readability.Heading, UiKit.Ink, style: FontStyle.Bold);
            foreach (var r in _v.Bests) Line(col, r);

            MenuBits.Gap(col, 6);
            UiKit.LabelPx("P", col, _v.Note ?? "", Readability.Small, UiKit.Dim);
            Footer(("닫기", true, true, () => Finish(null)));
        }

        static void Line(RectTransform col, DebriefLine l)
        {
            var row = DebriefUi.Card(col, UiKit.Row, 22, 14, 4);
            UiKit.LabelPx("Li", row, $"<b><color={DebriefUi.Rgb(DebriefUi.Accent)}>{l.Bold}</color></b>   {l.Text}", Readability.Body, UiKit.Ink);
            if (!string.IsNullOrEmpty(l.Small)) UiKit.LabelPx("Small", row, l.Small, Readability.Small, UiKit.Dim);
        }
    }
}

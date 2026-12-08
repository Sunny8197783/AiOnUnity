using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AiOn.Game;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// lounge({ name, best, topic }) -> null (original ui/lounge.js). 대피소 라운지: the last 12 hours of fixed-phrase
    /// messages from the public relay, phrase buttons and posting your best run; offline it says so and the game goes
    /// on. The original's live EventSource stream is replaced by polling the relay every few seconds. With no valid
    /// name in the options the name is made once and kept in PlayerPrefs (the original loungeName(store)).
    /// Keys: Tab / ← → choose a button, Enter or Space sends / closes, Esc closes.
    /// </summary>
    public class LoungeScreen : DebriefScreenBase
    {
        LoungeArgs _a;
        LoungeFeed _feed;
        RectTransform _feedList;
        ScrollRect _feedScroll;
        Text _status;
        readonly List<Button> _sendButtons = new();
        bool _connected;
        protected override bool EscCloses => true;

        public static async Task<JToken> Open(JObject options)
        {
            var a = LoungeLogic.Parse(options);
            if (!Lounge.IsName(a.Name))
            {
                var stored = PlayerPrefs.GetString(LoungeLogic.NameKey, "");
                a.Name = LoungeLogic.EnsureName(stored, null, out var created);
                if (created) { PlayerPrefs.SetString(LoungeLogic.NameKey, a.Name); PlayerPrefs.Save(); }
            }
            await Show<LoungeScreen>(s => s._a = a, W, H);
            return null;
        }

        const float W = 1240, H = 1010;

        protected override void Build()
        {
            _feed = new LoungeFeed(_a.Name);
            float inner = W - 96;
            // top: eyebrow, title, my name (each as tall as its text at this 글자 크기)
            float y = DebriefListRows.Head(Window, "대피소 라운지", "연무동 이웃들과 이야기하기", 48, inner) + 10;
            float nameH = MenuBits.LineH(21);
            MenuBits.LabelPx(Window, "Name", LoungeLogic.NameLine(_a.Name), 21, UiKit.Dim, 48, y, inner, nameH);
            y += nameH + 12;

            // the phrase buttons: two columns, every button as tall as the longest phrase needs (no shrinking text)
            var phrases = Lounge.Phrases.ToList();
            const float gap = 12;
            float cellW = (inner - gap) / 2f, cellH = 54;
            var made = new List<Button>();
            for (int i = 0; i < phrases.Count; i++)
            {
                var key = phrases[i].Key;
                var b = UiKit.ButtonPx("Phrase", Window, phrases[i].Value, Readability.Body, DebriefUi.Ghost, UiKit.Ink);
                var pt = b.GetComponentInChildren<Text>();
                if (pt) cellH = Mathf.Max(cellH, MenuBits.HeightAt(pt, cellW - 24) + 18);
                b.onClick.AddListener(() => Send(Lounge.PhraseBody(_a.Name, key)));
                _sendButtons.Add(b);
                Keys.Add(b);
                made.Add(b);
            }
            int rows = (made.Count + 1) / 2;
            float block = rows * cellH + Mathf.Max(0, rows - 1) * 10;

            // from the bottom up: footer buttons (Footer: y = height - 92), the note, the phrases, the status line; the
            // feed takes what is left (at least 220 px: the window grows for it at a large 글자 크기)
            var note = UiKit.LabelPx("Note", Window, LoungeLogic.Note, Readability.Meta, UiKit.Dim);
            float noteH = MenuBits.HeightAt(note, inner);
            _status = UiKit.LabelPx("Status", Window, LoungeLogic.Connecting, 21, UiKit.Dim);
            float longest = 0; // room for the longest status (offline) on one line, or two when it wraps
            foreach (var s in new[] { LoungeLogic.Connecting, LoungeLogic.Connected, LoungeLogic.Offline, LoungeLogic.SendFailed })
                longest = Mathf.Max(longest, MenuBits.Measure(s, MenuBits.Sc(21)));
            float statusH = MenuBits.LineH(21, longest > inner - 8 ? 2 : 1);
            float below = 12 + statusH + 10 + block + 18 + noteH + 18 + 92;
            float feedH = Mathf.Max(220, H - y - below), winH = y + feedH + below;
            Window.sizeDelta = new Vector2(W, winH);

            var feedArea = UiKit.Box("Feed", Window, new Color(0, 0, 0, 0.22f)).rectTransform;
            UiKit.At(feedArea, 48, y, inner, feedH);
            _feedList = UiKit.ScrollList("FeedScroll", feedArea, 8);
            _feedList.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(6, 6, 8, 8);
            _feedScroll = _feedList.parent.GetComponent<ScrollRect>();
            Keys.Scroll = _feedScroll;
            float sy = y + feedH + 12;
            UiKit.At(_status.rectTransform, 48, sy, inner, statusH);
            float py = sy + statusH + 10;
            for (int i = 0; i < made.Count; i++)
                UiKit.At((RectTransform)made[i].transform, 48 + (i % 2) * (cellW + gap), py + (i / 2) * (cellH + 10), cellW, cellH);
            UiKit.At(note.rectTransform, 48, py + block + 18, inner, noteH);

            var footer = new List<(string, bool, bool, Action)>();
            if (_a.Best != null) footer.Add(("내 최고 기록 알리기", false, false, () => Send(Lounge.RunBody(_a.Name, _a.Best))));
            footer.Add(("닫기", true, true, () => Finish(null)));
            var foot = Footer(footer.ToArray());
            if (_a.Best != null)
            {
                foot[0].GetComponent<Image>().color = new Color(1, 1, 1, 0.14f);
                _sendButtons.Add(foot[0]);
            }
            _ = PollLoop();
        }

        void AddRow(LoungeMessage m)
        {
            // the view follows new rows only when it was already at the bottom (or the row is the player's own): someone
            // reading older messages is not snapped down by every poll
            bool atBottom = _feedScroll.verticalNormalizedPosition <= 0.01f || _feedList.rect.height <= _feedScroll.viewport.rect.height + 0.5f;
            if (!_feed.Add(m)) return;
            var r = _feed.Rows[_feed.Rows.Count - 1];
            bool mine = r.Class.Contains("mine"), run = r.Class.Contains("run");
            var row = DebriefUi.Card(_feedList, mine ? new Color(0.24f, 0.78f, 0.71f, 0.12f) : run ? new Color(0.95f, 0.70f, 0.24f, 0.10f) : UiKit.Row, 18, 12, 2);
            UiKit.LabelPx("Li", row, $"<b><color={DebriefUi.Rgb(mine ? UiKit.Teal : run ? DebriefUi.Accent : UiKit.Ink)}>{r.Who}</color></b>   {r.Text}   {MenuBits.Sz(Readability.Meta)}<color={DebriefUi.Rgb(UiKit.Dim)}>{r.Time}</color></size>", Readability.Body, UiKit.Ink);
            while (_feedList.childCount > LoungeFeed.Max)
            {
                var first = _feedList.GetChild(0);
                first.SetParent(null, false);
                Destroy(first.gameObject);
            }
            Canvas.ForceUpdateCanvases();
            if (atBottom || mine) _feedScroll.verticalNormalizedPosition = 0;
        }

        /// <summary>History of the last 12 hours, then the messages after the newest one every few seconds.</summary>
        async Task PollLoop()
        {
            while (this)
            {
                var (ok, text) = await Request(LoungeLogic.PollUrl(_a.Topic, _feed.LastId), null);
                if (!this) return;
                if (ok)
                {
                    foreach (var m in Lounge.ReadHistory(text)) AddRow(m);
                    if (!_connected) { _connected = true; _status.text = LoungeLogic.Connected; }
                }
                else { _connected = false; _status.text = LoungeLogic.Offline; }
                float until = Time.unscaledTime + (float)LoungeLogic.PollEvery;
                while (this && Time.unscaledTime < until) await Task.Yield();
            }
        }

        /// <summary>One message per 5 s from this panel (the relay limits bursts too).</summary>
        async void Send(string body)
        {
            foreach (var b in _sendButtons) b.interactable = false;
            var (ok, _) = await Request(LoungeLogic.TopicUrl(_a.Topic), body);
            if (!this) return;
            if (!ok) _status.text = LoungeLogic.SendFailed;
            else _ = PollOnce();
            float until = Time.unscaledTime + (float)LoungeLogic.SendCooldown;
            while (this && Time.unscaledTime < until) await Task.Yield();
            if (!this) return;
            foreach (var b in _sendButtons) if (b) b.interactable = true;
        }

        /// <summary>Shows a sent message without waiting for the next poll.</summary>
        async Task PollOnce()
        {
            var (ok, text) = await Request(LoungeLogic.PollUrl(_a.Topic, _feed.LastId), null);
            if (this && ok) foreach (var m in Lounge.ReadHistory(text)) AddRow(m);
        }

        static async Task<(bool ok, string text)> Request(string url, string postBody)
        {
            using var req = postBody == null ? UnityWebRequest.Get(url) : new UnityWebRequest(url, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(postBody)),
                downloadHandler = new DownloadHandlerBuffer(),
            };
            req.timeout = 10;
            var op = req.SendWebRequest();
            while (!op.isDone) await Task.Yield();
            bool ok = req.result == UnityWebRequest.Result.Success && req.responseCode >= 200 && req.responseCode < 300;
            return (ok, ok ? req.downloadHandler.text : null);
        }
    }
}

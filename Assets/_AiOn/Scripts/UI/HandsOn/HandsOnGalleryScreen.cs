// 손으로 익히기 갤러리 ("handsonGallery", from the title's 손으로 익히기 button): every bench of HandsOnCatalog as one large
// tile — a rendered picture of the object, its name, one line, how many steps, and a "해 봄 ✓" chip once it was finished
// (here, or in the story save). A tile opens its bench in "free" mode on the HandsOnScreen; no story runs, so a judge sees
// the feature in seconds. Facts come from HandsOnCatalog.Cite (set at boot by StoryScreens.Register), the profile and
// reduce motion from the story host's settings, the done marks from the story store (HandsOnGalleryLogic.StoreKey, plus
// the save's handsOn_<id> know flags).
//
// Pictures: each bench is built once on a small HandsOnStudio, drawn, copied into a texture the gallery owns, and the
// studio goes again. MiniStudio hands out its 16 set slots round robin without checking which are in use, so the gallery
// never keeps more than one studio of its own alive: the highlighted tile's, built after the cursor rests on it, which
// turns the object slowly (none under reduce motion). A bench opened from here therefore always gets a free slot.
//
// The screen sits above the title's own nested canvases (the skyline at 221, the front at 222): OverTitleOrder.
//
// Input: click, 1-9, arrows + Enter/Space, the pad's d-pad + A, Esc / B to close. Nothing needs a drag or a held key.
// Low vision hears the list and each tile the cursor lands on. Never touches Time.timeScale. The smoke test
// (HandsOnSmoke) reaches the open gallery through Current.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Story;
using AiOn.UI.Studio;
using AiOn.UI.Studio.Polish;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using G = AiOn.UI.HandsOn.HandsOnGalleryLogic;

namespace AiOn.UI.HandsOn
{
    public sealed class HandsOnGalleryScreen : UiScreen
    {
        /// <summary>The picture's view of each object: a three-quarter front view a little from above.</summary>
        public const float PictureYaw = 28f, PicturePitch = 14f;
        /// <summary>
        /// The gallery's canvas order: over the title's front canvas (222), so a bench opened from here computes 224, still
        /// under the reread caption (225).
        /// </summary>
        public const int OverTitleOrder = 223;

        static HandsOnGalleryScreen _current;
        /// <summary>The open gallery, or null.</summary>
        public static HandsOnGalleryScreen Current => _current ? _current : null;

        /// <summary>
        /// The smoke test's check of a freshly built picture set (its root, the bench id) -> bad materials found; null in
        /// a normal run.
        /// </summary>
        public static Func<Transform, string, int> CheckPicture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _current = null; CheckPicture = null; }

        public static async Task Open()
        {
            await Show<HandsOnGalleryScreen>(null, G.Width, G.Height);
        }

        sealed class Tile
        {
            public HandsOnCatalog.Entry Entry;
            public Image Plate, Bar, Icon;
            public RectTransform Root, Picture;
            public RawImage View;
            public RenderTexture Snap;
            public Text Chip, Foot;
            public Image ChipBg;
            public int Steps;
            public float Yaw = PictureYaw, Pop;
            public bool Done;
        }

        readonly List<Tile> _tiles = new();
        readonly HashSet<string> _done = new();
        readonly HashSet<int> _turnFailed = new();
        Canvas _canvas;
        Text _count;
        int _cursor, _turnTile = -1;
        bool _child, _reduce, _picturesDone;
        string _profile = "";
        float _guardAt, _fitFor = -1f, _restAt;
        AiOn.Settings.HostSettings _voice;
        bool _voiceLooked;
        // the one live studio: the picture being made, or the highlighted tile's turn
        HandsOnStudio _making, _turn;
        Bench _makingBench, _turnBench;

        /// <summary>A bench opened from here is on screen.</summary>
        public bool Busy => _child;
        /// <summary>Every tile's picture was tried (made, or left as an icon).</summary>
        public bool PicturesDone => _picturesDone;
        public int TileCount => _tiles.Count;
        /// <summary>Tiles showing a rendered picture (the rest show their icon).</summary>
        public int PictureCount { get { int n = 0; foreach (var t in _tiles) if (t.Snap) n++; return n; } }
        /// <summary>Bad materials CheckPicture found in the picture sets.</summary>
        public int BadPictureMaterials { get; private set; }
        /// <summary>The bench ids in the order of the tiles.</summary>
        public IEnumerable<string> Ids { get { foreach (var t in _tiles) yield return t.Entry.Id; } }

        protected override object EscapeResult() => _child ? null : "close";

        // ------------------------------------------------------------------ build

        protected override void Build()
        {
            _current = this;
            _canvas = Root.GetComponent<Canvas>();
            if (_canvas) _canvas.sortingOrder = Mathf.Max(_canvas.sortingOrder, OverTitleOrder);
            var host = UnityStoryHost.Instance;
            if (host && host.settings != null) { _profile = host.settings.Profile ?? ""; _reduce = host.settings.ReduceMotion; }
            var store = Store();
            if (store != null)
            {
                _done.UnionWith(G.ReadDone(store.Get(G.StoreKey)));
                _done.UnionWith(G.SavedDone(store.Get(StoryDirector.SaveKey)));
            }
            ToCompanion(true);
            gameObject.AddComponent<Janitor>().Gone = Cleanup;

            // the header: kicker, title, then the intro with the count on its right; stacked by measured heights, and
            // the grid starts under it (lower, and a little shorter, only at 글자 크기 아주 크게)
            float y = 32;
            var kick = UiKit.LabelPx("Kicker", Window, G.Kicker, Readability.Small, UiKit.Teal, style: FontStyle.Bold);
            UiKit.At(kick.rectTransform, G.Margin, y, 1000, 30);
            y += FitHeight(kick) + 4;
            var title = UiKit.LabelPx("Title", Window, G.Heading, Readability.Title, UiKit.Ink, style: FontStyle.Bold);
            UiKit.At(title.rectTransform, G.Margin, y, 1000, 50);
            y += FitHeight(title) + 8;
            const float countW = 380;
            var intro = UiKit.LabelPx("Intro", Window, G.Intro, Readability.Body, UiKit.Dim);
            UiKit.At(intro.rectTransform, G.Margin, y, G.Width - 2 * G.Margin - countW - 24, 30);
            float introH = FitHeight(intro);
            _count = UiKit.LabelPx("Count", Window, "", Readability.Body, UiKit.Ink, TextAnchor.UpperRight, FontStyle.Bold);
            UiKit.At(_count.rectTransform, G.Width - G.Margin - countW, y, countW, introH);
            y += introH;
            float gridY = Mathf.Max(G.GridY, Mathf.Ceil(y + 24));
            float gridH = G.GridH - (gridY - G.GridY);

            var grid = UiKit.Rect("Grid", Window);
            UiKit.At(grid, G.GridX, gridY, G.GridW, gridH);
            var entries = HandsOnCatalog.All;
            var cells = G.Layout(entries.Count, G.GridW, gridH);
            for (int i = 0; i < entries.Count; i++) _tiles.Add(MakeTile(grid, entries[i], cells[i], i));
            if (entries.Count == 0)
                UiKit.Fill(UiKit.LabelPx("Empty", grid, G.Empty, Readability.Read, UiKit.Dim, TextAnchor.MiddleCenter).rectTransform);

            // the footer: the key legend (meta, one line) and the close button, centred on one line under the grid
            const float closeW = 260, closeH = 64;
            float footY = G.Height - 32 - closeH;
            var keys = UiKit.LabelPx("Keys", Window, G.Keys, Readability.Small, UiKit.Dim, TextAnchor.MiddleLeft);
            UiKit.At(keys.rectTransform, G.Margin, footY - 6, G.Width - 2 * G.Margin - closeW - 32, closeH + 12);
            var close = Action(Window, G.CloseLabel, false, () => { if (!_child) Finish("close"); }, G.Width - G.Margin - closeW, footY, closeW, closeH);
            close.navigation = new Navigation { mode = Navigation.Mode.None };

            RefreshMarks();
            SetCursor(0, false);
            var spoken = new List<(string, string, bool)>();
            foreach (var t in _tiles) spoken.Add((t.Entry.Title, t.Entry.Blurb, t.Done));
            Say(G.Spoken(spoken));
            StartCoroutine(MakePictures());
        }

        Tile MakeTile(RectTransform grid, HandsOnCatalog.Entry e, GalleryCell c, int index)
        {
            var t = new Tile { Entry = e };
            bool big = G.Big(c.H);
            t.Plate = UiKit.Box("Tile_" + e.Id, grid, Terminal.Plate, raycast: true);
            HudTheme.Round(t.Plate);
            t.Root = t.Plate.rectTransform;
            UiKit.At(t.Root, c.X, c.Y, c.W, c.H);
            // pivot in the middle, so the cursor's small pop grows from the centre (children still anchor to the corner)
            t.Root.pivot = new Vector2(0.5f, 0.5f);
            t.Root.anchoredPosition = new Vector2(c.X + c.W / 2f, -(c.Y + c.H / 2f));

            // the words first measured (name, one line, foot at the tile's width and the current 글자 크기): the picture
            // gets what they leave, down to G.MinPictureShare; the words are never shrunk to fit
            float tw = c.W - 48, padTop = big ? 18 : 12, padBottom = big ? 20 : 14, gapName = 4, gapFoot = big ? 12 : 8;
            var title = UiKit.LabelPx("Title", t.Root, e.Title, big ? 30 : 26, UiKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.At(title.rectTransform, 24, 0, tw, 30);
            float titleH = FitHeight(title);
            var blurb = UiKit.LabelPx("Blurb", t.Root, e.Blurb, big ? 24 : Readability.Body, UiKit.Dim, TextAnchor.UpperLeft);
            UiKit.At(blurb.rectTransform, 24, 0, tw, 30);
            float blurbH = FitHeight(blurb);
            // measured with the longest foot it will show ("6단계 · 열기 ▶"): RefreshMarks puts the step count in later
            t.Foot = UiKit.LabelPx("Foot", t.Root, G.Foot(88), big ? 22 : Readability.Small, UiKit.Teal, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.At(t.Foot.rectTransform, 24, 0, tw, 30);
            float footH = FitHeight(t.Foot);
            t.Foot.text = G.Foot(0);
            float picH = G.PictureHeight(c.H, padTop + titleH + gapName + blurbH + gapFoot + footH + padBottom);
            float y = picH + padTop;
            UiKit.At(title.rectTransform, 24, y, tw, titleH);
            y += titleH + gapName;
            UiKit.At(blurb.rectTransform, 24, y, tw, blurbH);
            UiKit.At(t.Foot.rectTransform, 24, c.H - padBottom - footH, tw, footH);

            // the picture: the studio's backdrop until the bench is drawn, with the object's icon on it
            var pic = UiKit.Box("Picture", t.Root, HandsOnStudio.Backdrop);
            t.Picture = pic.rectTransform;
            UiKit.At(t.Picture, 8, 8, c.W - 16, picH - 8);
            t.Picture.gameObject.AddComponent<RectMask2D>();
            t.Icon = UiKit.Box("Icon", t.Picture, new Color(1, 1, 1, 0.55f));
            t.Icon.sprite = HandsOnIcons.For(G.IconFor(e.Id));
            t.Icon.enabled = t.Icon.sprite;
            t.Icon.preserveAspect = true;
            var irt = t.Icon.rectTransform; irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
            float iconSize = Mathf.Min(120f, picH * 0.45f);
            irt.sizeDelta = new Vector2(iconSize, iconSize); irt.anchoredPosition = Vector2.zero;

            // the number (the key that opens it) and the done chip, over the picture
            var disc = UiKit.Box("No", t.Root, new Color(0.03f, 0.05f, 0.07f, 0.85f));
            disc.sprite = HudDraw.DiscSprite;
            float discSize = Mathf.Max(44f, Readability.BoxHeight(AiOn.Settings.SettingsMath.Scaled(Readability.Body, TextScaler.Scale), 1) + 8f);
            UiKit.At(disc.rectTransform, 20, 20, discSize, discSize);
            UiKit.Fill(UiKit.LabelPx("N", disc.rectTransform, (index + 1).ToString(), Readability.Body, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform);
            t.ChipBg = UiKit.Box("Chip", t.Root, UiKit.Teal);
            HudTheme.Round(t.ChipBg);
            t.Chip = UiKit.LabelPx("T", t.ChipBg.rectTransform, G.DoneChip, Readability.Small, new Color(0.04f, 0.08f, 0.08f), TextAnchor.MiddleCenter, FontStyle.Bold);
            t.Chip.horizontalOverflow = HorizontalWrapMode.Overflow; // one line; the chip is sized to it (RefreshMarks)
            UiKit.Fill(t.Chip.rectTransform);

            // the cursor's bar along the top
            t.Bar = UiKit.Box("Bar", t.Root, UiKit.Teal);
            UiKit.At(t.Bar.rectTransform, 16, 0, c.W - 32, 4);
            t.Bar.enabled = false;

            var b = t.Plate.gameObject.AddComponent<Button>();
            b.targetGraphic = t.Plate;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            int k = index;
            b.onClick.AddListener(() => { if (InputReady) OpenAt(k); });
            var trig = t.Plate.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (!_child && _cursor != k) { UiSound.Play("tick"); SetCursor(k, true); } });
            trig.triggers.Add(enter);
            UiAppear.On(t.Root.gameObject, 0.05f + index * 0.05f, !_reduce);
            return t;
        }

        void RefreshMarks()
        {
            int done = 0;
            foreach (var t in _tiles)
            {
                t.Done = _done.Contains(t.Entry.Id);
                if (t.Done) done++;
                // only a finished bench wears a chip: an unfinished one has nothing to say there
                t.ChipBg.gameObject.SetActive(t.Done);
                if (t.Done)
                {
                    // sized to its one line at the current 글자 크기
                    float w = Mathf.Ceil(t.Chip.preferredWidth) + 32, h = Mathf.Ceil(t.Chip.fontSize * Readability.LineHeightEm) + 14;
                    UiKit.At(t.ChipBg.rectTransform, t.Root.sizeDelta.x - 20 - w, 24, w, h);
                }
                t.Foot.text = G.Foot(t.Steps);
            }
            _count.text = _tiles.Count > 0 ? G.CountLine(done, _tiles.Count) : "";
        }

        // ------------------------------------------------------------------ pictures

        /// <summary>Makes each tile's picture, one after another, so the window comes up at once.</summary>
        IEnumerator MakePictures()
        {
            yield return null;
            foreach (var t in _tiles)
            {
                if (!this) yield break;
                while (_child) yield return null; // a bench opened before the pictures were done: wait for it
                yield return MakePicture(t);
            }
            _picturesDone = true;
        }

        /// <summary>Builds the bench on a studio, lets it draw, copies the picture into the tile's own texture, and drops the studio.</summary>
        IEnumerator MakePicture(Tile t)
        {
            if (!TryBuild(t, "gallery picture", out _making, out _makingBench)) { RefreshMarks(); yield break; }
            if (CheckPicture != null)
            {
                try { BadPictureMaterials += CheckPicture(_making.transform, t.Entry.Id); }
                catch (Exception e) { Debug.LogException(e); }
            }
            ShowOn(t, _making.Studio.Texture);
            _making.Studio.Live = false; // two frames are drawn, then it holds
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            if (!this) yield break;
            if (_making) t.Snap = Snapshot(_making.Studio.Texture, t.Snap);
            if (t.Snap) t.View.texture = t.Snap;
            else
            {
                Debug.LogWarning($"[HandsOn] no gallery picture for '{t.Entry.Id}': the picture could not be copied");
                t.View.enabled = false;
                t.Icon.enabled = t.Icon.sprite;
            }
            Drop(ref _making, ref _makingBench);
            RefreshMarks();
        }

        /// <summary>The bench of this tile on a new studio, framed from the tile's angle; false (logged, tile untouched) when it throws.</summary>
        bool TryBuild(Tile t, string what, out HandsOnStudio studio, out Bench bench)
        {
            studio = null; bench = null;
            try
            {
                var size = new Vector2(t.Picture.sizeDelta.x, t.Picture.sizeDelta.y);
                studio = HandsOnStudio.Create(this, MiniStudio.PixelsFor(_canvas, size, 1.25f), _reduce);
                bench = t.Entry.Factory();
                bench.Begin(studio, BenchOptions.From(G.FreeOptions(t.Entry.Id, _profile, _reduce), HandsOnCatalog.Cite));
                var steps = bench.Logic != null ? bench.Logic.Steps : null;
                t.Steps = steps != null ? steps.Count : 0;
                if (steps != null && steps.Count > 0)
                {
                    var icon = HandsOnIcons.For(G.IconFor(t.Entry.Id, steps[0].Icon));
                    if (icon) t.Icon.sprite = icon;
                }
                var c = studio.HomeCentre;
                studio.Orbit.Cut(t.Yaw, PicturePitch, studio.HomeDistance, c.x, c.y, c.z);
                studio.Tick(0f);
                return true;
            }
            catch (Exception e)
            {
                // the tile keeps its icon (or its last picture); the bench itself may still open (it builds again on its own screen)
                Debug.LogWarning($"[HandsOn] no {what} for '{t.Entry.Id}': {e.Message}");
                Drop(ref studio, ref bench);
                return false;
            }
        }

        void ShowOn(Tile t, Texture texture)
        {
            if (!t.View)
            {
                // the view belongs to the tile, not to the studio: it stays when the studio goes
                t.View = _making ? _making.Studio.Show(t.Picture) : _turn.Studio.Show(t.Picture);
                StudioReveal.On(t.View, _reduce, 0.45f, 0.02f);
            }
            t.View.texture = texture;
            t.View.enabled = true;
            t.Icon.enabled = false;
        }

        /// <summary>A copy of the studio's picture in a texture the gallery owns (dst reused when it has the size).</summary>
        static RenderTexture Snapshot(RenderTexture src, RenderTexture dst)
        {
            if (!src) return dst;
            try
            {
                if (!dst || dst.width != src.width || dst.height != src.height)
                {
                    Release(dst);
                    var d = src.descriptor;
                    d.depthBufferBits = 0;
                    d.msaaSamples = 1;
                    dst = new RenderTexture(d) { name = "HandsOnGalleryPicture" };
                    dst.Create();
                }
                if (SystemInfo.copyTextureSupport != CopyTextureSupport.None) Graphics.CopyTexture(src, 0, 0, dst, 0, 0);
                else Graphics.Blit(src, dst);
                return dst;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HandsOn] the gallery picture was not copied: " + e.Message);
                try { if (dst) Graphics.Blit(src, dst); } catch (Exception) { /* the tile keeps what it had */ }
                return dst;
            }
        }

        static void Release(RenderTexture rt)
        {
            if (!rt) return;
            rt.Release();
            Destroy(rt);
        }

        static void Drop(ref HandsOnStudio studio, ref Bench bench)
        {
            try { bench?.Dispose(); } catch (Exception e) { Debug.LogException(e); }
            bench = null;
            if (studio) Destroy(studio.gameObject);
            studio = null;
        }

        // ------------------------------------------------------------------ the turn

        /// <summary>
        /// The highlighted tile's picture turns: once the pictures are made and the cursor has rested a moment, its bench
        /// is built once more on a live studio; when the cursor moves on (or a bench opens), the last frame is kept as the
        /// tile's picture and the studio goes.
        /// </summary>
        void TurnTick(float dt)
        {
            bool want = _picturesDone && !_reduce && !_child && _tiles.Count > 0 && !_making
                && Time.unscaledTime - _restAt >= G.TurnDelay && !_turnFailed.Contains(_cursor) && (bool)_tiles[_cursor].Snap;
            if (_turnTile >= 0 && (!want || _turnTile != _cursor)) DropTurn();
            if (want && _turnTile < 0) StartTurn(_cursor);
            if (!_turn) return;
            var t = _tiles[_turnTile];
            t.Yaw = (float)AiOn.Game.HandsOn.OrbitState.Wrap(t.Yaw + G.TurnRate * dt);
            var c = _turn.HomeCentre;
            _turn.Orbit.Cut(t.Yaw, PicturePitch, _turn.HomeDistance, c.x, c.y, c.z);
            _turn.Tick(dt);
        }

        void StartTurn(int i)
        {
            var t = _tiles[i];
            if (!TryBuild(t, "turning picture", out _turn, out _turnBench)) { _turnFailed.Add(i); return; }
            _turnTile = i;
            ShowOn(t, _turn.Studio.Texture); // a live studio (HandsOnStudio.Create): drawn this frame, before the UI
        }

        void DropTurn()
        {
            if (_turnTile >= 0 && _turnTile < _tiles.Count && _turn)
            {
                var t = _tiles[_turnTile];
                t.Snap = Snapshot(_turn.Studio.Texture, t.Snap); // the angle it stopped at stays on the tile
                if (t.Snap && t.View) t.View.texture = t.Snap;
            }
            _turnTile = -1;
            Drop(ref _turn, ref _turnBench);
        }

        // ------------------------------------------------------------------ cursor, opening

        bool InputReady => IsTop && !_child && Time.unscaledTime - OpenedAt >= G.InputGuard && Time.unscaledTime - _guardAt >= G.InputGuard;

        void SetCursor(int i, bool speak)
        {
            if (_tiles.Count == 0) return;
            int next = Mathf.Clamp(i, 0, _tiles.Count - 1);
            if (next != _cursor) _restAt = Time.unscaledTime;
            _cursor = next;
            for (int k = 0; k < _tiles.Count; k++)
            {
                bool on = k == _cursor;
                _tiles[k].Plate.color = on ? Terminal.PlateHi : Terminal.Plate;
                _tiles[k].Bar.enabled = on;
                if (on && !_reduce) _tiles[k].Pop = 1f;
            }
            if (speak) { var t = _tiles[_cursor]; Say(G.SpokenTile(_cursor, t.Entry.Title, t.Entry.Blurb, t.Done)); }
        }

        /// <summary>Opens the bench of this id as its tile would (the smoke test); false when there is no such tile or one is open.</summary>
        public bool OpenBench(string id)
        {
            if (_child) return false;
            for (int i = 0; i < _tiles.Count; i++)
                if (_tiles[i].Entry.Id == id) { OpenAt(i); return true; }
            return false;
        }

        async void OpenAt(int i)
        {
            if (_child || i < 0 || i >= _tiles.Count) return;
            _child = true;
            SetCursor(i, false);
            UiSound.Play("click");
            var id = _tiles[i].Entry.Id;
            DropTurn(); // the gallery holds no live studio while the bench is up
            JObject r = null;
            // the bench window is slightly see-through: hide the tiles under it so their text does not show through
            CanvasGroup veil = null;
            if (Window && !Window.TryGetComponent(out veil)) veil = Window.gameObject.AddComponent<CanvasGroup>();
            if (veil) veil.alpha = 0f;
            try { r = await OpenBenchTask(id); }
            catch (Exception e) { Debug.LogException(e); }
            finally { _child = false; _guardAt = Time.unscaledTime; _restAt = Time.unscaledTime; if (veil) veil.alpha = 1f; }
            if (!this) return;
            if (G.Finished(r) && !_done.Contains(id))
            {
                _done.Add(id);
                try
                {
                    var store = Store();
                    if (store != null) store.Set(G.StoreKey, G.WithDone(store.Get(G.StoreKey), id));
                }
                catch (Exception e) { Debug.LogWarning("[HandsOn] the gallery record was not saved: " + e.Message); }
                RefreshMarks();
                Say(_tiles[i].Entry.Title + ", 해 봄.");
            }
        }

        async Task<JObject> OpenBenchTask(string id)
        {
            var options = G.FreeOptions(id, _profile, _reduce);
            var host = UnityStoryHost.Instance;
            // through the host when it is up: 도우미 모드 knows the screen, and a title return lets go as everywhere else
            if (host && host.Screens.ContainsKey(AiOn.Story.HandsOn.Screen)) return await host.Open(AiOn.Story.HandsOn.Screen, options) as JObject;
            return await HandsOnCatalog.Open(id, options);
        }

        // ------------------------------------------------------------------ frame

        protected override void Update()
        {
            base.Update();
            Fit();
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Animate(dt);
            TurnTick(dt);
            if (!InputReady) return;
            // no uGUI selection: Space / Enter never also "submit" the button clicked last
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null);
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            int dx = 0, dy = 0; bool open = false;
            if (kb != null)
            {
                for (int k = 0; k < _tiles.Count && k < 9; k++)
                    if (kb[Key.Digit1 + k].wasPressedThisFrame || kb[Key.Numpad1 + k].wasPressedThisFrame) { OpenAt(k); return; }
                dx += (kb.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.leftArrowKey.wasPressedThisFrame ? 1 : 0);
                dy += (kb.downArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.upArrowKey.wasPressedThisFrame ? 1 : 0);
                open |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            }
            if (gp != null)
            {
                dx += (gp.dpad.right.wasPressedThisFrame ? 1 : 0) - (gp.dpad.left.wasPressedThisFrame ? 1 : 0);
                dy += (gp.dpad.down.wasPressedThisFrame ? 1 : 0) - (gp.dpad.up.wasPressedThisFrame ? 1 : 0);
                open |= gp.buttonSouth.wasPressedThisFrame;
                if (gp.buttonEast.wasPressedThisFrame) { Finish("close"); return; }
            }
            if (dx != 0 || dy != 0)
            {
                int next = G.Move(_cursor, Math.Sign(dx), Math.Sign(dy), _tiles.Count);
                if (next != _cursor) { UiSound.Play("tick"); SetCursor(next, true); }
            }
            else if (open) OpenAt(_cursor);
        }

        /// <summary>The highlighted tile's plate settles from a small pop.</summary>
        void Animate(float dt)
        {
            foreach (var t in _tiles)
            {
                if (t.Pop <= 0f) continue;
                t.Pop = Mathf.Max(0f, t.Pop - dt * 4f);
                t.Root.localScale = Vector3.one * (1f + 0.025f * HudMotion.OutCubic(t.Pop));
            }
        }

        void Fit()
        {
            if (!Root || !Window) return;
            float cw = Root.rect.width;
            if (cw <= 0 || Mathf.Approximately(cw, _fitFor)) return;
            _fitFor = cw;
            float k = G.FitScale(cw, Root.rect.height);
            Window.localScale = new Vector3(k, k, 1f);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>A label's box made as tall as its wrapped text (its width already set); returns that height.</summary>
        static float FitHeight(Text t)
        {
            var rt = t.rectTransform;
            float h = Mathf.Ceil(t.preferredHeight) + 2f;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            return h;
        }

        static IStoryStore Store()
        {
            var runner = FindFirstObjectByType<StoryRunner>();
            return runner && runner.Director != null ? runner.Director.Store : null;
        }

        void Say(string text)
        {
            if (string.IsNullOrEmpty(text) || _profile != "lowvision") return;
            if (!_voiceLooked) { _voiceLooked = true; _voice = FindFirstObjectByType<AiOn.Settings.HostSettings>(); }
            if (_voice) _voice.Speak(AiOn.Game.EasyKorean.Of(text));
        }

        bool _companion;

        void ToCompanion(bool on)
        {
            if (on == _companion) return;
            _companion = on;
            if (on) AiOn.Game.Companion.PushScreen(G.Screen); else AiOn.Game.Companion.PopScreen(G.Screen);
        }

        void Cleanup()
        {
            ToCompanion(false);
            Drop(ref _making, ref _makingBench);
            Drop(ref _turn, ref _turnBench);
            _turnTile = -1;
            foreach (var t in _tiles)
            {
                if (t.View) t.View.texture = null;
                Release(t.Snap);
                t.Snap = null;
            }
            if (_current == this) _current = null;
        }

        /// <summary>Runs an action when the screen's object goes (a UiScreen's own OnDestroy must stay the base's).</summary>
        sealed class Janitor : MonoBehaviour
        {
            public Action Gone;
            void OnDestroy() { var g = Gone; Gone = null; g?.Invoke(); }
        }
    }
}

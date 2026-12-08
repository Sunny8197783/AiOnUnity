// The original ui/menu.js screens: landing (start screen with the animated skyline), pause, settings, about.
// Texts, button lists, the settings form and its result are in MenuLogic.cs; this file only draws and handles input.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Story;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>Registers landing, pause, settings and about on the story host.</summary>
    public static class MenuScreens
    {
        public static void Register(UnityStoryHost host)
        {
            host.Screens["landing"] = LandingScreen.Open;
            host.Screens["pause"] = PauseScreen.Open;
            host.Screens["settings"] = SettingsScreen.Open;
            host.Screens["about"] = AboutScreen.Open;
            SceneSelectScreen.Register(host); // the judge entry's 장면 바로가기
        }
    }

    // =====================================================================================================
    // landing({ hasSave, endings, challenges }) -> 'new'|'continue'|'settings'|'about'|'gallery'|'records'|'lounge'
    // =====================================================================================================
    public class LandingScreen : UiScreen
    {
        bool _hasSave; int _endings, _challenges;
        const int ArtOrder = 221; // the screen canvas is 220: its window fill, then the skyline (221), then the front (222)
        readonly MenuFocusRing _ring = new();

        // skyline
        Skyline _sky;
        Image[] _skyBands;
        Image _glow;
        readonly List<(Skyline.Window w, Image img, int layer)> _wins = new();
        readonly List<Text> _numbers = new();
        CanvasGroup _stars, _exits;
        int[] _state;
        bool _still;

        public static async Task<JToken> Open(JObject o)
        {
            var (hasSave, endings, challenges) = MenuLogic.LandingOptions(o);
            var r = await Show<LandingScreen>(s => { s._hasSave = hasSave; s._endings = endings; s._challenges = challenges; }, 1920, 1080);
            return r == null ? null : new JValue((string)r);
        }

        protected override void Build()
        {
            Window.GetComponent<Image>().color = MenuBits.Hex("#05070f");
            var host = UnityStoryHost.Instance;
            _still = host && host.ReduceMotion;
            // "그래픽 사실화": behind the menu, the real town at night (its own lit windows, street lamps, sky and fog) seen
            // from across the road, the camera drifting slowly; the flat 2D skyline stays as the fallback when the town
            // is not the loaded level (an editor test scene)
            _backdrop = TitleBackdrop.Begin(host);
            if (_backdrop) Window.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            else BuildSkyline();

            // Everything in front of the skyline sits on its own canvas after the skyline's: a nested canvas draws over
            // its parent's graphics, so without this the lit windows would draw across the text, buttons and panel.
            var front = UiKit.Rect("Front", Window); UiKit.Fill(front);
            _front = front;
            var fc = front.gameObject.AddComponent<Canvas>();
            fc.overrideSorting = true; fc.sortingOrder = ArtOrder + 1; // explicitly after the skyline canvas (equal orders draw in no fixed order)
            front.gameObject.AddComponent<GraphicRaycaster>();

            // shade for legibility (original .landing-shade): a soft left-to-right gradient over the whole screen and
            // a fade up from the bottom, so the hero copy reads and nothing ends on a hard edge
            var tint = new Color(0.02f, 0.03f, 0.05f, 1);
            UiKit.Fill(ScreenDecor.Raw("Shade", front, ScreenDecor.LandingShade, tint).rectTransform);
            var foot = ScreenDecor.Raw("ShadeBottom", front, ScreenDecor.FadeUp, new Color(tint.r, tint.g, tint.b, ScreenDecor.A(0.9f))).rectTransform;
            foot.anchorMin = Vector2.zero; foot.anchorMax = new Vector2(1, 0); foot.pivot = new Vector2(0.5f, 0);
            foot.offsetMin = Vector2.zero; foot.offsetMax = new Vector2(0, 1080 * 0.3f);
            BuildFront(front);
        }

        // Two columns that flow top to bottom (layout groups, so a larger 글자 크기 pushes down instead of overlapping):
        // the hero copy, actions and fiction note on the left; the chapters and the key hints on the right. A column that
        // grows past the screen at 글자 크기 아주 크게 is scaled down as a whole (MenuBits.FitHeight), never clipped.
        const float ColTop = 104, LeftX = 120, LeftW = 1020, RightX = 1196, RightW = 624, ColBottom = 1080 - 36;
        static readonly Color SoftTeal = MenuBits.Hex("#7fd8cc");

        void BuildFront(RectTransform Window)
        {
            // ---- left column: eyebrow, title, pitch, the loop, actions, fiction note
            var hero = UiKit.Rect("Hero", Window);
            UiKit.At(hero, LeftX, ColTop, LeftW, 0);
            var hv = MenuBits.Stack(hero, 0);
            hv.childForceExpandWidth = false; // a text is as wide as it needs (up to the column), so a capped note stays capped
            hero.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            UiKit.LabelPx("Eyebrow", hero, $"<color=#3cc6b5>●</color>  {MenuLogic.LandingEyebrow}", Readability.Body, UiKit.Dim);
            Space(hero, 10);
            var title = UiKit.LabelPx("Title", hero, $"<color=#9aa6ad>〈</color>{MenuLogic.LandingTitleKo}<color=#9aa6ad>〉</color>", 104, UiKit.Ink, style: FontStyle.Bold);
            title.fontSize = Mathf.Min(title.fontSize, 112); // display type: already 104 px, it does not need to grow with 글자 크기
            UiKit.LabelPx("TitleEn", hero, MenuLogic.LandingTitleEn, 30, UiKit.Amber);
            Space(hero, 22);
            UiKit.LabelPx("Pitch", hero, MenuLogic.LandingPitch, 34, UiKit.Ink, style: FontStyle.Bold);
            Space(hero, 12);
            var sub = UiKit.LabelPx("Sub", hero, MenuLogic.LandingSub, Readability.Read, UiKit.Dim);
            MenuBits.Fixed(sub, w: Mathf.Min(LeftW, Readability.LineWidth(MenuBits.Sc(Readability.Read), 42)));
            Space(hero, 24);

            // the loop: four chips in a row
            var loop = UiKit.Rect("Loop", hero);
            var lh = loop.gameObject.AddComponent<HorizontalLayoutGroup>();
            lh.spacing = 14; lh.childControlWidth = lh.childControlHeight = true; lh.childForceExpandWidth = lh.childForceExpandHeight = false;
            float chipH = MenuBits.LineH(Readability.Body) + 18;
            for (int i = 0; i < MenuLogic.LandingLoop.Length; i++)
            {
                var chip = ScreenDecor.Rounded("Loop" + i, loop, new Color(0.05f, 0.08f, 0.1f, ScreenDecor.A(0.85f)));
                var ct = UiKit.LabelPx("Text", chip.transform, $"<color=#3cc6b5><b>{i + 1}</b></color>  {MenuLogic.LandingLoop[i]}", Readability.Body, UiKit.Ink, TextAnchor.MiddleCenter);
                UiKit.Fill(ct.rectTransform);
                MenuBits.Fixed(chip, Mathf.Max(150, Mathf.Ceil(ct.preferredWidth) + 40), chipH);
            }
            Space(hero, 34);

            // actions: the big ones in a row, the ghost ones below them in a grid of three
            var bigRow = UiKit.Rect("Actions", hero);
            var bh = bigRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.spacing = 20; bh.childControlWidth = bh.childControlHeight = true; bh.childForceExpandWidth = bh.childForceExpandHeight = false;
            Space(hero, 16);
            var grid = UiKit.Rect("More", hero);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.spacing = new Vector2(16, 12);
            g.cellSize = new Vector2((LeftW - 2 * 16) / 3f, Mathf.Max(58, MenuBits.LineH(Readability.Body) + 18));
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 3;
            g.startAxis = GridLayoutGroup.Axis.Horizontal; g.childAlignment = TextAnchor.UpperLeft;
            float bigH = Mathf.Max(76, MenuBits.LineH(28) + 20);

            var buttons = MenuLogic.LandingButtons(_hasSave, _endings, _challenges, Challenges.All.Count);
            Button focus = null;
            foreach (var mb in buttons)
            {
                var id = mb.Id;
                // 손으로 익히기 opens over the landing (no story is needed); every other pick goes back to the title loop
                Action pick = id == AiOn.UI.HandsOn.HandsOnGalleryLogic.MenuId ? OpenHandsOn : () => { if (_handsOn) return; MenuBits.Cue(); Finish(id); };
                var b = MenuBits.BtnPx(mb.Ghost ? grid : bigRow, mb.Label, mb.Primary, mb.Ghost, pick, mb.Ghost ? Readability.Body : 28);
                if (!mb.Primary) b.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.07f, ScreenDecor.A(mb.Ghost ? 0.8f : 0.88f)); // dark fill: the skyline never reads through
                if (id == "scenes" || id == "teacher" || id == FamilyCard.Screen || id == Archive.Screen || id == AiOn.UI.HandsOn.HandsOnGalleryLogic.MenuId)
                {
                    // the judge / classroom / learning entries read as their own row: a teal-tinted fill and teal text
                    b.GetComponent<Image>().color = new Color(0.05f, 0.13f, 0.13f, ScreenDecor.A(0.88f));
                    var t = b.GetComponentInChildren<Text>(); if (t) t.color = MenuBits.Hex("#6fe0d2");
                }
                if (!mb.Ghost)
                {
                    var t = b.GetComponentInChildren<Text>();
                    MenuBits.Fixed(b, Mathf.Max(300, (t ? Mathf.Ceil(t.preferredWidth) : 0) + 64), bigH);
                }
                _ring.Add(b);
                if (mb.Autofocus) focus = b;
            }
            Space(hero, 28);
            var note = UiKit.LabelPx("Fiction", hero, MenuLogic.FictionNote, Readability.Small, UiKit.Dim);
            MenuBits.Fixed(note, w: Mathf.Min(LeftW, Readability.LineWidth(MenuBits.Sc(Readability.Small), 42)));
            MenuBits.FitHeight(hero, ColBottom - ColTop, 0.6f);

            // ---- right column: chapters (original .landing-chapters), then the keys
            var right = UiKit.Rect("Side", Window);
            UiKit.At(right, RightX, ColTop, RightW, 0);
            MenuBits.Stack(right, 18);
            right.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var ch = UiKit.Box("Chapters", right, new Color(0.047f, 0.07f, 0.082f, ScreenDecor.A(0.94f)));
            MenuBits.Stack(ch, 16, new RectOffset(32, 32, 28, 30));
            UiKit.LabelPx("Head", ch.transform, MenuLogic.LandingChaptersHead, Readability.Heading, UiKit.Ink, style: FontStyle.Bold);
            for (int i = 0; i < MenuLogic.Chapters.Length; i++)
            {
                var c = MenuLogic.Chapters[i];
                var row = UiKit.Rect("Chapter" + i, ch.transform);
                var rh = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                rh.spacing = 16; rh.childAlignment = TextAnchor.UpperLeft;
                rh.childControlWidth = rh.childControlHeight = true; rh.childForceExpandWidth = rh.childForceExpandHeight = false;
                var no = UiKit.LabelPx("No", row, c[0], Readability.Small, UiKit.Teal, style: FontStyle.Bold);
                MenuBits.Fixed(no, w: Mathf.Max(96, MenuBits.Measure("프롤로그", MenuBits.Sc(Readability.Small), FontStyle.Bold) + 8));
                var body = UiKit.Rect("Body", row);
                MenuBits.Stack(body, 3);
                MenuBits.Fixed(body, w: 10, flexW: 1);
                UiKit.LabelPx("Main", body, c[1], Readability.Button, UiKit.Ink, style: FontStyle.Bold);
                if (!string.IsNullOrEmpty(c[2])) UiKit.LabelPx("When", body, c[2], Readability.Small, SoftTeal);
                // at 글자 크기 크게 and up the one-line summaries are left out: the column then still fits the screen
                // with every chapter's name and time at the chosen size
                if (TextScaler.Scale <= 1.2f) UiKit.LabelPx("Line", body, c[3], 21, UiKit.Dim);
            }
            var keys = string.Join("     ", MenuLogic.LandingKeys.Select(k => $"<color=#f1f5f9><b>{k[0]}</b></color>  {k[1]}"));
            UiKit.LabelPx("Keys", right, keys, Readability.Small, UiKit.Dim);
            MenuBits.FitHeight(right, ColBottom - ColTop);

            if (focus) _ring.Focus((RectTransform)focus.transform); else _ring.Focus(0);
        }

        /// <summary>A fixed gap in a layout column.</summary>
        static void Space(RectTransform col, float h) => UiKit.Height(UiKit.Rect("Gap", col), h);

        void BuildSkyline()
        {
            var art = UiKit.Rect("Art", Window);
            UiKit.Fill(art);
            var ac = art.gameObject.AddComponent<Canvas>(); // its own canvas: the per-frame window changes do not rebuild the menu
            ac.overrideSorting = true; ac.sortingOrder = ArtOrder;
            _sky = new Skyline(1920, 1080);
            float ground = (float)_sky.Ground;

            const int bands = 24;
            _skyBands = new Image[bands];
            for (int i = 0; i < bands; i++)
            {
                var b = UiKit.Box("Sky" + i, art, Color.black);
                UiKit.At(b.rectTransform, 0, ground * i / bands, 1920, ground / bands + 1);
                _skyBands[i] = b;
            }
            var starRoot = UiKit.Rect("Stars", art); UiKit.Fill(starRoot);
            _stars = starRoot.gameObject.AddComponent<CanvasGroup>();
            foreach (var s in _sky.Stars)
                UiKit.At(UiKit.Box("Star", starRoot, MenuBits.Hex("#e8eefc")).rectTransform, (float)s.X, (float)s.Y, (float)Math.Max(1, s.R), (float)Math.Max(1, s.R));
            // moon and halo: soft round sprites, top right above the chapter panel (panel top is y 132; halo ends at y 122)
            const float moonX = 1690, moonY = 66;
            var halo = UiKit.Box("Halo", art, new Color(0.94f, 0.93f, 0.86f, 0.16f)); halo.sprite = ScreenDecor.Glow;
            UiKit.At(halo.rectTransform, moonX - 56, moonY - 56, 112, 112);
            var moon = UiKit.Box("Moon", art, MenuBits.Hex("#f1ecdd")); moon.sprite = ScreenDecor.Moon;
            UiKit.At(moon.rectTransform, moonX - 14, moonY - 14, 28, 28);
            _glow = UiKit.Box("Glow", art, new Color(1, 0.67f, 0.35f, 0.2f));
            UiKit.At(_glow.rectTransform, 0, ground - 1080 * 0.12f, 1920, 1080 * 0.12f);

            for (int li = 0; li < 3; li++)
            {
                var layer = UiKit.Rect("Layer" + li, art); UiKit.Fill(layer);
                var col = MenuBits.Hex(Skyline.LayerColors[li]);
                foreach (var b in _sky.Layers[li])
                {
                    UiKit.At(UiKit.Box("Slab", layer, col).rectTransform, (float)b.X, (float)b.Y, (float)b.W, (float)b.H);
                    if (li == 1)
                    {
                        var roof = MenuBits.Hex("#161c2a");
                        UiKit.At(UiKit.Box("Roof", layer, roof).rectTransform, (float)(b.X + b.W * 0.42), (float)b.Y - 10, (float)(b.W * 0.16), 10);
                        UiKit.At(UiKit.Box("Parapet", layer, roof).rectTransform, (float)b.X, (float)b.Y - 3, (float)b.W, 3);
                    }
                    foreach (var w in b.Win)
                    {
                        var img = UiKit.Box("Win", layer, MenuBits.Hex(w.Col));
                        UiKit.At(img.rectTransform, (float)w.X, (float)w.Y, (float)Math.Max(1, w.W), (float)Math.Max(1, w.H));
                        _wins.Add((w, img, li));
                    }
                    if (b.Label != null)
                    {
                        // a numeral painted on the slab (a print in the picture, not reading text: no floor, kept at 14+)
                        int size = Mathf.Max(Readability.PrintFloor, Mathf.RoundToInt((float)(b.W * 0.16)));
                        var t = UiKit.Print("No", layer, b.Label, size, new Color(0.86f, 0.89f, 0.93f, 0.55f), TextAnchor.UpperCenter, FontStyle.Bold);
                        UiKit.At(t.rectTransform, (float)b.X, (float)(b.Y + b.W * 0.2 - size), (float)b.W, size * 1.3f);
                        _numbers.Add(t);
                    }
                }
            }
            var exitRoot = UiKit.Rect("ExitLights", art); UiKit.Fill(exitRoot);
            _exits = exitRoot.gameObject.AddComponent<CanvasGroup>();
            var green = new Color(60 / 255f, 230 / 255f, 140 / 255f);
            foreach (var b in _sky.Layers[1])
                for (int f = 1; f < 15; f += 2)
                    UiKit.At(UiKit.Box("Exit", exitRoot, green).rectTransform, (float)(b.X + b.W - 7), (float)(b.Y + b.H / 15 * f + 4), 3, 2);

            UiKit.At(UiKit.Box("Ground", art, MenuBits.Hex("#07090e")).rectTransform, 0, ground, 1920, 1080 - ground);
            foreach (var x in _sky.Poles)
            {
                var pole = MenuBits.Hex("#05070b");
                UiKit.At(UiKit.Box("Pole", art, pole).rectTransform, (float)x - 2.5f, ground - 1080 * 0.3f, 5, 1080 * 0.3f);
                UiKit.At(UiKit.Box("Arm", art, pole).rectTransform, (float)x - 18, ground - 1080 * 0.28f, 36, 3);
            }
            _state = new int[_wins.Count];
            for (int i = 0; i < _state.Length; i++) _state[i] = -1;
            Animate(0);
        }

        void Animate(double now)
        {
            double p = Skyline.Phase(now, _still), dark = Skyline.Dark(p);
            var stops = Skyline.Sky(dark);
            for (int i = 0; i < _skyBands.Length; i++)
            {
                float k = (i + 0.5f) / _skyBands.Length;
                Color a = MenuBits.Rgb(stops[0]), m = MenuBits.Rgb(stops[1]), h = MenuBits.Rgb(stops[2]);
                _skyBands[i].color = k < 0.55f ? Color.Lerp(a, m, k / 0.55f) : Color.Lerp(m, h, (k - 0.55f) / 0.45f);
            }
            _stars.alpha = (float)(0.15 + dark * 0.85) * 0.8f;
            _glow.color = new Color(1, 0.67f, 0.35f, (float)(0.22 * (1 - dark)) * 0.6f);
            _exits.alpha = dark > 0.2 ? (float)dark : 0;
            // building numbers: quieter on the left half, where they would sit under the hero copy and buttons
            for (int i = 0; i < _numbers.Count; i++)
            {
                var t = _numbers[i];
                float a = (float)(0.55 - dark * 0.35);
                var rt = t.rectTransform;
                float cx = rt.anchoredPosition.x + rt.sizeDelta.x / 2, ty = -rt.anchoredPosition.y;
                // none behind the hero copy and buttons (light text at a low alpha still reads about .4 in linear blending)
                if (cx < 1000 && ty > 100 && ty < 820) a = 0;
                else if (cx < 960) a = Mathf.Min(a, 0.25f) * 0.6f;
                t.color = new Color(0.86f, 0.89f, 0.93f, a);
            }
            for (int i = 0; i < _wins.Count; i++)
            {
                var (w, img, li) = _wins[i];
                int st = _sky.WindowOn(w, p, now) ? 1 : Skyline.EmergencyLight(w, dark) ? 2 : 0;
                if (st == 2)
                {
                    var c = MenuBits.Hex("#f3f6ff"); c.a = (float)(0.5 + 0.5 * Math.Sin(now / 400 + w.K * 99)); img.color = c;
                    img.enabled = true;
                }
                else if (st != _state[i])
                {
                    img.enabled = st == 1;
                    if (st == 1) { var c = MenuBits.Hex(w.Col); c.a = li == 0 ? 0.55f : 0.92f; img.color = c; }
                }
                _state[i] = st;
            }
        }

        bool _backdrop;

        void OnDisable() { if (_backdrop) { TitleBackdrop.End(UnityStoryHost.Instance); _backdrop = false; } }

        protected override void Update()
        {
            base.Update();
            if (_backdrop) TitleBackdrop.Step(UnityStoryHost.Instance, Time.unscaledTime, _still);
            if (!_still && _sky != null) Animate(Time.unscaledTime * 1000.0);
            if (Time.unscaledTime - OpenedAt < 0.2f || _handsOn || Time.unscaledTime - _handsOnClosedAt < 0.22f) return;
            _ring.Tick(Keyboard.current);
        }

        // 손으로 익히기: the gallery is a screen over the landing; the landing's keys rest while it is open and for a moment
        // after. The landing's front (hero, buttons, chapters) is on its own nested canvas with its own raycaster: it is
        // hidden while the gallery is up, so nothing of the title draws over the gallery or takes its clicks.
        bool _handsOn;
        float _handsOnClosedAt = -10f;
        RectTransform _front;

        async void OpenHandsOn()
        {
            if (_handsOn) return;
            _handsOn = true;
            MenuBits.Cue();
            if (_front) _front.gameObject.SetActive(false);
            try { await AiOn.UI.HandsOn.HandsOnGalleryScreen.Open(); }
            catch (Exception e) { Debug.LogException(e); }
            finally
            {
                _handsOn = false;
                _handsOnClosedAt = Time.unscaledTime;
                if (this && _front) _front.gameObject.SetActive(true);
            }
        }
    }

    /// <summary>
    /// The title's 3D backdrop: the town level at night from the pavement by the corner shops, 103동 and the moon above, the camera
    /// drifting on a slow arc (still under reduce motion). The landing screen begins it when the town is the loaded level
    /// and ends it when it closes; the story sets its own look and camera when a run starts.
    /// </summary>
    public static class TitleBackdrop
    {
        /// <summary>Camera path (Unity coordinates): from A to B and back over Period seconds, always looking at Target.</summary>
        /// From across the main road, a little above the street lamps: 103동's lit facade and its neighbours in the open band
        /// between the hero copy and the chapter panel, the corner shops and the lamps along the bottom.
        public static readonly Vector3 A = new(18f, 10f, 34f), B = new(28f, 11.5f, 32f), Target = new(70f, 20f, -40f);
        public const float Period = 90f, Fov = 50f;

        /// <summary>Exposure lift (stops) of the night look behind the title: the street's own night grade read as a black
        /// field behind the menu.</summary>
        public const float ExposureLift = 1.2f;

        static string s_envBefore;

        /// <summary>The camera position at time t (pure; tested): a smooth back-and-forth between A and B.</summary>
        public static Vector3 PositionAt(float t, bool still)
        {
            if (still) return Vector3.Lerp(A, B, 0.5f);
            float k = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f / Period);
            return Vector3.Lerp(A, B, k);
        }

        public static bool Begin(UnityStoryHost host)
        {
            var env = AiOn.Levels.EnvironmentController.Instance;
            if (!host || host.LevelId != "town" || !env) return false;
            // the preloaded town is in the look the story left it in (StoryDirector.Preload: afternoon); End puts it back
            s_envBefore = host.Env;
            host.SetEnv("night", 0);
            env.SetGradeOverride(new Newtonsoft.Json.Linq.JObject { ["exposure"] = ExposureLift });
            Step(host, Time.unscaledTime, host.ReduceMotion);
            return true;
        }

        public static void Step(UnityStoryHost host, float t, bool still)
        {
            var rig = host ? host.cameraRig : null;
            if (!rig || host.LevelId != "town") return; // another level loaded under the title (a test drive): leave its camera alone
            rig.overrideActive = true; // set directly each frame (no CameraShot allocated per frame)
            rig.overridePosition = PositionAt(t, still);
            rig.overrideTarget = Target;
            rig.overrideFov = Fov;
        }

        public static void End(UnityStoryHost host)
        {
            if (!host) return;
            host.SetCameraOverride(null);
            // the story resumes in the town's own look, not the title's night (Evac and the town resume paths rely on it)
            if (s_envBefore != null && host.LevelId == "town" && host.Env == "night") host.SetEnv(s_envBefore, 0);
            else if (AiOn.Levels.EnvironmentController.Instance) AiOn.Levels.EnvironmentController.Instance.SetGradeOverride(null);
            s_envBefore = null;
        }
    }

    // =====================================================================================================
    // pause() -> 'resume'|'settings'|'save'|'lounge'|'menu'
    // =====================================================================================================
    public class PauseScreen : UiScreen
    {
        readonly MenuFocusRing _ring = new();
        RectTransform _confirm;
        Button _menuBtn, _exitBtn;
        bool _confirmOpen;

        public const float W = 1240, H = 960;

        public static async Task<JToken> Open(JObject o)
        {
            var r = await Show<PauseScreen>(null, W, H);
            return r == null ? null : new JValue((string)r);
        }

        protected override object EscapeResult() => "resume";

        protected override void Build()
        {
            float top = MenuBits.Header(Window, MenuLogic.PauseEyebrow, MenuLogic.PauseTitle) + 24;
            const float bx = 40, bw = 440;
            float bh = Mathf.Max(64, MenuBits.LineH(26) + 20), step = bh + 14;
            var list = MenuLogic.PauseButtons();
            for (int i = 0; i < list.Count; i++)
            {
                var mb = list[i];
                var id = mb.Id;
                Action click = id == "menu?" ? ShowConfirm : () => { MenuBits.Cue(); Finish(id); };
                var b = MenuBits.BtnPx(Window, mb.Label, mb.Primary, mb.Ghost, click, 26);
                UiKit.At((RectTransform)b.transform, bx, top + i * step, bw, bh);
                if (id == "menu?") _menuBtn = b;
            }

            // the confirm box grows with its text (layout group), its two buttons side by side under it
            _confirm = UiKit.Box("Confirm", Window, ScreenDecor.Over(UiKit.Panel, UiKit.Amber, 0.12f)).rectTransform;
            UiKit.At(_confirm, bx, top + list.Count * step + 10, bw, 0);
            MenuBits.Stack(_confirm, 18, new RectOffset(24, 24, 22, 22));
            _confirm.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UiKit.LabelPx("Text", _confirm, MenuLogic.PauseConfirmText, Readability.Body, UiKit.Ink);
            var pair = UiKit.Rect("Buttons", _confirm);
            var ph = pair.gameObject.AddComponent<HorizontalLayoutGroup>();
            ph.spacing = 16; ph.childControlWidth = ph.childControlHeight = true; ph.childForceExpandWidth = ph.childForceExpandHeight = true;
            MenuBits.Fixed(pair, h: Mathf.Max(60, MenuBits.LineH(Readability.Button) + 18));
            _exitBtn = MenuBits.BtnPx(pair, "나가기", true, false, () => { MenuBits.Cue(); Finish("menu"); });
            var cancel = MenuBits.BtnPx(pair, "취소", false, true, HideConfirm);
            _confirm.gameObject.SetActive(false);

            // key list (original dl.key-list): the whole key table (UiKeys), one row each, key and what side by side;
            // rows grow when a long key wraps, and the list scrolls (with a cue) if it ever runs past its box
            const float kx = 520, kw = W - kx - 40;
            var keys = UiKit.Box("Keys", Window, new Color(0, 0, 0, 0.18f)).rectTransform;
            UiKit.At(keys, kx, top, kw, H - top - 40);
            var col = UiKit.ScrollList("List", keys, 0);
            var sr = col.parent.GetComponent<ScrollRect>();
            col.parent.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            col.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, 10, 10);
            ScrollCue.Attach(sr, ScreenDecor.Over(UiKit.Panel, Color.black, 0.18f), 48, 2);
            var rows = MenuLogic.PauseKeysFor(DemoKeyHint.On); // a prepared run adds F10 처음 화면으로
            float keyW = Mathf.Min(300, kw * 0.46f);
            for (int i = 0; i < rows.Length; i++)
            {
                var k = rows[i];
                var row = UiKit.Box("Row", col, new Color(1, 1, 1, i % 2 == 0 ? 0.025f : 0f));
                var rh = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                rh.padding = new RectOffset(20, 20, 6, 6); rh.spacing = 16; rh.childAlignment = TextAnchor.MiddleLeft;
                rh.childControlWidth = rh.childControlHeight = true; rh.childForceExpandWidth = rh.childForceExpandHeight = false;
                MenuBits.Fixed(UiKit.LabelPx("Key", row.transform, k[0], Readability.Small, UiKit.Ink, style: FontStyle.Bold), w: keyW);
                MenuBits.Fixed(UiKit.LabelPx("What", row.transform, k[1], Readability.Small, UiKit.Dim), w: 10, flexW: 1);
            }
            Ring();
            _ring.Focus(0);
        }

        void Ring()
        {
            // the modal traps focus over every visible button in DOM order (the confirm's two follow the menu's five)
            _ring.Clear();
            foreach (var b in Window.GetComponentsInChildren<Button>()) _ring.Add(b);
        }

        void ShowConfirm()
        {
            _confirmOpen = true;
            _confirm.gameObject.SetActive(true);
            Ring();
            _ring.Focus((RectTransform)_exitBtn.transform); // confirmBox.querySelector('.btn').focus()
        }

        void HideConfirm()
        {
            _confirmOpen = false;
            _confirm.gameObject.SetActive(false);
            Ring();
            _ring.Focus((RectTransform)_menuBtn.transform);
        }

        protected override void Update()
        {
            if (Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                bool open = _confirmOpen;
                var r = MenuLogic.PauseEscape(ref open);
                if (r == null) HideConfirm(); else Finish(r);
                return;
            }
            _ring.Tick(kb);
        }
    }

    // =====================================================================================================
    // settings(current) -> { quality, qualityAuto, volume, mute, captions, reduceMotion, textScale, view, sensitivity,
    //   minimap, volAmbience, volEffects, volUi, profile, memoryCue, ...the rest of current }
    // =====================================================================================================
    public class SettingsScreen : UiScreen
    {
        SettingsForm _form;
        // the rows are sized to their text now (radio cells, switches, sliders): a column longer than its view scrolls with
        // the cue; 1040 keeps the window inside 1080 - 2 x 16 so it is never scaled down at 글자 크기 보통
        const float WinH = 1040;
        readonly MenuFocusRing _ring = new() { ArrowsMove = false };
        static readonly Color ListBg = new(0.057f, 0.082f, 0.09f);
        readonly Dictionary<string, Action> _refresh = new();

        public static async Task<JToken> Open(JObject current)
        {
            var form = new SettingsForm(current);
            var r = await Show<SettingsScreen>(s => s._form = form, 1720, WinH);
            return r as JObject ?? form.Cancel();
        }

        /// <summary>Copies what the story reads (captions, profile, memory cue, reduced motion) into the host's settings.</summary>
        public static void ApplyTo(StorySettings s, JObject result)
        {
            if (s == null || result == null) return;
            var (captions, profile, memoryCue, reduceMotion) = MenuLogic.StoryFields(result);
            s.Captions = captions; s.Profile = profile; s.MemoryCue = memoryCue; s.ReduceMotion = reduceMotion;
        }

        protected override object EscapeResult() => _form.Cancel();

        protected override void Build()
        {
            float top = MenuBits.Header(Window, SettingsForm.Eyebrow, SettingsForm.Title) + 16;
            // the two columns run down to 20 px above the 취소 / 적용 row; a column longer than its view gets a thin
            // scrollbar and a fade at the bottom so it is clear that more follows
            float btnH = Mathf.Max(60, MenuBits.LineH(Readability.Button) + 18), btnY = WinH - 28 - btnH, viewH = btnY - 20 - top;
            var leftView = UiKit.Rect("Left", Window); UiKit.At(leftView, 40, top, 800, viewH);
            var rightView = UiKit.Rect("Right", Window); UiKit.At(rightView, 880, top, 800, viewH);
            var left = UiKit.ScrollList("List", leftView, 8);
            var right = UiKit.ScrollList("List", rightView, 8);
            // the range labels share one width per screen (the sliders line up), wide enough for the longest label
            int rangePx = MenuBits.Sc(Readability.Body);
            float widest = 0;
            foreach (var r in new[] { _form.Brightness, _form.Sensitivity, _form.Volume }.Concat(_form.BusRanges))
                widest = Mathf.Max(widest, MenuBits.Measure(r.Label, rangePx));
            _rangeLabelW = Mathf.Clamp(widest + 16, 260, 788 * 0.5f);
            _rangeOutW = Mathf.Max(96, MenuBits.Measure("3.00배", rangePx, FontStyle.Bold) + 12);
            ScrollCue.Attach(left.parent.GetComponent<ScrollRect>(), ListBg, 64, -12);  // the bar just outside each column
            ScrollCue.Attach(right.parent.GetComponent<ScrollRect>(), ListBg, 64, -12);
            const float W = 788;

            // Left: the four choices (그래픽 품질, 시점, 글자 크기, 체험 모드). Right: 조작 (one slider and one switch), 소리,
            // 접근성. Measured at the default text size: left about 645 px, right about 730 px, both inside the 770 px views,
            // so nothing starts cut off under the fade; a larger text size still scrolls with the cue.
            // 화면 밝기 (feedback B3) is a slider under 그래픽 품질; the left column may now scroll a little, with the cue.
            var boxes = new List<RectTransform>();
            foreach (var g in _form.LeftRadios)
            {
                boxes.Add(RadioGroupUi(left, g, W));
                if (g.Name == "quality") RangeUi(left, _form.Brightness, W);
            }
            // 쉬운 한국어 · 도우미 모드 (competition upgrade): one row of two switches, so the left column still fits its view
            Legend(left, SettingsForm.TogetherLegend);
            var together = UiKit.Rect("Together", left);
            var th = together.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.spacing = 8; th.childControlWidth = th.childControlHeight = true; th.childForceExpandWidth = th.childForceExpandHeight = true;
            for (int i = 0; i < _form.TogetherToggles.Length; i++) ToggleUi(left, _form.TogetherToggles[i], W, together);

            Legend(right, SettingsForm.ControlsLegend);
            RangeUi(right, _form.Sensitivity, W);
            ToggleUi(right, _form.Minimap, W);
            Legend(right, SettingsForm.SoundLegend);
            RangeUi(right, _form.Volume, W);
            foreach (var r in _form.BusRanges) RangeUi(right, r, W);
            ToggleUi(right, _form.Mute, W);
            Legend(right, SettingsForm.AccessLegend);
            foreach (var t in _form.AccessToggles) ToggleUi(right, t, W);

            var cancel = MenuBits.BtnPx(Window, "취소", false, true, () => Finish(_form.Cancel()));
            UiKit.At((RectTransform)cancel.transform, 1180, btnY, 240, btnH);
            var apply = MenuBits.BtnPx(Window, "✓ 적용", true, false, Submit);
            UiKit.At((RectTransform)apply.transform, 1440, btnY, 240, btnH);
            _ring.Add(cancel);
            _ring.Add(apply);

            // the original focuses the first checked input (by its box: the brightness row sits between the groups in the ring)
            int first = 0;
            for (int i = 0; i < _form.LeftRadios.Count; i++) if (_form.Radio[_form.LeftRadios[i].Name] != null) { first = i; break; }
            _ring.Focus(boxes[first]);
        }

        /// <summary>
        /// 화면 밝기 shows at once while its slider moves (the world behind the screen brightens); 적용 keeps it and 취소 puts the
        /// saved value back, since the director applies whichever object the screen returns (HostSettings.Apply).
        /// </summary>
        void Preview(string name)
        {
            if (name == SettingsForm.BrightnessKey) AiOn.Rendering.AtmosphereDirector.Brightness = AiOn.Settings.SettingsMath.Brightness(_form.BrightnessStops);
        }

        void Submit()
        {
            MenuBits.Cue();
            Finish(_form.Submit());
        }

        static void Legend(RectTransform col, string text)
        {
            MenuBits.Gap(col, 14);
            MenuBits.ParaPx(col, text, 26, UiKit.Ink, FontStyle.Bold);
        }

        /// <summary>An option's label: the name, and its one-line subtitle under it (18, muted).</summary>
        static string Choice(string label, string sub) =>
            sub != null ? $"<b>{label}</b>\n{MenuBits.Sz(Readability.Meta)}<color={Readability.InkMutedHex}>{sub}</color></size>" : $"<b>{label}</b>";

        RectTransform RadioGroupUi(RectTransform col, RadioGroup g, float width)
        {
            Legend(col, g.Legend);
            int n = g.Options.Length;
            const float gap = 8;
            var box = UiKit.Rect("Seg_" + g.Name, col);
            var buttons = new Button[n];
            var labels = new Text[n];
            for (int i = 0; i < n; i++)
            {
                var o = g.Options[i];
                var b = UiKit.ButtonPx("Opt_" + o.Value, box, Choice(o.Label, o.Sub), Readability.Body, UiKit.Row, UiKit.Ink);
                var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
                var v = o.Value;
                b.onClick.AddListener(() => { _form.Radio[g.Name] = v; _refresh[g.Name](); _ring.Focus(box); });
                buttons[i] = b;
                labels[i] = b.GetComponentInChildren<Text>();
            }
            // as many columns as the widest option allows on one line each (fewer at a larger 글자 크기), every cell as
            // tall as the tallest option needs
            int cols = g.Cols > 0 ? g.Cols : n > 4 ? 3 : n;
            float need = 0;
            foreach (var t in labels) if (t) need = Mathf.Max(need, Mathf.Ceil(t.preferredWidth) + 28);
            while (cols > 1 && (width - (cols - 1) * gap) / cols < need) cols--;
            float cw = (width - (cols - 1) * gap) / cols, h = 48;
            foreach (var t in labels) if (t) h = Mathf.Max(h, MenuBits.HeightAt(t, cw - 24) + 18);
            int rows = (n + cols - 1) / cols;
            UiKit.Height(box, rows * h + (rows - 1) * gap);
            for (int i = 0; i < n; i++) UiKit.At((RectTransform)buttons[i].transform, (i % cols) * (cw + gap), (i / cols) * (h + gap), cw, h);
            _refresh[g.Name] = () =>
            {
                for (int i = 0; i < n; i++)
                {
                    bool on = _form.Radio[g.Name] == g.Options[i].Value;
                    buttons[i].GetComponent<Image>().color = on ? UiKit.RowSelected : UiKit.Row;
                    var t = buttons[i].GetComponentInChildren<Text>();
                    t.color = on ? MenuBits.Hex("#6fe0d2") : UiKit.Ink;
                }
            };
            _refresh[g.Name]();
            _ring.Add(box, null, d =>
            {
                int cur = Array.FindIndex(g.Options, o => o.Value == _form.Radio[g.Name]);
                int next = cur < 0 ? (d > 0 ? 0 : n - 1) : ((cur + d) % n + n) % n;
                _form.Radio[g.Name] = g.Options[next].Value;
                _refresh[g.Name]();
            }, Submit);
            if (g.Note != null) MenuBits.ParaPx(col, g.Note, Readability.Small, UiKit.Dim);
            return box;
        }

        float _rangeLabelW = 300, _rangeOutW = 96;

        void RangeUi(RectTransform col, RangeDef r, float width)
        {
            // one line: label, slider, value (the label-over-slider rows made both columns too tall to fit); the row is
            // as tall as its label needs, so a label that wraps at 글자 크기 아주 크게 stays inside it
            var row = UiKit.Rect("Range_" + r.Name, col);
            float labelW = _rangeLabelW, outW = _rangeOutW;
            var label = UiKit.LabelPx("Label", row, r.Label, Readability.Body, UiKit.Ink, TextAnchor.MiddleLeft);
            float rowH = Mathf.Max(54, MenuBits.HeightAt(label, labelW) + 16);
            UiKit.Height(row, rowH);
            UiKit.At(label.rectTransform, 0, 0, labelW, rowH);
            var output = MenuBits.LabelPx(row, "Out", _form.RangeText(r.Name), Readability.Body, UiKit.Teal, width - outW, 0, outW, rowH, TextAnchor.MiddleRight, FontStyle.Bold);

            var bg = UiKit.Box("Slider", row, ScreenDecor.Over(ListBg, Color.white, 0.08f), raycast: true);
            UiKit.At(bg.rectTransform, labelW + 16, (rowH - 22) / 2, width - labelW - outW - 36, 22);
            var slider = bg.gameObject.AddComponent<Slider>();
            var fillArea = UiKit.Rect("Fill Area", bg.transform); UiKit.Fill(fillArea);
            var fill = UiKit.Box("Fill", fillArea, UiKit.Teal);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var handleArea = UiKit.Rect("Handle Slide Area", bg.transform); UiKit.Fill(handleArea, 10, 0);
            var handle = UiKit.Box("Handle", handleArea, UiKit.Ink, raycast: true);
            handle.rectTransform.anchorMin = Vector2.zero; handle.rectTransform.anchorMax = new Vector2(0, 1);
            handle.rectTransform.sizeDelta = new Vector2(20, 8);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            var nav = slider.navigation; nav.mode = Navigation.Mode.None; slider.navigation = nav;
            slider.minValue = r.Min / (float)r.Step;
            slider.maxValue = r.Max / (float)r.Step;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(_form.Range[r.Name] / (float)r.Step);
            slider.onValueChanged.AddListener(x => { _form.SetRange(r.Name, x * r.Step); output.text = _form.RangeText(r.Name); Preview(r.Name); });
            _ring.Add(row, null, d =>
            {
                // the browser: Right/Up raise a range, Left/Down lower it
                _form.StepRange(r.Name, d);
                slider.SetValueWithoutNotify(_form.Range[r.Name] / (float)r.Step);
                output.text = _form.RangeText(r.Name);
                Preview(r.Name);
            }, Submit);
        }

        /// <summary>A switch row in a column, or (row given) one of several side by side in that row's layout group.</summary>
        void ToggleUi(RectTransform col, ToggleDef t, float width, RectTransform row = null)
        {
            var b = UiKit.ButtonPx("Toggle_" + t.Name, row ? row : col, "", Readability.Body, ScreenDecor.Over(ListBg, Color.white, 0.04f), UiKit.Ink);
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            // the row is as tall as its label and subtitle need (layout group), at least 60 px
            MenuBits.Stack(b, 0, new RectOffset(96, 16, 12, 12), TextAnchor.MiddleLeft);
            MenuBits.Fixed(b).minHeight = 60;
            var rt = (RectTransform)b.transform;
            var label = b.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            Readability.SetExact(label, Choice(t.Label, t.Sub));
            var track = UiKit.Box("Switch", rt, Color.white).rectTransform;
            MenuBits.Float(track);
            track.anchorMin = track.anchorMax = track.pivot = new Vector2(0, 0.5f);
            track.anchoredPosition = new Vector2(16, 0); track.sizeDelta = new Vector2(60, 30);
            var knob = UiKit.Box("Knob", track, UiKit.Ink).rectTransform;
            knob.anchorMin = knob.anchorMax = knob.pivot = new Vector2(0, 0.5f);
            knob.sizeDelta = new Vector2(24, 24);
            void Draw()
            {
                bool on = _form.Toggle[t.Name];
                track.GetComponent<Image>().color = on ? UiKit.Teal : ScreenDecor.Over(ListBg, Color.white, 0.16f);
                knob.anchoredPosition = new Vector2(on ? 33 : 3, 0);
            }
            Draw();
            b.onClick.AddListener(() => { _form.Toggle[t.Name] = !_form.Toggle[t.Name]; Draw(); _ring.Focus(rt); });
            _ring.Add(rt, () => { _form.Toggle[t.Name] = !_form.Toggle[t.Name]; Draw(); }, null, Submit);
        }

        protected override void Update()
        {
            base.Update();
            if (Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            // the browser raises a range with Up and lowers it with Down; MenuFocusRing passes Down as +1
            if (kb != null && _ring.Current?.Adjust != null && _ring.Current.Rt.name.StartsWith("Range_")
                && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
            {
                _ring.Current.Adjust(kb.upArrowKey.wasPressedThisFrame ? 1 : -1);
                return;
            }
            // without Adjust, Up/Down move between controls (Tab does too)
            _ring.Tick(kb);
        }
    }

    // =====================================================================================================
    // about({ sources: [{ publisher, title, url, checkedAt }] }) -> null
    // =====================================================================================================
    public class AboutScreen : UiScreen
    {
        JToken _sources;
        readonly MenuFocusRing _ring = new() { ArrowsMove = false };
        static readonly Color ListBg = new(0.057f, 0.082f, 0.09f);
        RectTransform _list;

        public static async Task<JToken> Open(JObject o)
        {
            var src = MenuLogic.AboutSources(o);
            await Show<AboutScreen>(s => s._sources = src, W, H);
            return null;
        }

        // narrower than before: a reading column of about 40 Hangul a line at 25 px instead of 50+
        public const float W = 1120, H = 990;

        protected override void Build()
        {
            float top = MenuBits.Header(Window, MenuLogic.AboutEyebrow, MenuLogic.AboutTitle, w: W - 80) + 22;
            float btnH = Mathf.Max(60, MenuBits.LineH(Readability.Button) + 18), btnY = H - 36 - btnH;
            var view = UiKit.Rect("Scroll", Window); UiKit.At(view, 40, top, W - 80, btnY - 20 - top);
            _list = UiKit.ScrollList("List", view, 10);
            var sr = _list.parent.GetComponent<ScrollRect>();
            _list.parent.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            _list.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 18, 6, 18); // room for the scrollbar
            ScrollCue.Attach(sr, UiKit.Panel, 56, 2);

            var fiction = MenuBits.Card(_list, ScreenDecor.Over(UiKit.Panel, UiKit.Amber, 0.09f), 32, 26, 14);
            MenuBits.ParaPx(fiction, MenuLogic.AboutFictionHead, Readability.Heading, UiKit.Amber, FontStyle.Bold);
            foreach (var p in MenuLogic.AboutFiction) MenuBits.ParaPx(fiction, p, Readability.Read - 1, UiKit.Ink);

            MenuBits.Gap(_list, Readability.GroupGap);
            var groups = MenuLogic.GroupSources(_sources, out int total);
            MenuBits.ParaPx(_list, MenuLogic.AboutSourcesHead(total), Readability.Heading, UiKit.Ink, FontStyle.Bold);
            foreach (var (pub, items) in groups)
            {
                MenuBits.Gap(_list, 10);
                MenuBits.ParaPx(_list, pub, Readability.Body, UiKit.Teal, FontStyle.Bold);
                foreach (var s in items)
                {
                    var small = s.CheckedText != null ? $"{MenuBits.Sz(Readability.Meta)}<color={Readability.InkMutedHex}>{s.CheckedText}</color></size>" : "";
                    if (s.Url != null)
                    {
                        // a link row as tall as its (wrapped) title: the label is laid out inside the button
                        var b = UiKit.ButtonPx("Link", _list, $"• <color=#8cc2ff>{s.Title}</color>{small}", Readability.Body, ScreenDecor.Over(UiKit.Panel, Color.white, 0.035f), UiKit.Ink);
                        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
                        var t = b.GetComponentInChildren<Text>(); t.alignment = TextAnchor.MiddleLeft;
                        MenuBits.Stack(b, 0, new RectOffset(16, 16, 9, 9), TextAnchor.MiddleLeft);
                        MenuBits.Fixed(b).minHeight = 46;
                        var url = s.Url;
                        b.onClick.AddListener(() => Application.OpenURL(url));
                        _ring.Add(b);
                    }
                    else MenuBits.ParaPx(_list, $"• {s.Title}{small}", Readability.Body, UiKit.Ink);
                }
            }

            MenuBits.Gap(_list, Readability.GroupGap);
            MenuBits.ParaPx(_list, MenuLogic.AboutCreditsHead, Readability.Heading, UiKit.Ink, FontStyle.Bold);
            foreach (var c in MenuLogic.AboutCredits) MenuBits.ParaPx(_list, $"• {c}", Readability.Body, UiKit.Ink);

            var close = MenuBits.BtnPx(Window, "닫기", true, false, () => Finish(null));
            UiKit.At((RectTransform)close.transform, W - 40 - 240, btnY, 240, btnH);
            _ring.Add(close);
            _ring.Focus((RectTransform)close.transform); // data-autofocus
        }

        protected override void Update()
        {
            if (Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Finish(null); return; }
            // the scroll area: arrows / Page keys scroll it (on a focused link too, like the browser; Tab moves focus)
            if (kb != null)
            {
                if (kb.downArrowKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_list, 80); return; }
                if (kb.upArrowKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_list, -80); return; }
            }
            if (kb != null && kb.pageDownKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_list, 500); return; }
            if (kb != null && kb.pageUpKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_list, -500); return; }
            _ring.Tick(kb);
        }
    }
}

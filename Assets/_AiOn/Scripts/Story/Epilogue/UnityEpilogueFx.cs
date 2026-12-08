// IEpilogueFx on the Unity host (the ending epilogue's film look): its own overlay canvas just over the cutscene overlay
// (2.39:1 bars that ease in, the title card, the "hold to skip" hint and bar, a dissolve image), a global volume with
// Bokeh depth of field that racks onto a point, three warm practical lights, and the score on a 2D AudioSource.
// Lives under the story host (persistent), made on first use by UnityCineFx; a title return destroys it with the host.
// Time is unscaled: a slowed cutscene does not slow the bars, the rack or the fades.
using System;
using System.Collections.Generic;
using AiOn.Levels;
using AiOn.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AiOn.Story.Epilogue
{
    public class UnityEpilogueFx : MonoBehaviour, IEpilogueFx
    {
        // ------------------------------------------------------------------ pure (EditMode-tested)

        /// <summary>Each bar's share of the screen height for a target aspect on a screen of this aspect (0 when the screen is wider).</summary>
        public static float BarFraction(float screenAspect, float targetAspect) =>
            targetAspect <= 0 || screenAspect <= 0 ? 0f : Mathf.Max(0f, (1f - screenAspect / targetAspect) * 0.5f);

        /// <summary>A lens's focal length (mm) for a vertical field of view on a 24 mm-high sensor (so the bokeh follows the zoom).</summary>
        public static float FocalLength(float fovDeg) => Mathf.Clamp(12f / Mathf.Tan(Mathf.Clamp(fovDeg, 5f, 120f) * 0.5f * Mathf.Deg2Rad), 18f, 135f);

        /// <summary>The score's gain: the epilogue's volume on the ambience bus (the game has no separate music bus).</summary>
        public static float MusicGain(float volume) => Mathf.Clamp01(volume) * 0.8f * AiOn.Settings.AudioBus.Ambience;

        // ------------------------------------------------------------------ host side

        const int Order = 152; // over CineOverlay (151) and StoryOverlay's fade (150), under modal screens
        /// <summary>
        /// The dissolve's held frame sits under StoryOverlay (150), whose canvas draws the captions and the fade: a still
        /// opens on its dissolve while its first caption is already up, and the caption must read through it.
        /// </summary>
        public const int DissolveOrder = 149;
        public const string MusicFolder = "EpilogueMusic";

        RectTransform _top, _bottom;
        float _bar, _barFrom, _barTo, _barT, _barDur;
        CanvasGroup _card, _skip;
        Text _cardLines, _cardFooter, _cardTheme, _skipText;
        RectTransform _skipFill;
        float _cardFrom, _cardTo, _cardT, _cardDur;
        RawImage _dissolve;
        RenderTexture _dissolveRt;
        float _dissolveT, _dissolveDur;
        double _skipK;

        Volume _volume;
        DepthOfField _dof;
        Func<double[]> _focusAt;
        float _aperture = 2.8f, _focus = 10f, _focusVel, _rack = 0.6f, _dofWeight, _dofWant;

        readonly Light[] _lamps = new Light[3];

        AudioSource _music;
        float _musicFrom, _musicTo, _musicT, _musicDur, _musicVol;
        bool _musicStop;

        /// <summary>The camera that draws the game (the story host's rig).</summary>
        public Func<Camera> CameraOf;

        public static UnityEpilogueFx Create(Transform parent, Func<Camera> cam)
        {
            var go = new GameObject("EpilogueFx");
            if (parent) go.transform.SetParent(parent, false); else DontDestroyOnLoad(go);
            var fx = go.AddComponent<UnityEpilogueFx>();
            fx.CameraOf = cam;
            fx.Build();
            return fx;
        }

        void Build()
        {
            // ---- overlay ----
            var canvas = UiKit.ScreenCanvas("EpilogueOverlay", Order);
            canvas.transform.SetParent(transform, false);
            Destroy(canvas.GetComponent<GraphicRaycaster>()); // never takes clicks
            var root = (RectTransform)canvas.transform;

            var under = UiKit.ScreenCanvas("EpilogueDissolve", DissolveOrder);
            under.transform.SetParent(transform, false);
            Destroy(under.GetComponent<GraphicRaycaster>());
            _dissolve = new GameObject("Dissolve", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            _dissolve.transform.SetParent(under.transform, false);
            UiKit.Fill(_dissolve.rectTransform);
            _dissolve.raycastTarget = false;
            _dissolve.color = new Color(1, 1, 1, 0);
            _dissolve.gameObject.SetActive(false);

            _top = UiKit.Box("BarTop", root, Color.black).rectTransform;
            _bottom = UiKit.Box("BarBottom", root, Color.black).rectTransform;
            foreach (var b in new[] { _top, _bottom }) { b.offsetMin = b.offsetMax = Vector2.zero; b.gameObject.SetActive(false); }

            // the title card: two lines in the middle, then the ending's number and title, then the game's line, all quiet
            var card = UiKit.Rect("Card", root);
            UiKit.Fill(card);
            _card = card.gameObject.AddComponent<CanvasGroup>();
            _card.alpha = 0; _card.blocksRaycasts = false; _card.interactable = false;
            // one centred column that grows with its lines (a long pack card or 글자 크기 아주 크게 wraps and pushes the footer
            // down instead of running into it): the two lines as the title (40), the ending's number and title as the
            // heading (28, amber), the game's line as a quiet secondary line (22, muted). Shadowed: there is no plate
            // behind the card, only the shot
            var stack = UiKit.Rect("Stack", card);
            Center(stack, 0, 20, CardWidth, 0);
            var col = stack.gameObject.AddComponent<VerticalLayoutGroup>();
            col.childAlignment = TextAnchor.MiddleCenter;
            col.childControlWidth = true; col.childForceExpandWidth = true;
            col.childControlHeight = true; col.childForceExpandHeight = false;
            col.spacing = Readability.Gap;
            stack.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _cardLines = HudTheme.WorldShadowed(UiKit.LabelPx("Lines", stack, "", Readability.Title, new Color(0.96f, 0.95f, 0.91f), TextAnchor.MiddleCenter));
            _cardLines.lineSpacing = 1.35f; // a title card's slow two lines
            UiKit.Height(UiKit.Rect("Gap", stack), Readability.GroupGap + 12); // the card's two lines, then air, then who and what
            _cardFooter = HudTheme.WorldShadowed(UiKit.LabelPx("Footer", stack, "", Readability.Heading, UiKit.Amber, TextAnchor.MiddleCenter));
            _cardTheme = HudTheme.WorldShadowed(UiKit.LabelPx("Theme", stack, EpiloguePlan.Theme, Readability.Body, Readability.InkMuted, TextAnchor.MiddleCenter));
            card.gameObject.SetActive(false);

            // the skip hint in the bottom bar's corner, with a thin bar under it that fills while a skip key is held
            var skip = UiKit.Rect("Skip", root);
            skip.anchorMin = skip.anchorMax = skip.pivot = new Vector2(1, 0);
            skip.anchoredPosition = new Vector2(-58, 36);
            skip.sizeDelta = new Vector2(520, 56);
            _skip = skip.gameObject.AddComponent<CanvasGroup>();
            _skip.alpha = 0; _skip.blocksRaycasts = false;
            _skipText = UiKit.LabelPx("Text", skip, "Space 길게 누르면 건너뜁니다", Readability.Meta, SkipIdle, TextAnchor.LowerRight);
            UiKit.Fill(_skipText.rectTransform);
            _skipText.rectTransform.offsetMin = new Vector2(0, 12); // the bar's row under the text
            var track = UiKit.Box("Track", skip, new Color(1, 1, 1, 0.16f)).rectTransform;
            track.anchorMin = new Vector2(1, 0); track.anchorMax = new Vector2(1, 0); track.pivot = new Vector2(1, 0);
            track.anchoredPosition = Vector2.zero; track.sizeDelta = new Vector2(220, 4);
            _skipFill = UiKit.Box("Fill", track, new Color(0.95f, 0.7f, 0.24f, 0.9f)).rectTransform;
            _skipFill.anchorMin = Vector2.zero; _skipFill.anchorMax = new Vector2(0, 1); _skipFill.pivot = new Vector2(0, 0.5f);
            _skipFill.offsetMin = _skipFill.offsetMax = Vector2.zero;
            skip.gameObject.SetActive(false);

            // ---- lens: Bokeh depth of field over everything (the smoke and low-vision blurs are Gaussian and lower) ----
            var vgo = new GameObject("EpilogueLens");
            vgo.transform.SetParent(transform, false);
            _volume = vgo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 60;
            _volume.weight = 0;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.profile = profile;
            _dof = profile.Add<DepthOfField>(true);
            _dof.mode.Override(DepthOfFieldMode.Bokeh);
            _dof.focusDistance.Override(10f);
            _dof.aperture.Override(2.8f);
            _dof.focalLength.Override(50f);
            _dof.bladeCount.Override(7);
            _dof.bladeCurvature.Override(0.85f);

            // ---- practical lights ----
            for (int i = 0; i < _lamps.Length; i++)
            {
                var l = new GameObject("Practical" + i).AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.intensity = 0;
                l.enabled = false;
                _lamps[i] = l;
            }

            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false; _music.loop = false; _music.spatialBlend = 0; _music.volume = 0;
            _music.priority = 32;
        }

        /// <summary>The title card's column: about 36 Hangul of its 40 px lines (Readability.LineWidth would give 1325).</summary>
        const float CardWidth = 1400f;
        /// <summary>The skip hint at rest: the muted ink, quiet but readable on the black bar (it brightens while held).</summary>
        static readonly Color SkipIdle = new Color(Readability.InkMuted.r, Readability.InkMuted.g, Readability.InkMuted.b, 0.85f);

        static void Center(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------------------------ IEpilogueFx

        public void Letterbox(double aspect, double seconds)
        {
            float screen = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            _barFrom = _bar;
            _barTo = aspect > 0 ? BarFraction(screen, (float)aspect) : 0f;
            _barT = 0; _barDur = Mathf.Max(0.0001f, (float)seconds);
            _skip.gameObject.SetActive(aspect > 0);
            if (aspect > 0) { _top.gameObject.SetActive(true); _bottom.gameObject.SetActive(true); }
        }

        public void Focus(Func<double[]> at, double aperture, double seconds)
        {
            _focusAt = at;
            if (at == null) { _dofWant = 0; return; }
            _aperture = Mathf.Clamp((float)aperture, 1f, 32f);
            _rack = Mathf.Max(0.05f, (float)seconds);
            _dofWant = 1;
        }

        public void Practical(int slot, double x, double y, double z, double intensity, string color, double range)
        {
            if (slot < 0 || slot >= _lamps.Length || !_lamps[slot]) return;
            var l = _lamps[slot];
            if (intensity <= 0) { l.enabled = false; l.intensity = 0; return; }
            l.transform.position = LevelLayout.ToUnity((float)x, (float)y, (float)z);
            l.intensity = (float)intensity;
            l.range = Mathf.Clamp((float)range, 0.5f, 40f);
            l.color = UnityCineFx.ParseColor(color, new Color(1f, 0.8f, 0.55f));
            l.enabled = true;
        }

        public void Music(string name, double volume, double fadeSeconds)
        {
            if (!_music) return;
            if (name == null)
            {
                if (!_music.isPlaying) return;
                _musicFrom = _music.volume; _musicTo = 0; _musicT = 0; _musicDur = Mathf.Max(0.05f, (float)fadeSeconds); _musicStop = true;
                return;
            }
            var clip = Resources.Load<AudioClip>(MusicFolder + "/" + name);
            if (!clip) return; // no score: the epilogue plays with its ambience and cues
            _music.Stop();
            _music.clip = clip;
            _musicVol = (float)volume;
            _music.volume = 0;
            _music.Play();
            _musicFrom = 0; _musicTo = MusicGain(_musicVol); _musicT = 0; _musicDur = Mathf.Max(0.05f, (float)fadeSeconds); _musicStop = false;
        }

        public void Card(IReadOnlyList<string> lines, string footer, double fadeSeconds)
        {
            if (lines != null && lines.Count > 0)
            {
                _cardLines.text = AiOn.Game.EasyKorean.Of(string.Join("\n", lines));
                _cardFooter.text = footer ?? "";
                _card.gameObject.SetActive(true);
                _cardFrom = _card.alpha; _cardTo = 1;
            }
            else { _cardFrom = _card.alpha; _cardTo = 0; }
            _cardT = 0; _cardDur = Mathf.Max(0.05f, (float)fadeSeconds);
        }

        public void Dissolve(double seconds)
        {
            var cam = CameraOf?.Invoke();
            if (!cam || seconds <= 0) return;
            try
            {
                int w = Mathf.Max(16, Screen.width / 2), h = Mathf.Max(16, Screen.height / 2); // half size: it is fading out anyway
                if (!_dissolveRt || _dissolveRt.width != w || _dissolveRt.height != h)
                {
                    if (_dissolveRt) { _dissolveRt.Release(); Destroy(_dissolveRt); }
                    // sRGB: the camera's linear output is stored encoded and decoded again when the RawImage samples it, so
                    // the held frame matches the live one (a linear ARGB32 target showed it darker in linear colour space)
                    _dissolveRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "EpilogueDissolve" };
                }
                // the camera still holds the outgoing shot's last pose (the next shot moves it from its first frame on)
                var req = new RenderPipeline.StandardRequest { destination = _dissolveRt };
                if (!RenderPipeline.SupportsRenderRequest(cam, req)) return;
                RenderPipeline.SubmitRenderRequest(cam, req);
                _dissolve.texture = _dissolveRt;
                _dissolve.color = Color.white;
                _dissolve.gameObject.SetActive(true);
                _dissolveT = 0; _dissolveDur = (float)seconds;
            }
            catch (Exception e) { Debug.LogWarning("[epilogue] dissolve skipped: " + e.Message); }
        }

        public bool SkipHeld
        {
            get
            {
                var kb = Keyboard.current;
                if (kb != null && (kb.spaceKey.isPressed || kb.escapeKey.isPressed || kb.enterKey.isPressed || kb.numpadEnterKey.isPressed)) return true;
                var pad = Gamepad.current;
                return pad != null && (pad.buttonEast.isPressed || pad.startButton.isPressed);
            }
        }

        public void SkipProgress(double k) => _skipK = Math.Max(0, Math.Min(1, k));

        public void End()
        {
            Focus(null, 0, 0);
            for (int i = 0; i < _lamps.Length; i++) Practical(i, 0, -500, 0, 0, null, 1);
            Letterbox(0, 0.3);
            Music(null, 0, 0.6);
            Card(null, null, 0.3);
            SkipProgress(0);
        }

        // ------------------------------------------------------------------ frame

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            // bars
            if (_barT < _barDur)
            {
                _barT += dt;
                float k = Mathf.Clamp01(_barT / _barDur);
                _bar = Mathf.Lerp(_barFrom, _barTo, k * k * (3 - 2 * k));
                if (_barTo <= 0 && k >= 1) { _top.gameObject.SetActive(false); _bottom.gameObject.SetActive(false); }
            }
            if (_top.gameObject.activeSelf)
            {
                _top.anchorMin = new Vector2(0, 1 - _bar); _top.anchorMax = Vector2.one;
                _bottom.anchorMin = Vector2.zero; _bottom.anchorMax = new Vector2(1, _bar);
            }
            // the skip hint shows quietly while the bars are up; the fill tracks the hold
            if (_skip.gameObject.activeSelf)
            {
                _skip.alpha = Mathf.MoveTowards(_skip.alpha, _bar > 0.01f ? 1f : 0f, dt * 1.5f);
                _skipFill.anchorMax = new Vector2((float)_skipK, 1);
                _skipText.color = _skipK > 0 ? Readability.Ink : SkipIdle;
            }

            // card
            if (_cardT < _cardDur)
            {
                _cardT += dt;
                _card.alpha = Mathf.Lerp(_cardFrom, _cardTo, Mathf.Clamp01(_cardT / _cardDur));
                if (_cardTo <= 0 && _cardT >= _cardDur) _card.gameObject.SetActive(false);
            }

            // dissolve: the held frame fades over the new shot
            if (_dissolve.gameObject.activeSelf)
            {
                _dissolveT += dt;
                float a = 1 - Mathf.Clamp01(_dissolveT / Mathf.Max(0.05f, _dissolveDur));
                _dissolve.color = new Color(1, 1, 1, a * a * (3 - 2 * a));
                if (a <= 0) _dissolve.gameObject.SetActive(false);
            }

            // lens: measure the distance to the subject from the drawing camera, rack there smoothly
            _dofWeight = Mathf.MoveTowards(_dofWeight, _dofWant, dt * 2f);
            _volume.weight = _dofWeight;
            var cam = CameraOf?.Invoke();
            if (_focusAt != null && cam)
            {
                var p = _focusAt();
                if (p != null && p.Length >= 3)
                {
                    float d = Vector3.Distance(cam.transform.position, LevelLayout.ToUnity((float)p[0], (float)p[1], (float)p[2]));
                    _focus = Mathf.SmoothDamp(_focus, Mathf.Max(0.3f, d), ref _focusVel, _rack * 0.35f, Mathf.Infinity, dt);
                }
                _dof.focusDistance.value = _focus;
                _dof.aperture.value = _aperture;
                _dof.focalLength.value = FocalLength(cam.fieldOfView);
            }

            // score
            if (_music && _musicT < _musicDur)
            {
                _musicT += dt;
                _music.volume = Mathf.Lerp(_musicFrom, _musicTo, Mathf.Clamp01(_musicT / _musicDur));
                if (_musicStop && _musicT >= _musicDur) _music.Stop();
            }
            else if (_music && _music.isPlaying && !_musicStop) _music.volume = MusicGain(_musicVol); // the 환경음 slider moved
        }

        void OnDestroy()
        {
            if (_dissolveRt) { _dissolveRt.Release(); Destroy(_dissolveRt); }
            if (_volume && _volume.profile) Destroy(_volume.profile);
        }
    }
}

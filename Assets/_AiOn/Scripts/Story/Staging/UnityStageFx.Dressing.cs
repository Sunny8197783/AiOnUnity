// UnityStageFx, the dressing of a staged moment: three soft lights that fade in and out, a focus pull (its own global
// volume with Bokeh depth of field, under the epilogue's), and the spoken line: a subtitle plate that is never the HUD's
// caption (captions are compared by the golden tests; this is drawn by the host alone). The line sits low in the frame
// above the bottom bar; while a talk box or a staged choice is up it moves under the top bar so the two never overlap,
// and while a full-screen card or a screen covers the picture it is not drawn at all (its time still runs).
// It fades (no slide: nothing to reduce under 움직임 줄이기), is sized by the text scale setting through UiKit.Label, is
// reworded by 쉬운 한국어 like every caption, and is read aloud in the 저시력 profile (HostSettings.Speak).
using System;
using AiOn.Game;
using AiOn.Settings;
using AiOn.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AiOn.Story
{
    public sealed partial class UnityStageFx
    {
        // ------------------------------------------------------------------ pure layout rules (EditMode-tested)

        /// <summary>The letterbox bar's height on the 1080p reference (StoryOverlay's bars).</summary>
        public const float Bar = 110f;
        // about 37 Hangul a line at the line's 26 px (Readability: 30-42), padded like every plate (24-40)
        public const float LineWidth = 1000f, LinePad = 28f, LineFade = 0.18f;
        /// <summary>The line's type (px, LabelPx): the words as primary reading text, the speaker as a bold amber name.</summary>
        public const int LineTextSize = Readability.Read + 1, LineSpeakerSize = Readability.Body;

        /// <summary>
        /// Where the line's plate sits: (top, y). Low in the frame above the bottom bar, or under the top bar while a talk
        /// box or a staged choice owns the lower half. y is the distance from that edge on the 1080p reference.
        /// </summary>
        public static (bool top, float y) LinePlace(bool talkOpen, bool choiceStaged) =>
            talkOpen || choiceStaged ? (true, Bar + 26f) : (false, Bar + 30f);

        /// <summary>
        /// The line is drawn: it has time left, and no full-screen card or screen covers the picture (a staged card is a
        /// lower-third plate: the line stays, under the top bar).
        /// </summary>
        public static bool LineShown(float secondsLeft, int modalsOpen, bool staged) => secondsLeft > 0 && (modalsOpen <= 0 || staged);

        /// <summary>The plate's height for a speaker line (0 = none) and the text's height.</summary>
        public static float LineHeight(float speakerHeight, float textHeight) =>
            LinePad * 0.8f + (speakerHeight > 0 ? speakerHeight + 4f : 0f) + Mathf.Max(1f, textHeight) + LinePad * 0.8f;

        /// <summary>What is read aloud for a line: "speaker. text", tags stripped.</summary>
        public static string LineSpeech(string speaker, string text) =>
            OverlaySpeech.Plain(string.IsNullOrEmpty(speaker) ? text : speaker + ". " + text);

        // ------------------------------------------------------------------ lights

        sealed class Lamp
        {
            public Light L;
            public float Want, Rate;
        }

        readonly Lamp[] _lamps = new Lamp[3];
        static readonly Color LampDefault = new Color(0xdf / 255f, 0xe6 / 255f, 1f); // the cutscene fill's cool white

        Lamp LampOf(int slot)
        {
            var lamp = _lamps[slot];
            if (lamp != null && lamp.L) return lamp;
            var go = new GameObject("StageLight" + slot);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.intensity = 0;
            l.enabled = false;
            return _lamps[slot] = new Lamp { L = l };
        }

        public void Light(int slot, double x, double y, double z, double intensity, string color, double range, double seconds)
        {
            if (slot < 0 || slot >= _lamps.Length) return;
            float want = UnityCineFx.FillIntensity(intensity);
            if (want <= 0) { LampOff(slot, (float)seconds); return; }
            var lamp = LampOf(slot);
            lamp.L.transform.position = AiOn.Levels.LevelLayout.ToUnity((float)x, (float)y, (float)z);
            lamp.L.range = Mathf.Clamp((float)range, 1f, 30f);
            lamp.L.color = UnityCineFx.ParseColor(color, LampDefault);
            lamp.L.enabled = true;
            lamp.Want = want;
            lamp.Rate = seconds > 0 ? Mathf.Max(want, lamp.L.intensity) / (float)seconds : float.PositiveInfinity;
            if (seconds <= 0) lamp.L.intensity = want;
        }

        void LampOff(int slot, float seconds)
        {
            var lamp = _lamps[slot];
            if (lamp == null || !lamp.L) return;
            lamp.Want = 0;
            lamp.Rate = seconds > 0 ? Mathf.Max(lamp.L.intensity, 0.01f) / seconds : float.PositiveInfinity;
            if (seconds <= 0) { lamp.L.intensity = 0; lamp.L.enabled = false; }
        }

        // ------------------------------------------------------------------ focus pull

        Volume _lens;
        DepthOfField _dof;
        Func<double[]> _focusAt;
        float _aperture = 2.8f, _focus = 4f, _focusVel, _rack = 0.6f, _dofWeight, _dofWant;

        public void Focus(Func<double[]> at, double aperture, double seconds)
        {
            _focusAt = at;
            if (at == null) { _dofWant = 0; if (seconds <= 0 && _lens) { _dofWeight = 0; _lens.weight = 0; } return; }
            if (!_lens)
            {
                var go = new GameObject("StageLens");
                go.transform.SetParent(transform, false);
                _lens = go.AddComponent<Volume>();
                _lens.isGlobal = true;
                _lens.priority = 55; // over the level's grade and the low-vision blur, under the epilogue's lens (60)
                _lens.weight = 0;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                _lens.profile = profile;
                _dof = profile.Add<DepthOfField>(true);
                _dof.mode.Override(DepthOfFieldMode.Bokeh);
                _dof.focusDistance.Override(4f);
                _dof.aperture.Override(2.8f);
                _dof.focalLength.Override(50f);
                _dof.bladeCount.Override(7);
                _dof.bladeCurvature.Override(0.85f);
            }
            _aperture = Mathf.Clamp((float)aperture, 1f, 32f);
            _rack = Mathf.Max(0f, (float)seconds);
            _dofWant = 1;
            if (seconds <= 0)
            {
                _dofWeight = 1; _focusVel = 0;
                var cam = Host && Host.cameraRig ? Host.cameraRig.cam : null;
                var p = SafeFocus();
                if (cam && p != null) _focus = Mathf.Max(0.3f, Vector3.Distance(cam.transform.position, ToUnity(p)));
            }
        }

        double[] SafeFocus()
        {
            if (_focusAt == null) return null;
            try { var p = _focusAt(); return p != null && p.Length >= 3 ? p : null; }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------ the spoken line

        CanvasGroup _lineGroup;
        RectTransform _linePlate;
        Text _lineSpeaker, _lineText;
        float _lineLeft, _lineAlpha;
        bool _lineTop;

        void BuildLine()
        {
            var canvas = UiKit.ScreenCanvas("StageLines", 151); // just over StoryOverlay (150), under modal screens
            canvas.transform.SetParent(transform, false);
            Destroy(canvas.GetComponent<GraphicRaycaster>()); // never takes clicks
            _linePlate = HudTheme.Plate("Line", canvas.transform, dense: true).rectTransform;
            _lineGroup = _linePlate.gameObject.AddComponent<CanvasGroup>();
            _lineGroup.alpha = 0; _lineGroup.blocksRaycasts = false; _lineGroup.interactable = false;
            _lineSpeaker = UiKit.LabelPx("Speaker", _linePlate, "", LineSpeakerSize, UiKit.Amber, TextAnchor.UpperLeft, FontStyle.Bold);
            _lineText = UiKit.LabelPx("Text", _linePlate, "", LineTextSize, UiKit.Ink); // wrapped lines spaced 1.15 by LabelPx
            foreach (var t in new[] { _lineSpeaker, _lineText }) HudTheme.Shadowed(t);
            _lineTop = false;
            PlaceLine(false, force: true);
        }

        public void Line(string speaker, string text, double seconds)
        {
            if (string.IsNullOrEmpty(text)) { _lineLeft = 0; return; }
            if (!_linePlate) BuildLine();
            string shown = EasyKorean.Of(text) ?? text;
            _lineSpeaker.text = speaker ?? "";
            _lineSpeaker.gameObject.SetActive(!string.IsNullOrEmpty(speaker));
            Readability.Set(_lineText, shown);
            float inner = LineWidth - LinePad * 2;
            float sh = string.IsNullOrEmpty(speaker) ? 0 : Mathf.Ceil(_lineSpeaker.fontSize * 1.3f);
            UiKit.At(_lineSpeaker.rectTransform, LinePad, LinePad * 0.8f, inner, Mathf.Max(1, sh));
            _lineText.rectTransform.sizeDelta = new Vector2(inner, 40);
            float th = Mathf.Ceil(_lineText.preferredHeight);
            UiKit.At(_lineText.rectTransform, LinePad, LinePad * 0.8f + (sh > 0 ? sh + 4 : 0), inner, Mathf.Max(1, th));
            _linePlate.sizeDelta = new Vector2(LineWidth, LineHeight(sh, th));
            _lineLeft = Mathf.Max(0.3f, (float)seconds);
            // 저시력: the line is spoken (HostSettings speaks only in that profile)
            if (Host && Host.TryGetComponent(out HostSettings settings)) settings.Speak(LineSpeech(speaker, shown));
        }

        void PlaceLine(bool top, bool force = false)
        {
            if (!_linePlate || (!force && top == _lineTop)) return;
            _lineTop = top;
            var (_, y) = LinePlace(top, false);
            _linePlate.anchorMin = _linePlate.anchorMax = _linePlate.pivot = new Vector2(0.5f, top ? 1f : 0f);
            _linePlate.anchoredPosition = new Vector2(0, top ? -y : y);
        }

        // ------------------------------------------------------------------ frame, teardown

        void TickDressing(float dt)
        {
            foreach (var lamp in _lamps)
            {
                if (lamp == null || !lamp.L || !lamp.L.enabled) continue;
                lamp.L.intensity = Mathf.MoveTowards(lamp.L.intensity, lamp.Want, float.IsInfinity(lamp.Rate) ? 1000f : lamp.Rate * dt);
                if (lamp.Want <= 0 && lamp.L.intensity <= 0.001f) { lamp.L.intensity = 0; lamp.L.enabled = false; }
            }

            if (_lens)
            {
                _dofWeight = Mathf.MoveTowards(_dofWeight, _dofWant, dt * 3f);
                _lens.weight = _dofWeight;
                var cam = Host && Host.cameraRig ? Host.cameraRig.cam : null;
                if (_dofWeight > 0 && cam)
                {
                    var p = SafeFocus();
                    if (p != null)
                    {
                        float d = Mathf.Max(0.3f, Vector3.Distance(cam.transform.position, ToUnity(p)));
                        _focus = _rack <= 0 ? d : Mathf.SmoothDamp(_focus, d, ref _focusVel, _rack * 0.35f, Mathf.Infinity, dt);
                    }
                    _dof.focusDistance.value = _focus;
                    _dof.aperture.value = _aperture;
                    _dof.focalLength.value = Epilogue.UnityEpilogueFx.FocalLength(cam.fieldOfView);
                }
            }

            if (_linePlate)
            {
                if (_lineLeft > 0) _lineLeft -= dt;
                float want = LineShown(_lineLeft, UiScreen.OpenCount, StagePresentLink.Active) ? 1f : 0f;
                _lineAlpha = Mathf.MoveTowards(_lineAlpha, want, dt / LineFade);
                _lineGroup.alpha = _lineAlpha;
                // only moves while faded out or on its way in, never under the reader's eyes
                if (_lineAlpha < 0.05f || want > 0 && _lineAlpha < 0.3f)
                    PlaceLine(LinePlace(StoryOverlay.TalkOpen, StagePresentLink.Active).top);
            }
        }

        void DestroyDressing()
        {
            if (_lens && _lens.profile) Destroy(_lens.profile);
        }
    }
}

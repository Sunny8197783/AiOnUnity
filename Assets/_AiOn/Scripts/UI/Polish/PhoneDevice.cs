// 정민's phone as a thing in the hand (competition polish, minigames-b): the rendered handset (MinigameArt "phone":
// metal frame, black glass, punch-hole camera, side keys; its screen cut out) laid over a screen rect the caller fills,
// plus the moments a real phone has: the screen waking from black, the handset buzzing in the hand (a decaying shake
// in the vibration pattern, with the motor's sound) and coming up into view. 움직임 줄이기 keeps the wake and the sound
// and drops the movement.
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI.Polish
{
    public sealed class PhoneDevice
    {
        /// <summary>The handset (pivot centre): move or shake this.</summary>
        public RectTransform Root;
        /// <summary>Where the phone's own UI goes (under the bezel; its rounded corners are the picture's).</summary>
        public RectTransform Screen;
        /// <summary>A black layer over the screen for the wake (alpha 1 = off).</summary>
        public Image Dark;
        public Image Picture;
        public Vector2 Size, ScreenSize;

        static bool Still => AiOn.Rendering.AtmosphereDirector.ReduceMotion;

        /// <summary>
        /// The handset centred in <paramref name="parent"/>, its body <paramref name="bodyWidth"/> units wide; null when
        /// the picture is not there (the caller keeps its flat look).
        /// </summary>
        public static PhoneDevice Build(RectTransform parent, float bodyWidth, Color screenColor)
        {
            var art = MinigameArt.Plate("phone");
            if (!art || !parent) return null;
            var (pic, scr) = MinigameArt.PhoneLayout(bodyWidth);
            var d = new PhoneDevice { Size = pic, ScreenSize = scr };
            d.Root = UiKit.Rect("Handset", parent);
            d.Root.anchorMin = d.Root.anchorMax = d.Root.pivot = new Vector2(0.5f, 0.5f);
            d.Root.sizeDelta = pic;
            d.Root.anchoredPosition = Vector2.zero;
            // a soft drop shadow under the handset (the room behind is dim; this keeps the edge from melting into it)
            var shadow = ScreenDecor.Rounded("Shadow", d.Root, new Color(0, 0, 0, 0.45f));
            var srt = shadow.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0.5f);
            srt.sizeDelta = scr + new Vector2(40, 46); srt.anchoredPosition = new Vector2(6, -10);
            var screen = UiKit.Box("Screen", d.Root, screenColor);
            d.Screen = screen.rectTransform;
            d.Screen.anchorMin = d.Screen.anchorMax = d.Screen.pivot = new Vector2(0.5f, 0.5f);
            d.Screen.sizeDelta = scr; d.Screen.anchoredPosition = Vector2.zero;
            d.Screen.gameObject.AddComponent<RectMask2D>();
            d.Dark = UiKit.Box("Off", d.Root, Color.black);
            var drt = d.Dark.rectTransform;
            drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(0.5f, 0.5f); drt.sizeDelta = scr;
            d.Dark.color = new Color(0, 0, 0, 0);
            d.Picture = UiKit.Box("Body", d.Root, Color.white);
            d.Picture.sprite = art;
            var prt = d.Picture.rectTransform;
            UiKit.Fill(prt);
            // a faint sheen across the glass, under nothing the player reads (it sits under the bezel's own reflections)
            var sheen = ScreenDecor.Raw("Sheen", d.Root, ScreenDecor.FadeUp, new Color(1, 1, 1, 0.035f));
            var shrt = (RectTransform)sheen.transform;
            shrt.anchorMin = shrt.anchorMax = shrt.pivot = new Vector2(0.5f, 0.5f);
            shrt.sizeDelta = new Vector2(scr.x, scr.y * 0.45f); shrt.anchoredPosition = new Vector2(0, scr.y * 0.275f);
            sheen.raycastTarget = false;
            d.Picture.transform.SetAsLastSibling();
            return d;
        }

        /// <summary>The screen lights up from black over <paramref name="seconds"/>, after <paramref name="delay"/>.</summary>
        public void Wake(float delay, float seconds = 0.3f)
        {
            var dark = Dark;
            if (!dark) return;
            dark.color = Color.black;
            Tween.Run(dark.gameObject, delay + seconds, k =>
            {
                float t = k * (delay + seconds);
                float a = t < delay ? 1f : 1f - Ease.OutCubic((t - delay) / seconds);
                if (dark) dark.color = new Color(0, 0, 0, a);
            }, null, "wake");
        }

        /// <summary>Comes up from below into place (and fades in through <paramref name="group"/>, if given).</summary>
        public void Rise(float distance, float seconds, CanvasGroup group = null)
        {
            var root = Root;
            if (Still)
            {
                if (group) Tween.Run(root.gameObject, 0.2f, k => group.alpha = k, null, "rise");
                return;
            }
            root.anchoredPosition = new Vector2(0, -distance);
            Tween.Run(root.gameObject, seconds, k =>
            {
                if (!root) return;
                root.anchoredPosition = new Vector2(root.anchoredPosition.x, -distance * (1 - Ease.OutBack(k, 1.2f)));
                if (group) group.alpha = Mathf.Clamp01(k * 2.5f);
            }, null, "rise");
        }

        /// <summary>
        /// Buzzes in the given pattern (seconds on, off, on...) at <paramref name="strength"/> px, after
        /// <paramref name="delay"/>; plays the motor's sound unless <paramref name="sound"/> is false.
        /// </summary>
        public void Vibrate(float delay, float[] pattern, float strength, bool sound = true)
        {
            var root = Root;
            float total = delay;
            foreach (var p in pattern) total += p;
            if (sound) Tween.Run(root.gameObject, delay, _ => { }, () => TactileAudio.Play(TactileAudio.BuzzClip(pattern), 0.55f), "buzzSound");
            if (Still) return;
            Tween.Run(root.gameObject, total, k =>
            {
                if (!root) return;
                float t = k * total - delay;
                float x = 0, rot = 0;
                float at = 0;
                for (int i = 0; i < pattern.Length; i++)
                {
                    if (i % 2 == 0 && t >= at && t < at + pattern[i])
                    {
                        float local = t - at;
                        x = Ease.Buzz(local, pattern[i], 31f) * strength;
                        rot = Ease.Buzz(local + 0.011f, pattern[i], 23f) * strength * 0.16f;
                    }
                    at += pattern[i];
                }
                root.anchoredPosition = new Vector2(x, root.anchoredPosition.y);
                root.localEulerAngles = new Vector3(0, 0, rot);
            }, () => { if (root) { root.anchoredPosition = new Vector2(0, root.anchoredPosition.y); root.localEulerAngles = Vector3.zero; } }, "buzz");
        }
    }
}

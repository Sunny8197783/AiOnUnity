using System;
using System.Threading.Tasks;
using AiOn.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// Base for a full-screen modal screen built in code (the ports of the original ui/*.js screens). Open() makes the
    /// canvas, holds the player (InputGate), frees the cursor and builds the window; the screen calls Finish(result) to
    /// close it, which completes the task Open returned. Esc closes with the screen's EscapeResult().
    /// </summary>
    public abstract class UiScreen : MonoBehaviour
    {
        /// <summary>The window panel (1720 x 940, centred) children are built into.</summary>
        protected RectTransform Window { get; private set; }
        protected RectTransform Root { get; private set; }
        protected float OpenedAt { get; private set; }

        TaskCompletionSource<object> _done;
        bool _closed, _counted;

        /// <summary>Modal windows open now: UiScreens plus the overlay's story cards and time skips (PushModal).</summary>
        public static int OpenCount { get; private set; }
        /// <summary>Raised when the first modal opens (true) and when the last one closes (false): the HUD fades under them.</summary>
        public static event Action<bool> ModalChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { OpenCount = 0; ModalChanged = null; Stack.Clear(); }

        /// <summary>The open screens, oldest first: only the newest takes Esc (a screen opened from another closes alone).</summary>
        static readonly System.Collections.Generic.List<UiScreen> Stack = new();

        /// <summary>No other screen was opened over this one (and is still open).</summary>
        protected bool IsTop
        {
            get
            {
                for (int i = Stack.Count - 1; i >= 0; i--)
                {
                    if (!Stack[i] || Stack[i]._closed) { Stack.RemoveAt(i); continue; }
                    return Stack[i] == this;
                }
                return false;
            }
        }

        /// <summary>The newest open screen's window, or null (도우미 모드's hint plate finds the free margin beside it).</summary>
        public static RectTransform TopWindow
        {
            get
            {
                for (int i = Stack.Count - 1; i >= 0; i--)
                    if (Stack[i] && !Stack[i]._closed && Stack[i].Window) return Stack[i].Window;
                return null;
            }
        }

        static int _escFrame = -1;

        /// <summary>
        /// This frame's Esc, for the top screen only and only once: the screen under a closing one does not see the same
        /// press as its own (it becomes the top in the same frame).
        /// </summary>
        protected bool TakeEscape()
        {
            if (_escFrame == Time.frameCount || !IsTop) return false;
            _escFrame = Time.frameCount;
            return true;
        }

        /// <summary>Counts a modal that is not a UiScreen (a story card, a time skip); pair with PopModal.</summary>
        public static void PushModal()
        {
            if (++OpenCount == 1) RaiseModal(true);
        }

        /// <summary>
        /// A run let go of (TitleReturn): no modal counts survive into the next, whatever was open when it was torn down.
        /// Screens destroyed afterwards find the count at 0 and leave it (PopModal does not go below 0).
        /// </summary>
        public static void ResetModals()
        {
            bool was = OpenCount > 0;
            OpenCount = 0;
            if (was) RaiseModal(false);
        }

        public static void PopModal()
        {
            if (OpenCount <= 0) return;
            if (--OpenCount == 0) RaiseModal(false);
        }

        static void RaiseModal(bool any)
        {
            try { ModalChanged?.Invoke(any); } catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Creates screen T on its own canvas and returns when it finishes.</summary>
        public static async Task<object> Show<T>(Action<T> setup = null, float width = 1720, float height = 940) where T : UiScreen
        {
            // above every screen already open (equal orders draw in no set order: a report opened from the ending
            // document could land under it), and still under the reread caption (225)
            int order = 220;
            foreach (var other in FindObjectsByType<UiScreen>(FindObjectsSortMode.None))
            {
                var oc = other && !other._closed ? other.GetComponent<Canvas>() : null;
                if (oc) order = Mathf.Max(order, oc.sortingOrder + 1);
            }
            var canvas = UiKit.ScreenCanvas(typeof(T).Name, Mathf.Min(order, 224));
            var s = canvas.gameObject.AddComponent<T>();
            s._done = new TaskCompletionSource<object>();
            s.Root = (RectTransform)canvas.transform;
            UiKit.Fill(UiKit.Box("Shade", s.Root, UiKit.ModalShade, raycast: true).rectTransform);
            var win = UiKit.Box("Window", s.Root, UiKit.Panel).rectTransform;
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(width, height);
            s.Window = win;
            Stack.Add(s);
            InputGate.Hold();
            s._counted = true;
            PushModal();
            UiSound.Play("open");
            PlayerInputReader.HoldPointer(); // every UiScreen is clicked: the cursor shows until the last one closes
            s._pointer = true;
            setup?.Invoke(s);
            s.Build();
            // a window bigger than the canvas (Build may have resized it) is scaled down as a whole, never clipped
            if (win)
            {
                var cs = UiKit.CanvasSize(Screen.width, Screen.height);
                float k = WindowFit(cs.x, cs.y, win.sizeDelta.x, win.sizeDelta.y);
                if (k < 1f) win.localScale = new Vector3(k, k, 1f);
            }
            UiAppear.On(win.gameObject, 0f, slide: true, duration: 0.22f); // the window fades and slides up into place
            s.OpenedAt = Time.unscaledTime;
            return await s._done.Task;
        }

        /// <summary>Margin kept free around a window that had to be scaled down to fit the canvas.</summary>
        public const float WindowMargin = 16f;

        /// <summary>A window's scale on a canvas of this size: 1 when it fits, smaller when it does not (pure; tested).</summary>
        public static float WindowFit(float canvasWidth, float canvasHeight, float windowWidth, float windowHeight)
        {
            if (!(canvasWidth > 0) || !(canvasHeight > 0) || !(windowWidth > 0) || !(windowHeight > 0)) return 1f;
            float k = Mathf.Min(1f, (canvasWidth - 2 * WindowMargin) / windowWidth, (canvasHeight - 2 * WindowMargin) / windowHeight);
            return float.IsNaN(k) || float.IsInfinity(k) ? 1f : Mathf.Clamp(k, 0.5f, 1f);
        }

        /// <summary>Lays the screen out (Window is ready).</summary>
        protected abstract void Build();

        /// <summary>What Esc returns (null = Esc does nothing).</summary>
        protected virtual object EscapeResult() => null;

        /// <summary>Closes the screen and hands the result to the caller.</summary>
        protected void Finish(object result)
        {
            if (_closed) return;
            _closed = true;
            InputGate.Release();
            Uncount();
            UiSound.Play("close");
            Unpoint();
            Destroy(gameObject);
            _done.TrySetResult(result);
        }

        void OnDestroy()
        {
            if (_closed) return;
            _closed = true;
            InputGate.Release();
            Uncount();
            Unpoint();
            _done?.TrySetResult(EscapeResult());
        }

        bool _pointer;

        void Unpoint()
        {
            if (!_pointer) return;
            _pointer = false;
            PlayerInputReader.ReleasePointer();
        }

        void Uncount()
        {
            if (!_counted) return;
            _counted = false;
            PopModal();
        }

        protected virtual void Update()
        {
            if (_closed || Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && TakeEscape())
            {
                var r = EscapeResult();
                if (r != null) Finish(r);
            }
        }

        // ---------- small builders on top of UiKit ----------

        /// <summary>
        /// The window's kicker (secondary, muted, Readability.Small like every other screen's) and its one title
        /// (Readability.Title, bold), the title placed under the kicker's measured height so a larger 글자 크기 does not
        /// run them together. <see cref="HeaderBottom"/> is where the title ends: at 글자 크기 아주 크게 about 128, so
        /// content laid out from y 134-136 stays clear of it.
        /// </summary>
        protected Text Title(string kicker, string title)
        {
            const float top = 20;
            var k = UiKit.LabelPx("Kicker", Window, kicker ?? "", Readability.Small, UiKit.Dim);
            UiKit.At(k.rectTransform, 40, top, 900, 30);
            float kh = Mathf.Max(26, Mathf.Ceil(k.preferredHeight));
            UiKit.At(k.rectTransform, 40, top, 900, kh);
            var t = UiKit.LabelPx("Title", Window, title ?? "", Readability.Title, UiKit.Ink, style: FontStyle.Bold);
            UiKit.At(t.rectTransform, 40, top + kh, 1300, 56);
            float th = Mathf.Max(56, Mathf.Ceil(t.preferredHeight));
            UiKit.At(t.rectTransform, 40, top + kh, 1300, th);
            HeaderBottom = top + kh + th;
            return t;
        }

        /// <summary>Where the heading block <see cref="Title"/> made ends (px from the window's top); 0 before it is made.</summary>
        protected float HeaderBottom { get; private set; }

        protected Button Action(RectTransform parent, string label, bool primary, Action onClick, float x, float y, float w = 240, float h = 60)
        {
            var b = UiKit.ButtonPx(label, parent, label, Readability.Button, primary ? UiKit.Teal : ScreenDecor.Over(UiKit.Panel, Color.white, 0.08f), primary ? new Color(0.04f, 0.08f, 0.08f) : UiKit.Ink);
            UiKit.At((RectTransform)b.transform, x, y, w, h);
            b.onClick.AddListener(() => onClick());
            return b;
        }

        protected static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
            t.DetachChildren();
        }
    }
}

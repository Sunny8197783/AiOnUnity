// The CPR screen's timing strip (competition polish, minigames-a): a thin bar under the picture with the beat's window
// in the middle (the narrow "perfect" band inside the wider "good" one, both as CprLogic judges them now, so they
// visibly narrow as fatigue sets in) and a tick for each of the last few presses where it landed: left of centre was
// early (빠름), right was late (늦음). It shows what the depth and the feedback line cannot: drifting ahead of the beat.
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI.Studio.Polish
{
    public sealed class TimingStrip
    {
        const int Ticks = 6;
        readonly RectTransform _root, _good, _perfect;
        readonly Image[] _tick = new Image[Ticks];
        readonly float[] _age = new float[Ticks];
        readonly float _w;
        int _next;

        /// <summary>How far either side of the beat the strip reaches (s): half of the 110 BPM interval.</summary>
        public static double Range => AiOn.Game.CprLogic.Interval * 0.5;

        public GameObject Root => _root.gameObject;

        TimingStrip(RectTransform root, RectTransform good, RectTransform perfect, float w) { _root = root; _good = good; _perfect = perfect; _w = w; }

        public static TimingStrip Build(RectTransform parent, float x, float y, float w, float h)
        {
            var root = UiKit.Box("TimingStrip", parent, new Color(0.03f, 0.05f, 0.06f, 0.72f)).rectTransform;
            UiKit.At(root, x, y, w, h);
            var good = UiKit.Box("Good", root, new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.18f)).rectTransform;
            var perfect = UiKit.Box("Perfect", root, new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.38f)).rectTransform;
            foreach (var r in new[] { good, perfect })
            {
                r.anchorMin = new Vector2(0.5f, 0.2f); r.anchorMax = new Vector2(0.5f, 0.8f); r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = Vector2.zero;
            }
            var mid = UiKit.Box("Beat", root, new Color(1, 1, 1, 0.55f)).rectTransform;
            mid.anchorMin = new Vector2(0.5f, 0.1f); mid.anchorMax = new Vector2(0.5f, 0.9f); mid.sizeDelta = new Vector2(2, 0); mid.anchoredPosition = Vector2.zero;
            var early = UiKit.Label("Early", root, "빠름", 15, UiKit.Dim, TextAnchor.MiddleLeft);
            UiKit.At(early.rectTransform, 8, 0, 60, h);
            var late = UiKit.Label("Late", root, "늦음", 15, UiKit.Dim, TextAnchor.MiddleRight);
            UiKit.At(late.rectTransform, w - 68, 0, 60, h);
            var s = new TimingStrip(root, good, perfect, w);
            for (int i = 0; i < Ticks; i++)
            {
                var t = UiKit.Box("Tick", root, new Color(1, 1, 1, 0));
                var rt = t.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.05f); rt.anchorMax = new Vector2(0.5f, 0.95f); rt.sizeDelta = new Vector2(5, 0);
                s._tick[i] = t;
                s._age[i] = 99f;
            }
            return s;
        }

        /// <summary>Where an offset (s, negative early) sits on the strip, from its centre, in canvas units.</summary>
        public static float X(double offset, float width) => (float)(System.Math.Max(-1, System.Math.Min(1, offset / Range)) * width * 0.5 * 0.86);

        /// <summary>The beat's windows now (s each way): they narrow with fatigue.</summary>
        public void Windows(double perfect, double good)
        {
            _perfect.sizeDelta = new Vector2(Mathf.Max(3f, X(perfect, _w) * 2f), 0);
            _good.sizeDelta = new Vector2(Mathf.Max(3f, X(good, _w) * 2f), 0);
        }

        /// <summary>A press landed <paramref name="offset"/> s from its beat (0 perfect, 1 good, 2 off).</summary>
        public void Hit(double offset, int grade)
        {
            var t = _tick[_next];
            _age[_next] = 0;
            _next = (_next + 1) % Ticks;
            t.rectTransform.anchoredPosition = new Vector2(X(offset, _w), 0);
            t.color = grade == 0 ? UiKit.Teal : grade == 1 ? new Color(0.75f, 0.92f, 0.88f) : UiKit.Amber;
        }

        /// <summary>The ticks fade over two seconds; the newest stays brightest.</summary>
        public void Tick(float dt)
        {
            for (int i = 0; i < Ticks; i++)
            {
                if (_age[i] > 3f) continue;
                _age[i] += dt;
                var c = _tick[i].color;
                c.a = Mathf.Clamp01(1f - _age[i] / 2f);
                _tick[i].color = c;
            }
        }
    }
}

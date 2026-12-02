// 숨 고르기's sound (competition polish, minigames-b): under the circle, the hall the family is resting in (a very low,
// soft room tone: the shelter's distant murmur and ventilation as filtered noise, never voices or words), and over it the
// breath itself, air moving as the circle grows and shrinks (louder while it moves, brighter as the lungs fill).
// Generated on the audio thread from two numbers the screen sets; the ambience bus carries the room, the effects bus the
// breath; the listener's master volume and 청각 장애 mode apply as everywhere.
using UnityEngine;

namespace AiOn.UI.Polish
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class BreathSound : MonoBehaviour
    {
        /// <summary>How full the breath is (0..1, the circle's size).</summary>
        public float Fill;
        public bool On = true;

        float _fill, _flow, _room, _breath, _env;
        float _lastFill;
        uint _seed = 9182;
        float _a1, _a2, _r1, _r2, _hp, _hpPrev;
        double _ph;
        int _rate = 48000;

        public static BreathSound Create(Transform parent)
        {
            var go = new GameObject("BreathSound");
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false; src.loop = true; src.spatialBlend = 0; src.ignoreListenerPause = true;
            var s = go.AddComponent<BreathSound>();
            src.Play();
            return s;
        }

        void Awake() => _rate = AudioSettings.outputSampleRate;

        void Update()
        {
            float dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
            float f = Mathf.Clamp01(Fill);
            float flow = Mathf.Clamp01(Mathf.Abs(f - _lastFill) / dt * 0.45f);
            _lastFill = f;
            _fill = f;
            _flow = Mathf.Lerp(_flow, flow, 0.25f);
            _room = On ? AiOn.Settings.AudioBus.Ambience : 0f;
            _breath = On ? AiOn.Settings.AudioBus.Effects : 0f;
        }

        float Rand()
        {
            _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
            return (_seed & 0xffffff) / (float)0x7fffff - 1f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float room = _room, breath = _breath, fill = _fill, flow = _flow;
            float cut = Mathf.Lerp(0.05f, 0.22f, fill); // brighter air as the lungs fill
            float dt = 1f / _rate;
            for (int i = 0; i < data.Length; i += channels)
            {
                _env += ((room + breath > 0 ? 1f : 0f) - _env) * 0.0004f;
                float n = Rand();
                // room tone: deep, slow (a low-passed noise with a faint 100 Hz ventilation hum)
                _r1 += (n - _r1) * 0.012f; _r2 += (_r1 - _r2) * 0.012f;
                _ph += 2 * System.Math.PI * 100.0 * dt;
                float roomS = _r2 * 2.2f + (float)System.Math.Sin(_ph) * 0.004f;
                // the breath: band-passed air
                _a1 += (n - _a1) * cut; _a2 += (_a1 - _a2) * cut;
                _hp = 0.97f * (_hp + _a2 - _hpPrev); _hpPrev = _a2;
                float air = _hp * 2.4f * flow;
                float s = (roomS * 0.05f * room + air * 0.16f * breath) * _env;
                for (int c = 0; c < channels; c++) data[i + c] = s;
            }
        }
    }
}

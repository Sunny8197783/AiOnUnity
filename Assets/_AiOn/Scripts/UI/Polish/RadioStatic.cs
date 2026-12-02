// The radio's sound while it is on (competition polish, minigames-b): band-limited hiss and crackle that fall away as
// the signal clears, a heterodyne whistle that sweeps down and vanishes as the needle closes on a station, and under
// them a voice-like murmur (filtered noise in syllable rhythm, never words) that comes through as the static clears.
// The captions carry what is said; this is only the feel of tuning in. Generated on the audio thread from three
// numbers the screen sets (On, Clarity, Offset), on the effects bus; the listener's volume (master, 청각 장애) applies.
using UnityEngine;

namespace AiOn.UI.Polish
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class RadioStatic : MonoBehaviour
    {
        /// <summary>Switched on (antenna up / earphones in is the screen's business: it passes the clarity it has).</summary>
        public volatile bool On;
        /// <summary>0 nothing but noise .. 1 a clear station (RadioTuner.Clarity).</summary>
        public float Clarity;
        /// <summary>How far the needle is from the nearest station, MHz (0 on it); drives the whistle's pitch.</summary>
        public float Offset = 1f;
        /// <summary>A station is broadcasting where the needle is (the murmur only plays over one).</summary>
        public bool Station;

        float _clar, _off = 1f, _gain;
        bool _station;
        uint _seed = 22222;
        float _lp1, _lp2, _hp, _hpPrev, _vb1, _vb2, _env, _syll, _crackle;
        double _whPhase;
        int _rate = 48000;

        public static RadioStatic Create(Transform parent)
        {
            var go = new GameObject("RadioStatic");
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false; src.loop = true; src.spatialBlend = 0; src.ignoreListenerPause = true;
            var s = go.AddComponent<RadioStatic>();
            src.Play(); // no clip: OnAudioFilterRead writes the samples
            return s;
        }

        void Awake() => _rate = AudioSettings.outputSampleRate;

        void Update()
        {
            // the bus is read on the main thread; the audio thread only reads the floats
            _gain = On ? AiOn.Settings.AudioBus.Effects : 0f;
            _clar = Mathf.Clamp01(Clarity);
            _off = Mathf.Abs(Offset);
            _station = Station;
        }

        float Rand()
        {
            _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
            return (_seed & 0xffffff) / (float)0x7fffff - 1f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float gain = _gain;
            if (gain <= 0.0001f && _env <= 0.0001f) { System.Array.Clear(data, 0, data.Length); return; }
            float clar = _clar, off = _off;
            float noiseLevel = RadioMix.Noise(clar) * 0.32f;
            float voiceLevel = _station ? RadioMix.Voice(clar) * 0.5f : 0f;
            float whistle = RadioMix.Whistle(off, clar) * 0.08f;
            float whHz = 400f + off * 5200f;
            float dt = 1f / _rate;
            for (int i = 0; i < data.Length; i += channels)
            {
                _env += ((gain > 0 ? 1f : 0f) - _env) * 0.0005f; // a soft switch-on and off
                float n = Rand();
                // hiss: a band between ~300 Hz and ~4 kHz (an AM-ish, small-speaker static)
                _lp1 += (n - _lp1) * 0.45f;
                _hp = 0.985f * (_hp + _lp1 - _hpPrev); _hpPrev = _lp1;
                float hiss = _hp;
                // crackle: rare clicks, more of them the weaker the signal
                if (Rand() > 1f - 0.0006f * (1.2f - clar)) _crackle = Rand() * 1.4f;
                _crackle *= 0.93f;
                // the murmur: noise through a voice band, opened and closed at syllable pace
                _vb1 += (n - _vb1) * 0.12f; _vb2 += (_vb1 - _vb2) * 0.12f;
                _syll += dt * (3.6f + 1.8f * Mathf.Sin(_syll * 0.7f));
                float open = Mathf.Max(0f, Mathf.Sin(_syll * Mathf.PI * 2f)) * (0.55f + 0.45f * Mathf.Sin(_syll * 0.37f));
                float voice = (_vb1 - _vb2) * 3.2f * open;
                _whPhase += 2 * System.Math.PI * whHz * dt;
                float wh = (float)System.Math.Sin(_whPhase);
                float s = (hiss * noiseLevel + _crackle * noiseLevel * 0.6f + voice * voiceLevel + wh * whistle) * gain * _env;
                for (int c = 0; c < channels; c++) data[i + c] = s;
            }
        }
    }

    /// <summary>The radio sound's mix as a function of the signal (pure, for the tests).</summary>
    public static class RadioMix
    {
        /// <summary>Static level: full in the noise, almost gone on a clear station.</summary>
        public static float Noise(float clarity) => Mathf.Lerp(1f, 0.08f, Mathf.Pow(Mathf.Clamp01(clarity), 0.8f));

        /// <summary>The murmur: nothing until the signal starts to come through, then up to full.</summary>
        public static float Voice(float clarity) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.85f, clarity));

        /// <summary>The whistle: only near a station (within ~0.6 MHz) and only while it is not yet clear.</summary>
        public static float Whistle(float offsetMhz, float clarity)
        {
            float near = 1f - Mathf.Clamp01(Mathf.Abs(offsetMhz) / 0.6f);
            return near * (1f - Mathf.Clamp01(clarity)) * (Mathf.Abs(offsetMhz) < 0.03f ? 0f : 1f);
        }
    }
}

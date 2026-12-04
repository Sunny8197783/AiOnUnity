// 손으로 익히기 (hands-on benches): a bench's sounds. One-shots go out on the shared tactile voices (the effects bus);
// a held sound (powder rushing, a radio's hiss) is a looping source on the screen whose level the bench sets each frame.
// Every sound here only underlines something that is also seen or written (a deaf player misses nothing), so nothing
// is ever cued by sound alone.
using System.Collections.Generic;
using AiOn.UI.Polish;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    public sealed class HandsOnSound
    {
        readonly GameObject _host;
        readonly Dictionary<string, AudioSource> _loops = new();

        public HandsOnSound(GameObject host) { _host = host; }

        /// <summary>A one-shot (a click, a snap) at volume (times the effects bus), on a voice of its own.</summary>
        public void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip) TactileAudio.Play(clip, volume, pitch);
        }

        /// <summary>One of TactileAudio's named sounds (TactileAudio.Press, Detent, Settle, Lift...).</summary>
        public void Play(string tactile, float volume = 1f, float pitch = 1f) => TactileAudio.Play(tactile, volume, pitch);

        /// <summary>
        /// A held sound at level 0..1 (call every frame; 0 lets it stop). The source is made on first use and goes with
        /// the screen.
        /// </summary>
        public void Loop(string key, AudioClip clip, float level, float pitch = 1f)
        {
            if (!_host || !clip) return;
            if (!_loops.TryGetValue(key, out var src) || !src)
            {
                if (level <= 0.001f) return;
                src = _host.AddComponent<AudioSource>();
                src.playOnAwake = false; src.loop = true; src.spatialBlend = 0f; src.ignoreListenerPause = true;
                src.clip = clip;
                _loops[key] = src;
            }
            src.volume = Mathf.Clamp01(level) * AiOn.Settings.AudioBus.Effects;
            src.pitch = pitch;
            if (level > 0.001f) { if (!src.isPlaying) src.Play(); }
            else if (src.isPlaying) src.Stop();
        }

        public void StopAll()
        {
            foreach (var s in _loops.Values) if (s) s.Stop();
        }
    }
}

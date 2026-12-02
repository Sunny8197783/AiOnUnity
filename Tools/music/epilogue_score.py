"""Offline score for the six ending epilogues (경보 이전, competition upgrade): gentle piano + strings, project's own work.

Everything is synthesised here from first principles with numpy (no samples, no third-party audio):
  * piano   additive partials with string inharmonicity, two- or three-string unison detune (the slow beating of a real
            piano), a two-stage decay that is faster for higher partials, a felt-hammer noise burst and a damper release
  * strings an ensemble pad: per note three detuned voices of band-limited saw (additive, rolled off), slow bow attack,
            gentle vibrato that fades in, a dynamic swell per section
  * bass    a soft sustained cello-like low voice under the pad
  * room    convolution with a synthetic hall impulse response (early reflections + a damped exponential tail)
Then a gentle bus compressor, a loudness target and a peak ceiling, and 48 kHz stereo WAV -> Ogg Vorbis (ffmpeg).

All six cues share one leitmotif (the "neighbour" motif: 5-3-2-1, answered 1-2-3-5-6-5), re-harmonised per ending so the
endings feel like one story told six ways.

usage: python -I Tools/music/epilogue_score.py <out_dir> [cue ...]      (cues: bus stay seoyeon volunteer walk missed)
"""
import math
import os
import subprocess
import sys
import wave

import numpy as np

SR = 48000
RNG = np.random.default_rng(20261201)

NOTE = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def midi(name):
    """'C4', 'Db3', 'F#5' -> midi number."""
    n = NOTE[name[0]]
    i = 1
    while i < len(name) and name[i] in "#b":
        n += 1 if name[i] == "#" else -1
        i += 1
    return n + 12 * (int(name[i:]) + 1)


def hz(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)


# ----------------------------------------------------------------------------------------------- instruments

def piano_note(m, dur, vel=0.6, release=0.35):
    """One piano note: dur = how long the key is held (s). Returns mono samples (key down + release + ring)."""
    f0 = hz(m)
    ring = min(9.0, 2.5 + 260.0 / f0 * 1.6)          # low notes ring longer
    total = dur + release + 0.05
    n = int(SR * min(total + ring * 0.25, dur + ring))
    t = np.arange(n) / SR
    out = np.zeros(n)
    B = 0.00012 * (f0 / 261.6) ** 1.1                  # inharmonicity grows with pitch (shorter, stiffer strings)
    strings = 1 if m < 40 else 2 if m < 52 else 3
    detune_c = [0.0, 0.9, -0.7][:strings]              # cents: the slow unison beating
    bright = 0.55 + 0.45 * vel
    nyq = SR * 0.45
    for k in range(1, 28):
        fk = f0 * k * math.sqrt(1 + B * k * k)
        if fk > nyq:
            break
        amp = (1.0 / k ** (1.35 - 0.45 * bright)) * (0.6 + 0.4 * math.exp(-k * 0.08))
        if k % 7 == 0:                                  # hammer strikes near 1/7 of the string: that partial is weak
            amp *= 0.25
        # two-stage decay: prompt sound then the long after-sound; higher partials die sooner
        d1 = 1.6 + 0.9 * k + f0 / 220.0
        d2 = (0.35 + 0.05 * k) * (220.0 / f0) ** 0.55
        env = 0.7 * np.exp(-t * d1) + 0.3 * np.exp(-t * d2)
        for c in detune_c:
            ph = RNG.uniform(0, 2 * math.pi)
            out += (amp / strings) * env * np.sin(2 * math.pi * fk * 2 ** (c / 1200.0) * t + ph)
    # felt hammer: a short low-passed noise thump, brighter with velocity
    hn = int(SR * 0.025)
    noise = RNG.standard_normal(hn)
    a = 0.12 + 0.25 * vel
    for i in range(1, hn):
        noise[i] = noise[i - 1] + a * (noise[i] - noise[i - 1])
    noise *= np.exp(-np.arange(hn) / (SR * 0.006)) * 0.05 * vel
    out[:hn] += noise
    # damper: after the key is released the strings are stopped over ~release seconds
    rel_start = int(SR * dur)
    if rel_start < n:
        r = np.exp(-(t[rel_start:] - dur) / max(0.05, release * 0.35))
        out[rel_start:] *= r
    # soft attack edge (no click)
    att = int(SR * 0.002)
    out[:att] *= np.linspace(0, 1, att)
    return out * vel


def string_note(m, dur, vel=0.5, attack=1.6, rel=2.2):
    """An ensemble string note: three detuned band-limited saw voices with bowing envelope and vibrato."""
    f0 = hz(m)
    n = int(SR * (dur + rel))
    t = np.arange(n) / SR
    out = np.zeros(n)
    vib_depth = 0.0035 * np.clip((t - 0.6) / 1.5, 0, 1)   # vibrato fades in after the bow settles
    for v, cents in enumerate((-6.0, 0.0, 5.0)):
        rate = 4.8 + 0.6 * v
        vib = 1 + vib_depth * np.sin(2 * math.pi * rate * t + RNG.uniform(0, 6.28))
        phase = 2 * math.pi * f0 * 2 ** (cents / 1200.0) * np.cumsum(vib) / SR
        voice = np.zeros(n)
        for k in range(1, 18):
            if f0 * k > 7000:
                break
            # saw partials 1/k, rolled off further for a soft, distant section sound
            voice += np.sin(k * phase + RNG.uniform(0, 6.28)) / k * math.exp(-k * 0.16)
        out += voice / 3.0
    env = np.ones(n)
    a = int(SR * attack)
    env[:a] = (np.linspace(0, 1, a)) ** 1.6
    d = int(SR * dur)
    if d < n:
        env[d:] = np.exp(-(t[d:] - dur) / (rel * 0.35))
    return out * env * vel * 0.18


def bass_note(m, dur, vel=0.5):
    """A soft low sustained voice (cello/bass section feel) under the pad."""
    return string_note(m, dur, vel=vel * 1.2, attack=2.2, rel=2.8)


# ----------------------------------------------------------------------------------------------- mixing tools

class Track:
    def __init__(self, seconds):
        self.n = int(SR * seconds)
        self.L = np.zeros(self.n)
        self.R = np.zeros(self.n)

    def add(self, x, at, pan=0.0, gain=1.0):
        i = int(SR * at)
        if i >= self.n:
            return
        j = min(self.n, i + len(x))
        x = x[: j - i] * gain
        l, r = math.cos((pan + 1) * math.pi / 4), math.sin((pan + 1) * math.pi / 4)   # equal-power pan
        self.L[i:j] += x * l
        self.R[i:j] += x * r


def hall_ir(seconds=3.2, rt60=2.6):
    """A synthetic stereo hall: sparse early reflections, then decorrelated noise with a decay that also darkens."""
    n = int(SR * seconds)
    t = np.arange(n) / SR
    irs = []
    for ch in range(2):
        noise = RNG.standard_normal(n)
        # darken over time: a one-pole low-pass whose cutoff falls as the tail decays (air and wall absorption)
        y = np.zeros(n)
        acc = 0.0
        coef = np.clip(0.55 * np.exp(-t * 1.4) + 0.06, 0.02, 0.6)
        for i in range(n):
            acc += coef[i] * (noise[i] - acc)
            y[i] = acc
        y *= np.exp(-6.91 * t / rt60)
        y[: int(SR * 0.018)] *= np.linspace(0, 1, int(SR * 0.018))    # pre-delay into the tail
        for k in range(14):                                             # early reflections
            d = int(SR * (0.011 + 0.006 * k + RNG.uniform(0, 0.004) + 0.002 * ch))
            if d < n:
                y[d] += RNG.uniform(0.15, 0.4) * (0.8 ** k) * (1 if RNG.random() > 0.4 else -1)
        irs.append(y / np.sqrt(np.sum(y * y)))
    return irs


def convolve(x, h):
    m = len(x) + len(h) - 1
    size = 1 << (m - 1).bit_length()
    y = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(h, size), size)[:m]
    return y[: len(x)]


def master(tr, wet=0.30, fade_in=0.4, fade_out=6.0):
    irL, irR = hall_ir()
    dry = np.stack([tr.L, tr.R])
    mono = 0.5 * (tr.L + tr.R)
    wetL = convolve(tr.L * 0.8 + mono * 0.2, irL)
    wetR = convolve(tr.R * 0.8 + mono * 0.2, irR)
    mix = dry * (1 - wet * 0.5) + np.stack([wetL, wetR]) * wet * 2.2
    # gentle bus compression on a slow RMS envelope (2:1 above the threshold): evens the swells, keeps the piano's attack
    power = np.mean(mix * mix, axis=0)
    w = int(SR * 0.3)
    c = np.concatenate([[0.0], np.cumsum(power)])
    avg = (c[w:] - c[:-w]) / w                                   # a running mean (a direct convolution took minutes)
    avg = np.concatenate([np.full(w // 2, avg[0]), avg, np.full(len(power) - len(avg) - w // 2, avg[-1])])
    rms = np.sqrt(avg + 1e-12)
    thr = 0.12
    gain = np.where(rms > thr, (thr / rms) ** 0.5, 1.0)
    mix *= gain
    # loudness: quiet and intimate (about -20 dBFS RMS), the peak below -1.5 dBFS
    body = mix[:, int(SR * 2): -int(SR * 4)] if mix.shape[1] > SR * 8 else mix
    cur = math.sqrt(float(np.mean(body * body))) + 1e-12
    mix *= 10 ** (-20 / 20) / cur
    peak = float(np.max(np.abs(mix)))
    ceil = 10 ** (-1.5 / 20)
    if peak > ceil:
        mix *= ceil / peak
    n = mix.shape[1]
    fi, fo = int(SR * fade_in), int(SR * fade_out)
    mix[:, :fi] *= np.linspace(0, 1, fi)
    mix[:, n - fo:] *= np.linspace(1, 0, fo) ** 1.5
    return mix


def write(mix, path_wav):
    data = (np.clip(mix.T, -1, 1) * 32767).astype("<i2")
    with wave.open(path_wav, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


# ----------------------------------------------------------------------------------------------- harmony helpers

MAJOR = [0, 2, 4, 5, 7, 9, 11]
MINOR = [0, 2, 3, 5, 7, 8, 10]


def degree(key_root, scale, d, octave):
    """Scale degree d (1-based, may exceed 7) in a key, at an octave: midi."""
    d0 = d - 1
    return key_root + scale[d0 % 7] + 12 * (d0 // 7) + 12 * (octave + 1)


def chord(key_root, scale, d, octave, kind="triad", inv=0):
    """Chord on degree d: triad, or add9 / 7 colour; returns midi notes (ascending)."""
    steps = {"triad": [0, 2, 4], "add9": [0, 2, 4, 8], "sus2": [0, 1, 4], "7": [0, 2, 4, 6], "add6": [0, 2, 4, 5]}[kind]
    ns = [degree(key_root, scale, d + s, octave) for s in steps]
    for _ in range(inv):
        ns = ns[1:] + [ns[0] + 12]
    return ns


# the leitmotif in scale degrees with beats: "5-3-2-1 · 1-2-3-5-6-5"
MOTIF_A = [(5, 1.5), (3, 0.5), (2, 1), (1, 1)]
MOTIF_B = [(1, 0.5), (2, 0.5), (3, 1), (5, 1), (6, 0.75), (5, 1.25)]


def compose(cue):
    """Each cue: key, mode, tempo, the bar-by-bar chords (degree, kind, inversion) and where the motif and strings enter."""
    P = {
        # night in the southern housing: letters, a phone call home. Intimate solo piano, strings at the call.
        "bus": dict(root=NOTE["D"] - 1, scale=MAJOR, bpm=64, bars=26, strings_from=8, motif_bars=[2, 6, 12, 16, 20],
                    prog=[(1, "add9"), (6, "triad"), (4, "add9"), (5, "sus2"), (1, "triad"), (3, "triad"), (4, "add9"), (5, "triad")]),
        # dawn over the empty complex: rising arpeggios, the water tank shared.
        "stay": dict(root=NOTE["G"], scale=MAJOR, bpm=62, bars=25, strings_from=4, motif_bars=[4, 8, 14, 18],
                     prog=[(1, "add9"), (5, "triad"), (6, "triad"), (4, "add9"), (1, "triad"), (5, "sus2"), (4, "add6"), (1, "add9")]),
        # golden hour, the lift that finally works, laughter, the van pulling away: lighter and quicker.
        "seoyeon": dict(root=NOTE["F"], scale=MAJOR, bpm=74, bars=30, strings_from=10, motif_bars=[2, 6, 10, 14, 22, 26],
                        prog=[(1, "triad"), (4, "add9"), (6, "triad"), (5, "triad"), (1, "add9"), (2, "7"), (4, "triad"), (5, "sus2")]),
        # water up the stairs to 304, the elder's hands: a steady walking pulse.
        "volunteer": dict(root=NOTE["E"] - 1, scale=MAJOR, bpm=68, bars=28, strings_from=6, motif_bars=[2, 8, 12, 18, 22],
                          prog=[(1, "triad"), (5, "triad"), (6, "add9"), (3, "triad"), (4, "add9"), (1, "triad"), (2, "7"), (5, "sus2")]),
        # the long road: a solemn minor that turns to its relative major when water is shared.
        "walk": dict(root=NOTE["D"], scale=MINOR, bpm=58, bars=24, strings_from=0, motif_bars=[4, 8, 14, 18], turn_bar=12,
                     prog=[(1, "triad"), (6, "add9"), (3, "triad"), (7, "triad"), (1, "triad"), (4, "triad"), (6, "add9"), (5, "sus2")]),
        # the empty assembly point, then the next bus three days later and who waited with you.
        "missed": dict(root=NOTE["A"], scale=MINOR, bpm=56, bars=24, strings_from=10, motif_bars=[6, 14, 18], turn_bar=12,
                       prog=[(1, "triad"), (6, "triad"), (3, "add9"), (7, "sus2"), (4, "triad"), (1, "triad"), (6, "add9"), (5, "triad")]),
    }
    return P[cue]


def render(cue, out_dir):
    p = compose(cue)
    beat = 60.0 / p["bpm"]
    bar = 4 * beat
    seconds = p["bars"] * bar + 9.0
    tr = Track(seconds)
    root, scale = p["root"], p["scale"]
    turn = p.get("turn_bar")
    t = 0.6
    for b in range(p["bars"]):
        sc, rt = scale, root
        if turn is not None and b >= turn:                 # minor -> relative major: same notes, brighter centre
            sc, rt = MAJOR, root + 3
        d, kind = p["prog"][b % len(p["prog"])]
        if turn is not None and b >= turn:
            d = [1, 4, 6, 5, 1, 2, 4, 5][b % 8]
            kind = "add9" if b % 4 == 0 else "triad"
        last = b == p["bars"] - 1
        if last:
            d, kind = 1, "add9"
        swell = 0.55 + 0.45 * math.sin(math.pi * min(1.0, b / max(1, p["bars"] - 3)))   # one long arc over the cue
        # --- piano left hand: broken chord (low root, fifth, tenth) with a little rubato ---
        lh = chord(rt, sc, d, 2, kind)
        low = lh[0] - 12
        pattern = [low, lh[1], lh[2] if len(lh) > 2 else lh[1] + 7, lh[1]] if cue != "volunteer" else [low, lh[2], low + 12, lh[2]]
        steps = 4 if cue != "seoyeon" else 8
        for i in range(steps):
            note = pattern[i % len(pattern)] + (12 if (steps == 8 and i >= 4) else 0)
            at = t + i * (bar / steps) + RNG.uniform(-0.012, 0.012)
            vel = (0.32 if i else 0.42) * (0.8 + 0.25 * swell)
            hold = bar / steps * (1.6 if i == 0 else 1.2)
            tr.add(piano_note(note, hold, vel), at, pan=-0.25 + 0.02 * (note - 48), gain=0.9)
        if last:
            tr.add(piano_note(low - 12, bar * 2.5, 0.38), t + 0.02, pan=-0.3)
        # --- piano right hand: the motif on its bars, otherwise sparse chord tones ---
        if b in p["motif_bars"] or (b - 1) in p["motif_bars"]:
            motif = MOTIF_A if b in p["motif_bars"] else MOTIF_B
            at = t
            for (deg, beats) in motif:
                m = degree(rt, sc, deg, 4 if cue != "walk" else 4)
                vel = 0.5 * (0.85 + 0.3 * swell)
                tr.add(piano_note(m, beats * beat * 0.95, vel), at + RNG.uniform(-0.01, 0.015), pan=0.15 + 0.01 * (m - 60))
                if swell > 0.8 and cue in ("stay", "seoyeon", "volunteer"):
                    tr.add(piano_note(m - 12, beats * beat * 0.9, vel * 0.45), at + 0.004, pan=0.05)   # octave in the swell
                at += beats * beat
        elif not last:
            top = chord(rt, sc, d, 4, kind, inv=1)
            for j, m in enumerate(top[:2]):
                tr.add(piano_note(m, beat * 1.8, 0.22 * (0.8 + 0.3 * swell)), t + beat * (1.5 + j * 1.0) + RNG.uniform(0, 0.02),
                       pan=0.2 + 0.01 * (m - 60))
        else:
            for j, m in enumerate(chord(rt, sc, 1, 4, "add9")):
                tr.add(piano_note(m, bar * 2.2, 0.3), t + 0.05 + j * 0.06, pan=0.1 + 0.05 * j)       # final rolled chord
        # --- strings: a pad on each chord after their entry, swelling with the arc ---
        if b >= p["strings_from"]:
            pad = chord(rt, sc, d, 3, "triad", inv=1)
            entry = 1.0 if b > p["strings_from"] else 0.6
            for k, m in enumerate(pad):
                tr.add(string_note(m, bar * 1.02 + (bar * 1.5 if last else 0), 0.42 * swell * entry,
                                   attack=1.8 if b == p["strings_from"] else 0.9), t, pan=-0.45 + 0.45 * k, gain=0.85)
            tr.add(bass_note(degree(rt, sc, d, 1), bar * 1.02 + (bar * 1.5 if last else 0), 0.35 * swell * entry), t, pan=-0.1)
            if swell > 0.85 and cue != "missed":                      # a high violin line doubling the motif's peak
                tr.add(string_note(degree(rt, sc, 5 if b % 2 else 3, 5), bar * 1.0, 0.16 * swell, attack=1.4), t, pan=0.35)
        t += bar
    mix = master(tr, wet=0.32 if cue not in ("walk", "missed") else 0.38, fade_out=7.0)
    os.makedirs(out_dir, exist_ok=True)
    wav = os.path.join(out_dir, f"epi_{cue}.wav")
    write(mix, wav)
    ogg = os.path.join(out_dir, f"epi_{cue}.ogg")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", wav, "-c:a", "libvorbis", "-q:a", "5", ogg], check=True)
    os.remove(wav)
    print(f"{cue}: {seconds:.1f} s -> {ogg} ({os.path.getsize(ogg) // 1024} KB)")


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    cues = sys.argv[2:] or ["bus", "stay", "seoyeon", "volunteer", "walk", "missed"]
    for c in cues:
        render(c, out)

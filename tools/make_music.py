"""Makes the placeholder music. Needs only Python: python tools/make_music.py [track ...]

Each track is a loop written as notes below and rendered by simple synths: band-limited detuned saws, filters
with envelopes, distortion, a synthesized drum kit and a reverb. A track writes its stems to game/music as
<track>_<stem>.wav (stereo, lining up sample for sample) and a preview of all stems mixed to
build/music-preview/<track>_full.wav. Play the stems together in Godot and fade layers for intensity. Note tails
and reverb wrap round to the start, so the loops have no seam.

Tracks:
  menu      32 bars, 128 BPM, bright fusion in the style of late-90s fighting game menus.
            Stems: drums, bass, keys (electric piano and pad), lead (synth brass and bell).
  battle_1  32 bars, 150 BPM, A minor. Stems: drums, bass, guitar, synth, lead.
  battle_2  32 bars, 160 BPM, E minor, half-time breakdown in bars 17-24. Same stems as battle_1.

With no names it renders every track; a full run takes a few minutes. To replace a track with a real
recording, delete its files from game/music and its entry in TRACKS.
"""
import array
import math
import pathlib
import random
import sys
import wave

RATE = 32000
ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "game" / "music"
PREVIEW = ROOT / "build" / "music-preview"
TWO_PI = 2 * math.pi

# Chords: name -> (root pitch class, intervals above the root).
CHORDS = {
    "Am": (9, [0, 3, 7]), "Dm": (2, [0, 3, 7]), "Em": (4, [0, 3, 7]),
    "C": (0, [0, 4, 7]), "D": (2, [0, 4, 7]), "E": (4, [0, 4, 7]), "F": (5, [0, 4, 7]),
    "G": (7, [0, 4, 7]), "B": (11, [0, 4, 7]),
    "Am7": (9, [0, 3, 7, 10]), "Gm7": (7, [0, 3, 7, 10]), "Gm9": (7, [0, 3, 7, 10, 14]),
    "Dm9": (2, [0, 3, 7, 10, 14]), "Bbmaj7": (10, [0, 4, 7, 11]), "C7sus": (0, [0, 5, 7, 10]),
}


def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def chord_base(name):
    root = CHORDS[name][0]
    return 60 + root if root < 7 else 48 + root      # G3 to F#4


def chord_tone(name, index):
    """Melodies index chord tones upward: 0 is the root near middle C, then each tone, then the next octave."""
    ints = CHORDS[name][1]
    return chord_base(name) + ints[index % len(ints)] + 12 * (index // len(ints))


def chord_notes(name, octave=0):
    return [chord_base(name) + i + 12 * octave for i in CHORDS[name][1]]


def bass_root(name):
    root = CHORDS[name][0]
    return 36 + root if root >= 4 else 48 + root      # E2 up to D#3


def pan_gains(pan):
    a = (max(-1.0, min(1.0, pan)) + 1) * math.pi / 4
    return math.cos(a), math.sin(a)


class Stem:
    def __init__(self, n):
        self.l = [0.0] * n
        self.r = [0.0] * n
        self.send = [0.0] * n          # mono signal for the reverb


class Song:
    """A loop of whole bars of sixteenth notes. Positions are in samples; anything past the end wraps."""

    def __init__(self, bpm, bars, seed):
        assert RATE * 15 % bpm == 0, "pick a tempo that gives a whole number of samples per sixteenth"
        self.bpm = bpm
        self.bars = bars
        self.step = RATE * 15 // bpm
        self.bar = self.step * 16
        self.n = self.bar * bars
        self.rng = random.Random(seed)

    def stem(self):
        return Stem(self.n)

    def at(self, bar, step):
        return bar * self.bar + step * self.step

    def steps(self, count):
        return count * self.step / RATE

    def note(self, stem, start, midis, seconds, level, osc="saw", voices=1, detune=0.0, width=0.0, pan=0.0,
             cutoff=None, env_cut=0.0, cut_decay=0.1, q=1.0, drive=0.0, post_cut=None, attack=0.003,
             decay=None, release=0.05, vibrato=0.0, sub=0.0, send=0.0):
        """A synth note or chord. Each pitch gets `voices` oscillators detuned across `detune` cents and spread
        across `width` of the stereo field, then: a resonant low-pass (cutoff plus env_cut falling away over
        cut_decay; q below 1 resonates), tanh distortion, a second gentle low-pass (post_cut, a speaker
        cabinet), and the volume envelope."""
        n = self.n
        total = int((seconds + release) * RATE)
        oscs = []
        for m in midis:
            f = hz(m)
            for v in range(voices):
                x = 2 * v / (voices - 1) - 1 if voices > 1 else 0.0
                gl, gr = pan_gains(pan + width * x)
                oscs.append([f * 2 ** (detune * x / 1200) / RATE, self.rng.random(), gl, gr])
        norm = 1 / math.sqrt(len(oscs))
        saw = osc == "saw"
        sub_inc, sub_ph = hz(midis[0]) / RATE, 0.0
        ce, ck = 1.0, math.exp(-1 / (cut_decay * RATE))
        de, dk = level, math.exp(-1 / (decay * RATE)) if decay else 1.0
        att = max(1, int(attack * RATE))
        rel_at, rel_len = int(seconds * RATE), max(1, int(release * RATE))
        lowl = bandl = lowr = bandr = 0.0
        pa = 1 - math.exp(-TWO_PI * post_cut / RATE) if post_cut else 0.0
        p1l = p2l = p1r = p2r = 0.0
        dn = 1 / math.tanh(drive) if drive else 1.0
        tanh, sin = math.tanh, math.sin
        L, R, S = stem.l, stem.r, stem.send
        for i in range(total):
            vib = 1.0
            if vibrato:
                t = i / RATE
                vib += vibrato * sin(TWO_PI * 5.5 * t) * min(1.0, max(0.0, (t - 0.12) / 0.25))
            sl = sr = 0.0
            for o in oscs:
                dt = o[0] * vib
                ph = o[1] + dt
                if ph >= 1.0:
                    ph -= 1.0
                o[1] = ph
                if saw:
                    w = 2 * ph - 1
                    if ph < dt:
                        u = ph / dt
                        w -= u + u - u * u - 1
                    elif ph > 1 - dt:
                        u = (ph - 1) / dt
                        w -= u * u + u + u + 1
                else:
                    w = sin(TWO_PI * ph)
                sl += w * o[2]
                sr += w * o[3]
            sl *= norm
            sr *= norm
            if sub:
                sub_ph += sub_inc
                if sub_ph >= 1.0:
                    sub_ph -= 1.0
                s = sub * sin(TWO_PI * sub_ph)
                sl += s
                sr += s
            if cutoff:
                f = (cutoff + env_cut * ce) * TWO_PI / RATE
                ce *= ck
                if f > 0.85:
                    f = 0.85
                lowl += f * bandl
                bandl += f * (sl - lowl - q * bandl)
                lowr += f * bandr
                bandr += f * (sr - lowr - q * bandr)
                sl, sr = lowl, lowr
            if drive:
                sl = tanh(drive * sl) * dn
                sr = tanh(drive * sr) * dn
            if post_cut:
                p1l += pa * (sl - p1l)
                p2l += pa * (p1l - p2l)
                p1r += pa * (sr - p1r)
                p2r += pa * (p1r - p2r)
                sl, sr = p2l, p2r
            env = de
            de *= dk
            if i < att:
                env *= i / att
            if i > rel_at:
                env *= max(0.0, 1 - (i - rel_at) / rel_len)
            j = (start + i) % n
            L[j] += env * sl
            R[j] += env * sr
            if send:
                S[j] += send * env * (sl + sr) * 0.5

    def epiano(self, stem, start, midis, seconds, level, spread=0.4, decay=1.1, release=0.12, send=0.0):
        """FM electric piano: a sine bent by itself, brightest at the strike, plus a short metallic tine."""
        n = self.n
        L, R, S = stem.l, stem.r, stem.send
        sin = math.sin
        total = int((seconds + release) * RATE)
        rel_at, rel_len = int(seconds * RATE), max(1, int(release * RATE))
        count = len(midis)
        for k, m in enumerate(midis):
            gl, gr = pan_gains((2 * k / (count - 1) - 1) * spread if count > 1 else 0.0)
            inc = hz(m) / RATE
            ph = 0.0
            ie, ik = 1.0, math.exp(-1 / (0.35 * RATE))
            te, tk = 1.0, math.exp(-1 / (0.012 * RATE))
            de, dk = level / math.sqrt(count), math.exp(-1 / (decay * RATE))
            for i in range(total):
                ph += inc
                if ph >= 1.0:
                    ph -= 1.0
                y = sin(TWO_PI * ph + (0.3 + 1.7 * ie) * sin(TWO_PI * ph)) + 0.25 * te * sin(TWO_PI * 14 * ph)
                ie *= ik
                te *= tk
                env = de * min(1.0, i / 64)
                de *= dk
                if i > rel_at:
                    env *= max(0.0, 1 - (i - rel_at) / rel_len)
                j = (start + i) % n
                L[j] += env * y * gl
                R[j] += env * y * gr
                if send:
                    S[j] += send * env * y

    def hit(self, stem, start, samples, level, pan=0.0, send=0.0):
        """A drum hit: samples is a list (placed at pan) or a (left, right) pair of lists."""
        n = self.n
        L, R, S = stem.l, stem.r, stem.send
        if isinstance(samples, tuple):
            left, right = samples
            gl = gr = level
        else:
            left = right = samples
            gl, gr = pan_gains(pan)
            gl *= level
            gr *= level
        for i in range(len(left)):
            j = (start + i) % n
            a, b = left[i], right[i]
            L[j] += gl * a
            R[j] += gr * b
            if send:
                S[j] += send * level * (a + b) * 0.5

    def reverb(self, stem, wet, size=1.0, damp=0.3, feedback=0.8):
        """Adds a Schroeder-style reverb of the stem's send signal. It runs over the end of the loop first, so
        the tail that rings past the end carries on at the start."""
        scale = RATE / 44100 * size
        for out, spread in ((stem.l, 0), (stem.r, 23)):
            combs = [int((d + spread) * scale) for d in (1116, 1277, 1422, 1557)]
            passes = [int(d * RATE / 44100) for d in (556, 341)]
            cb = [[0.0] * d for d in combs]
            ci = [0] * 4
            cs = [0.0] * 4
            ab = [[0.0] * d for d in passes]
            ai = [0, 0]
            send = stem.send
            n = self.n
            warm = min(n, 3 * RATE)
            keep = 1 - damp
            for pos in range(-warm, n):
                i = pos % n
                x = send[i] * 0.2
                acc = 0.0
                for c in range(4):
                    buf = cb[c]
                    k = ci[c]
                    y = buf[k]
                    cs[c] = y * keep + cs[c] * damp
                    buf[k] = x + cs[c] * feedback
                    ci[c] = k + 1 if k + 1 < len(buf) else 0
                    acc += y
                for a in range(2):
                    buf = ab[a]
                    k = ai[a]
                    b = buf[k]
                    y = b - acc
                    buf[k] = acc + b * 0.5
                    ai[a] = k + 1 if k + 1 < len(buf) else 0
                    acc = y
                if pos >= 0:
                    out[i] += wet * acc

    def saturate(self, stem, drive):
        """Soft-clips a whole stem, as a drum bus compressor would: loud hits are squashed, quiet ones kept."""
        tanh = math.tanh
        for ch in (stem.l, stem.r):
            for i, x in enumerate(ch):
                ch[i] = tanh(drive * x) / drive

    def melody(self, stem, progression, phrases, level, **voice):
        """Lays melody templates over a progression. phrases[i] is a tuple of bar templates, cycled through
        for the bars of phrase i (8 bars each). A template is (sixteenth, chord tone index, sixteenths)."""
        for bar, name in enumerate(progression):
            templates = phrases[bar // 8]
            for start, degree, length in templates[bar % len(templates)]:
                seconds = length * self.step / RATE * 0.92
                self.note(stem, self.at(bar, start), [chord_tone(name, degree)], seconds, level, **voice)


# ---- drum sounds ----

def make_kick(rng):
    out, phase = [], 0.0
    for i in range(int(0.45 * RATE)):
        t = i / RATE
        phase += TWO_PI * (50 + 140 * math.exp(-t / 0.035)) / RATE
        body = math.sin(phase) * math.exp(-t / 0.28)
        click = rng.uniform(-1, 1) * math.exp(-t / 0.004) * 0.5
        out.append(math.tanh(1.8 * (body + click)) / math.tanh(1.8) * min(1, t / 0.0008))
    return out


def make_snare(rng):
    out, low = [], 0.0
    for i in range(int(0.35 * RATE)):
        t = i / RATE
        noise = rng.uniform(-1, 1)
        low += 0.3 * (noise - low)
        body = 0.55 * math.sin(TWO_PI * 185 * t) * math.exp(-t / 0.07) + 0.3 * math.sin(TWO_PI * 330 * t) * \
            math.exp(-t / 0.04)
        rattle = (noise - low) * (0.8 * math.exp(-t / 0.12) + 0.6 * math.exp(-t / 0.01))
        out.append(math.tanh(1.5 * (body + rattle)) / math.tanh(1.5))
    return out


def make_clap(rng):
    out, prev = [], 0.0
    for i in range(int(0.3 * RATE)):
        t = i / RATE
        noise = rng.uniform(-1, 1)
        band = noise - prev
        prev = noise
        bursts = sum(math.exp(-(t - d) / 0.004) for d in (0.0, 0.011, 0.022) if t >= d)
        out.append(band * 0.5 * (bursts + (math.exp(-(t - 0.022) / 0.09) if t >= 0.022 else 0)))
    return out


def make_tom(rng, pitch):
    out, phase = [], 0.0
    for i in range(int(0.4 * RATE)):
        t = i / RATE
        phase += TWO_PI * pitch * (1 + 0.6 * math.exp(-t / 0.04)) / RATE
        out.append(math.sin(phase) * math.exp(-t / 0.2) + rng.uniform(-1, 1) * 0.2 * math.exp(-t / 0.015))
    return out


def make_hat(rng, decay, attack=0.0005):
    out, a, b = [], 0.0, 0.0
    for i in range(int(decay * 6 * RATE)):
        t = i / RATE
        noise = rng.uniform(-1, 1)
        hp = noise - 2 * a + b          # second difference: only the top of the noise is left
        b, a = a, noise
        out.append(hp * 0.3 * math.exp(-t / decay) * min(1, t / attack))
    return out


def make_crash(rng):
    sides = []
    for _ in range(2):
        out, prev = [], 0.0
        for i in range(int(2.2 * RATE)):
            noise = rng.uniform(-1, 1)
            out.append((noise - prev) * 0.45 * math.exp(-i / RATE / 0.6))
            prev = noise
        sides.append(out)
    return tuple(sides)


class Kit:
    def __init__(self, seed):
        rng = random.Random(seed)
        self.kick = make_kick(rng)
        self.snare = make_snare(rng)
        self.clap = make_clap(rng)
        self.toms = [make_tom(rng, p) for p in (190, 140, 100)]
        self.hat = make_hat(rng, 0.025)
        self.open_hat = make_hat(rng, 0.13)
        self.shaker = make_hat(rng, 0.035, attack=0.008)
        self.crash = make_crash(rng)


def flatten(phrases):
    return [chord for phrase in phrases for chord in phrase]


# ---- shared battle parts ----

def guitar_chord(song, stem, start, name, seconds, muted, pan, detune):
    """A distorted power chord: root, fifth and octave. Muted chords are short and dark (palm muting)."""
    root = bass_root(name)
    if muted:
        song.note(stem, start, [root, root + 7, root + 12], seconds, 0.45, voices=2, detune=detune, pan=pan,
                  cutoff=500, env_cut=1200, cut_decay=0.03, drive=7, post_cut=3200, decay=0.08, release=0.02)
    else:
        song.note(stem, start, [root, root + 7, root + 12], seconds, 0.36, voices=2, detune=detune, pan=pan,
                  cutoff=1700, env_cut=1500, cut_decay=0.1, drive=7, post_cut=3600, decay=1.2, release=0.06)


def double_guitar(song, stem, start, name, seconds, muted):
    """Two takes panned hard left and right, detuned differently, the way rock guitars are double-tracked."""
    guitar_chord(song, stem, start, name, seconds, muted, -0.75, 7)
    guitar_chord(song, stem, start, name, seconds, muted, 0.75, 11)


def battle_bass(song, stem, start, midi, seconds, level, decay=0.14):
    song.note(stem, start, [midi], seconds, level, sub=0.55, cutoff=420, env_cut=1600, cut_decay=0.05, q=0.8,
              drive=1.8, decay=decay, release=0.03)


def pluck(song, stem, start, midi, level, pan):
    song.note(stem, start, [midi], 0.08, level, voices=2, detune=9, pan=pan, width=0.3, cutoff=900,
              env_cut=3500, cut_decay=0.05, q=0.7, decay=0.09, release=0.05, send=0.3)


SUPERSAW_LEAD = dict(voices=5, detune=16, width=0.6, cutoff=2600, env_cut=2400, cut_decay=0.15, q=0.9,
                     drive=1.3, attack=0.006, release=0.09, vibrato=0.006, send=0.35)


def battle_drums(song, kit, drums, bar, kicks, snares, hats16, fill):
    """One bar of rock drums. A fill bar ends in a snare build and a run down the toms."""
    for s in kicks:
        song.hit(drums, song.at(bar, s), kit.kick, 0.9)
    for s in snares:
        song.hit(drums, song.at(bar, s), kit.snare, 0.75, send=0.5)
    if fill:
        for s in (8, 9, 10, 11):
            song.hit(drums, song.at(bar, s), kit.snare, 0.35 + 0.1 * (s - 8), send=0.5)
        for s, tom, pan in ((12, 0, 0.4), (13, 0, 0.4), (14, 1, 0.0), (15, 2, -0.4)):
            song.hit(drums, song.at(bar, s), kit.toms[tom], 0.75, pan=pan, send=0.4)
    for s in range(0, 8 if fill else 16, 1 if hats16 else 2):
        level = 0.5 if s % 4 == 0 else 0.35 if s % 2 == 0 else 0.22
        song.hit(drums, song.at(bar, s), kit.open_hat if s == 14 else kit.hat, level, pan=0.3)
    if bar % 8 == 0:
        song.hit(drums, song.at(bar, 0), kit.crash, 0.55 if bar % 16 == 0 else 0.4)


def finish_drums(song, drums):
    song.reverb(drums, 0.5, size=0.8)
    song.saturate(drums, 1.3)


# ---- battle 1: 150 BPM, A minor ----

B1_PROGRESSION = flatten([
    ["Am", "F", "C", "G"] * 2,
    ["Am", "F", "C", "G"] * 2,
    ["Dm", "Am", "F", "E"] * 2,
    ["Dm", "Am", "F", "E", "Dm", "F", "G", "E"],
])
B1_HOOK = [(0, 3, 3), (3, 4, 1), (4, 5, 4), (8, 4, 2), (10, 3, 2), (12, 5, 4)]
B1_RUN = [(i * 2, d, 2) for i, d in enumerate([3, 4, 5, 6, 5, 4, 5, 4])]
B1_SYNCOPATED = [(0, 3, 2), (2, 2, 2), (4, 3, 2), (6, 4, 2), (8, 3, 4), (12, 2, 2), (14, 1, 2)]
B1_ANSWER = [(0, 5, 3), (3, 4, 1), (4, 3, 4), (8, 4, 2), (10, 5, 2), (12, 6, 4)]


def battle_1():
    song = Song(150, 32, seed=1)
    prog = B1_PROGRESSION
    kit = Kit(7)

    drums = song.stem()
    for bar in range(song.bars):
        fill = bar % 8 == 7
        battle_drums(song, kit, drums, bar, (0, 6, 8, 11) if not fill else (0, 6), (4, 12) if not fill else (4,),
                     hats16=False, fill=fill)
    finish_drums(song, drums)

    bass = song.stem()
    for bar, name in enumerate(prog):
        root = bass_root(name)
        for eighth in range(8):
            battle_bass(song, bass, song.at(bar, eighth * 2), root + (12 if eighth % 4 == 3 else 0), 0.16, 0.8)

    guitar = song.stem()
    for bar, name in enumerate(prog):
        if bar % 8 == 7:
            double_guitar(song, guitar, song.at(bar, 0), name, song.steps(8), muted=False)
            double_guitar(song, guitar, song.at(bar, 8), name, song.steps(8), muted=False)
            continue
        double_guitar(song, guitar, song.at(bar, 0), name, song.steps(4), muted=False)
        for s in range(4, 16, 2):
            double_guitar(song, guitar, song.at(bar, s), name, 0.1, muted=True)

    synth = song.stem()
    pattern = [0, 1, 2, 1]
    for bar, name in enumerate(prog):
        for s in range(16):
            note = chord_tone(name, 3 + pattern[s % 4]) + (12 if s >= 8 and bar % 2 else 0)
            pluck(song, synth, song.at(bar, s), note, 0.42, -0.5 if s % 2 else 0.5)
    song.reverb(synth, 0.4)

    lead = song.stem()
    song.melody(lead, prog, [(B1_HOOK,), (B1_RUN,), (B1_SYNCOPATED,), (B1_ANSWER,)], 0.62, **SUPERSAW_LEAD)
    song.reverb(lead, 0.45)
    return song, {"drums": drums, "bass": bass, "guitar": guitar, "synth": synth, "lead": lead}


# ---- battle 2: 160 BPM, E minor, half-time breakdown in phrase 3 ----

B2_PROGRESSION = flatten([
    ["Em", "C", "D", "B"] * 2,
    ["Em", "C", "D", "B"] * 2,
    ["Am", "Em", "C", "B"] * 2,
    ["Am", "Em", "C", "D", "Am", "C", "D", "B"],
])
B2_HOOK = [(0, 3, 2), (2, 3, 1), (3, 4, 1), (4, 5, 4), (8, 4, 2), (10, 3, 2), (12, 2, 4)]
B2_SHRED = [(i, d, 1) for i, d in enumerate([5, 4, 3, 2, 3, 4, 5, 4, 3, 2, 1, 2, 3, 2, 1, 0])]
B2_BREAK = [(0, 3, 8), (8, 2, 6), (14, 1, 2)]
B2_FINAL = [(0, 2, 2), (2, 3, 2), (4, 4, 2), (6, 5, 2), (8, 4, 4), (12, 3, 2), (14, 2, 2)]


def battle_2():
    song = Song(160, 32, seed=2)
    prog = B2_PROGRESSION
    kit = Kit(11)

    def breakdown(bar):
        return 16 <= bar < 24

    drums = song.stem()
    for bar in range(song.bars):
        fill = bar % 8 == 7
        if breakdown(bar):
            for s in (0, 10):
                song.hit(drums, song.at(bar, s), kit.kick, 0.9)
            song.hit(drums, song.at(bar, 8), kit.snare, 0.8, send=0.7)
            for s in range(0, 16, 4):
                song.hit(drums, song.at(bar, s), kit.open_hat, 0.3, pan=0.3)
            if fill:                                    # build back into the last phrase
                for s in range(12, 16):
                    song.hit(drums, song.at(bar, s), kit.snare, 0.4 + 0.12 * (s - 12), send=0.5)
            if bar == 16:
                song.hit(drums, song.at(bar, 0), kit.crash, 0.55)
            continue
        battle_drums(song, kit, drums, bar, (0, 3, 8, 10) if not fill else (0, 3), (4, 12) if not fill else (4,),
                     hats16=True, fill=fill)
    finish_drums(song, drums)

    bass = song.stem()
    for bar, name in enumerate(prog):
        root = bass_root(name)
        if breakdown(bar):
            for s in (0, 8):
                battle_bass(song, bass, song.at(bar, s), root, song.steps(7), 0.6, decay=0.6)
            continue
        for s in range(16):
            if s % 4 != 1:                              # gallop: x.xx
                battle_bass(song, bass, song.at(bar, s), root + (12 if s % 8 == 4 else 0), 0.07, 0.8,
                            decay=0.08)

    guitar = song.stem()
    for bar, name in enumerate(prog):
        if breakdown(bar):
            double_guitar(song, guitar, song.at(bar, 0), name, song.steps(16), muted=False)
            continue
        double_guitar(song, guitar, song.at(bar, 0), name, song.steps(2), muted=False)
        for s in range(2, 16):
            if s % 4 != 1:
                double_guitar(song, guitar, song.at(bar, s), name, 0.06, muted=True)

    synth = song.stem()
    pattern = [0, 2, 1, 2]
    for bar, name in enumerate(prog):
        for s in range(16):
            note = chord_tone(name, 3 + pattern[s % 4]) + (12 if bar % 4 == 3 and s >= 8 else 0)
            pluck(song, synth, song.at(bar, s), note, 0.5 if breakdown(bar) else 0.36, -0.5 if s % 2 else 0.5)
    song.reverb(synth, 0.45)

    lead = song.stem()
    song.melody(lead, prog, [(B2_HOOK,), (B2_SHRED, B2_HOOK), (B2_BREAK,), (B2_FINAL, B2_HOOK)], 0.58,
                **SUPERSAW_LEAD)
    song.reverb(lead, 0.5)
    return song, {"drums": drums, "bass": bass, "guitar": guitar, "synth": synth, "lead": lead}


# ---- menu: 128 BPM, bright fusion ----

MENU_A = ["Bbmaj7", "Am7", "Gm7", "C7sus", "Bbmaj7", "Am7", "Dm9", "C7sus"]
MENU_B = ["Gm9", "Am7", "Bbmaj7", "C", "Dm9", "Bbmaj7", "Gm7", "C7sus"]
MENU_PROGRESSION = MENU_A + MENU_B + MENU_A + MENU_B
MENU_CALL = [(0, 4, 2), (2, 5, 2), (4, 6, 4), (8, 5, 2), (10, 4, 1), (11, 3, 1), (12, 4, 4)]
MENU_CALL_2 = [(0, 4, 1), (1, 5, 1), (2, 6, 2), (4, 7, 4), (8, 6, 2), (10, 5, 2), (12, 6, 4)]
MENU_ANSWER = [(0, 6, 3), (3, 5, 1), (4, 4, 2), (6, 2, 2), (8, 3, 6), (14, 4, 2)]
MENU_SOAR = [(0, 6, 6), (6, 7, 2), (8, 6, 4), (12, 5, 4)]
MENU_SOAR_REPLY = [(0, 4, 8), (8, 5, 2), (10, 6, 2), (12, 7, 4)]
MENU_FALL = [(0, 7, 4), (4, 6, 2), (6, 5, 2), (8, 4, 2), (10, 5, 2), (12, 3, 4)]
MENU_HOLD = [(0, 4, 12), (12, 5, 2), (14, 6, 2)]
# Slap bass: (sixteenth, semitones above the root, length in sixteenths).
MENU_BASS = [(0, 0, 2), (2, 12, 1), (3, 0, 1), (6, 0, 1), (7, 12, 1), (8, 7, 2), (10, 0, 1), (11, 12, 1),
             (14, 7, 1), (15, 12, 1)]
MENU_COMP = [(0, 3), (6, 2), (10, 1), (11, 3)]     # electric piano rhythm: (sixteenth, length)
BRASS = dict(voices=5, detune=12, width=0.5, cutoff=900, env_cut=3200, cut_decay=0.18, q=0.9, attack=0.015,
             release=0.1, vibrato=0.005, send=0.35)


def menu():
    song = Song(128, 32, seed=3)
    prog = MENU_PROGRESSION
    kit = Kit(3)

    drums = song.stem()
    for bar in range(song.bars):
        fill = bar % 8 == 7
        for s in (0, 6, 10):
            song.hit(drums, song.at(bar, s), kit.kick, 0.8)
        for s in (4, 12):
            song.hit(drums, song.at(bar, s), kit.snare, 0.55, send=0.4)
            song.hit(drums, song.at(bar, s), kit.clap, 0.45, pan=-0.1, send=0.5)
        for s in range(16):
            if fill and s >= 12:
                continue
            song.hit(drums, song.at(bar, s), kit.open_hat if s == 14 else kit.hat,
                     0.4 if s % 4 == 2 else 0.28 if s % 2 == 0 else 0.16, pan=0.3)
            song.hit(drums, song.at(bar, s), kit.shaker, 0.18 if s % 2 else 0.1, pan=-0.35)
        if fill:
            song.hit(drums, song.at(bar, 10), kit.snare, 0.4, send=0.4)
            for s, tom, pan in ((12, 0, 0.4), (13, 1, 0.1), (14, 1, 0.1), (15, 2, -0.4)):
                song.hit(drums, song.at(bar, s), kit.toms[tom], 0.6, pan=pan, send=0.4)
        if bar % 8 == 0:
            song.hit(drums, song.at(bar, 0), kit.crash, 0.35)
    finish_drums(song, drums)

    bass = song.stem()
    for bar, name in enumerate(prog):
        root = bass_root(name)
        for s, offset, length in MENU_BASS:
            pop = offset == 12
            song.note(bass, song.at(bar, s), [root + offset], song.steps(length) * 0.8, 0.55 if pop else 0.6,
                      sub=0.5, cutoff=350, env_cut=4200 if pop else 2400, cut_decay=0.05, q=0.6, drive=1.5,
                      decay=0.25, release=0.03)

    keys = song.stem()
    for bar, name in enumerate(prog):
        notes = chord_notes(name)
        for s, length in MENU_COMP:
            song.epiano(keys, song.at(bar, s), notes, song.steps(length), 0.55, send=0.3)
        song.note(keys, song.at(bar, 0), notes, song.steps(16), 0.12, voices=3, detune=14, width=0.9,
                  cutoff=1100, q=1.0, attack=0.25, release=0.3, send=0.4)
    song.reverb(keys, 0.5, size=1.1)

    lead = song.stem()
    phrases = [(MENU_CALL, MENU_ANSWER), (MENU_SOAR, MENU_SOAR_REPLY), (MENU_CALL_2, MENU_ANSWER),
               (MENU_FALL, MENU_HOLD)]
    song.melody(lead, prog, phrases, 0.6, **BRASS)
    for bar, name in enumerate(prog[16:], start=16):            # a bell doubles the melody, higher, at the end
        templates = phrases[bar // 8]
        for s, degree, length in templates[bar % 2]:
            song.epiano(lead, song.at(bar, s), [chord_tone(name, degree) + 12], song.steps(length), 0.2,
                        decay=0.5, send=0.4)
    song.reverb(lead, 0.5, size=1.1)
    return song, {"drums": drums, "bass": bass, "keys": keys, "lead": lead}


TRACKS = {"menu": menu, "battle_1": battle_1, "battle_2": battle_2}


def write_wav(path, left, right, gain):
    data = array.array("h", [0]) * (2 * len(left))
    for i in range(len(left)):
        data[2 * i] = max(-32767, min(32767, int(left[i] * gain * 32767)))
        data[2 * i + 1] = max(-32767, min(32767, int(right[i] * gain * 32767)))
    with wave.open(str(path), "wb") as f:
        f.setnchannels(2)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes(data.tobytes())


def render(name):
    song, stems = TRACKS[name]()
    left = [sum(ch) for ch in zip(*(s.l for s in stems.values()))]
    right = [sum(ch) for ch in zip(*(s.r for s in stems.values()))]
    gain = 0.9 / max(max(map(abs, left)), max(map(abs, right)))   # one gain, so the stems still add up to the mix
    write_wav(PREVIEW / f"{name}_full.wav", left, right, gain)
    for stem, s in stems.items():
        write_wav(OUT / f"{name}_{stem}.wav", s.l, s.r, gain)
    print(f"{name}: {song.n / RATE:.1f}s loop, {song.bpm} BPM, {song.bars} bars, gain {gain:.2f}")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    PREVIEW.mkdir(parents=True, exist_ok=True)
    names = sys.argv[1:] or list(TRACKS)
    for name in names:
        if name not in TRACKS:
            sys.exit(f"unknown track {name!r}; tracks are {', '.join(TRACKS)}")
        render(name)


if __name__ == "__main__":
    main()

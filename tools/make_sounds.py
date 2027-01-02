"""Makes the sounds in game/sounds. Needs only Python: python tools/make_sounds.py

Each sound is layered from sweeps and noise. To replace one with a recording, put a WAV of the same name in
game/sounds and take its line out of SOUNDS below, or the next run overwrites it.
"""
import array
import math
import pathlib
import random
import wave

RATE = 44100
OUT = pathlib.Path(__file__).resolve().parent.parent / "game" / "sounds"


def silence(seconds):
    return [0.0] * int(seconds * RATE)


def add_sweep(out, start_hz, end_hz, decay, level, glide=0.05, at=0.0, attack=0.001):
    """A tone that glides between two pitches while it fades. Times are in seconds."""
    phase = 0.0
    first = int(at * RATE)
    for i in range(len(out) - first):
        t = i / RATE
        phase += 2 * math.pi * (end_hz + (start_hz - end_hz) * math.exp(-t / glide)) / RATE
        out[first + i] += level * min(1, t / attack) * math.exp(-t / decay) * math.sin(phase)


def add_noise(out, rng, low_hz, high_hz, level, envelope, end_low_hz=None, end_high_hz=None, at=0.0):
    """Noise between two pitches, which may glide to others over the length of the sound."""
    low = high = 0.0
    first = int(at * RATE)
    count = len(out) - first
    for i in range(count):
        x = i / count
        high_now = high_hz * ((end_high_hz or high_hz) / high_hz) ** x
        low_now = low_hz * ((end_low_hz or low_hz) / low_hz) ** x
        high += (1 - math.exp(-2 * math.pi * high_now / RATE)) * (rng.uniform(-1, 1) - high)
        low += (1 - math.exp(-2 * math.pi * low_now / RATE)) * (high - low)
        out[first + i] += level * envelope(i / RATE) * (high - low)


def fade(decay):
    return lambda t: math.exp(-t / decay)


def swell(seconds):
    return lambda t: math.sin(math.pi * min(1, t / seconds)) ** 2


def finish(out, drive, peak):
    """Squashes the loudest parts, which is what makes a hit sound solid, and fades out the very end."""
    top = max(abs(v) for v in out)
    out = [math.tanh(drive * v / top) for v in out]
    top = max(abs(v) for v in out)
    tail = int(0.01 * RATE)
    return [v / top * peak * min(1, (len(out) - 1 - i) / tail) for i, v in enumerate(out)]


def add_note(out, hz, at, decay, level):
    """A bright, plucked note: a few overtones, of which the high ones fade first."""
    for overtone in range(1, 6):
        add_sweep(out, hz * overtone, hz * overtone, decay / overtone ** 0.7, level / overtone ** 1.3, at=at, attack=0.004)


def hit(rng, v):
    """A punch: a crack at once, and a short thump under it."""
    out = silence(0.28)
    add_noise(out, rng, 900, 7500, 2.6, fade(0.012))
    add_noise(out, rng, 250, 1800, 1.8, fade(0.035))
    add_sweep(out, 330 + 40 * v, 75, 0.07, 1.3, 0.022)
    return finish(out, 2.6, 0.75)


def heavy_hit(rng, v):
    """The same, but deeper and longer, with some of it still rumbling after."""
    out = silence(0.6)
    add_noise(out, rng, 700, 9000, 3.0, fade(0.016))
    add_noise(out, rng, 120, 1300, 2.4, fade(0.09), 70, 400)
    add_sweep(out, 420, 42, 0.17, 1.8, 0.03)
    add_sweep(out, 150, 55, 0.1, 0.8, 0.02, at=0.018)
    return finish(out, 3.4, 0.9)


def menu_move(rng, v):
    """A soft tick, because it is heard a lot."""
    out = silence(0.07)
    add_sweep(out, 1150, 780, 0.014, 1.0, 0.01)
    add_noise(out, rng, 2500, 8000, 0.25, fade(0.004))
    return finish(out, 1.1, 0.3)


def menu_choose(rng, v):
    """Two quick notes upwards."""
    out = silence(0.34)
    add_note(out, 659.3, 0, 0.06, 0.8)
    add_note(out, 987.8, 0.06, 0.1, 1.0)
    add_noise(out, rng, 2500, 8000, 0.3, fade(0.005))
    return finish(out, 1.3, 0.45)


def match_won(rng, v):
    """A fanfare: up the chord of C, and then all of it."""
    out = silence(2.6)
    for at, hz in ((0, 392.0), (0.13, 523.3), (0.26, 659.3), (0.39, 784.0), (0.65, 659.3)):
        add_note(out, hz, at, 0.16, 0.8)
        add_note(out, hz / 2, at, 0.16, 0.4)
    for hz in (130.8, 261.6, 523.3, 659.3, 784.0, 1046.5):
        add_note(out, hz, 0.8, 0.75, 0.6)
    for i in range(6):
        add_note(out, (1046.5, 1318.5, 1568.0)[i % 3] * (1 + i // 3), 0.95 + 0.07 * i, 0.2, 0.15)
    return finish(out, 1.5, 0.6)


def match_lost(rng, v):
    """Down step by step, slower each time, to a low chord in minor."""
    out = silence(2.9)
    for at, hz in ((0, 392.0), (0.25, 349.2), (0.52, 311.1), (0.83, 293.7)):
        add_note(out, hz, at, 0.22, 0.8)
        add_note(out, hz / 2, at, 0.25, 0.5)
    for hz in (65.4, 130.8, 196.0, 261.6, 311.1):
        add_note(out, hz, 1.22, 0.8, 0.6)
    add_noise(out, rng, 50, 160, 1.2, lambda t: math.exp(-max(0, t - 1.22) / 0.4) if t > 1.22 else 0)
    return finish(out, 1.5, 0.6)


def swing(rng, v):
    out = silence(0.17)
    add_noise(out, rng, 500 + 80 * v, 2200 + 300 * v, 1, swell(0.16), 250, 900)
    return finish(out, 1.2, 0.45)


def launch(rng, v):
    out = silence(0.55)
    add_noise(out, rng, 400, 1200, 1, swell(0.55), 1400, 4200)
    add_sweep(out, 380, 1150 + 90 * v, 0.3, 0.22, 0.3, attack=0.06)
    return finish(out, 1.3, 0.45)


def knockout(rng, v):
    out = silence(1.3)
    add_noise(out, rng, 900, 9000, 2.2, fade(0.03))
    add_noise(out, rng, 60, 1500, 2.6, fade(0.32), 40, 300)
    add_sweep(out, 150, 32, 0.45, 2.0, 0.08)
    add_sweep(out, 900, 180, 0.25, 0.4, 0.2, at=0.03)
    return finish(out, 3.5, 0.95)


def jump(rng, v):
    out = silence(0.14)
    add_sweep(out, 230 + 20 * v, 520 + 30 * v, 0.05, 1, 0.05, attack=0.006)
    add_noise(out, rng, 600, 2500, 0.5, fade(0.03))
    return finish(out, 1.2, 0.35)


def air_jump(rng, v):
    out = silence(0.2)
    add_sweep(out, 320 + 20 * v, 760 + 40 * v, 0.07, 0.8, 0.06, attack=0.008)
    add_noise(out, rng, 900, 4000, 1, swell(0.15))
    return finish(out, 1.2, 0.35)


def dash(rng, v):
    out = silence(0.13)
    add_noise(out, rng, 300 + 60 * v, 1700 + 200 * v, 1, swell(0.12), 200, 800)
    return finish(out, 1.3, 0.3)


def dodge(rng, v):
    out = silence(0.24)
    add_noise(out, rng, 1200, 3500 + 300 * v, 1, swell(0.22), 500, 1400)
    return finish(out, 1.2, 0.35)


def ledge(rng, v):
    out = silence(0.16)
    add_noise(out, rng, 600, 3000, 1.6, fade(0.018))
    add_sweep(out, 300 + 20 * v, 170, 0.04, 1, 0.02)
    return finish(out, 1.8, 0.5)


def land(rng, v):
    out = silence(0.13)
    add_sweep(out, 130 + 10 * v, 60, 0.035, 1, 0.02)
    add_noise(out, rng, 200, 1200, 1.2, fade(0.02))
    return finish(out, 1.5, 0.4)


def thud(rng, v):
    out = silence(0.3)
    add_sweep(out, 105 + 8 * v, 38, 0.09, 1.6, 0.03)
    add_noise(out, rng, 90, 900, 1.3, fade(0.05), 60, 300)
    add_noise(out, rng, 300, 1400, 0.5, fade(0.03), at=0.09)
    return finish(out, 2.4, 0.65)


def tech(rng, v):
    out = silence(0.16)
    add_noise(out, rng, 2500, 8000, 0.8, fade(0.008))
    add_sweep(out, 1250, 1500, 0.045, 1, 0.02)
    add_sweep(out, 1900, 2250, 0.035, 0.5, 0.02, at=0.025)
    return finish(out, 1.4, 0.45)


def block(rng, v):
    out = silence(0.2)
    add_noise(out, rng, 900, 5000, 1.6, fade(0.014))
    add_sweep(out, 620 + 40 * v, 430 + 30 * v, 0.06, 0.8, 0.02)
    add_sweep(out, 170, 90, 0.05, 1, 0.02)
    return finish(out, 1.8, 0.6)


def grab(rng, v):
    out = silence(0.18)
    add_noise(out, rng, 500, 3200, 1.4, swell(0.05), 200, 1200)
    add_noise(out, rng, 900, 5000, 1.5, fade(0.02))
    add_sweep(out, 210 + 20 * v, 95, 0.06, 1.1, 0.03, at=0.03)
    return finish(out, 1.8, 0.55)


def rush(rng, v):
    out = silence(0.42)
    add_noise(out, rng, 500, 2600 + 300 * v, 1.4, swell(0.4), 250, 900)
    add_sweep(out, 170, 480 + 50 * v, 0.14, 0.5, 0.16, attack=0.03)
    return finish(out, 1.5, 0.55)


def toss(rng, v):
    out = silence(0.24)
    add_noise(out, rng, 350, 1500 + 200 * v, 1.2, swell(0.2), 200, 600)
    add_sweep(out, 260, 150, 0.06, 0.6, 0.05, at=0.02)
    return finish(out, 1.3, 0.45)


def alarm(rng, v):
    out = silence(0.95)
    for i in range(9):
        pitch = 1900 if i % 2 else 1620
        add_sweep(out, pitch, pitch, 0.045, 0.7, at=i * 0.05)
        add_sweep(out, pitch * 2.02, pitch * 2.02, 0.03, 0.3, at=i * 0.05)
    add_noise(out, rng, 250, 5000, 2.4, fade(0.1))
    add_sweep(out, 200, 45, 0.16, 1.6, 0.04)
    return finish(out, 2.6, 0.85)


def splash(rng, v):
    out = silence(0.6)
    add_noise(out, rng, 500, 4500, 2.0, fade(0.05), 250, 1500)
    for i in range(6):
        pitch = rng.uniform(350, 900)
        add_sweep(out, pitch, pitch * 1.7, 0.03, 0.45, 0.03, at=rng.uniform(0.01, 0.2))
    add_noise(out, rng, 3500, 11000, 0.8, fade(0.22), at=0.05)
    return finish(out, 1.6, 0.6)


def bong(rng, v):
    """Bubbles, and then a cough at the tick at which the move pushes people away."""
    out = silence(1.35)
    at = 0.2
    while at < 0.58:
        pitch = rng.uniform(130, 260)
        add_sweep(out, pitch, pitch * 2.1, 0.022, 0.9, 0.03, at=at, attack=0.004)
        at += rng.uniform(0.022, 0.045)
    for at, strength in ((0.76, 1), (0.97, 0.7), (1.13, 0.45)):
        add_noise(out, rng, 350, 2200, 3.2 * strength, lambda t: min(1, t / 0.01) * math.exp(-t / 0.05), at=at)
        add_sweep(out, 210, 110, 0.05, 1.1 * strength, 0.05, at=at, attack=0.008)
    return finish(out, 1.8, 0.6)


def add_motor(out, hz, level, seconds, at, wobble=0.02):
    """A buzzing motor that runs up, stays there and runs down again."""
    first, count = int(at * RATE), int(seconds * RATE)
    phase = 0.0
    for i in range(min(count, len(out) - first)):
        x = i / count
        speed = min(1, x / 0.15, (1 - x) / 0.2)
        phase += hz * (0.35 + 0.65 * speed) * (1 + wobble * math.sin(i * 0.011)) / RATE
        buzz = sum(math.sin(2 * math.pi * phase * n) / n for n in range(1, 9))
        out[first + i] += level * min(1, speed * 1.5) * buzz


def nail(rng, v):
    """The bang comes at the tick at which the nail leaves."""
    out = silence(0.42)
    add_noise(out, rng, 1500, 5000, 0.35, fade(0.03))
    add_noise(out, rng, 700, 9000, 3.2, fade(0.018), at=0.17)
    add_sweep(out, 320 + 30 * v, 80, 0.05, 1.6, 0.02, at=0.17)
    add_noise(out, rng, 3000, 11000, 0.7, fade(0.07), at=0.19)
    return finish(out, 2.2, 0.55)


def drill(rng, v):
    out = silence(0.8)
    add_motor(out, 172, 0.7, 0.78, 0.02)
    add_motor(out, 517, 0.25, 0.78, 0.02)
    add_noise(out, rng, 1200, 6000, 1.0, swell(0.75))
    return finish(out, 1.6, 0.5)


def saw(rng, v):
    out = silence(0.75)
    add_motor(out, 305, 0.5, 0.72, 0.03, 0.01)
    add_noise(out, rng, 2500, 10000, 1.3, swell(0.7))
    return finish(out, 1.5, 0.45)


def tape(rng, v):
    """A metal tape that runs out over its clicks."""
    out = silence(0.36)
    add_noise(out, rng, 2200, 8000, 0.8, swell(0.28))
    for i in range(13):
        add_sweep(out, 1900 + 70 * i + 120 * v, 1500, 0.006, 0.7, at=0.02 + i * 0.019)
    add_noise(out, rng, 900, 7000, 2.0, fade(0.012), at=0.29)
    return finish(out, 1.6, 0.42)


def ladder(rng, v):
    """Its parts slide out and lock one after another."""
    out = silence(0.45)
    add_noise(out, rng, 700, 3500, 0.7, swell(0.4))
    for i in range(5):
        pitch = 520 + 95 * i
        add_sweep(out, pitch, pitch * 0.97, 0.035, 0.9, at=0.1 + i * 0.055)
        add_noise(out, rng, 1500, 7000, 1.5, fade(0.008), at=0.1 + i * 0.055)
    return finish(out, 1.8, 0.5)


def whip(rng, v):
    """It cracks at the tick at which the whip hits."""
    out = silence(0.4)
    add_noise(out, rng, 400, 1500, 0.7, swell(0.19), 1500, 6000)
    add_noise(out, rng, 1800, 12000, 3.4, fade(0.012), at=0.18)
    add_sweep(out, 2400 + 200 * v, 500, 0.02, 1.1, 0.01, at=0.18)
    return finish(out, 2.2, 0.5)


def stab(rng, v):
    """Two thin blades of sound, one for each stab."""
    out = silence(0.5)
    for at, pitch in ((0.12, 1500), (0.22, 1900)):
        add_noise(out, rng, 2000, 9000, 1.8, fade(0.03), at=at)
        add_sweep(out, pitch * 1.5, pitch, 0.09, 0.6, 0.02, at=at)
        add_sweep(out, pitch * 2.76, pitch * 2.7, 0.06, 0.3, 0.02, at=at)
    return finish(out, 1.6, 0.45)


def ice(rng, v):
    """A cold wind, and then ice that bursts out of the ground."""
    out = silence(0.95)
    add_noise(out, rng, 1500, 5000, 0.5, swell(0.3))
    add_noise(out, rng, 400, 8000, 2.6, fade(0.06), at=0.23)
    add_sweep(out, 220, 60, 0.1, 1.2, 0.04, at=0.23)
    for _ in range(14):
        pitch = rng.uniform(2200, 5200)
        add_sweep(out, pitch, pitch * 0.98, 0.07, 0.28, at=rng.uniform(0.23, 0.6))
    return finish(out, 1.7, 0.5)


def cast(rng, v):
    """A dark wind that swells, and a low chord at the tick at which the spell works."""
    out = silence(1.0)
    add_noise(out, rng, 200, 1400, 1.1, swell(0.55), 500, 3500)
    add_sweep(out, 70, 190, 0.5, 0.7, 0.3, attack=0.25)
    for pitch in (147, 175, 220):
        add_sweep(out, pitch * 1.04, pitch, 0.22, 0.6, 0.05, at=0.45, attack=0.01)
    add_noise(out, rng, 900, 6000, 1.0, fade(0.03), at=0.45)
    return finish(out, 1.8, 0.5)


def vengeance(rng, v):
    """Something heavy comes back."""
    out = silence(0.9)
    add_sweep(out, 90, 320, 0.3, 1.2, 0.12, attack=0.02)
    add_sweep(out, 135, 480, 0.3, 0.8, 0.12, attack=0.02)
    add_noise(out, rng, 300, 5000, 2.4, fade(0.09), at=0.02)
    for pitch in (392, 466, 587):
        add_sweep(out, pitch, pitch, 0.35, 0.35, at=0.1, attack=0.02)
    return finish(out, 1.9, 0.6)


def thunder(rng, v):
    """A stomp at the tick at which Thunder Clap hits, with lightning on top and a long rumble."""
    out = silence(1.1)
    add_noise(out, rng, 300, 2000, 0.4, swell(0.25))
    add_sweep(out, 170, 38, 0.2, 1.8, 0.05, at=0.25)
    add_noise(out, rng, 1200, 11000, 3.0, fade(0.03), at=0.25)
    for at in (0.29, 0.34, 0.37, 0.45):
        add_noise(out, rng, 1800, 9000, 1.5, fade(0.014), at=at)
    add_noise(out, rng, 50, 420, 2.4, fade(0.28), at=0.26)
    return finish(out, 2.2, 0.6)


def leap_slam(rng, v):
    """A heavy landing at once, and then broken ground that falls back down."""
    out = silence(0.9)
    add_sweep(out, 150, 34, 0.18, 2.0, 0.05)
    add_noise(out, rng, 200, 3000, 2.2, fade(0.05))
    add_noise(out, rng, 50, 380, 2.0, fade(0.2))
    for at in (0.09, 0.16, 0.2, 0.28, 0.37):
        add_noise(out, rng, 500, 3500, 0.8, fade(0.018), at=at)
    return finish(out, 2.2, 0.6)


def shield_slam(rng, v):
    """A swing, and then the ring of a heavy metal plate."""
    out = silence(0.8)
    add_noise(out, rng, 400, 2000, 0.6, swell(0.18), 900, 4000)
    add_sweep(out, 260, 80, 0.07, 1.5, 0.03, at=0.18)
    add_noise(out, rng, 1000, 7000, 1.6, fade(0.02), at=0.18)
    for pitch, decay, level in ((410, 0.2, 0.7), (673, 0.16, 0.5), (1130, 0.11, 0.35), (1790, 0.07, 0.25)):
        add_sweep(out, pitch * 1.02, pitch, decay, level, 0.02, at=0.18)
    return finish(out, 1.9, 0.5)


def rage(rng, v):
    """A low growl that rises."""
    out = silence(0.6)
    for pitch in (82, 110, 123):
        add_sweep(out, pitch * 0.7, pitch * 1.5, 0.22, 0.8, 0.2, attack=0.05)
    add_noise(out, rng, 200, 1100, 1.1, swell(0.5), 400, 2600)
    return finish(out, 2.6, 0.42)


def add_arcing(out, rng, at, seconds, level):
    """Electricity: a harsh buzz at the pitch of the mains, broken up by crackles."""
    first = int(at * RATE)
    for i in range(min(int(seconds * RATE), len(out) - first)):
        t = i / RATE
        buzz = 1 if math.sin(2 * math.pi * 120 * t) > 0.55 else 0
        out[first + i] += level * buzz * rng.uniform(-1, 1) * math.exp(-t / seconds * 2.5)
    for _ in range(int(seconds * 40)):
        add_noise(out, rng, 2200, 11000, level * 1.4, fade(0.006), at=at + rng.uniform(0, seconds * 0.8))


def zap(rng, v):
    """A live cable hits the ground."""
    out = silence(0.45)
    add_sweep(out, 1900 + 200 * v, 180, 0.05, 0.9, 0.02)
    add_arcing(out, rng, 0, 0.38, 1.3)
    return finish(out, 2.0, 0.45)


def short(rng, v):
    """Two wires touch at the tick at which the move hits."""
    out = silence(0.75)
    add_noise(out, rng, 400, 2000, 0.4, swell(0.22))
    add_sweep(out, 300, 60, 0.1, 1.4, 0.04, at=0.22)
    add_arcing(out, rng, 0.22, 0.45, 1.6)
    return finish(out, 2.2, 0.55)


def crack(rng, v):
    """A heavy cable swings round, and cracks at the tick at which it hits."""
    out = silence(0.75)
    add_noise(out, rng, 250, 1200, 0.8, swell(0.3), 900, 5000)
    add_noise(out, rng, 1500, 12000, 3.4, fade(0.014), at=0.3)
    add_sweep(out, 1900 + 200 * v, 260, 0.03, 1.2, 0.012, at=0.3)
    add_arcing(out, rng, 0.31, 0.25, 0.8)
    return finish(out, 2.2, 0.55)


def flick(rng, v):
    """Something small and light leaves a thumb."""
    out = silence(0.3)
    add_noise(out, rng, 1500, 6000, 1.2, fade(0.01), at=0.14)
    add_sweep(out, 700 + 90 * v, 1500, 0.03, 0.8, 0.02, at=0.15)
    return finish(out, 1.4, 0.35)


def sniff(rng, v):
    """A bag rustles, and then one long sniff that ends at the tick at which the bump works, and a happy breath out."""
    out = silence(1.05)
    for _ in range(7):
        add_noise(out, rng, 2500, 9000, 0.35, fade(0.012), at=rng.uniform(0.02, 0.2))
    add_noise(out, rng, 1100, 3200, 2.6, lambda t: min(1, t / 0.14) ** 2 if t < 0.16 else 0, 1900, 6500, at=0.29)
    add_noise(out, rng, 350, 1500, 0.9, swell(0.34), 300, 1000, at=0.62)
    return finish(out, 1.6, 0.5)


def shield_break(rng, v):
    out = silence(0.9)
    add_noise(out, rng, 1500, 11000, 2.4, fade(0.05))
    for i in range(14):
        pitch = rng.uniform(1600, 4800)
        add_sweep(out, pitch, pitch * 0.96, rng.uniform(0.04, 0.14), 0.35, at=rng.uniform(0, 0.3))
    add_sweep(out, 700, 90, 0.3, 1.1, 0.2)
    return finish(out, 2.2, 0.85)


def count(rng, v):
    """The beep of each number of the countdown."""
    out = silence(0.4)
    add_sweep(out, 880, 880, 0.09, 1.0, glide=0.01)
    add_sweep(out, 1760, 1760, 0.05, 0.3, glide=0.01)
    add_noise(out, rng, 2000, 6000, 0.4, fade(0.01))
    return finish(out, 1.4, 0.6)


def go(rng, v):
    """The start of the fight: higher than the beeps, with a blast under it."""
    out = silence(0.9)
    add_sweep(out, 1320, 1320, 0.3, 0.9, glide=0.01)
    add_sweep(out, 1980, 1980, 0.2, 0.4, glide=0.01)
    add_sweep(out, 2640, 2640, 0.1, 0.25, glide=0.01)
    add_sweep(out, 400, 70, 0.22, 1.4, 0.06)
    add_noise(out, rng, 300, 7000, 1.6, fade(0.08), 200, 1500)
    return finish(out, 2.0, 0.9)


SOUNDS = {
    hit: 1, heavy_hit: 1, menu_move: 1, menu_choose: 1, match_won: 1, match_lost: 1,
    swing: 3, launch: 2, knockout: 2, jump: 2, air_jump: 2, dash: 2, dodge: 2, ledge: 1,
    land: 2, thud: 2, tech: 1, block: 3, grab: 2, shield_break: 1, rush: 2, toss: 2, splash: 2, bong: 1, alarm: 1,
    nail: 2, drill: 1, saw: 1, tape: 2, ladder: 1, count: 1, go: 1,
    whip: 2, stab: 1, ice: 1, cast: 1, vengeance: 1, thunder: 1, leap_slam: 1, shield_slam: 1, rage: 1,
    zap: 2, short: 1, crack: 2, flick: 2, sniff: 1,
}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for make, versions in SOUNDS.items():
        for version in range(versions):
            name = f"{make.__name__}_{version + 1}.wav"
            samples = array.array("h", (round(32767 * v) for v in make(random.Random(name), version)))
            with wave.open(str(OUT / name), "wb") as file:
                file.setnchannels(1)
                file.setsampwidth(2)
                file.setframerate(RATE)
                file.writeframes(samples.tobytes())
            loudness = math.sqrt(sum(s * s for s in samples) / len(samples)) / 32767
            print(f"{name:20} {len(samples) / RATE:5.2f} s  peak {max(map(abs, samples)) / 32767:.2f}  rms {loudness:.2f}")


if __name__ == "__main__":
    main()

"""Makes the placeholder sounds in game/sounds. Needs only Python: python tools/make_sounds.py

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


def swing(rng, v):
    out = silence(0.17)
    add_noise(out, rng, 500 + 80 * v, 2200 + 300 * v, 1, swell(0.16), 250, 900)
    return finish(out, 1.2, 0.45)


def hit(rng, v):
    out = silence(0.22)
    add_noise(out, rng, 1800, 9000, 2.2, fade(0.012))
    add_noise(out, rng, 500, 2600 + 300 * v, 2.0, fade(0.035))
    add_sweep(out, 210 + 15 * v, 75, 0.07, 1.1, 0.02)
    return finish(out, 2.5, 0.8)


def heavy_hit(rng, v):
    out = silence(0.5)
    add_noise(out, rng, 1500, 10000, 2.6, fade(0.018))
    add_noise(out, rng, 250, 1800 + 200 * v, 2.4, fade(0.09))
    add_sweep(out, 190 + 12 * v, 44, 0.17, 1.6, 0.035)
    add_sweep(out, 520 + 40 * v, 130, 0.05, 0.6, 0.02)
    return finish(out, 3.5, 0.95)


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


def finish_bell(rng, v):
    out = silence(1.6)
    for at, strength in ((0, 1), (0.16, 0.8), (0.32, 1)):
        for pitch, part, length in ((880, 1, 0.5), (1760 * 1.01, 0.5, 0.3), (2640 * 1.02, 0.35, 0.2), (440, 0.6, 0.6)):
            add_sweep(out, pitch, pitch, length, strength * part, at=at)
        add_sweep(out, 160, 60, 0.12, strength, 0.05, at=at)
    return finish(out, 2.0, 0.8)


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


def shield_break(rng, v):
    out = silence(0.9)
    add_noise(out, rng, 1500, 11000, 2.4, fade(0.05))
    for i in range(14):
        pitch = rng.uniform(1600, 4800)
        add_sweep(out, pitch, pitch * 0.96, rng.uniform(0.04, 0.14), 0.35, at=rng.uniform(0, 0.3))
    add_sweep(out, 700, 90, 0.3, 1.1, 0.2)
    return finish(out, 2.2, 0.85)


def menu_move(rng, v):
    out = silence(0.07)
    add_noise(out, rng, 700, 3500, 1, fade(0.012))
    add_sweep(out, 340, 250, 0.02, 0.5)
    return finish(out, 1.3, 0.35)


def menu_choose(rng, v):
    out = silence(0.3)
    add_noise(out, rng, 400, 4000, 1.6, fade(0.05))
    add_sweep(out, 240, 90, 0.08, 1.2, 0.03)
    return finish(out, 2.5, 0.65)


SOUNDS = {
    swing: 3, hit: 4, heavy_hit: 3, launch: 2, knockout: 2, jump: 2, air_jump: 2, dash: 2, dodge: 2, ledge: 1,
    land: 2, block: 3, grab: 2, shield_break: 1, rush: 2, toss: 2, splash: 2, bong: 1, alarm: 1, finish_bell: 1, menu_move: 1, menu_choose: 1,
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

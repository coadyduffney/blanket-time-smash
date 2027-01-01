"""Copies the sounds the game uses from downloaded packs into game/sounds. Run: python tools/import_pack_sounds.py

The packs live in assets/sfx-packs, outside git (see docs/music-and-sound.md). Each sound is trimmed: silence before the sound
starts is cut, so a hit is heard on the frame it lands, and the tail is cut once it has faded away, with a short fade
so it ends without a click. To stop using one, take its line out of SOUNDS and run tools/make_sounds.py for the
placeholder, after putting its line back there.
"""
import array
import pathlib
import sys
import wave

ROOT = pathlib.Path(__file__).resolve().parent.parent
PACKS = ROOT / "assets" / "sfx-packs"
OUT = ROOT / "game" / "sounds"

# Game sound -> file in a pack.
SOUNDS = {
    "hit_1": "ovani-starter-1/Hollywood/Karate Punch.wav",
    "heavy_hit_1": "ovani-starter-1/Hollywood/Deathpunch.wav",
    "menu_move_1": "ovani-starter-1/UI & Menus/Click Bounce.wav",
    "menu_choose_1": "ovani-starter-1/UI & Menus/Select.wav",
    "match_won_1": "ovani-starter-1/Jingles & Stingers/Success.wav",
    "match_lost_1": "ovani-starter-1/Jingles & Stingers/Game Over.wav",
}

START_LEVEL = 0.05   # of the peak: where the sound starts
END_LEVEL = 0.01     # of the peak: after the last sample this loud, the sound is over
LEAD_IN = 0.002      # seconds kept before the start
FADE_OUT = 0.03      # seconds


def trim(path, out):
    with wave.open(str(path)) as source:
        params = source.getparams()
        if params.sampwidth != 2:
            sys.exit(f"{path} is not 16-bit; convert it first")
        samples = array.array("h")
        samples.frombytes(source.readframes(params.nframes))
    channels, rate = params.nchannels, params.framerate
    peak = max(map(abs, samples))
    frames = len(samples) // channels
    loud = [max(abs(samples[f * channels + c]) for c in range(channels)) for f in range(frames)]
    first = next(f for f, level in enumerate(loud) if level > peak * START_LEVEL)
    last = max(f for f, level in enumerate(loud) if level > peak * END_LEVEL)
    start = max(0, first - int(LEAD_IN * rate))
    end = min(frames, last + int(FADE_OUT * rate))
    kept = samples[start * channels:end * channels]
    fade = int(FADE_OUT * rate)
    for f in range(max(0, end - start - fade), end - start):
        gain = (end - start - f) / fade
        for c in range(channels):
            kept[f * channels + c] = int(kept[f * channels + c] * gain)
    with wave.open(str(out), "wb") as target:
        target.setnchannels(channels)
        target.setsampwidth(2)
        target.setframerate(rate)
        target.writeframes(kept.tobytes())
    return frames / rate, (end - start) / rate, start / rate


def main():
    for name, source in SOUNDS.items():
        path = PACKS / source
        if not path.exists():
            sys.exit(f"Missing {path}. docs/music-and-sound.md says how to get the pack.")
        before, after, cut = trim(path, OUT / f"{name}.wav")
        print(f"{name:15} {source:45} {before:.2f}s -> {after:.2f}s (cut {cut * 1000:.0f} ms from the start)")


if __name__ == "__main__":
    main()

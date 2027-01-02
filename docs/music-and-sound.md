# Music and sound

All music is written as notes in a Python script and rendered to WAV files. Most sounds are made by a script as well, and six come from a downloaded pack.

| | Made by | In git | After a fresh clone |
|---|---|---|---|
| Music, `game/music` | `tools/make_music.py` | No, about 90 MB | **Run the script once** |
| Most sounds, `game/sounds` | `tools/make_sounds.py` | Yes | Nothing to do |
| Hits, menus, match won and lost | `tools/import_pack_sounds.py`, from a pack | No, the licence forbids it | Get the pack, see below |

## Generate the music

```powershell
python tools/make_music.py
Godot_v4.7.2-stable_mono_win64_console.exe --headless --path game --import
```

This takes about 5 minutes and needs nothing but Python. Do it once after cloning, and again when `tools/make_music.py` has changed. `dotnet build` does not do it for you. Without the files the game runs without music, and its log says which one is missing. Packaging stops if there is no music at all.

To render only some tracks, name them:

```powershell
python tools/make_music.py battle_1
```

The result is the same every time, so everyone has the same music.

## The tracks

| Track | Plays | Tempo | Stems |
|---|---|---|---|
| `menu` | In the menus, the lobby and the results | 128 BPM | drums, bass, keys, lead |
| `battle_1` | In matches | 150 BPM | drums, bass, guitar, synth, lead |
| `battle_2` | In matches | 160 BPM | drums, bass, guitar, synth, lead |

Each is a loop of 32 bars. A match picks one of the battle tracks at random, separately on every PC.

A track is split into **stems**, one file per group of instruments, called `<track>_<stem>.wav`. The game plays them together. That lets it hold back the `synth` stem of the battle tracks until the match gets tense: someone is on their last life, or 30 seconds are left.

`game/Music.cs` plays the music: which tracks exist, their stems, fading, loudness, and when a match counts as tense. Players can turn the music off in Settings, which mutes its bus while the tracks play on.

## Change a track

1. Edit the track in `tools/make_music.py`. Each has its own function, such as `battle_1()`, with its chords and melodies above it. A melody note is `(start, chord tone, length)`: start and length in sixteenths of a bar, and chord tone 0 is the root of the current chord.
2. Render it and listen to `build/music-preview/<track>_full.wav`, which has all stems mixed.
3. Run `--import` and listen to it in the game.
4. Commit the script. The WAV files stay out of git, so tell the others to render the track again.

## Add a track

1. Write a function in `tools/make_music.py` that returns the song and its stems, and add it to `TRACKS`.
2. Add its name and stems to `Stems` in `game/Music.cs`. For a battle track, add it to `Battles` too. Call one stem `synth` if it should join in late.
3. Render, import and listen as above.

To use a real recording instead, take the track out of `TRACKS`, so that the script does not overwrite it, and save the recording as `<track>_<stem>.wav` in `game/music`. It can be a single stem; list what there is in `Stems`. All stems must be equally long and loop cleanly. Recordings cannot be generated again, so take them out of `.gitignore`, but only if their licence allows sharing them in a public repository.

## Sounds

`make_sounds.py` writes the sounds it knows again, so only run it after changing it. Files are called `<name>_1.wav`, `<name>_2.wav` and so on; the game alternates between the versions and varies the pitch a little. `game/MatchSounds.cs` decides what plays when, and `game/Sounds.cs` plays it.

To replace a generated sound with a recording, put it in `game/sounds` under the same name and take its line out of `SOUNDS` in `make_sounds.py`.

### The sounds that are not in git

Without these six, the game is silent for hits, menus and match results, and logs "There is no sound called ...". Everything else works.

1. Download [Sound FX Starter Pack Vol. 1](https://store.godotengine.org/asset/ovani-sound/sound-fx-starter-pack-vol/) by Ovani Sound.
2. Unzip its contents into `assets/sfx-packs/ovani-starter-1/`.
3. Run `python tools/import_pack_sounds.py`, which trims and copies them, and then `--import`.

The licence allows them in the game, also commercially and without credit, but not apart from it, and not for training AI. **Never commit them.** `.gitignore` leaves them out. If you use another sound from the pack, add it there too.

# Music and sound

All music is written as notes in a Python script and rendered to WAV files. The sounds are made by a script as well. The results are in git, so a fresh clone or worktree has all of them.

| | Made by |
|---|---|
| Music, `game/music` | `tools/make_music.py` |
| Sounds, `game/sounds` | `tools/make_sounds.py` |

## Generate the music

```powershell
python tools/make_music.py
Godot_v4.7.2-stable_mono_win64_console.exe --headless --path game --import
```

This takes about 5 minutes and needs nothing but Python. Only do it after changing `tools/make_music.py`; `dotnet build` does not do it for you.

To render only some tracks, name them:

```powershell
python tools/make_music.py battle_1
```

The result is the same every time, so only tracks that you changed show up in git. Each stem is 6 to 8 MB and every version stays in the history for good, so commit a track once it is finished rather than after every try.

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
4. Commit the script together with the WAV files and their `.import` files.

## Add a track

1. Write a function in `tools/make_music.py` that returns the song and its stems, and add it to `TRACKS`.
2. Add its name and stems to `Stems` in `game/Music.cs`. For a battle track, add it to `Battles` too. Call one stem `synth` if it should join in late.
3. Render, import and listen as above.

To use a real recording instead, take the track out of `TRACKS`, so that the script does not overwrite it, and save the recording as `<track>_<stem>.wav` in `game/music`. It can be a single stem; list what there is in `Stems`. All stems must be equally long and loop cleanly. Only use one whose licence allows sharing it in a public repository.

## Sounds

`make_sounds.py` writes the sounds it knows again, so only run it after changing it. Files are called `<name>_1.wav`, `<name>_2.wav` and so on; the game alternates between the versions and varies the pitch a little. `game/MatchSounds.cs` decides what plays when, and `game/Sounds.cs` plays it.

To replace a generated sound with a recording, put it in `game/sounds` under the same name and take its line out of `SOUNDS` in `make_sounds.py`.

**Never commit sounds from a pack whose licence forbids sharing them apart from the game.** This repository is public. Many packs that are free to use in a game have such a licence.

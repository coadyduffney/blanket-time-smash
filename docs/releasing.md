# Releasing

A release is a zip for Windows and a `.tar.gz` for Linux on the [releases page](https://github.com/coadyduffney/blanket-time-smash/releases). There is no server to deploy to, and nothing releases by itself.

## Once per PC

- Everything in [Development setup](development.md), including the music and the sounds that are not in git. The script stops if they are missing.
- Godot's export templates for the .NET build: in the Godot editor, **Editor > Manage Export Templates > Download and Install**. They are about 1.2 GB. The folder must be called `4.7.2.stable.mono`.

The first run also downloads .NET itself from NuGet, about 70 MB, because it is packed into the game.

## Every release

1. Raise the version in **both** `game/project.godot` (`config/version`) and `src/Bts.Lobby/BuildInfo.cs` (`Version`).
2. If packets or lobby messages changed since the last release, raise `Protocol` in `BuildInfo.cs`.
3. Update `packaging/HOW TO PLAY.txt` and the [README](../README.md) if controls, fighters or steps changed.
4. Commit everything. The script packages the working folder as it is, including changes that are not committed.
5. Make the packages. This runs all tests first and takes about 4 minutes:

   ```powershell
   python tools/package.py
   ```

6. Unpack `build/BlanketTimeSmash-<version>-Windows.zip` somewhere else, and check that Practice works and that Host shows a code. Do the same with the Linux one if you can.
7. Merge to `main` and push.
8. On GitHub, [draft a new release](https://github.com/coadyduffney/blanket-time-smash/releases/new): tag `v<version>`, target `main`, both packages attached. Mark test versions as a pre-release.
9. Tell everyone to update. Different versions cannot play together.

`--skip-tests` leaves out the tests, for trying the packaging itself. Do not release that way.

If a release is broken, fix it and release a higher version. Do not replace the files of an existing one, because two people with the same version number could then have different games.

## Good to know

- Windows warns about the game because it is not signed.
- The game uses app ID 480, Valve's test app "Spacewar". A real Steam release needs its own app ID, set in `game/steam/SteamLobbyService.cs`.
- The export settings are in `game/export_presets.cfg`. Steam's files for each system are in `lib/steam`.
- Test online with the [playtest sheet](playtest-stage-1.md).

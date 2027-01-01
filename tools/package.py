"""Packages the game for friends: python tools/package.py

Runs the tests, exports the game for Windows and Linux, and writes both packages to build/. It stops at the first
problem. It needs the .NET build of Godot 4.7.2 with its export templates, and packages the working folder as it is.

  --skip-tests    leaves out the tests, which take a few minutes
  --godot PATH    where Godot is, if it is not on the PATH
"""

import argparse
import re
import shutil
import subprocess
import sys
import tarfile
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
GAME = ROOT / "game"
BUILD = ROOT / "build"
NAME = "BlanketTimeSmash"
GODOT_NAMES = ["Godot_v4.7.2-stable_mono_win64_console.exe", "Godot_v4.7.2-stable_mono_linux.x86_64", "godot"]
TEST_PROJECTS = ["Bts.Sim.Tests", "Bts.Rollback.Tests", "Bts.Lobby.Tests"]

# What each package must contain, besides the program: the data file, the game's code, .NET, and Steam.
TARGETS = {
    "Windows": (f"{NAME}.exe", ["Bts.Game.dll", "Steamworks.NET.dll", "steam_api64.dll", "coreclr.dll"]),
    "Linux": (f"{NAME}.x86_64", ["Bts.Game.dll", "Steamworks.NET.dll", "libsteam_api.so", "libcoreclr.so"]),
}

LICENCES = {
    "Steamworks.NET.txt": ROOT / "lib/steam/LICENSE.txt",
    "Bevan font.txt": GAME / "branding/Bevan-OFL.txt",
}


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--skip-tests", action="store_true")
    parser.add_argument("--godot")
    options = parser.parse_args()

    godot = options.godot or next(filter(None, map(shutil.which, GODOT_NAMES)), None)
    if not godot:
        sys.exit("Godot was not found. Say where it is with --godot.")
    if not any((GAME / "music").glob("*.wav")):
        sys.exit("There is no music yet. Run python tools/make_music.py first.")
    if not (GAME / "sounds/hit_1.wav").exists():
        sys.exit("The sounds from the sound pack are missing. docs/music-and-sound.md says how to get them.")
    version = re.search(r'config/version="(.+)"', (GAME / "project.godot").read_text(encoding="utf-8"))[1]

    run("Checking the docs", [sys.executable, ROOT / "tools/check_docs.py"])
    if not options.skip_tests:
        run_tests()

    run("Building", ["dotnet", "build", GAME / "Bts.Game.csproj", "--nologo", "-v", "q"])
    run("Importing", [godot, "--headless", "--path", GAME, "--import"])
    for target, (program, needed) in TARGETS.items():
        folder = BUILD / target / NAME
        if folder.exists():
            shutil.rmtree(folder)
        folder.mkdir(parents=True)
        run(f"Exporting for {target}", [godot, "--headless", "--path", GAME, "--export-release", target, folder / program])
        check(folder, program, needed)
        add_texts(folder)
        package = pack(folder, program, target, version)
        print(f"  {package.relative_to(ROOT)}, {package.stat().st_size / 1e6:.0f} MB")


def run_tests():
    print("Testing, which takes a few minutes...", flush=True)
    for project in TEST_PROJECTS:
        run(f"Building {project}", ["dotnet", "build", ROOT / "tests" / project, "--nologo", "-v", "q"])
    tests = [
        (project, subprocess.Popen(
            ["dotnet", "test", str(ROOT / "tests" / project), "--no-build", "--nologo"],
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors="replace"))
        for project in TEST_PROJECTS
    ]
    failed = False
    for project, process in tests:
        output = process.communicate()[0]
        if process.returncode != 0:
            failed = True
            print(output)
        print(f"  {project}: {'failed' if process.returncode else 'passed'}", flush=True)
    if failed:
        sys.exit("Some tests failed, so nothing was packaged.")


def run(what, command):
    print(f"{what}...", flush=True)
    result = subprocess.run(
        [str(part) for part in command], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors="replace")
    if result.returncode != 0:
        print(result.stdout)
        sys.exit(f"{what} failed with code {result.returncode}.")


def check(folder, program, needed):
    """Godot can report success although the export is not whole."""
    names = {path.name for path in folder.rglob("*")}
    missing = [name for name in [program, f"{NAME}.pck", *needed] if name not in names]
    if missing:
        sys.exit(f"The export is incomplete. Missing: {', '.join(missing)}")


def add_texts(folder):
    shutil.copy(ROOT / "packaging/HOW TO PLAY.txt", folder)
    licences = folder / "licences"
    licences.mkdir()
    for name, source in LICENCES.items():
        shutil.copy(source, licences / name)
    shutil.copy(ROOT / "packaging/Godot and .NET.txt", licences)


def pack(folder, program, target, version):
    """Windows gets a zip. Linux gets an archive that remembers which file is a program."""
    if target == "Windows":
        package = BUILD / f"{NAME}-{version}-{target}.zip"
        with zipfile.ZipFile(package, "w", zipfile.ZIP_DEFLATED) as archive:
            for path in sorted(folder.rglob("*")):
                archive.write(path, path.relative_to(folder.parent))
        return package

    def set_mode(entry):
        entry.mode = 0o755 if entry.isdir() or Path(entry.name).name == program else 0o644
        entry.uid = entry.gid = 0
        entry.uname = entry.gname = ""
        return entry

    package = BUILD / f"{NAME}-{version}-{target}.tar.gz"
    with tarfile.open(package, "w:gz") as archive:
        archive.add(folder, NAME, filter=set_mode)
    return package


if __name__ == "__main__":
    main()

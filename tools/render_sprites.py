"""Renders all the sprites of a fighter: python tools/render_sprites.py base

Reads art/fighters/<name> and the fighter's move data, and writes game/fighters/<name>. Needs Blender 4.2 or later.
Set the BLENDER environment variable if it is not in the usual place.
"""
import os
import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parent


def find_blender():
    if os.environ.get("BLENDER"):
        return os.environ["BLENDER"]
    installed = pathlib.Path(os.environ.get("ProgramFiles", "C:/Program Files")) / "Blender Foundation"
    versions = sorted(installed.glob("*/blender.exe"), key=lambda p: [int(n) for n in re.findall(r"\d+", p.parent.name)])
    if not versions:
        sys.exit("Blender was not found. Set BLENDER to the full path of blender.exe.")
    return str(versions[-1])


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    command = [find_blender(), "--background", "--factory-startup", "--python-exit-code", "1",
               "--python", str(ROOT / "sprites" / "render.py"), "--", *sys.argv[1:]]
    process = subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors="replace")
    for line in process.stdout:
        # Blender reports every saved picture, which would bury what matters.
        if "Saved:" not in line and line.strip():
            print(line.rstrip(), flush=True)
    sys.exit(process.wait())


if __name__ == "__main__":
    main()

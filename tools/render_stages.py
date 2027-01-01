"""Turns the drawings of the stages into the pictures the game uses: python tools/render_stages.py [stage ...]

Reads art/stages/<stage>/*.svg and writes game/stages/<stage>/*.png, each as large as its drawing says. It needs
Microsoft Edge, Chrome or Chromium, which draws them without opening a window.
"""

import os
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "art" / "stages"
TARGET = ROOT / "game" / "stages"

NAMES = ("msedge", "chrome", "google-chrome", "chromium", "chromium-browser", "microsoft-edge")
WINDOWS_PATHS = (r"Microsoft\Edge\Application\msedge.exe", r"Google\Chrome\Application\chrome.exe")


def main():
    stages = sys.argv[1:] or sorted(folder.name for folder in SOURCE.iterdir() if folder.is_dir())
    drawings = [drawing for stage in stages for drawing in sorted((SOURCE / stage).glob("*.svg"))]
    if not drawings:
        sys.exit(f"There are no drawings for {' '.join(stages)} in {SOURCE}.")
    browser = find_browser()
    with ThreadPoolExecutor(max_workers=3) as pool:
        for picture in pool.map(lambda drawing: render(browser, drawing), drawings):
            print(picture.relative_to(ROOT).as_posix())


def find_browser():
    for name in NAMES:
        if path := shutil.which(name):
            return path
    for folder in ("ProgramFiles", "ProgramFiles(x86)", "LocalAppData"):
        for path in WINDOWS_PATHS:
            if folder in os.environ and (full := Path(os.environ[folder]) / path).exists():
                return str(full)
    sys.exit("This needs Microsoft Edge, Chrome or Chromium.")


def render(browser, drawing):
    root = ElementTree.parse(drawing).getroot()
    picture = TARGET / drawing.parent.name / f"{drawing.stem}.png"
    picture.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
        # The browser cuts a picture to its window, and the page around the drawing must add no edge of its own.
        page = Path(folder) / "page.html"
        svg = drawing.read_text(encoding="utf-8")
        page.write_text(
            f'<!doctype html><meta charset="utf-8"><base href="{drawing.as_uri()}">'
            f"<style>body{{margin:0;overflow:hidden}}svg{{display:block}}</style>{svg}", encoding="utf-8")
        result = Path(folder) / "result.png"
        subprocess.run(
            [browser, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files",
             "--force-device-scale-factor=1", "--default-background-color=00000000", f"--user-data-dir={folder}/profile",
             f"--window-size={root.get('width')},{root.get('height')}", f"--screenshot={result}", page.as_uri()],
            check=True, capture_output=True, timeout=60)
        shutil.copyfile(result, picture)
    return picture


if __name__ == "__main__":
    main()

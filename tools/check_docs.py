"""Checks the documentation against the project: python tools/check_docs.py

Finds links and file names that lead nowhere, and version numbers that disagree. It needs no internet, so it does not
check links to websites. The designs and plans in docs/superpowers are history and are left out.
"""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DOCS = [*ROOT.glob("*.md"), *(ROOT / "docs").glob("*.md")]
NOTES = {"inbox.md"}

# A name in backticks counts as a file of ours if it starts with one of these folders.
FOLDERS = ("src/", "game/", "tests/", "tools/", "docs/", "packaging/", "lib/", "art/")
NOT_IN_GIT = ("game/music",)


def main():
    problems = []
    for doc in DOCS:
        if doc.name in NOTES:
            continue
        text = doc.read_text(encoding="utf-8")
        name = doc.relative_to(ROOT).as_posix()
        for link in re.findall(r"\]\(([^)\s]+)\)|src=\"([^\"]+)\"", text):
            target = (link[0] or link[1]).split("#")[0]
            if target and not target.startswith("http") and not (doc.parent / target).exists():
                problems.append(f"{name}: the link to {target} leads nowhere")
        for path in re.findall(r"`([^`\n]+)`", text):
            if path.startswith(FOLDERS) and "<" not in path and not path.startswith(NOT_IN_GIT):
                if not any(ROOT.glob(path.rstrip("/"))):
                    problems.append(f"{name}: there is no {path}")

    problems += check_versions()
    print("\n".join(problems) or "The docs match the project.")
    return 1 if problems else 0


def check_versions():
    def find(path, pattern):
        return re.search(pattern, (ROOT / path).read_text(encoding="utf-8"))[1]

    problems = []
    game = find("game/project.godot", r'config/version="(.+)"')
    lobby = find("src/Bts.Lobby/BuildInfo.cs", r'Version = "(.+)"')
    if game != lobby:
        problems.append(f"project.godot has version {game}, but BuildInfo.cs has {lobby}")

    setup = (ROOT / "docs/development.md").read_text(encoding="utf-8")
    for what, version in {
        "version of Godot": find("game/Bts.Game.csproj", r"Godot\.NET\.Sdk/([\d.]+)"),
        "version of .NET": find("Directory.Build.props", r"<TargetFramework>(.+)</TargetFramework>"),
        "version of xUnit": find("tests/Bts.Sim.Tests/Bts.Sim.Tests.csproj", r'"xunit" Version="(.+?)"'),
        "version of Steamworks.NET": find("lib/steam/README.md", r"Steamworks\.NET ([\d.]+)"),
    }.items():
        if version not in setup:
            problems.append(f"docs/development.md does not have the {what}, {version}")
    return problems


if __name__ == "__main__":
    sys.exit(main())

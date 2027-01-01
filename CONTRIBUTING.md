# Contributing

1. Set up your PC with [Development setup](docs/development.md).
2. Read [Architecture](docs/architecture.md), above all the rules for the simulation. Breaking them makes online matches fall apart.
3. Work on a branch, and keep `main` in a state that builds and passes the tests.
4. Before merging, run:

   ```powershell
   dotnet test BlanketTimeSmash.sln
   python tools/check_docs.py
   ```

Warnings count as errors. Commit messages start with what kind of change it is: `feat:`, `fix:`, `docs:`, `build:` or `chore:`.

## Do not commit

- Sounds from downloaded packs, or anything else whose licence forbids sharing it. This repository is public.
- Photos of people, passwords or keys.
- Names, characters, art or sounds of Nintendo or other companies. The style is the reference, the content is ours. One deliberate exception: the "Tim's" cup on The Drive-Thru.

## Keep the docs up to date

Update the docs in the same commit as the change they describe:

| When this changes | Update |
|---|---|
| Something to install, a version, a command or a tool | [docs/development.md](docs/development.md) |
| How the parts fit together, network behaviour, where code lives | [docs/architecture.md](docs/architecture.md) |
| What a fighter consists of, or how sprites are made | [docs/adding-a-fighter.md](docs/adding-a-fighter.md) |
| What a stage consists of, or how its pictures are made | [docs/adding-a-stage.md](docs/adding-a-stage.md) |
| Tracks, sounds, or how they are made | [docs/music-and-sound.md](docs/music-and-sound.md) |
| Packaging, versions or how a release is made | [docs/releasing.md](docs/releasing.md) |
| Controls, fighters, stages or modes | [README.md](README.md) and `packaging/HOW TO PLAY.txt` |
| Something on the roadmap is done | [README.md](README.md) |

`tools/check_docs.py` finds broken links, files that no longer exist and version numbers that disagree. It cannot tell whether the text is still true, so read it. The designs and plans in `docs/superpowers` record what was decided at the time and are not kept up to date.

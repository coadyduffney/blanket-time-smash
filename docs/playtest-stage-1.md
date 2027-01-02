# Online playtest

Make the packages with `python tools/package.py`. They end up in `build/`: a zip for Windows and a `.tar.gz` for
Linux, each with a `HOW TO PLAY.txt`. Everyone needs a package from the same run, or at least from the same code.

## What to try

1. A friend on another home connection joins by code, without changing anything on their router.
2. Play for 10 minutes. Press F3 to see ping, whether Steam relays the connection, and "Checksums", which must say OK.
3. Start a second match from the same lobby.
4. Someone leaves in the middle of a match. The others must be able to go on.
5. The host leaves the lobby. Someone else must become the host.
6. Play with a controller, with Steam Input switched on for Spacewar in Steam (Library > Spacewar > Properties > Controller).
7. If possible, mix Windows and Linux, and repeat with as many friends as are around, up to 8.

## Results

| Date | Players | Windows / Linux | Ping | Relayed or direct | Longest wait | Checksums | Comments |
|---|---|---|---|---|---|---|---|
| Before 2027-01-02 | 3 | Both | | | | | Worked. The rest was not written down. |

# Builds the game and starts it: .\play.ps1
# Anything after that goes to the game, for example: .\play.ps1 --local

$ErrorActionPreference = 'Stop'
$game = Join-Path $PSScriptRoot 'game'
$godot = 'Godot_v4.7.2-stable_mono_win64_console.exe'

foreach ($tool in 'dotnet', $godot) {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
        Write-Host "$tool is not on your PATH. See docs\development.md." -ForegroundColor Red
        exit 1
    }
}

Write-Host 'Building...'
dotnet build (Join-Path $game 'Bts.Game.csproj') --verbosity quiet --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host 'The build failed, so the game was not started.' -ForegroundColor Red
    exit 1
}

# Importing takes a while, so only do it when a picture, sound or font changed since the last time.
$marker = Join-Path $game '.godot\play-imported'
$changed = Get-ChildItem $game -Recurse -File -Include *.png, *.wav, *.ttf, *.import |
    Where-Object { -not (Test-Path $marker) -or $_.LastWriteTime -gt (Get-Item $marker).LastWriteTime } |
    Select-Object -First 1
if ($changed) {
    Write-Host 'Importing pictures and sounds...'
    & $godot --headless --path $game --import | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'The import failed, so the game was not started.' -ForegroundColor Red
        exit 1
    }
    Set-Content $marker ''
}

if (-not (Test-Path (Join-Path $game 'music\*.wav'))) {
    Write-Host 'There is no music yet. To make it (about 5 minutes): python tools\make_music.py' -ForegroundColor Yellow
}

Write-Host 'Starting the game...'
& $godot --path $game -- @args
exit $LASTEXITCODE

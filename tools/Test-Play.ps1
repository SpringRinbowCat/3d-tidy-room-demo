param([Parameter(Mandatory)][string]$Godot)

$ErrorActionPreference = 'Stop'
$profilePath = Join-Path ([IO.Path]::GetTempPath()) ('tidy-play-' + [guid]::NewGuid().ToString('N'))
$original = $env:APPDATA, $env:LOCALAPPDATA, $env:TIDY_TEST_PROFILE
try {
    $env:TIDY_TEST_PROFILE = (New-Item -ItemType Directory -Path $profilePath).FullName
    $env:APPDATA = $env:LOCALAPPDATA = $env:TIDY_TEST_PROFILE
    & $Godot --headless --fixed-fps 60 --path (Split-Path -Parent $PSScriptRoot) res://tests/PlayChecks.tscn
    if ($LASTEXITCODE) { throw "Play checks failed in $profilePath" }
} finally {
    $env:APPDATA, $env:LOCALAPPDATA, $env:TIDY_TEST_PROFILE = $original
}

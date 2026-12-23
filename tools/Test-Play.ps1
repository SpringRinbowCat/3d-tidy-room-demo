param([Parameter(Mandatory)][string]$Godot)

$ErrorActionPreference = 'Stop'
$profilePath = Join-Path ([IO.Path]::GetTempPath()) ('tidy-play-' + [guid]::NewGuid().ToString('N'))
$original = $env:APPDATA, $env:LOCALAPPDATA, $env:TIDY_TEST_PROFILE
try {
    $env:TIDY_TEST_PROFILE = (New-Item -ItemType Directory -Path $profilePath).FullName
    $env:APPDATA = $env:LOCALAPPDATA = $env:TIDY_TEST_PROFILE
    $log = Join-Path $profilePath "play.log"
    & $Godot --log-file $log --headless --fixed-fps 60 --path (Split-Path -Parent $PSScriptRoot) res://tests/PlayChecks.tscn
    if ($LASTEXITCODE -or (Select-String -LiteralPath $log -Pattern '^\s*(SCRIPT )?ERROR:' -Quiet)) {
        throw "Play checks failed. See $log"
    }
} finally {
    $env:APPDATA, $env:LOCALAPPDATA, $env:TIDY_TEST_PROFILE = $original
}

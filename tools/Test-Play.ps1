param([Parameter(Mandatory)][string]$Godot, [switch]$Windowed)

$ErrorActionPreference = 'Stop'
$profilePath = Join-Path ([IO.Path]::GetTempPath()) ('tidy-play-' + [guid]::NewGuid().ToString('N'))
$original = $env:APPDATA, $env:LOCALAPPDATA, $env:TIDY_TEST_PROFILE
try {
    $env:TIDY_TEST_PROFILE = (New-Item -ItemType Directory -Path $profilePath).FullName
    $env:APPDATA = $env:LOCALAPPDATA = $env:TIDY_TEST_PROFILE
    $log = Join-Path $profilePath "play.log"
    [string[]]$display = if ($Windowed) { "--audio-driver", "Dummy", "--disable-vsync", "--resolution", "1280x720" } else { "--headless" }
    & $Godot --log-file $log @display --fixed-fps 60 --path (Split-Path -Parent $PSScriptRoot) res://tests/PlayChecks.tscn
    if ($LASTEXITCODE -or !(Select-String -LiteralPath $log -SimpleMatch 'Play checks passed' -Quiet) -or
        (Select-String -LiteralPath $log -Pattern '^\s*(SCRIPT )?ERROR:|ObjectDB instances? (was|were) leaked at exit' -Quiet)) {
        throw "Play checks failed. See $log"
    }
} finally {
    $env:APPDATA, $env:LOCALAPPDATA, $env:TIDY_TEST_PROFILE = $original
}

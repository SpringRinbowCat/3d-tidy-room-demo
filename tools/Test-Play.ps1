param([Parameter(Mandatory)][string]$Godot, [switch]$Windowed, [switch]$ExportWindows)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$profilePath = Join-Path ([IO.Path]::GetTempPath()) ('tidy-play-' + [guid]::NewGuid().ToString('N'))
$original = $env:APPDATA, $env:LOCALAPPDATA, $env:TIDY_TEST_PROFILE

# Exported games ignore command-line scene overrides. Change the entry point
# only in a disposable project and use the normal binary scene conversion.
function Export-PlayChecks {
    $source = (New-Item -ItemType Directory -Path (Join-Path $profilePath 'project')).FullName
    foreach ($part in 'assets','scenes','scripts','tests','3D Tidy Room.csproj','3D Tidy Room.sln') {
        Copy-Item -LiteralPath (Join-Path $root $part) -Destination $source -Recurse
    }
    $project = [IO.File]::ReadAllText((Join-Path $root 'project.godot'))
    $project = $project.Replace('res://scenes/main.tscn', 'res://tests/PlayChecks.tscn')
    [IO.File]::WriteAllText((Join-Path $source 'project.godot'), $project)
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'WindowsChecks.cfg') -Destination (Join-Path $source 'export_presets.cfg')
    dotnet build (Join-Path $source '3D Tidy Room.csproj') --nologo
    if ($LASTEXITCODE) { throw 'QA build failed' }
    $engine = (Get-Command $Godot -CommandType Application | Select-Object -First 1).Source
    $export = Start-Process -FilePath $engine -WorkingDirectory $source -WindowStyle Hidden -PassThru -Wait `
        -ArgumentList '--audio-driver', 'Dummy', '--path', '.', '--export-debug', '"Windows Desktop"', '../Checks.exe' `
        -RedirectStandardOutput (Join-Path $profilePath 'export.log') -RedirectStandardError (Join-Path $profilePath 'export.err')
    if ($export.ExitCode -or !(Test-Path -LiteralPath (Join-Path $profilePath 'Checks.pck')) -or
        (Select-String -LiteralPath (Join-Path $profilePath 'export.err') -Pattern '^(SCRIPT )?ERROR:' -Quiet)) {
        throw "Windows export failed. See $profilePath"
    }
}

try {
    $env:TIDY_TEST_PROFILE = (New-Item -ItemType Directory -Path $profilePath).FullName
    if ($ExportWindows) { Export-PlayChecks }
    $env:APPDATA = $env:LOCALAPPDATA = $env:TIDY_TEST_PROFILE
    $log = Join-Path $profilePath "play.log"
    [string[]]$display = if ($Windowed -or $ExportWindows) { "--audio-driver", "Dummy", "--disable-vsync", "--resolution", "1280x720" } else { "--headless" }
    if ($ExportWindows) {
        $game = Start-Process -FilePath (Join-Path $profilePath 'Checks.exe') -WorkingDirectory $profilePath -WindowStyle Hidden -Wait -PassThru `
            -ArgumentList ($display + @('--log-file', "`"$log`"", '--fixed-fps', '60', '--quit-after', '45000'))
        $result = $game.ExitCode
        Select-String -LiteralPath $log -Pattern '^Transition|passed$|^ERROR:' | ForEach-Object { $_.Line }
    } else {
        & $Godot --log-file $log @display --fixed-fps 60 --path $root res://tests/PlayChecks.tscn
        $result = $LASTEXITCODE
    }
    if ($result -or !(Select-String -LiteralPath $log -SimpleMatch 'Play checks passed' -Quiet) -or
        (Select-String -LiteralPath $log -Pattern '^\s*(SCRIPT )?ERROR:|ObjectDB instances? (was|were) leaked at exit' -Quiet)) {
        throw "Play checks failed. See $log"
    }
    if ($ExportWindows) { Write-Output "Windows export checks passed. See $log" }
} finally {
    $env:APPDATA, $env:LOCALAPPDATA, $env:TIDY_TEST_PROFILE = $original
}

param(
    [Parameter(Mandatory)][string]$Godot,
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)

# Godot 4.8 .NET on Windows crashes in headless editor startup when it
# detects a .csproj, before scanning resources. Import with the same res://
# paths in a disposable resource-only project. Never move the live project.
$ErrorActionPreference = 'Stop'
$engine = (Get-Command $Godot -CommandType Application | Select-Object -First 1).Source
$root = (Resolve-Path -LiteralPath $ProjectRoot).Path
$temp = [IO.Path]::GetTempPath()
$name = 'tidy-import-' + [guid]::NewGuid().ToString('N')
$stage = (New-Item -ItemType Directory -Path (Join-Path $temp $name)).FullName
try {
    foreach ($part in 'project.godot','assets','scenes','scripts','tests') {
        Copy-Item -LiteralPath (Join-Path $root $part) -Destination $stage -Recurse
    }
    $log = Join-Path $stage 'import.log'
    & $engine --headless --path $stage --import --log-file $log
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $log) -or
        (Select-String -LiteralPath $log -Pattern '^(SCRIPT )?ERROR:')) {
        throw "Godot import failed ($LASTEXITCODE). The original cache was not modified."
    }
    $cache = Join-Path $stage '.godot/imported'
    if (!(Test-Path -LiteralPath $cache) -or !(Get-ChildItem -LiteralPath $cache -File)) {
        throw 'Godot produced no imported resources.'
    }
    $target = Join-Path $root '.godot/imported'
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    Get-ChildItem -LiteralPath $cache -File | Copy-Item -Destination $target -Force
    foreach ($part in 'assets','scenes','scripts','tests') {
        Get-ChildItem -LiteralPath (Join-Path $stage $part) -Recurse -File -Include '*.import','*.uid' |
            Where-Object { $_.Extension -in '.import','.uid' } |
            ForEach-Object {
                $destination = Join-Path $root $_.FullName.Substring($stage.Length + 1)
                if (!(Test-Path -LiteralPath $destination) -or
                    (Get-FileHash -LiteralPath $_.FullName).Hash -ne (Get-FileHash -LiteralPath $destination).Hash) {
                    Copy-Item -LiteralPath $_.FullName -Destination $destination
                }
            }
    }
    Write-Output 'Godot resource import completed.'
}
finally {
    if ((Resolve-Path -LiteralPath $stage).Path -eq [IO.Path]::GetFullPath((Join-Path $temp $name))) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}

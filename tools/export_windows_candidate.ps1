param(
    [Parameter(Mandatory=$true)][string]$Godot,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [switch]$Tournament
)
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$candidatePath = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $candidatePath) { throw 'Use a new staging directory.' }
if ((Split-Path $candidatePath -Leaf) -in @('windows','windows-rollback')) {
    throw 'Export to staging; official and rollback directories are protected.'
}
foreach ($color in @('blue-violet','red','gold')) {
    if (!(Test-Path -LiteralPath "$projectRoot/data/effects/kofxi-super-sparks/$color.png")) {
        throw "Missing approved $color texture. Restore authorized local resources before exporting."
    }
}
New-Item -ItemType Directory -Path $candidatePath | Out-Null
$package = $candidatePath
$preset = 'Windows Desktop'
$extraChecks = @()
if ($Tournament) {
    $preset = 'Windows Tournament'
    $package = Join-Path $candidatePath 'package'
    New-Item -ItemType Directory -Path $package | Out-Null
    $extraChecks = @('--tournament-lock', (Join-Path $candidatePath 'tournament.json'))
}
$previous = $env:NewKofTournamentBuild
try {
    $env:NewKofTournamentBuild = if ($Tournament) { 'true' } else { 'false' }
    & $Godot --headless --editor --path $projectRoot --import *> "$candidatePath/import.log"
    if ($LASTEXITCODE -ne 0) { throw 'Godot import failed; candidate is not installable.' }
    & $Godot --headless --path $projectRoot --export-release $preset "$package/NewKOF.exe" --quit *> "$candidatePath/export.log"
    if ($LASTEXITCODE -ne 0) { throw 'Godot export failed; candidate is not installable.' }
} finally {
    $env:NewKofTournamentBuild = $previous
}
& python "$PSScriptRoot/check_windows_package.py" $package --source $projectRoot --report "$candidatePath/resource-verification.json" @extraChecks
if ($LASTEXITCODE -ne 0) { throw 'Exported resource verification failed; do not install.' }
Write-Output "Verified staging candidate: $package/NewKOF.exe"

param(
    [Parameter(Mandatory=$true)][string]$Godot,
    [Parameter(Mandatory=$true)][string]$OutputDirectory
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
& $Godot --headless --editor --path $projectRoot --import *> "$candidatePath/import.log"
if ($LASTEXITCODE -ne 0) { throw 'Godot import failed; candidate is not installable.' }
& $Godot --headless --path $projectRoot --export-release 'Windows Desktop' "$candidatePath/NewKOF.exe" --quit *> "$candidatePath/export.log"
if ($LASTEXITCODE -ne 0) { throw 'Godot export failed; candidate is not installable.' }
& python "$PSScriptRoot/check_windows_package.py" $candidatePath --source $projectRoot --report "$candidatePath/resource-verification.json"
if ($LASTEXITCODE -ne 0) { throw 'Exported resource verification failed; do not install.' }
Write-Output "Verified staging candidate: $candidatePath/NewKOF.exe"

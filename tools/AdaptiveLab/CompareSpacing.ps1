# Run from the project root in a D: environment. Uses only synthetic demonstrations.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Directory,
    [Parameter(Mandatory)] [string] $Champion,
    [ValidateRange(1,16)] [int] $Workers = 6
)
$ErrorActionPreference = 'Stop'
$lab = Join-Path $PSScriptRoot 'bin\Release\net8.0\AdaptiveLab.dll'
$Directory = [IO.Path]::GetFullPath($Directory)
$Champion = (Resolve-Path -LiteralPath $Champion).Path
if ([IO.Path]::GetPathRoot($Directory) -ne 'D:\' -or [IO.Path]::GetPathRoot($Champion) -ne 'D:\' -or
    (Test-Path -LiteralPath $Directory)) { throw 'Use a fresh directory and a champion on D:.' }
$sha = '59DA7E572FB664DB9366337E5D0F5C157C9F9B0018D7AF1743EB3B2EDF39474A'
if ((Get-FileHash -LiteralPath $Champion).Hash -ne $sha) { throw 'Expected the original M1 B package.' }
$logs = Join-Path $Directory logs
New-Item -ItemType Directory -Path $logs | Out-Null

function Invoke-SpacingLab([string] $Task, [int] $Series, [string[]] $Flags) {
    & dotnet $lab $Task --lab $run --series $Series --seconds 30 --workers $Workers @Flags > "$logs\$Task-$trial.json"
    if ($LASTEXITCODE -ne 0) { throw "Failed $Task in $run" }
    Write-Host "$Task-$trial complete"
}
foreach ($trial in 14,15,16) {
    $run = Join-Path $Directory "train$trial"
    New-Item -ItemType Directory -Path $run | Out-Null
    Copy-Item -LiteralPath $Champion -Destination "$run\active.nkai"
    Invoke-SpacingLab spacing $trial @('--games','240','--epochs','18')
    Invoke-SpacingLab gate 1 @('--candidate','spacing.nkai','--check-only','1')
    Invoke-SpacingLab league 21 @('--a','spacing.nkai','--b','candidate.nkai','--pairs','16','--replay','spacing.nkreplay')
    Invoke-SpacingLab replay 21 @('--file','spacing.nkreplay')
    Invoke-SpacingLab audit 21 @('--pairs','24')
    Invoke-SpacingLab diagnose 21 @('--pairs','24')
    if ((Get-FileHash -LiteralPath "$run\active.nkai").Hash -ne $sha) { throw 'Active copy changed.' }
}
& python -B "$PSScriptRoot\spacing_report.py" $logs "$Directory\summary"
if ($LASTEXITCODE -ne 0) { throw 'Summary failed.' }

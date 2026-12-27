# Run after a Release build in a D: environment. No recording, installation or publication.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Directory,
    [Parameter(Mandatory)] [string] $Champion,
    [string] $Archive,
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
function Invoke-TimingLab([string] $Task, [int] $Series, [string[]] $Flags, [string] $Tag='') {
    & dotnet $lab $Task --lab $run --series $Series --seconds 30 --workers $Workers @Flags > "$logs\$Task$Tag-$trial.json"
    if ($LASTEXITCODE -ne 0) { throw "Failed $Task in $run" }
    Write-Host "$Task$Tag-$trial complete"
}
foreach ($trial in 25,26) {
    $run = Join-Path $Directory "train$trial"
    New-Item -ItemType Directory -Path $run | Out-Null
    Copy-Item -LiteralPath $Champion -Destination "$run\active.nkai"
    Invoke-TimingLab timing $trial @('--games','180','--epochs','18')
    Invoke-TimingLab trial 32 @('--pairs','12')
    Invoke-TimingLab trial 32 @('--pairs','12','--detail','1') '-detail'
    if ($Archive) {
        $source = (Resolve-Path -LiteralPath "$Archive\train$($trial-11)\spacing.nkai").Path
        Invoke-TimingLab trial 32 @('--pairs','12','--reference',$source) '-reference'
        Invoke-TimingLab trial 32 @('--pairs','12','--detail','1','--reference',$source) '-archive'
    }
    foreach ($arm in 'timing','timing-old','timing-rl') {
        Invoke-TimingLab gate 1 @('--candidate',"$arm.nkai",'--check-only','1') "-$arm"
    }
    Invoke-TimingLab league 32 @('--a','timing.nkai','--b','timing-rl.nkai','--pairs','12','--replay','offline.nkreplay')
    Invoke-TimingLab replay 32 @('--file','offline.nkreplay')
    if ((Get-FileHash -LiteralPath "$run\active.nkai").Hash -ne $sha) { throw 'Active copy changed.' }
}
& python -B "$PSScriptRoot\timing_report.py" $logs "$Directory\summary"
if ($LASTEXITCODE -ne 0) { throw 'Summary failed.' }

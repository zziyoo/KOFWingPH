# Run from the D: project root after building AdaptiveLab in Release.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Directory,
    [Parameter(Mandatory)] [string] $Champion,
    [string] $HistoricalClone,
    [ValidateRange(1,16)] [int] $Workers = 6
)
$ErrorActionPreference = 'Stop'
$lab = Join-Path $PSScriptRoot 'bin\Release\net8.0\AdaptiveLab.dll'
$Directory = [IO.Path]::GetFullPath($Directory)
$Champion = (Resolve-Path -LiteralPath $Champion).Path
if ([IO.Path]::GetPathRoot($Directory) -ne 'D:\' -or [IO.Path]::GetPathRoot($Champion) -ne 'D:\' -or
    (Test-Path -LiteralPath $Directory)) { throw 'Use a fresh directory and a champion on D:.' }
if ((Get-FileHash -LiteralPath $Champion).Hash -ne '59DA7E572FB664DB9366337E5D0F5C157C9F9B0018D7AF1743EB3B2EDF39474A') {
    throw 'Expected the M1 B champion. Run the M1 experiment first.'
}
$old = @()
if ($HistoricalClone) { $old = @('--previous',(Resolve-Path -LiteralPath $HistoricalClone).Path) }
$logs = Join-Path $Directory logs
New-Item -ItemType Directory -Path $logs -Force | Out-Null
Copy-Item -LiteralPath $Champion -Destination "$Directory\active.nkai"

function Invoke-SequenceLab([string] $Task, [string] $Base, [int] $Series, [string] $Name, [string[]] $Flags) {
    $report = Join-Path $logs "$Name.json"
    & dotnet $lab $Task --lab $Base --series $Series --seconds 30 --workers $Workers @Flags > $report
    if ($LASTEXITCODE -ne 0) { throw "Failed $Task in $Base" }
    Write-Host "$Name complete"
}
$budget = @('--games','240','--epochs','18')
Invoke-SequenceLab sequence $Directory 4 training $budget
Invoke-SequenceLab gate $Directory 1 gate @('--check-only','1')
Invoke-SequenceLab challenge $Directory 5 holdout (@('--pairs','32') + $old)
Invoke-SequenceLab league $Directory 5 league @('--pairs','16','--replay','league.nkreplay')
Invoke-SequenceLab replay $Directory 5 replay @('--file','league.nkreplay')
foreach ($series in 4,6,7) {
    $run = Join-Path $Directory "repeat$series"
    Invoke-SequenceLab sequence $run $series "train-$series" $budget
    if ($series -eq 4) {
        foreach ($file in 'control','clone','candidate','average') {
            if ((Get-FileHash -LiteralPath "$Directory\$file.nkai").Hash -ne (Get-FileHash -LiteralPath "$run\$file.nkai").Hash) {
                throw "Repeated run produced a different $file"
            }
        }
    }
    Invoke-SequenceLab challenge $run 9 "confirm-$series" @('--pairs','32','--suite','2')
    Invoke-SequenceLab challenge $run 10 "audit-$series" @('--pairs','32','--suite','1','--previous','average.nkai')
}
if ((Get-FileHash -LiteralPath $Champion).Hash -ne (Get-FileHash -LiteralPath "$Directory\active.nkai").Hash) {
    throw 'Active copy changed.'
}
& python -B "$PSScriptRoot\sequence_report.py" $logs "$Directory\summary"
if ($LASTEXITCODE -ne 0) { throw 'Summary failed.' }

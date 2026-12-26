# Optional replay of the historical M3 pairing, then freeze its B-side on fresh seeds.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Experiment,
    [Parameter(Mandatory)] [string] $M3,
    [ValidateRange(1,16)] [int] $Workers = 6
)
$ErrorActionPreference = 'Stop'
$lab = Join-Path $PSScriptRoot 'bin\Release\net8.0\AdaptiveLab.dll'
$M3 = (Resolve-Path -LiteralPath $M3).Path
$Experiment = (Resolve-Path -LiteralPath $Experiment).Path
$opponent = Join-Path $M3 'candidate.nkai'
$logs = Join-Path $Experiment 'logs'
function Invoke-FrozenDuel([string]$Name, [string]$Model, [int]$Series) {
    & dotnet $lab league --lab $Experiment --a $Model --b $opponent --series $Series --seconds 30 --workers $Workers --pairs 16 > "$logs\frozen-$Name.json"
    if ($LASTEXITCODE -ne 0) { throw "Failed $Name." }
    $run = (Get-Content -LiteralPath "$logs\frozen-$Name.json" -Raw | ConvertFrom-Json).data
    if (-not $run.b.StartsWith('BCD54F45') -or ($Name.StartsWith('old') -and -not $run.a.StartsWith('BC19B795'))) {
        throw 'Expected the original M3 series 4 packages.'
    }
}
Invoke-FrozenDuel old5 "$M3\clone.nkai" 5
Invoke-FrozenDuel old21 "$M3\clone.nkai" 21
foreach ($trial in 14,15,16) {
    foreach ($arm in 'clone','spacing') {
        Invoke-FrozenDuel "$arm-$trial" "$Experiment\train$trial\$arm.nkai" 21
    }
}
& python -B "$PSScriptRoot\spacing_report.py" $logs "$Experiment\summary"
if ($LASTEXITCODE -ne 0) { throw 'Summary failed.' }

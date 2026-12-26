# Run from the project root, after building the Release lab. No access to player recordings.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Directory,
    [Parameter(Mandatory)] [string] $Champion,
    [ValidateRange(1,16)] [int] $Workers = 6,
    [switch] $EvaluateOnly
)
$ErrorActionPreference = 'Stop'
$Directory = [IO.Path]::GetFullPath($Directory)
$Champion = (Resolve-Path -LiteralPath $Champion).Path
if ([IO.Path]::GetPathRoot($Directory) -ne 'D:\' -or [IO.Path]::GetPathRoot($Champion) -ne 'D:\') {
    throw 'Use the D: workspace.'
}
$lab = Join-Path $PSScriptRoot 'bin\Release\net8.0\AdaptiveLab.dll'
$logs = Join-Path $Directory 'logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
function Invoke-AdaptiveLab([string] $Task, [int] $Series, [string] $Name, [string[]] $Flags) {
    $file = Join-Path $logs "$Name.json"
    if (Test-Path -LiteralPath $file) { throw "Existing report $file. Use a new directory." }
    & dotnet $lab $Task --lab $Directory --series $Series --seconds 30 --workers $Workers @Flags > $file
    if ($LASTEXITCODE -ne 0) { throw "Failed $Task" }
    Write-Host "$Name complete"
}
$active = Join-Path $Directory 'active.nkai'
if (!$EvaluateOnly) {
    if (Test-Path -LiteralPath $active) { throw 'Use a new directory.' }
    Copy-Item -LiteralPath $Champion -Destination $active
    Invoke-AdaptiveLab imitate 2 imitate @('--games','120','--epochs','14','--compare','1')
    foreach ($n in 6,18) {
        foreach ($method in 'reinforce','clip') {
            Invoke-AdaptiveLab curriculum 2 "$method-$n" @('--history','active.nkai','--algorithm',$method,
                '--batches',"$n",'--batch-size','20')
        }
    }
}
if ((Get-FileHash -LiteralPath $Champion).Hash -ne (Get-FileHash -LiteralPath $active).Hash) {
    throw 'Expected the original M1 champion.'
}
# Only the tuning rounds on gears enter this ranking. Break ties by mean HP differential then name.
$results = foreach ($n in 6,18) {
    foreach ($method in 'reinforce','clip') {
        $trial = (Get-Content -LiteralPath "$logs\$method-$n.json" -Raw | ConvertFrom-Json).data
        if ($trial.output -ne "$method-$($n)x20.nkai") { throw 'Unexpected trial output.' }
        if (($trial.training.stage -notcontains 1) -or ($trial.training.stage -notcontains 2)) {
            throw 'Incomplete curriculum. Inspect the five drill counts.'
        }
        [pscustomobject]@{ Policy = $trial.output; Score = $trial.points; Net = $trial.validation.net; Digest = $trial.Checksum }
    }
}
$ranking = $results | Sort-Object @{Expression='Score';Descending=$true},@{Expression='Net';Descending=$true},Policy
$ranking | Format-Table Policy,Score,Net
$source = Join-Path $Directory $ranking[0].Policy
$stream = [IO.File]::OpenRead($source)
try {
    if (!$stream.CanSeek -or $stream.Length -ne 48180) { throw 'Unexpected v2 checkpoint size.' }
    $tail = [byte[]]::new(32)
    $stream.Position = $stream.Length - 32
    if ($stream.Read($tail, 0, 32) -ne 32 -or [BitConverter]::ToString($tail).Replace('-','') -ne $ranking[0].Digest) {
        throw 'Wrong checkpoint.'
    }
}
finally { $stream.Dispose() }
$candidate = Join-Path $Directory 'candidate.nkai'
if (Test-Path -LiteralPath $candidate) { throw 'Use a fresh candidate slot.' }
Copy-Item -LiteralPath $source -Destination $candidate
Invoke-AdaptiveLab gate 1 gate @('--candidate','candidate.nkai')
Invoke-AdaptiveLab benchmark 1 original @('--pairs','6','--previous',$Champion)
Invoke-AdaptiveLab benchmark 3 heldout @('--pairs','16','--previous',$Champion)
Invoke-AdaptiveLab league 1 league-m1seeds @('--pairs','8')
Invoke-AdaptiveLab league 1 league @('--pairs','16','--replay','league.nkreplay')
Invoke-AdaptiveLab replay 1 replay @('--file','league.nkreplay')

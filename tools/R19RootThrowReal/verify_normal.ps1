# Use the prepared private Windows environment and an empty output directory.
param(
    [Parameter(Mandatory)][string] $Archive,
    [Parameter(Mandatory)][string] $Output,
    [Parameter(Mandatory)][string[]] $Rooms,
    [Parameter(Mandatory)][string] $K2
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
if ((Get-Location).Path -ne $root) { throw 'Run from the candidate checkout root' }
if (Test-Path -LiteralPath $Output) { throw 'Expected a new private output directory' }
$Output = (New-Item -ItemType Directory -Path $Output).FullName
$env:R19_ROOT_THROW_ARCHIVE = (Resolve-Path -LiteralPath $Archive).Path
$env:R19_NORMAL_PROGRAM = Join-Path $Output 'normal.json'
$env:DOTNET_PROCESSOR_COUNT = '2'
$env:COMPlus_gcServer = '0'
$env:PYTHONPATH = Join-Path $root 'tools/MugenImporter'
python -B -m mugen_importer $Archive $env:R19_NORMAL_PROGRAM --hidden --root-throw-800
if ($LASTEXITCODE -ne 0) { throw 'Normal source conversion failed' }
python -B -m unittest discover -s tools/MugenImporter/tests -p test_root_throw_normal.py
if ($LASTEXITCODE -ne 0) { throw 'Compiler test failed' }
dotnet test tests/BattleCore.Tests -c Release --disable-build-servers -m:1 -p:UseSharedCompilation=false --filter FullyQualifiedName~R19NormalThrowTests
if ($LASTEXITCODE -ne 0) { throw 'Normal session test failed' }
$project = Join-Path $root 'tools/R19RootThrowContracts/Replay'
dotnet build $project -c Release --disable-build-servers -m:1 -p:UseSharedCompilation=false
if ($LASTEXITCODE -ne 0) { throw 'Replay build failed' }
$result = Join-Path $Output 'replay.json'
dotnet "$project/bin/Release/net8.0/ContractReplay.dll" normal $env:R19_NORMAL_PROGRAM $result @Rooms
if ($LASTEXITCODE -ne 0) { throw 'Native and Core comparison failed' }
& "$root/tools/R19RootThrowImport/K2/run.ps1" -Checkout $K2 -Work "$Output/k2" -NormalReceipts $result
# The lower-level CLI also accepts subsets for diagnosis. Acceptance
# requires all 22 inputs in the documented order and both receipt sets.
function Confirm-NormalReceipt([string] $Candidate, [string] $Published) {
    $actual = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $Candidate).Path).Replace("`r`n", "`n")
    $expected = [IO.File]::ReadAllText("$root/docs/r19-root-throw-real/$Published").Replace("`r`n", "`n")
    if ($actual -cne $expected) { throw "Missing or changed observations for $Published" }
}
Confirm-NormalReceipt $result 'normal-replay.json'
Confirm-NormalReceipt "$Output/k2/k2-normal.json" 'normal-k2.json'
Write-Output 'Verified 12 complete routes, 10 refused prefixes and 12 isolated K2 settlements.'

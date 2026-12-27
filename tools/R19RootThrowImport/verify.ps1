# From the live checkout. Each invocation keeps its own private checkpoint files.
param([string]$Archive)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/environment.ps1"
$tool = 'tools/R19RootThrowImport'
$docs = 'docs/r19-root-throw-import'
$out = Join-Path "$w/out" ("check-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
function Assert-RootThrowResult([string] $stage) {
    if ($LASTEXITCODE -ne 0) { throw "Failed $stage" }
}
function Assert-RootThrowText([string] $file, [string] $published) {
    $a = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $file)).Replace("`r`n","`n")
    $b = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $published)).Replace("`r`n","`n")
    if ($a -cne $b) { throw "Changed receipt $file" }
}
python -m mugen_importer.root_throw "$tool/fixtures/pair.json" "$out/linked.json"
Assert-RootThrowResult 'compiler'
Assert-RootThrowText "$out/linked.json" "$tool/fixtures/linked.json"
if ($Archive) {
    python "$tool/Site/extract.py" $Archive
    Assert-RootThrowResult 'private source controller'
}
python -m unittest discover -s tools/MugenImporter/tests -p 'test_root_throw_*.py'
Assert-RootThrowResult 'Python fixtures'
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~R19ImportedThrowTests'
Assert-RootThrowResult 'Core fixtures'
foreach ($mode in 'record','verify') {
    dotnet run -c Release --project "$tool/Replay" -- $mode "$out/linked.json" "$docs/site.json" "$out/tapes"
    Assert-RootThrowResult $mode
}
Assert-RootThrowText "$out/tapes/sessions.json" "$docs/sessions.json"
Write-Output "Verified private snapshots under $out"

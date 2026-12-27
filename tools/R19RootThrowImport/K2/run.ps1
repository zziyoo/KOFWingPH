param(
    [string] $Checkout = 'D:/KOF-F5/k2',
    [string] $Work = 'D:/KOF-F5/k2work',
    [string] $NormalReceipts,
    [string] $RepeatReceipts,
    [string] $DashReceipts
)
$ErrorActionPreference = 'Stop'
$revision = '583d2b248b7567d7041994c2c8dd3dab5cbcf887'
$Checkout = (Resolve-Path -LiteralPath $Checkout).Path
$head = git -C $Checkout rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $head -ne $revision) { throw "Expected K2 at $revision" }
$changes = git --no-optional-locks -C $Checkout status --porcelain --untracked-files=all -- core/BattleCore
if ($LASTEXITCODE -ne 0 -or $changes) { throw 'The K2 Core checkout must be clean' }

$artifacts = Join-Path $Work 'artifacts'
dotnet build "$PSScriptRoot/K2Probe.csproj" -c Release --artifacts-path $artifacts --disable-build-servers `
    -m:1 "-p:K2Source=$Checkout" -p:NuGetAudit=false -p:UseSharedCompilation=false
if ($LASTEXITCODE -ne 0) { throw 'K2 probe build failed' }
$result = Join-Path $Work 'k2.json'
$f5 = Join-Path $PSScriptRoot '../../../docs/r19-root-throw-import/sessions.json'
dotnet "$artifacts/bin/K2Probe/release/BattleCore.Tests.dll" $head $result $f5
if ($LASTEXITCODE -ne 0) { throw 'K2 probe failed' }
$baseline = Join-Path $PSScriptRoot '../../../docs/r19-root-throw-import/k2.json'
if (Test-Path -LiteralPath $baseline) {
    $expected = [IO.File]::ReadAllText($baseline).Replace("`r`n", "`n")
    $actual = [IO.File]::ReadAllText($result).Replace("`r`n", "`n")
    if ($actual -cne $expected) { throw "K2 measurements differ. Check $result" }
    Write-Output 'K2 measurements match the published fixture.'
}
if ($NormalReceipts) {
    $image = '16AF1097DC69F81DE44A98F2D54F1FCBAB113C5BDBCC92B502DD5933321F492D'
    dotnet "$artifacts/bin/K2Probe/release/BattleCore.Tests.dll" normal $image $NormalReceipts "$Work/k2-normal.json"
    if ($LASTEXITCODE -ne 0) { throw 'K2 normal receipts failed' }
}
if ($RepeatReceipts) {
    $docs = Join-Path $PSScriptRoot '../../../docs/r19-root-throw-real'
    $outputFile = Join-Path $Work 'k2-repeat.json'
    dotnet "$artifacts/bin/K2Probe/release/BattleCore.Tests.dll" repeat $head $RepeatReceipts `
        "$docs/repeat-native.json" $outputFile
    if ($LASTEXITCODE -ne 0) { throw 'K2 repeated throw receipts failed' }
    $baseline = Join-Path $docs 'repeat-k2.json'
    if (Test-Path -LiteralPath $baseline) {
        $expected = [IO.File]::ReadAllText($baseline).Replace("`r`n", "`n")
        $actual = [IO.File]::ReadAllText($outputFile).Replace("`r`n", "`n")
        if ($actual -cne $expected) { throw 'K2 repeat measurements changed' }
    }
    Write-Output 'K2 checked 52 independent F9 payments and 52 replay duplicates.'
}
if ($DashReceipts) {
    $docs = Join-Path $PSScriptRoot '../../../docs/r19-root-throw-real'
    $outputFile = Join-Path $Work 'k2-dash.json'
    dotnet "$artifacts/bin/K2Probe/release/BattleCore.Tests.dll" dash $head $DashReceipts $docs $outputFile
    if ($LASTEXITCODE -ne 0) { throw 'K2 running throw receipts failed' }
    $baseline = Join-Path $docs 'dash-k2.json'
    if (Test-Path -LiteralPath $baseline) {
        $expected = [IO.File]::ReadAllText($baseline).Replace("`r`n", "`n")
        $actual = [IO.File]::ReadAllText($outputFile).Replace("`r`n", "`n")
        if ($actual -cne $expected) { throw 'K2 dash measurements changed' }
    }
    Write-Output 'K2 checked 12 running-throw payments including 4 repeat captures.'
}

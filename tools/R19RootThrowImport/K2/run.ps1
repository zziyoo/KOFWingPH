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

# Q3 does not check out the historical evidence tree. Extract only the
# requested F9 receipts and verify their Git blob IDs before using them.
function Get-PublishedThrowReceipt([string] $Name) {
    $relative = "docs/r19-root-throw-real/$Name"
    $spec = "bfd8748047c4a2cccf6a96d1eb0b02ae4a6514af:$relative"
    $objectId = git -C $PSScriptRoot rev-parse --verify $spec
    if ($LASTEXITCODE -ne 0) { throw "Missing published object $spec" }
    $lines = git -C $PSScriptRoot show $spec
    if ($LASTEXITCODE -ne 0) { throw "Cannot read $spec" }
    $text = ($lines -join "`n") + "`n"
    $localFile = Join-Path $PSScriptRoot "../../../$relative"
    if ((Test-Path -LiteralPath $localFile) -and
        [IO.File]::ReadAllText($localFile).Replace("`r`n", "`n") -cne $text) {
        throw "Conflicting local reference $Name"
    }
    $path = Join-Path $docs $Name
    [IO.File]::WriteAllText($path, $text, [Text.UTF8Encoding]::new($false))
    $actual = git -C $PSScriptRoot hash-object --no-filters -- $path
    if ($LASTEXITCODE -ne 0 -or $actual -cne $objectId) { throw "Changed bytes for $spec" }
    return $path
}

function Assert-ThrowReceipt([string] $Baseline, [string] $Result) {
    $expected = [IO.File]::ReadAllText($Baseline).Replace("`r`n", "`n")
    $actual = [IO.File]::ReadAllText($Result).Replace("`r`n", "`n")
    if (-not [string]::Equals($actual, $expected, [StringComparison]::Ordinal)) {
        throw "K2 measurements differ. Check $Result"
    }
}

$docs = [IO.Directory]::CreateDirectory((Join-Path $Work 'published-f9')).FullName
$artifacts = Join-Path $Work 'artifacts'
dotnet build "$PSScriptRoot/K2Probe.csproj" -c Release --artifacts-path $artifacts --disable-build-servers `
    -m:1 "-p:K2Source=$Checkout" -p:NuGetAudit=false -p:UseSharedCompilation=false
if ($LASTEXITCODE -ne 0) { throw 'K2 probe build failed' }
$result = Join-Path $Work 'k2.json'
$f5 = Join-Path $PSScriptRoot '../../../docs/r19-root-throw-import/sessions.json'
dotnet "$artifacts/bin/K2Probe/release/BattleCore.Tests.dll" $head $result $f5
if ($LASTEXITCODE -ne 0) { throw 'K2 probe failed' }
$baseline = Join-Path $PSScriptRoot '../../../docs/r19-root-throw-import/k2.json'
Assert-ThrowReceipt $baseline $result
Write-Output 'K2 measurements match the published fixture.'
if ($NormalReceipts) {
    $image = '16AF1097DC69F81DE44A98F2D54F1FCBAB113C5BDBCC92B502DD5933321F492D'
    dotnet "$artifacts/bin/K2Probe/release/BattleCore.Tests.dll" normal $image $NormalReceipts "$Work/k2-normal.json"
    if ($LASTEXITCODE -ne 0) { throw 'K2 normal receipts failed' }
    Assert-ThrowReceipt (Get-PublishedThrowReceipt 'normal-k2.json') "$Work/k2-normal.json"
    Write-Output 'K2 checked 12 normal payments.'
}
if ($RepeatReceipts) {
    $outputFile = Join-Path $Work 'k2-repeat.json'
    dotnet "$artifacts/bin/K2Probe/release/BattleCore.Tests.dll" repeat $head $RepeatReceipts `
        (Get-PublishedThrowReceipt 'repeat-native.json') $outputFile
    if ($LASTEXITCODE -ne 0) { throw 'K2 repeated throw receipts failed' }
    Assert-ThrowReceipt (Get-PublishedThrowReceipt 'repeat-k2.json') $outputFile
    Write-Output 'K2 checked 52 independent F9 payments and 52 replay duplicates.'
}
if ($DashReceipts) {
    $null = Get-PublishedThrowReceipt 'replay.json'
    $null = Get-PublishedThrowReceipt 'dash.json'
    $outputFile = Join-Path $Work 'k2-dash.json'
    dotnet "$artifacts/bin/K2Probe/release/BattleCore.Tests.dll" dash $head $DashReceipts $docs $outputFile
    if ($LASTEXITCODE -ne 0) { throw 'K2 running throw receipts failed' }
    Assert-ThrowReceipt (Get-PublishedThrowReceipt 'dash-k2.json') $outputFile
    Write-Output 'K2 checked 12 running-throw payments including 4 repeat captures.'
}

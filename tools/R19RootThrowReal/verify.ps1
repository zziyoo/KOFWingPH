# Run inside D:/KOF-F6/live. Only a private program and replay logs are written.
$ErrorActionPreference='Stop'
. "$PSScriptRoot/environment.ps1"
$root=(Resolve-Path "$PSScriptRoot/../..").Path
if ($root -ne (Resolve-Path "$w/live").Path) { throw 'Use the isolated F6 checkout.' }
function Invoke-VerifiedTool([string]$Command,[string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Verification failed for $Command $Arguments" }
}
Push-Location $root
try {
    $output="$w/out/verify-$([guid]::NewGuid().ToString('N'))"
    [IO.Directory]::CreateDirectory($output) | Out-Null
    $env:R19_ROOT_THROW_ARCHIVE="$w/private/site/input.zip"
    $env:R19_REAL_PROGRAM="$output/real.json"
    $zip=$env:R19_ROOT_THROW_ARCHIVE
    $image=$env:R19_REAL_PROGRAM
    Invoke-VerifiedTool python @('-m','mugen_importer',$zip,$image,'--root-throw-1500','--hidden')
    Invoke-VerifiedTool python @('tools/MugenImporter/root_throw_real_audit.py',$zip,$image)
    Invoke-VerifiedTool python @('-m','unittest','discover','-s','tools/MugenImporter/tests','-p','test_root_throw_real.py')
    $build="$w/live/build/f6"
    Invoke-VerifiedTool dotnet @('test','tests/BattleCore.Tests','-c','Release','--artifacts-path',$build,'--filter','FullyQualifiedName~R19RealThrow')
    $project='tools/R19RootThrowContracts/Replay'
    Invoke-VerifiedTool dotnet @('build',$project,'-c','Release','--artifacts-path',$build)
    foreach ($mode in 'record','verify') {
        Invoke-VerifiedTool dotnet @("$build/bin/ContractReplay/release/ContractReplay.dll",
            '--image',$image,$mode,$root,"$output/logs")
    }
    Invoke-VerifiedTool python @('tools/R19RootThrowReal/report.py',$image,"$output/logs/sessions.json")
} finally {
    Pop-Location
}

# Same-machine gate. All reference archives, captures and previous TRX files stay private.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Work
)
$Q = 'D:/KOF-Q'
$D8 = 'D:/KOF-D8'
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$w = (New-Item -ItemType Directory -Path $Work).FullName
$logs = (New-Item -ItemType Directory "$w/logs").FullName
function Confirm-Reserve {
    foreach ($dir in $root,$w) {
        if ((Get-Item $dir).PSDrive.Free -lt 3GB) { throw "Below the 3 GiB reserve on $dir" }
    }
}
Confirm-Reserve
Push-Location $root
try {
    . "$Q/env.ps1"
    . "$Q/q3run/inputs.ps1"
    $env:TEMP = $env:TMP = $env:TMPDIR = (New-Item -ItemType Directory "$w/tmp").FullName
    $env:NEWKOF_D13_NATIVE = "$D8/d12/build/d12impact"
    $env:NEWKOF_D13_CHECK = "$logs/oracle"
    $env:NEWKOF_Q3_NATIVE = "$Q/q3run/d/root/build/d12/projection"
    $zips = (Get-ChildItem "$D8/archives/*.zip").FullName
    $tool = "tools/R19E/literal_dispatch"
    $dll = 'core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll'
    $test = 'tests/BattleCore.Tests/BattleCore.Tests.csproj'
    $o2 = 'D:/KOF-O2/history'
    $q3Core = "$Q/q3/$dll"
    if ((Get-FileHash $q3Core).Hash -ne '52E41C5B0C992969DE9CF65E422A29E604378A656C35B3B3D820E74DBBA88E09') {
        throw 'Expected the original Q3 Release assembly for the layout check'
    }
    if ((Get-Item $w).PSDrive.Free -lt 5GB) { throw 'Choose scratch with at least 2 GiB beyond the reserve' }
    New-Item -ItemType Directory -Force build/wall | Out-Null
    if (!(Test-Path build/validation)) {
        New-Item -ItemType Directory "$w/validation" | Out-Null
        New-Item -ItemType Junction build/validation -Target "$w/validation" | Out-Null
    }
    foreach ($p in 'p1','p2') {
        if (!(Test-Path "build/wall/$p")) {
            New-Item -ItemType Junction "build/wall/$p" -Target "$D8/d13/build/wall/$p" | Out-Null
        }
    }
    python -B tools/Q4/clocks.py $env:NEWKOF_D12_NATIVE $env:NEWKOF_Q3_NATIVE --out "$logs/clocks.json"
    python -B "$tool/command_branch_source.py" --archives @zips --capture $env:NEWKOF_D13_NATIVE --out "$logs/source.json" --check docs/r19-root-command-first-hit/source.json *> "$logs/source.log"
    python -B "$tool/command_branch_random.py" --capture $env:NEWKOF_D13_NATIVE --dest $env:NEWKOF_D13_CHECK --check *> "$logs/random.log"
    python -B "$tool/command_branch_edge.py" --capture $env:NEWKOF_D13_NATIVE --dest build/wall --check *> "$logs/wall.log"
    python -B -m unittest discover -s tools/R19E -v *> "$logs/r19e.log"
    python -B tools/R19E/batch_blocker_matrix.py --archives @zips --output "$logs/matrix.csv" *> "$logs/matrix.log"
    Confirm-Reserve
    python -B "$tool/snapshots.py" . --a2 *> "$logs/snapshots.log"
    dotnet test $test -c Release --logger 'trx;LogFileName=core.trx' --results-directory $w *> "$logs/core.log"
    python -B "$tool/command_branch_regression.py" "$D8/d12" --pair "$w/pair-checked" *> "$logs/opt-checked.log"
    Confirm-Reserve
    python -B tools/Q/compare.py --work "$w/old" --reader $dll --program $env:R19_REAL_PROGRAM *> "$logs/old.log"
    python -B tools/Q3/compare.py --work "$w/branches" --reader $dll *> "$logs/branches.log"
    python -B tools/Q4/compare_d13.py --work "$w/d13" --reader $dll *> "$logs/d13.log"
    Confirm-Reserve
    python -B tools/R19RootThrowReal/verify_f9_native.py D:/KOF-F8 D:/KOF-F6 D:/KOF-F8/out/f9 *> "$logs/f9-native.log"
    dotnet build tools/R19RootThrowContracts/Replay -c Release "-p:ArtifactsPath=$w/throws" -v:q
    $probe = "$w/throws/bin/ContractReplay/release/ContractReplay.dll"
    dotnet $probe repeat $env:R19_NORMAL_PROGRAM D:/KOF-F8/out/f9/native "$logs/repeat.json"
    dotnet $probe --image $env:R19_REAL_PROGRAM dash D:/KOF-F8/out/f9/dash/tapes "$logs/dash.json"
    Confirm-Reserve
    dotnet build tools/Q3/Fields -c Release "-p:ArtifactsPath=$w/fields" -v:q
    dotnet "$w/fields/bin/Fields/release/Fields.dll" $q3Core $dll > "$logs/fields.json"
    & "$PSScriptRoot/replay_o2.ps1" -Work "$w/o2" -Reference $o2 *> "$logs/o2.log"
    python -B tools/O2Replay/Audit/compare_k.py "$Q/base" . "$o2/history/record.bin" "$w/raw" *> "$logs/raw.log"
    foreach ($config in 'Debug','Release') {
        Confirm-Reserve
        dotnet build NewKOF.csproj -c $config -v:q *> "$logs/godot-$config.log"
    }
    Confirm-Reserve
    dotnet build NewKOF.csproj -c Debug -v:q -p:NewKofStage3DAcceptance=true -p:NewKofDebugBoxAcceptance=true -p:NewKofPaletteAcceptance=true -p:NewKofHudAcceptance=true -p:NewKofNoAirGuardAcceptance=true *> "$logs/godot-Acceptance.log"
    python -B tools/Q4/check_gates.py --q3 "$Q/q3run/checked.trx" --d13 "$D8/d13/build/reg/core.trx" --work $w --results $logs --out "$w/results.json"
} finally {
    Pop-Location
}

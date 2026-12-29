# Same-machine replay using the existing O2 SDK, Q4 local captures and P imports.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Work,
      [string]$PriorTrx='C:/Users/32360/AppData/Local/Temp/KOFQ4-gates/core.trx')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$prior = (Resolve-Path $PriorTrx).Path
function Confirm-Reserve {
    if ((Get-PSDrive D).Free -lt 3GB) { throw 'D: below 3 GiB' }
}
Confirm-Reserve
if ([IO.Path]::GetPathRoot([IO.Path]::GetFullPath($Work)) -ne 'D:\') { throw 'Use D: for scratch' }
$w = (New-Item -ItemType Directory $Work).FullName
$logs = (New-Item -ItemType Directory "$w/logs").FullName
function Invoke-Checked([string]$Name, [string[]]$Command) {
    Confirm-Reserve
    Write-Host $Name
    python -B tools/Q5/reserve.py @Command *> "$logs/$Name.log"
}
Push-Location $root
try {
    . D:/KOF-Q/env.ps1
    . D:/KOF-Q/q3run/inputs.ps1
    $env:HOME=$env:USERPROFILE=$env:ProgramData="$Q/dotnet"
    $env:TEMP=$env:TMP=$env:TMPDIR=(New-Item -ItemType Directory "$w/tmp").FullName
    $env:NEWKOF_D13_NATIVE='D:/KOF-D8/d12/build/d12impact'
    $env:NEWKOF_D13_CHECK="$logs/oracle"
    $env:NEWKOF_Q3_NATIVE='D:/KOF-Q/q3run/d/root/build/d12/projection'
    $archives=(Get-ChildItem D:/KOF-D8/archives/*.zip).FullName
    $tool='tools/R19E/literal_dispatch'
    $dll='core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll'
    $ref='D:/KOF-O2/history'
    if (Test-Path build/validation) {
        if ((Get-Item build/validation).LinkType) { throw 'Use a local D: build/validation directory' }
    }
    New-Item -ItemType Directory -Force build/wall | Out-Null
    foreach ($seat in 'p1','p2') {
        if (!(Test-Path "build/wall/$seat")) {
            New-Item -ItemType Junction "build/wall/$seat" -Target "D:/KOF-D8/d13/build/wall/$seat" | Out-Null
        }
    }
    # Q4's original launcher checks capacity for the simultaneous N/N2 output files.
    Invoke-Checked o2 @('pwsh','-NoProfile','-File','tools/Q4/replay_o2.ps1','-Work',"$w/o2",'-Reference',$ref)
    Invoke-Checked trajectory @('dotnet','run','--project','tools/Q5/Trajectory','-c','Release','--','.',
        "$ref/history/record.bin","$logs/trajectory.json")
    Invoke-Checked clocks @('python','-B','tools/Q4/clocks.py',$env:NEWKOF_D12_NATIVE,$env:NEWKOF_Q3_NATIVE,
        '--out',"$logs/clocks.json")
    Invoke-Checked source (@('python','-B',"$tool/command_branch_source.py",'--archives') + $archives + @(
        '--capture',$env:NEWKOF_D13_NATIVE,'--out',"$logs/source.json",'--check','docs/r19-root-command-first-hit/source.json'))
    Invoke-Checked random @('python','-B',"$tool/command_branch_random.py",'--capture',$env:NEWKOF_D13_NATIVE,
        '--dest',$env:NEWKOF_D13_CHECK,'--check')
    Invoke-Checked wall @('python','-B',"$tool/command_branch_edge.py",'--capture',$env:NEWKOF_D13_NATIVE,
        '--dest','build/wall','--check')
    Invoke-Checked matrix (@('python','-B','tools/R19E/batch_blocker_matrix.py','--archives') + $archives + @('--output',"$logs/matrix.csv"))
    Invoke-Checked r19e @('python','-B','-m','unittest','discover','-s','tools/R19E','-v')
    Invoke-Checked snapshots @('python','-B',"$tool/snapshots.py",'.','--a2')
    Invoke-Checked core-build @('dotnet','build',$test,'-c','Release','-v:q')
    $parts=[ordered]@{
        legacy='FullyQualifiedName!~.R19'
        shared='FullyQualifiedName~.R19&FullyQualifiedName!~.R19CNative&FullyQualifiedName!~.R19CRoot&FullyQualifiedName!~.R19E&FullyQualifiedName!~.R19F'
        e='FullyQualifiedName~.R19E'
        c='FullyQualifiedName~.R19CNative|FullyQualifiedName~.R19CRoot'
        f='FullyQualifiedName~.R19F&FullyQualifiedName!~.R19F55'
        f55='FullyQualifiedName~.R19F55'
    }
    foreach ($key in $parts.Keys) {
        Invoke-Checked "core-$key" @('dotnet','test',$test,'-c','Release','--no-build','--filter',$parts[$key],
            '--logger',"trx;LogFileName=$key.trx",'--results-directory',"$w/parts")
    }
    Invoke-Checked opt-checked @('python','-B',"$tool/command_branch_regression.py",'D:/KOF-D8/d12','--pair',"$w/pair-checked")
    Invoke-Checked old @('python','-B','tools/Q/compare.py','--work',"$w/checked/old",'--reader',$dll,'--program',$env:R19_REAL_PROGRAM)
    Invoke-Checked branches @('python','-B','tools/Q3/compare.py','--work',"$w/checked/branches",'--reader',$dll)
    Invoke-Checked d13 @('python','-B','tools/Q4/compare_d13.py','--work',"$w/checked/d13",'--reader',$dll)
    Invoke-Checked f9-native @('python','-B','tools/R19RootThrowReal/verify_f9_native.py','D:/KOF-F8','D:/KOF-F6','D:/KOF-F8/out/f9')
    Invoke-Checked throw-build @('dotnet','build','tools/R19RootThrowContracts/Replay','-c','Release',"-p:ArtifactsPath=$w/throws",'-v:q')
    $probe="$w/throws/bin/ContractReplay/release/ContractReplay.dll"
    Invoke-Checked repeat @('dotnet',$probe,'repeat',$env:R19_NORMAL_PROGRAM,'D:/KOF-F8/out/f9/native',"$logs/repeat.json")
    Invoke-Checked dash @('dotnet',$probe,'--image',$env:R19_REAL_PROGRAM,'dash','D:/KOF-F8/out/f9/dash/tapes',"$logs/dash.json")
    Invoke-Checked rollback @('dotnet','run','--project','tests/MechanicsRollback','-c','Release')
    Invoke-Checked imports @('python','-B','tools/Q5/link_imports.py','D:/KOF-P/src')
    $build=@('dotnet','build','NewKOF.csproj','-v:q','-c')
    Invoke-Checked godot-probe ($build + @('Debug','-p:NewKofMechanicsAcceptance=true'))
    foreach ($dir in 'fixed','repeat') {
        $name=if($dir -eq 'fixed'){'fixed'}else{'render-repeat'}
        Invoke-Checked $name @($gd,'--path','.','--audio-driver','Dummy','--fixed-fps','10','--disable-vsync',
            '--rendering-method','gl_compatibility','--rendering-driver','opengl3','--log-file',"$logs/$dir.godot.log",
            'res://tests/GodotHudAcceptance/MechanicsProbe.tscn','--',"--output=$w/$dir")
    }
    Invoke-Checked menu @('python','-B','tools/GodotUiAcceptance/training_menu.py','--godot',$gd,'--out',"$w/menu2")
    foreach ($config in 'Release','ExportRelease') {
        Invoke-Checked "godot-$config" ($build + $config)
    }
    Invoke-Checked godot-Acceptance ($build + @('Debug','-p:NewKofStage3DAcceptance=true',
        '-p:NewKofDebugBoxAcceptance=true','-p:NewKofPaletteAcceptance=true','-p:NewKofHudAcceptance=true',
        '-p:NewKofNoAirGuardAcceptance=true','-p:NewKofMechanicsAcceptance=true'))
    Invoke-Checked godot-Debug ($build + 'Debug')
    Confirm-Reserve
    python -B tools/Q5/check.py --work $w --q4-trx $prior --out "$w/results.json"
} finally {
    Pop-Location
}

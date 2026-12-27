# Same-machine offline replay. Keep all scratch, inputs, TRX and native traces outside the checkout.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Work,
    [ValidateSet('all','birth','common','remaining','verify-remaining','verify-birth','verify-common','compile-common','focused','bodies',
                 'atlas','screens','grid','suite','native','controls','inputs','snapshots','o2','core',
                 'history','render','godot','verify')]
    [string]$Part = 'all',
    [string]$Case,
    [ValidateRange(-1,8)][int]$Batch = -1
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$scratch = [IO.Path]::GetFullPath($Work)
if ([IO.Path]::GetPathRoot($scratch) -ne 'D:\' -or [IO.Path]::GetPathRoot($root) -ne 'D:\' -or
    ($scratch + '\').StartsWith($root + '\',[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use a separate D: work directory'
}
if ($Case -and $Part -notin 'birth','common','remaining','atlas') { throw 'Case applies to native runs or an atlas' }
if ($Batch -ge 0 -and $Part -ne 'suite') { throw 'Batch applies to the importer suite' }

function Confirm-Q7Window {
    if ((Get-PSDrive D).Free -lt 3GB + 160MB) { throw 'D: reserve' }
    # Check the gap between adjacent timed games, not just a single process snapshot.
    $strict = 'D:/KOF-L4/proof/l6-strict'
    if (Test-Path $strict) {
        $recent = [DateTime]::UtcNow.AddSeconds(-90)
        if ((Get-Item $strict).LastWriteTimeUtc -gt $recent -or
            (Get-ChildItem -LiteralPath $strict -Directory | Where-Object LastWriteTimeUtc -gt $recent)) {
            throw 'Recent L6 sampling window'
        }
    }
    foreach ($p in Get-Process -Name 'NewKOF*','Godot*','*Bench*','python*','dotnet*' -ErrorAction SilentlyContinue) {
        if ($p.Path -like 'D:\KOF-L4\*' -or $p.Name -like '*Bench*') { throw 'Concurrent L6 or benchmark process' }
    }
}

function Invoke-Q7Gate([string]$Name, [string[]]$Command) {
    Confirm-Q7Window
    Write-Host $Name
    python -B tools/Q5/reserve.py @Command *> "$logs/$Name.log"
}

function Invoke-Q7Observer([string]$Name, [string]$Module) {
    $argsForProbe = @('python','-B',"tools/Q7/Native/$Module.py",'--work',"$workRoot/$Name",
                      '--engine',$engine,'--libs',"$external/dll",'--archives',$archives)
    if (!$Case) { Invoke-Q7Gate "$Name-build" ($argsForProbe + '--build-only') }
    $cases = python -B -c "import sys;sys.path.insert(0,'tools/Q7/Native');import $Module as m;print(*m.CASES,sep=chr(10))"
    if ($Case -and $Case -cnotin $cases) { throw 'Unknown native case' }
    foreach ($nameOfCase in $cases) {
        if (!$Case -or $Case -ceq $nameOfCase) {
            Invoke-Q7Gate "$Name-$nameOfCase" ($argsForProbe + @('--case',$nameOfCase))
        }
    }
}

Push-Location $root
try {
    Confirm-Q7Window
    . D:/KOF-Q/env.ps1
    $workRoot = (New-Item -Force -ItemType Directory $scratch).FullName
    $logs = (New-Item -Force -ItemType Directory "$workRoot/logs").FullName
    $external = 'D:/KOF-D8'
    $archives = $env:Q7_ARCHIVES = "$external/archives"
    $engine = $env:Q7_IKEMEN = "$external/ikemen"
    $env:TEMP = $env:TMP = $env:TMPDIR = (New-Item -Force -ItemType Directory "$workRoot/tmp").FullName
    $env:HOME = $env:USERPROFILE = $env:ProgramData = "$Q/dotnet"
    $env:GOROOT = "$external/go"
    $env:GOCACHE = "$external/go-cache"
    $env:GOPATH = "$external/gopath"
    $env:GOMODCACHE = "$external/gomod"
    $env:GOTMPDIR = $env:TEMP
    $env:GOTELEMETRY = $env:GOPROXY = $env:GOSUMDB = $env:GOENV = 'off'
    $env:GOMAXPROCS = '1'
    $env:DOTNET_PROCESSOR_COUNT = '2'
    $env:CC = 'gcc'
    $env:CXX = 'g++'
    $env:Path = "D:/KOF-O2/python;$external/go/bin;$external/mingw64/bin;" + $env:Path
    $env:R19_ROOT_THROW_ARCHIVE = 'D:/KOF-F6/private/site/input.zip'
    $env:Q7_EVIDENCE = $proof = "$workRoot/proof"
    $env:Q7_COMMON = $common = "$workRoot/common-products"
    $env:Q7_COMMON_OBSERVED = $observed = "$workRoot/common-observed"
    $flags = @("-p:CustomAfterMicrosoftCommonTargets=$root/tools/Q7/Q7.targets",
               '-p:UseSharedCompilation=false','-maxcpucount:1')
    if ($Part -in 'all','birth') { Invoke-Q7Observer 'birth-native' 'observe' }
    if ($Part -in 'all','verify-birth') {
        Invoke-Q7Gate 'verify-birth' @('python','-B','tools/Q7/Native/verify.py','--work',"$workRoot/birth-native",
                                       '--archives',$archives,'--output',$proof)
    }
    if ($Part -in 'all','common') { Invoke-Q7Observer 'common-native' 'common_probe' }
    if ($Part -in 'all','verify-common') {
        Invoke-Q7Gate 'verify-common' @('python','-B','tools/Q7/Native/verify_common.py','--work',"$workRoot/common-native",
                                        '--archives',$archives,'--output',$observed)
    }
    if ($Part -in 'all','compile-common') {
        Invoke-Q7Gate 'compile-common' @('python','-B','tools/Q7/common.py','--engine',$engine,'--archives',$archives,
                                         '--captures',$observed,'--output',$common)
    }
    if ($Part -in 'all','remaining') { Invoke-Q7Observer 'remaining-native' 'remaining_probe' }
    if ($Part -in 'all','verify-remaining') {
        Invoke-Q7Gate 'verify-remaining' @('python','-B','tools/Q7/Native/verify_remaining.py',
            '--work',"$workRoot/remaining-native",'--archives',$archives,'--output',"$workRoot/remaining.json")
    }
    if ($Part -in 'all','focused') {
        Invoke-Q7Gate 'focused' @('python','-B','-m','unittest','discover','-s','tools/Q7','-p','test_*.py','-v')
    }
    if ($Part -in 'all','bodies') {
        Invoke-Q7Gate 'bodies' (@('dotnet','test','tests/BattleCore.Tests/BattleCore.Tests.csproj','-c','Release',
            '--filter','FullyQualifiedName~.Q7','--logger','trx;LogFileName=q7.trx','--results-directory',$logs) + $flags)
    }
    if ($Part -in 'all','atlas') {
        if ($Case -and $Case -notin '4','1','2','12') { throw 'Unknown ACT atlas case' }
        foreach ($slot in '4','1','2','12') {
            if (!$Case -or $Case -eq $slot) {
                Invoke-Q7Gate "atlas-$slot" @('python','-B','tools/Q7/atlas.py','--work',$proof,'--archives',$archives,
                                              '--slot',$slot)
            }
        }
    }
    if ($Part -in 'all','screens') {
        Invoke-Q7Gate 'screens-build' (@('dotnet','build','NewKOF.csproj','-c','Debug','-v:q') + $flags)
        Invoke-Q7Gate 'screens' @($gd,'--path','.','--audio-driver','Dummy','--fixed-fps','10','--disable-vsync',
                      '--rendering-method','gl_compatibility','--rendering-driver','opengl3','--resolution','240x160',
                      '--position','-10000,-10000','--quit-after','600','--log-file',"$logs/screens.godot.log",
                      'res://tools/Q7/BirthRender.tscn')
        Invoke-Q7Gate 'screens-reset' @('dotnet','build','NewKOF.csproj','-c','Debug','-v:q')
    }
    if ($Part -in 'all','grid') {
        Invoke-Q7Gate 'grid' @('python','-B','tools/Q7/matrix.py','--archives',$archives,'--engine',$engine,
                                '--proof',$proof,'--common-products',$common,'--output',"$workRoot/grid")
    }
    if ($Part -in 'all','suite') {
        $suite = @('python','-B','tools/Q7/importer_suite.py','--work',"$workRoot/suite")
        if ($Batch -lt 0) {
            Invoke-Q7Gate 'suite-inputs' ($suite + @('--original',$repo,'--archives',$archives))
        }
        foreach ($i in 0..8) {
            if ($Batch -lt 0 -or $Batch -eq $i) {
                Invoke-Q7Gate "suite-$i" ($suite + @('--part',"$i"))
            }
        }
        if ($Batch -lt 0 -or $Batch -eq 8) { Invoke-Q7Gate 'suite' $suite }
    }
    foreach ($name in 'native','controls','inputs','core','o2','history','render','godot','snapshots') {
        if (($Part -eq 'all' -and $name -ne 'snapshots') -or $Part -eq $name) {
            Confirm-Q7Window
            pwsh -NoProfile -File tools/Q6/run.ps1 -Work "$workRoot/q6" -Part $name
        }
    }
    if ($Part -in 'all','verify') {
        Confirm-Q7Window
        python -B tools/Q7/accept.py --work $workRoot --out "$workRoot/results.json"
    }
}
finally { Pop-Location }

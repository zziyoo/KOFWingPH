[CmdletBinding()]
param(
    [string]$Tag = "regression-$(Get-Date -Format yyyyMMdd-HHmmss-fff)",
    [switch]$Compact,
    [switch]$MatrixOnly,
    [switch]$RequireIdle
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\rollback_l4_env.ps1"
$project=(Resolve-Path "$PSScriptRoot\..").Path
. "$PSScriptRoot\rollback_l3_load.ps1"
if ($Tag -notmatch '^[a-zA-Z0-9_-]+$') { throw 'Invalid tag' }
$proof = "$root\proof\$Tag"
$dll = "$project\tests\BattleCore.Tests\bin\Release\net8.0\BattleCore.Tests.dll"
if (!(Test-Path -LiteralPath $dll)) { throw 'Build BattleCore.Tests in Release first.' }
New-Item -ItemType Directory -Path $proof | Out-Null
if ($Compact) {
    compact.exe /C $proof | Out-Null
    if ($LASTEXITCODE -or !((Get-Item $proof).Attributes -band [IO.FileAttributes]::Compressed)) {
        throw 'NTFS compression unavailable'
    }
}
$env:NEWKOF_ROLLBACK_TRACE='1'
$env:DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER='1'
$dotnet=(Get-Command dotnet.exe).Source
Start-RollbackSampling $proof
if($RequireIdle -and !(Test-RollbackIdle $proof 'pre')){
    throw 'Busy host before regression'
}
$testArgs=@('vstest',$dll,"--ResultsDirectory:$proof",'--Logger:trx;LogFileName=release.trx')
# Keep the network timing gate independent of external importer subprocesses.
# The complete main suite runs separately, with its private inputs.
if ($MatrixOnly) { $testArgs += '--TestCaseFilter:FullyQualifiedName~RollbackMatrixTests' }
$proc=Start-Process -FilePath $dotnet -ArgumentList $testArgs -WindowStyle Hidden -WorkingDirectory "$project" -PassThru -RedirectStandardOutput "$proof\stdout.log" -RedirectStandardError "$proof\stderr.log"
$own=@{}; $own[$proc.Id]=0L
$deadline=(Get-Date).AddMinutes(8)
try{
    while(!$proc.WaitForExit(1000)){
        if((Get-Date) -gt $deadline){throw 'Regression timeout'}
        $list=@(Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe' OR Name LIKE 'testhost%' OR Name LIKE 'vstest%' OR Name LIKE 'Godot%' OR Name LIKE 'NewKOF%'" -Property Name,ProcessId,ParentProcessId,KernelModeTime,UserModeTime)
        for($i=0;$i -lt 4;$i++){
            foreach($t in $list){
                $key=[int]$t.ProcessId
                if(($key -eq $proc.Id -or $own.ContainsKey([int]$t.ParentProcessId)) -and $t.Name -match '^(dotnet|testhost|vstest)'){
                    $own[$key]=[long]$t.KernelModeTime+[long]$t.UserModeTime
                }
            }
        }
        $foreign=@($list | Where-Object { !$own.ContainsKey([int]$_.ProcessId) })
        $otherG=@($foreign | Where-Object Name -Match '^(Godot|NewKOF)').Count
        $otherD=$foreign.Count-$otherG
        $now=[datetime]::UtcNow
        $ticks=[RollbackLoad]::Read()
        $total=$ticks[1]-$script:cpuTicks[1]
        $cpu=100*(1-($ticks[0]-$script:cpuTicks[0])/$total)
        $used=($own.Values | Measure-Object -Sum).Sum
        $self=100*($used-$script:pairTicks)/$total
        $script:pairTicks=$used
        $script:cpuTicks=$ticks
        [string]::Format([cultureinfo]::InvariantCulture,'{0:o},regression,{1:F2},{2:F2},{3:F2},{4},{5},,,,',$now,$cpu,$self,($cpu-$self),$otherG,$otherD) | Add-Content "$proof\load.csv"
        "$($now.ToString('o')) self=$($own.Keys -join ',') foreign=$($foreign.ProcessId -join ',')" | Add-Content "$proof\ownership.log"
    }
    "vstest exit $($proc.ExitCode); regression background gate $(Test-RollbackIdle $proof 'regression')" | Tee-Object "$proof\result.txt"
    Get-Content "$proof\stdout.log" -Tail 12
    Get-Content "$proof\stderr.log" -Tail 10
    # Keep a one-element array. Splatting a scalar string passes one argument per character.
    $options = @(if ($RequireIdle) { '--require-idle' })
    python.exe -B "$PSScriptRoot\rollback_l4_summary.py" --matrix "$proof\release.trx" --out "$proof\summary" @options
    if ($LASTEXITCODE) { throw 'Matrix audit failed' }
    if($proc.ExitCode -ne 0){throw 'Regression failed'}
}finally{
    if(!$proc.HasExited){$proc.Kill($true); $proc.WaitForExit()}
    $proc.Dispose()
}

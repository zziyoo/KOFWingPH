# Run one graphics pair. A deliberate CPU worker always disqualifies the run as idle.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Candidate,
    [Parameter(Mandatory)][ValidateSet('Idle','Load','Burst')][string]$Mode,
    [string]$Tag = "l7-$(Get-Date -Format yyyyMMdd-HHmmss-fff)",
    [ValidateRange(1024,65534)][int]$Port = 29841
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\rollback_l4_env.ps1"
$project = (Resolve-Path "$PSScriptRoot\..").Path
$exe = (Resolve-Path -LiteralPath $Candidate).Path
if ($Tag -notmatch '^[a-zA-Z0-9_-]+$' -or $project -notlike 'D:\*' -or $exe -notlike 'D:\*') {
    throw 'Choose a simple tag and keep candidate, project and evidence on D:'
}
if ((Get-PSDrive D).Free -lt (3GB+128MB)) { throw 'Space reserve reached' }
$condition = "$root\proof\$Tag"
New-Item -ItemType Directory -Path $condition | Out-Null
Get-FileHash $exe,([IO.Path]::ChangeExtension($exe,'pck')),"$(Split-Path $exe)\data_NewKOF_windows_x86_64\NewKOF*.dll" |
    Export-Csv "$condition\build.csv" -NoTypeInformation
$pair = "$condition\pair"
$options = @{
    Godot=$exe; Exported=$true; Evidence=$pair; Port=$Port; Delay=2; Window=8
    Network=$(if ($Mode -eq 'Burst') {'burst'} else {'clean'})
    Matches=1; Transport='redundant'; Trace=$true; NoShots=$true
    MeasureLoad=$true; ObserveWindows=$true; RequireIdle=($Mode -eq 'Idle')
}
$worker = $null
try {
    if ($Mode -eq 'Load') {
        $workerArgs = @('-B', ('"{0}\rollback_l7_worker.py"' -f $PSScriptRoot), ('"{0}"' -f $condition))
        $worker = Start-Process -FilePath (Get-Command python.exe).Source -ArgumentList $workerArgs -PassThru -WindowStyle Hidden -WorkingDirectory $project -RedirectStandardError "$condition\worker.err"
        Start-Sleep -Seconds 1
        if ($worker.HasExited) { throw 'Load worker stopped before launch' }
    }
    & "$PSScriptRoot\run_rollback_pair.ps1" @options *> "$condition\pair.log"
    if ($worker -and $worker.HasExited) { throw 'Load worker did not span the pair' }
} finally {
    if ($worker) {
        New-Item -ItemType File "$condition\stop" | Out-Null
        if (!$worker.WaitForExit(5000)) { $worker.Kill(); $worker.WaitForExit() }
        $worker.Dispose()
        if (Test-Path -LiteralPath $pair) {
            New-Item -ItemType File "$pair\intentional-load" | Out-Null
        }
    }
}
$audit = @(if ($Mode -eq 'Idle') { '--require-idle' })
python.exe -B "$PSScriptRoot\rollback_l4_summary.py" --out "$condition\summary" --require-post @audit $pair
if ($LASTEXITCODE) { throw 'Pair audit failed' }
python.exe -B "$PSScriptRoot\rollback_l5_clocks.py" --out "$condition\clocks.json" --require-windows $pair
if ($LASTEXITCODE) { throw 'Clock audit failed' }
python.exe -B "$PSScriptRoot\rollback_l7_spans.py" --out "$condition\spans.json" $pair
if ($LASTEXITCODE) { throw 'Timing audit failed' }
Write-Output $condition

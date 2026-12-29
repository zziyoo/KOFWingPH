# Human P1 in a visible window. P2 runs the deterministic input script.
[CmdletBinding()]
param(
    [ValidateRange(0,8)][int]$Delay = 2,
    [ValidateRange(1024,65535)][int]$Port = 29864,
    [string]$Tag = "hands-$(Get-Date -Format yyyyMMdd-HHmmss-fff)",
    [string]$Candidate,
    [switch]$Compact,
    [switch]$DeviceAudio,
    [switch]$ObserveWindows,
    [switch]$RequireIdle
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\rollback_l4_env.ps1"
$project=(Resolve-Path "$PSScriptRoot\..").Path
. "$PSScriptRoot\rollback_l3_load.ps1"
if ($Tag -notmatch '^[a-zA-Z0-9_-]+$') { throw 'Invalid tag' }
$exe = if ($Candidate) { (Resolve-Path -LiteralPath $Candidate).Path } else { "$root\out\candidate\NewKOF.exe" }
$proof = "$root\proof\$Tag"
New-Item -ItemType Directory -Path $proof | Out-Null
if ($Compact) {
    compact.exe /C $proof | Out-Null
    if ($LASTEXITCODE -or !((Get-Item $proof).Attributes -band [IO.FileAttributes]::Compressed)) {
        throw 'NTFS compression unavailable'
    }
}
$sampler = $null
if ($ObserveWindows -and !('RollbackWindowSampler' -as [type])) {
    Add-Type -Path "$PSScriptRoot\RollbackWindowSampler.cs"
}
Start-RollbackSampling $proof
if ($RequireIdle -and !(Test-RollbackIdle $proof 'pre')) { throw "Busy host. Retain $proof" }
$engine = @('--audio-driver','Dummy','--max-fps','60','--resolution','1280x720',
            '--rendering-method','gl_compatibility','--disable-vsync','--log-file')
$game = @('--','--netplay','--net-ip=127.0.0.1',"--net-port=$Port",'--net-trace',
          '--net-no-shots',"--net-proof=$proof","--net-delay=$Delay",'--net-window=8',
          '--net-transport=redundant','--net-form=0','--net-arena=0')
# Only P1 uses the default output device when explicitly requested.
$hostEngine = if ($DeviceAudio) { @('--verbose') + $engine[2..($engine.Length-1)] } else { $engine }
"p1DefaultDevice=$($DeviceAudio.IsPresent) p2Dummy=True" | Set-Content "$proof\audio.txt"
$peers = @()
try {
    $peers += Start-Process -FilePath $exe -WorkingDirectory "$project" -PassThru -WindowStyle Normal -ArgumentList ($hostEngine + "$proof\host.log" + $game + '--net-role=host') -RedirectStandardOutput "$proof\host.out" -RedirectStandardError "$proof\host.err"
    $until = (Get-Date).AddSeconds(80)
    while (!(Test-Path "$proof\p1\frames.csv")) {
        if ($peers[0].HasExited -or (Get-Date) -gt $until) { throw "Host failed. See $proof" }
        Start-Sleep -Milliseconds 150
    }
    $peers += Start-Process -FilePath $exe -WorkingDirectory "$project" -PassThru -WindowStyle Hidden -ArgumentList ($engine + "$proof\join.log" + $game + '--net-role=join' + '--net-auto') -RedirectStandardOutput "$proof\join.out" -RedirectStandardError "$proof\join.err"
    if ($ObserveWindows) { $sampler = [RollbackWindowSampler]::new($proof, $peers[0].Id, $peers[1].Id) }
    $deadline = (Get-Date).AddMinutes(10)
    while (!$peers[0].HasExited -and !$peers[1].HasExited) {
        if ((Get-Date) -gt $deadline) { throw 'Manual trial timed out' }
        Start-Sleep -Milliseconds 250
        Write-RollbackSample $proof $peers
    }
    if (!$peers[1].WaitForExit(8000) -or $peers[1].ExitCode -ne 0) { throw "Incomplete P2. See $proof" }
    # Keep a one-element array. Splatting a scalar string passes one argument per character.
    $options = @(if ($RequireIdle) { '--require-idle' })
    python.exe -B "$PSScriptRoot\rollback_l4_summary.py" --out "$proof\summary" --manual --require-post @options $proof
    if ($LASTEXITCODE) { throw 'Manual validation failed' }
} finally {
    if ($sampler) { $sampler.Dispose() }
    foreach ($peer in $peers) {
        if (!$peer.HasExited -and !$peer.WaitForExit(3000)) { $peer.Kill($true) }
        $peer.Dispose()
    }
}

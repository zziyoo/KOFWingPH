[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Godot,
    [string]$Evidence = "$(Split-Path (Split-Path $PSScriptRoot -Parent) -Parent)\proof\$(Get-Date -Format yyyyMMdd-HHmmss-fff)",
    [ValidateRange(1024,65535)][int]$Port = 27863,
    [ValidateRange(0,8)][int]$Delay = 2,
    [ValidateRange(1,24)][int]$Window = 8,
    [ValidateRange(0,2)][int]$P1 = 0,
    [ValidateRange(0,2)][int]$P2 = 0,
    [ValidateRange(0,1)][int]$Arena = 0,
    [ValidateSet('none','version','manifest','hash','bounds','leave','duplicate','kill')][string]$Fault = 'none',
    [ValidateSet('reliable','redundant')][string]$Transport = 'redundant',
    [ValidateSet('clean','loss','jitter','gap','burst')][string]$Network = 'clean',
    [ValidateRange(1,50)][int]$Matches = 1,
    [switch]$Witness,
    [switch]$Cold,
    [switch]$Exported,
    [switch]$Trace,
    [switch]$KeyProbe,
    [switch]$NoShots,
    [switch]$MeasureLoad,
    [switch]$ObserveWindows,
    [switch]$RequireIdle,
    [string]$Ffmpeg,
    [switch]$Headless,
    [switch]$Build,
    [switch]$Import
)

$ErrorActionPreference = 'Stop'
if ($Exported -and ($Build -or $Import)) { throw 'Build and import require the editor.' }
if ($KeyProbe -and (!$Trace -or $Headless)) { throw 'Key probe requires a traced graphical trial.' }
if ($Network -in 'gap','burst' -and $Transport -ne 'redundant') { throw 'Gap and burst fixtures require redundant inputs.' }
if ($Network -eq 'burst' -and !$Trace) { throw 'Burst requires -Trace to audit actual input recovery.' }
if ($RequireIdle) { $MeasureLoad = $true }
if ($MeasureLoad) { . "$PSScriptRoot\rollback_l3_load.ps1" }
if ($Ffmpeg) {
    if ($Headless) { throw 'Video capture needs a graphical Godot instance.' }
    $Ffmpeg = (Resolve-Path -LiteralPath $Ffmpeg).Path
}
$project = (Resolve-Path "$PSScriptRoot\..").Path
$Godot = (Resolve-Path -LiteralPath $Godot).Path
$Evidence = [IO.Path]::GetFullPath($Evidence)
if ($Evidence -notlike 'D:\*' -or $project -notlike 'D:\*') { throw 'Run in a D: worktree with D: output.' }
if (Test-Path -LiteralPath $Evidence) { throw 'Choose a new evidence directory.' }
New-Item -Type Directory -Path $Evidence | Out-Null
$cache = Join-Path (Split-Path $project -Parent) 'rollback-cache'
$env:TMP = $env:TEMP = $env:TMPDIR = "$cache\tmp"
$env:APPDATA = "$cache\roaming"
$env:LOCALAPPDATA = "$cache\local"
$env:DOTNET_CLI_HOME = "$cache\dotnet"
if ($env:NUGET_PACKAGES -notlike 'D:\*') { $env:NUGET_PACKAGES = "$cache\packages" }
$env:NUGET_HTTP_CACHE_PATH = "$cache\http"
$env:NUGET_PLUGINS_CACHE_PATH = "$cache\plugins"
$env:XDG_CACHE_HOME = "$cache\xdg"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
New-Item -Force -Type Directory -Path $env:TEMP,$env:APPDATA,$env:LOCALAPPDATA,$env:DOTNET_CLI_HOME | Out-Null
if ($Build) {
    dotnet build "$project\NewKOF.csproj" -p:UseSharedCompilation=false
    if ($LASTEXITCODE) { throw 'Build failed' }
}
if ($Import) {
    & $Godot --headless --path $project --import --log-file "$Evidence\import.log"
    if ($LASTEXITCODE) { throw 'Import failed' }
}

function Start-FriendPeer([string]$Role, [int]$Form) {
    $engine = @('--path', ('"' + $project + '"'), '--log-file', ('"' + $Evidence + '\' + $Role + '.log"'),
        '--audio-driver', 'Dummy', '--max-fps', '60')
    if ($Exported) { $engine = $engine[2..($engine.Length - 1)] }
    if ($Headless) { $engine += '--headless' }
    else { $engine += @('--resolution','1280x720','--rendering-method','gl_compatibility','--disable-vsync') }
    if ($VerbosePreference -eq 'Continue') { $engine += '--verbose' }
    $endpoint = if ($Role -eq 'join' -and $Network -ne 'clean') { $Port + 1 } else { $Port }
    $game = @('--','--netplay','--net-auto',"--net-role=$Role","--net-port=$endpoint","--net-delay=$Delay",
        "--net-transport=$Transport","--net-matches=$Matches",
        "--net-window=$Window","--net-form=$Form","--net-arena=$Arena","--net-fault=$Fault",
        ('"--net-proof=' + $Evidence + '"'))
    if ($Witness) { $game += '--net-witness' }
    if ($Cold) { $game += '--net-cold' }
    if ($Trace) { $game += '--net-trace' }
    if ($KeyProbe) { $game += '--net-key-probe' }
    if ($NoShots) { $game += '--net-no-shots' }
    if ($Ffmpeg) { $game += '--net-video' }
    Start-Process -FilePath $Godot -WorkingDirectory $project -WindowStyle Hidden -PassThru -ArgumentList ($engine + $game) -RedirectStandardOutput "$Evidence\$Role.out" -RedirectStandardError "$Evidence\$Role.err"
}

function Write-FriendMovie {
    foreach ($seat in 1,2) {
        $folder = "$Evidence\p$seat\movie"
        $frames = @(Get-ChildItem -LiteralPath $folder -Filter '*.jpg' | Sort-Object Name)
        if ($frames.Count -lt 2) { throw 'No captured video frames.' }
        $list = for ($i = 0; $i -lt $frames.Count; $i++) {
            "file '$($frames[$i].Name)'"
            if ($i + 1 -lt $frames.Count) {
                $seconds = ([long]$frames[$i+1].BaseName - [long]$frames[$i].BaseName) / 1000.0
                'duration ' + $seconds.ToString('F3', [Globalization.CultureInfo]::InvariantCulture)
            }
        }
        $list | Set-Content -Encoding ascii "$folder\frames.txt"
    }
    & $Ffmpeg -nostdin -loglevel error -f concat -safe 1 -i "$Evidence\p1\movie\frames.txt" -f concat -safe 1 -i "$Evidence\p2\movie\frames.txt" -filter_complex '[0:v]fps=15,scale=960:540[a];[1:v]fps=15,scale=960:540[b];[a][b]hstack=inputs=2:shortest=1' -c:v libx264 -crf 17 -pix_fmt yuv420p -movflags +faststart -an "$Evidence\duel.mp4"
    if ($LASTEXITCODE) { throw 'Movie encoding failed.' }
}

$sampler = $null
if ($ObserveWindows -and !('RollbackWindowSampler' -as [type])) {
    Add-Type -Path "$PSScriptRoot\RollbackWindowSampler.cs"
}
$peers = @()
$shaper = $null
Write-Host "Evidence $Evidence"
try {
    if ($MeasureLoad) { Start-RollbackSampling $Evidence }
    if ($RequireIdle -and !(Test-RollbackIdle $Evidence 'pre')) {
        throw 'Busy host before launch. Keep load.csv and retry with a new directory.'
    }
    $peers += Start-FriendPeer 'host' $P1
    $deadline = (Get-Date).AddSeconds(60 + 140 * $Matches)
    do {
        Start-Sleep -Milliseconds 150
        if ($peers[0].HasExited -or (Get-Date) -gt $deadline) { throw 'Host startup failed' }
    } until ((Test-Path "$Evidence\p1\frames.csv") -or
        ((Test-Path "$Evidence\host.log") -and (Select-String -Quiet -SimpleMatch '[LAN] bound' "$Evidence\host.log")))
    if ($Network -ne 'clean') {
        if ($Port -eq 65535) { throw 'Choose a port with a free adjacent loopback port.' }
        $env:PYTHONDONTWRITEBYTECODE = '1'
        $arguments = @('-B', ('"' + $PSScriptRoot + '\rollback_loopback.py"'), $Port, $Network, ('"' + $Evidence + '"'))
        $shaper = Start-Process -FilePath (Get-Command python.exe).Source -WindowStyle Hidden -PassThru -ArgumentList $arguments -RedirectStandardError "$Evidence\shaper.err" -RedirectStandardOutput "$Evidence\shaper.log"
        while (!(Test-Path "$Evidence\shaper.json")) {
            if ($shaper.HasExited -or (Get-Date) -gt $deadline) { throw 'Loopback shaper failed' }
            Start-Sleep -Milliseconds 100
        }
    }
    $peers += Start-FriendPeer 'join' $P2
    if ($ObserveWindows) { $sampler = [RollbackWindowSampler]::new($Evidence, $peers[0].Id, $peers[1].Id) }
    if ($Fault -eq 'kill') {
        do {
            Start-Sleep -Milliseconds 200
            if ($peers[1].HasExited -or (Get-Date) -gt $deadline) { throw 'No game to disconnect.' }
        } until ((Test-Path "$Evidence\p2\kill-ready") -or
            ((Test-Path "$Evidence\join.log") -and (Select-String -Quiet -SimpleMatch '[LAN] ready for process termination' "$Evidence\join.log")))
        $peers[1].Kill($true)
    }
    while (!$peers[0].HasExited -or !$peers[1].HasExited) {
        if ($shaper -and $shaper.HasExited) { throw 'Loopback shaper stopped' }
        if ((Get-Date) -gt $deadline) { throw 'Timeout. See host.log and join.log.' }
        Start-Sleep -Milliseconds 250
        if ($MeasureLoad) { Write-RollbackSample $Evidence $peers }
    }
    if ($shaper) {
        New-Item -Type File -Path "$Evidence\finish" | Out-Null
        if (!$shaper.WaitForExit(5000) -or $shaper.ExitCode -ne 0) { throw 'Loopback shaper did not finish' }
    }
    Get-Content "$Evidence\host.log","$Evidence\join.log" | Select-String -SimpleMatch '[LAN]'
    if ($Fault -in 'none','duplicate') {
        if ($Network -eq 'burst') {
            $burst = (Get-Content -Raw "$Evidence\shaper.json" | ConvertFrom-Json).burst
            if (!$burst.start -or !$burst.end -or !$burst.dropped -or !$burst.hashBlocked) {
                throw 'Burst was not exercised. Check datagrams.csv before comparing recovery.'
            }
        }
        foreach ($peer in $peers) { if ($peer.ExitCode -ne 0) { throw "Peer failed with $($peer.ExitCode)" } }
        $a = Get-FileHash "$Evidence\p1\frames.csv"
        $b = Get-FileHash "$Evidence\p2\frames.csv"
        if ($a.Hash -ne $b.Hash) { throw 'Inputs, hashes or events diverged' }
        foreach ($seat in 1,2) {
            $r = Get-Content -Raw "$Evidence\p$seat\report.json" | ConvertFrom-Json
            $checked = ($r.rounds | Measure-Object -Property verified -Sum).Sum
            if ($r.confirmed -ne $checked -or $r.rounds.Count -lt (2 * $Matches) -or $r.matches -ne $Matches -or $r.profile.hashMs.count -ne $checked -or
                $r.profile.witnessMs.count -ne ([int]$Witness.IsPresent * $checked) -or $r.profile.batchMs.count -ne ($r.rounds | Measure-Object -Property RollbackCount -Sum).Sum -or $r.samples -lt 1) { throw 'Incomplete report' }
            if (!$Headless -and !$NoShots -and !(Test-Path "$Evidence\p$seat\final.png")) { throw 'No Godot screenshot' }
        }
        if ($Ffmpeg) { Write-FriendMovie }
        Write-Host "PASS $checked verified frames per seat, identical CSV $($a.Hash)"
    } else {
        $pattern = switch ($Fault) {
            'version' { 'Incompatible game' }
            'manifest' { 'Manifest mismatch' }
            'hash' { 'Desync at frame 48' }
            'bounds' { 'Out-of-range frame' }
            default { 'Peer (timeout|disconnected|left)' }
        }
        if ($Fault -eq 'leave' -and !(Select-String -Quiet -SimpleMatch '[LAN] local leave' "$Evidence\join.log")) {
            throw 'Joiner did not reach the scripted exit'
        }
        if (!(Select-String -Quiet -Pattern $pattern "$Evidence\host.log") -or
            (Test-Path "$Evidence\p1\report.json")) { throw 'Unexpected fault behavior' }
        Write-Host "PASS rejected $Fault"
    }
    if ($RequireIdle -and !(Test-RollbackIdle $Evidence 'pair')) {
        throw 'Background load during run. Preserve the run separately from idle trials.'
    }
}
finally {
    if ($sampler) { $sampler.Dispose() }
    if ($shaper) { if (!$shaper.HasExited) { $shaper.Kill() }; $shaper.Dispose() }
    foreach ($peer in $peers) { if (!$peer.HasExited) { $peer.Kill($true) }; $peer.Dispose() }
}

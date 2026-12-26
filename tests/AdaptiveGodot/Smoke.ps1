<#
Run after importing and building the .NET Godot project. Only synthetic keyboard
events are used. Each run gets its own D: profile, logs, and disposable recordings.
Example from the repository root:
  ./tests/AdaptiveGodot/Smoke.ps1 -Godot $gd -PlayerOpponent D:\KOF-M\lab\clone.nkai
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Godot,
    [string] $ProjectRoot = (Join-Path $PSScriptRoot '..\..'),
    [string] $OutputRoot = 'D:\KOF-M\tmp\adaptive-godot',
    [string] $PlayerOpponent = 'D:\KOF-M\lab\clone.nkai',
    [string] $SecondModel = 'D:\KOF-M\lab\initial.nkai',
    [string] $FighterId = 'TerryStrongRisingTackle'
)

$ErrorActionPreference = 'Stop'
$Godot = (Resolve-Path -LiteralPath $Godot).Path
$ProjectRoot = (Resolve-Path -LiteralPath $ProjectRoot).Path
$PlayerOpponent = (Resolve-Path -LiteralPath $PlayerOpponent).Path
$SecondModel = (Resolve-Path -LiteralPath $SecondModel).Path
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
foreach ($path in @($ProjectRoot, $PlayerOpponent, $SecondModel, $OutputRoot)) {
    if ([IO.Path]::GetPathRoot($path) -ne 'D:\') { throw 'Use drive D for project, models and test outputs.' }
}
$work = Join-Path $OutputRoot ([guid]::NewGuid().ToString('N'))
$profileDir = Join-Path $work 'roaming\Godot\app_userdata\NewKOF'
$before = $env:APPDATA, $env:LOCALAPPDATA, $env:TEMP, $env:TMP

function Invoke-AdaptiveScenario([string] $Name, [int] $Frames, [string[]] $Options) {
    $log = Join-Path $work "$Name.log"
    $records = Join-Path $work "$Name-records"
    # Dummy rendering can tear down while async texture requests are still in flight.
    $launchArgs = @('--no-preload', "--nkai-fighter=$FighterId", "--nkai-record-dir=$records",
        '--ui-rounds=1', '--ui-round-time=4', "--ui-quit-frame=$Frames") + $Options
    & $Godot --headless --audio-driver Dummy --fixed-fps 60 --path $ProjectRoot --log-file $log -- @launchArgs > "$work\$Name.out" 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Godot failed with exit code $LASTEXITCODE. See $log" }
    $trace = Get-Content -Raw -LiteralPath $log -Encoding utf8
    if ($trace -match '(?im)^\s*(ERROR|SCRIPT ERROR):|Unhandled exception') { throw "Engine error in $log" }
    if ($Name -ne 'record' -and (Test-Path -LiteralPath $records)) { throw "Unexpected data collection in $Name" }
    foreach ($snapshot in $snapshots) {
        if ((Get-FileHash -LiteralPath $snapshot.Path).Hash -ne $snapshot.Hash) {
            throw "Changed a local input or setting in $Name"
        }
    }
    return $trace
}

try {
    $env:APPDATA = Join-Path $work 'roaming'
    $env:LOCALAPPDATA = Join-Path $work 'local'
    $env:TEMP = $env:TMP = Join-Path $work 'tmp'
    New-Item -ItemType Directory -Force -Path $profileDir,$env:LOCALAPPDATA,$env:TMP | Out-Null
    Write-Output "Isolated test output: $work"
    # The legacy bindings fixture also detects accidental startup migration writes.
    $bindings = Join-Path $profileDir 'input_bindings.json'
    $settings = Join-Path $profileDir 'settings.json'
    $bad = Join-Path $work 'truncated.nkai'
    Set-Content -LiteralPath $bindings -Encoding ascii -Value '{"schemaVersion":4,"p1":{"LightPunch":["J"]}}'
    Set-Content -LiteralPath $settings -Encoding ascii -Value '{"language":"en","roundsToWin":1,"maxRounds":1}'
    Set-Content -LiteralPath $bad -Encoding ascii -Value 'NKAI'
    $snapshots = Get-FileHash -LiteralPath $bindings,$settings,$bad,$PlayerOpponent,$SecondModel

    $trace = Invoke-AdaptiveScenario 'invalid' 36 @("--nkai-p2=$bad", '--nkai-record=p1', '--ui-flow-audit')
    if ($trace -notmatch 'Truncated NKAI header' -or $trace -notmatch '"screen":"LocalAi"' -or
        $trace -match '\[MvpScreen\] (Battle|Versus)') { throw 'Invalid package was not rejected in the picker.' }
    Write-Output 'PASS  Truncated package rejected without profile changes or recording.'

    $trace = Invoke-AdaptiveScenario 'ai-seat' 36 @("--nkai-p1=$SecondModel", '--nkai-record=p1')
    if ($trace -notmatch 'Only human seats' -or $trace -notmatch '\[MvpScreen\] LocalAi') {
        throw 'AI seat was incorrectly accepted for player recording.'
    }
    Write-Output 'PASS  AI seat refused as a source of player data.'

    $trace = Invoke-AdaptiveScenario 'record' 730 @(
        "--nkai-p2=$PlayerOpponent", '--nkai-record=p1',
        '--ui-logic-key=20:down:D', '--ui-logic-key=32:down:F7', '--ui-logic-key=33:up:F7',
        '--ui-logic-key=37:down:J', '--ui-logic-key=42:up:J',
        '--ui-logic-key=48:down:F7', '--ui-logic-key=49:up:F7', '--ui-logic-key=55:up:D'
    )
    $files = @(Get-ChildItem -LiteralPath "$work\record-records" -File -Filter '*.nklog')
    if ($files.Count -ne 1 -or $trace -notmatch '\[MvpScreen\] Results' -or
        $trace -notmatch '\[LocalAI\] P1.*Player.*P2.*AI \w+ v\d+') { throw 'Expected one completed player vs model capture.' }
    $data = @(Get-Content -LiteralPath $files[0].FullName -Encoding utf8 | ConvertFrom-Json)
    $rows = $data[1..($data.Count - 1)]
    $starts = @($rows | Where-Object { $_.SegmentStart })
    if ($data[0].Seat -ne 0 -or $data[0].Fighter -ne $FighterId -or $starts.Count -ne 2 -or
        $starts[1].Frame -lt 48 -or ($rows[-1].Frame - $rows[0].Frame + 1 - $rows.Count) -ne 16 -or
        ($rows | Where-Object { ($_.Bits -band 16) -or ($_.Frame -ge 37 -and $_.Frame -le 42) }) -or
        -not ($rows | Where-Object { $_.Bits -band 8 })) { throw 'Unexpected recorded keys or pause interval.' }
    Write-Output 'PASS  Player seat vs model. F7 skipped 16 frames including the synthetic punch.'

    $trace = Invoke-AdaptiveScenario 'auto' 1440 @(
        "--nkai-p1=$SecondModel", "--nkai-p2=$PlayerOpponent",
        '--ui-key=680:down:Enter', '--ui-key=681:up:Enter'
    )
    if (($trace -split '\[MvpScreen\] Results').Count -ne 3 -or $trace -notmatch '\[LocalAI\] Matches 2' -or
        $trace -notmatch '\[LocalAI\] P1.*AI \w+ v\d+.*P2.*AI \w+ v\d+') {
        throw 'Two automatic matches and cumulative statistics expected.'
    }
    Write-Output 'PASS  Two models completed two matches with cumulative statistics and recording off.'
}
finally {
    $env:APPDATA, $env:LOCALAPPDATA, $env:TEMP, $env:TMP = $before
}

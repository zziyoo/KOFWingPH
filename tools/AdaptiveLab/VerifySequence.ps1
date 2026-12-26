# Run from the project root. The player seat is driven exclusively by synthetic UI key events.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Directory,
    [Parameter(Mandatory)] [string] $Godot
)
$ErrorActionPreference = 'Stop'
$work = [IO.Path]::GetFullPath($Directory)
if ([IO.Path]::GetPathRoot($work) -ne 'D:\' -or (Test-Path -LiteralPath $work)) {
    throw 'Choose a new D: directory for this synthetic fixture.'
}
New-Item -ItemType Directory -Path $work | Out-Null
$lab = Join-Path $PSScriptRoot 'bin\Release\net8.0\AdaptiveLab.dll'
function Invoke-SeatFixture([string] $Name, [string[]] $Flags) {
    & $Godot --headless --path . --audio-driver Dummy --fixed-fps 60 --log-file "$work\$Name.log" -- --no-preload --frozen-default-bindings "--nkai-record-dir=$work\records" --ui-rounds=1 --ui-round-time=8 --ui-quit-frame=1080 @Flags *> "$work\$Name.out"
    if ($LASTEXITCODE -ne 0) { throw "Godot failed $Name" }
    $log = Get-Content -LiteralPath "$work\$Name.log" -Raw -Encoding UTF8
    if ($Name -eq 'reject') {
        if ($log -notmatch 'NKAI checksum mismatch' -or $log -match '\[MvpScreen\] Battle') {
            throw 'Invalid model reached a battle or the checksum error was missing.'
        }
    } elseif ($log -notmatch '\[MvpScreen\] Results') { throw "Incomplete fight $Name" }
    return $log
}
foreach ($n in 1..6) {
    $keys = @("--nkai-p2=rule","--nkai-record=p1","--ai-seed=$($n+3456)",
        "--ui-logic-key=12:down:D","--ui-logic-key=$($n+30):up:D",
        "--ui-logic-key=52:down:W","--ui-logic-key=56:up:W")
    $press = 0
    for ($tick=69+$n; $tick -lt 465; $tick+=14+$n) {
        $button = @('K','J','I','U')[$press%4]
        $frames = @(1,2,5,2)[$press%4]
        $keys += @("--ui-logic-key=$($tick):down:$button","--ui-logic-key=$($tick+$frames):up:$button")
        if ($press%3 -eq 0) {
            $keys += @("--ui-logic-key=$($tick-3):down:D","--ui-logic-key=$($tick+4):up:D")
        }
        $press++
    }
    $null = Invoke-SeatFixture "seat$n" $keys
}
& dotnet $lab sequence --lab $work --records records --epochs 8 > "$work\clone.json"
if ($LASTEXITCODE -ne 0) { throw 'Clone failed.' }
$trained = (Get-Content -LiteralPath "$work\clone.json" -Raw | ConvertFrom-Json).data
if (($trained.games -join ',') -ne '4,1,1' -or $trained.results.Count -ne 1) { throw 'Unexpected player split.' }
$checksum = $trained.results[0].Checksum.Substring(0,8)
& dotnet $lab export --lab $work --records records > "$work\export.json"
if ($LASTEXITCODE -ne 0) { throw 'Recording export failed.' }
Copy-Item -LiteralPath "$work\clone.nkai" -Destination "$work\exchange.nkai"
$bytes = [IO.File]::ReadAllBytes("$work\clone.nkai")
$bytes[306] = $bytes[306] -bxor 1
[IO.File]::WriteAllBytes("$work\bad.nkai", $bytes)
$null = Invoke-SeatFixture reject @("--nkai-p2=$work\bad.nkai")
$log = Invoke-SeatFixture mirror @("--nkai-p2=$work\exchange.nkai","--ui-logic-key=40:down:D",
    "--ui-logic-key=65:up:D","--ui-logic-key=72:down:I","--ui-logic-key=75:up:I")
if ($log -notmatch "AI Clone v3 g1 . $checksum" -or
    (Get-ChildItem -LiteralPath "$work\records" -Filter *.nklog).Count -ne 6 -or
    (Get-FileHash -LiteralPath "$work\exchange.nkai").Hash -ne (Get-FileHash -LiteralPath "$work\clone.nkai").Hash) {
    throw 'Unexpected package, extra recording or local changes.'
}
Write-Host "6 synthetic player-seat fights, 4/1/1 split, private export, rejected corruption and mirror with SEQ3 $checksum verified."

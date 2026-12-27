# Run after the Godot Mono Debug build and import, with a fresh D: output directory.
# Only synthetic P1 UI key events are supplied. This never opts in to recording.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Directory,
    [Parameter(Mandatory)] [string] $Godot,
    [Parameter(Mandatory)] [string] $Model,
    [Parameter(Mandatory)] [string] $Opponent,
    [string] $Fighter = 'TerryStrongRisingTackle',
    [int] $Seed = 5566000
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath("$PSScriptRoot\..\..")
$work = [IO.Path]::GetFullPath($Directory)
$Model = [IO.Path]::GetFullPath($Model)
$Opponent = [IO.Path]::GetFullPath($Opponent)
foreach ($path in @($root, $work, $Model, $Opponent)) {
    if ([IO.Path]::GetPathRoot($path) -ne 'D:\') { throw "Expected a D: path for $path" }
}
if (Test-Path -LiteralPath $work) { throw 'Choose a new output directory.' }
if (!(Test-Path -LiteralPath "$root\.godot\mono\temp\bin\Debug\NewKOF.dll") -or
    !(Get-ChildItem -LiteralPath "$root\.godot\imported" -Filter 'NotoSansSC-VF.ttf-*.fontdata' -File -ErrorAction SilentlyContinue)) {
    throw 'Build the Debug game and import resources first.'
}
New-Item -ItemType Directory -Path $work | Out-Null
# Keep game settings, caches and logs independent of a real player profile.
$folders = @{ TEMP="$work\temp"; TMP="$work\temp"; APPDATA="$work\appdata"
    LOCALAPPDATA="$work\local"; XDG_CACHE_HOME="$work\cache" }
New-Item -ItemType Directory -Path ($folders.Values | Sort-Object -Unique) | Out-Null

function Get-ModelTag([string] $Path) {
    # The game's loader performs all validation. Read only the HUD checksum prefix here.
    $file = [IO.File]::OpenRead($Path)
    try {
        if ($file.Length -lt 32 -or $file.Length -gt 1MB) { throw 'Bad local fixture size.' }
        $file.Position = $file.Length - 32
        $tag = New-Object byte[] 4
        if ($file.Read($tag, 0, 4) -ne 4) { throw 'Bad local fixture footer.' }
        return [BitConverter]::ToString($tag).Replace('-', '')
    } finally { $file.Dispose() }
}
$left = Get-ModelTag $Model
$right = Get-ModelTag $Opponent
$before = (Get-FileHash -LiteralPath $Model,$Opponent).Hash -join ','
function Invoke-GameProbe([string] $Name, [int] $Until, [string[]] $Flags, [string] $Frames = '') {
    $engine = @('--headless')
    if ($Frames) {
        $engine = @('--rendering-method','gl_compatibility','--disable-vsync')
        $Flags += @("--ui-shot-dir=$work\$Name","--ui-shot-frames=$Frames",'--ui-initial-window=1280x720')
    }
    if ($Name -ne 'title') { $Flags += "--nkai-record-dir=$work\records" }
    $saved = @{}
    try {
        foreach ($key in $folders.Keys) {
            $saved[$key] = [Environment]::GetEnvironmentVariable($key)
            [Environment]::SetEnvironmentVariable($key, $folders[$key])
        }
        & $Godot --path $root @engine --audio-driver Dummy --fixed-fps 60 --quit-after ($Until+120) `
            --log-file "$work\$Name.log" -- --no-preload --frozen-default-bindings "--ui-quit-frame=$Until" @Flags *> "$work\$Name.out"
        if ($LASTEXITCODE -ne 0) { throw "Godot failed $Name ($LASTEXITCODE)." }
    } finally {
        foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key]) }
    }
    $log = Get-Content -LiteralPath "$work\$Name.log" -Raw -Encoding UTF8
    if ($log -match '(?m)^\s*(?:SCRIPT )?ERROR:|Unhandled exception|\[F7\]' -or (Test-Path -LiteralPath "$work\records")) {
        throw "Engine error or unexpected recording state. Inspect $work\$Name.log."
    }
    if ($Frames) {
        foreach ($frame in $Frames.Split(',')) {
            $pattern = 'ui-{0:D5}*.png' -f [int] $frame
            $hits = @(Get-ChildItem -LiteralPath "$work\$Name" -Filter $pattern -File)
            if ($log -notmatch "\[UiCapture\] frame=$frame .* result=Ok" -or $hits.Count -ne 1 -or $hits[0].Length -lt 1024) {
                throw "Missing screenshot in $Name at frame $frame."
            }
        }
    }
    return $log
}

$title = Invoke-GameProbe title 60 @()
if ($title -notmatch '\[MvpScreen\] Title' -or $title -match '\[LocalAI\]| LocalAi\b| Battle\b') {
    throw 'Unexpected game entry without local AI arguments.'
}
$menu = Invoke-GameProbe menu 70 @('--nkai') '40'
if ($menu -notmatch '\[MvpScreen\] LocalAi' -or $menu -match '\[LocalAI\]|\[MvpScreen\] Battle') {
    throw 'The local menu started a match or reported a problem.'
}
# Invalid input must stay in the chooser. The 8-byte header has an unsupported version.
[IO.File]::WriteAllBytes("$work\invalid.nkai", [byte[]](78,75,65,73,255,255,0,0))
$reject = Invoke-GameProbe reject 60 @("--nkai-p2=$work\invalid.nkai")
if ($reject -notmatch 'Unsupported NKAI version' -or $reject -notmatch '\[MvpScreen\] LocalAi' -or
    $reject -match '\[MvpScreen\] (Versus|Battle)') { throw 'Unexpected handling of unsupported NKAI.' }

$common = @("--nkai-fighter=$Fighter","--ai-seed=$Seed",'--ui-rounds=1','--ui-round-time=30','--ui-flow-audit')
$player = (Get-Content -LiteralPath "$root\data\localization\zh_CN.json" -Raw -Encoding UTF8 | ConvertFrom-Json).'nkai.player'
$scenes = @(
    @{ Name='mirror'; P1="(?:Player|$([regex]::Escape($player)))"; P2=$left; Flags=@("--nkai-p2=$Model",
        '--ui-logic-key=34:down:D','--ui-logic-key=70:up:D','--ui-logic-key=74:down:K','--ui-logic-key=76:up:K') }
    @{ Name='duel'; P1="AI [^|]+ $left"; P2=$right; Flags=@("--nkai-p1=$Model","--nkai-p2=$Opponent") }
)
foreach ($scene in $scenes) {
    $name = $scene.Name
    $log = Invoke-GameProbe $name 2640 ($common + $scene.Flags) '360,466,2580'
    if ($log -notmatch "\[LocalAI\] P1 .* / +$($scene.P1) \| P2 .* / +AI .+ $($scene.P2)\s*[\r\n]" -or
        $log -notmatch '\[MvpScreen\] Battle' -or $log -notmatch '\[MvpScreen\] Results') {
        throw "Wrong seats, package or incomplete match in $name."
    }
    if ($name -eq 'mirror' -and ($log -notmatch 'target=34 key=D down' -or $log -notmatch 'target=76 key=K up')) {
        throw 'The simulated player key sequence was not delivered.'
    }
    $states = [regex]::Matches($log, '(?m)^\[FlowAudit\] (.+)$') |
        ForEach-Object { $_.Groups[1].Value | ConvertFrom-Json }
    $fight = $states | Where-Object { $_.screen -eq 'Battle' -and $_.logic -gt 100 } | Select-Object -First 1
    $result = $states | Where-Object { $_.screen -eq 'Results' } | Select-Object -First 1
    if (!$fight -or $fight.p1 -ne $Fighter -or $fight.p2 -ne $Fighter -or $fight.mode -ne 'Duel' -or
        !$result -or $result.render -gt 2580) { throw "Unexpected mirror or missing result in $name." }
    Write-Host "$name $Fighter $($result.reason) wins $($result.wins1)-$($result.wins2)"
}
if (((Get-FileHash -LiteralPath $Model,$Opponent).Hash -join ',') -ne $before -or
    (Get-ChildItem -LiteralPath $work -Filter '*.nklog' -File -Recurse)) {
    throw 'Unexpected model write or recording.'
}
Write-Host "Verified title, opt-in menu, rejected version, synthetic P1 vs $left and $left vs $right. No recording."

# For a built, imported test checkout with the authorized local fighter packs.
param(
    [Parameter(Mandatory)][string]$Godot,
    [Parameter(Mandatory)][string]$Output,
    [string]$Project = "$PSScriptRoot/../..",
    [ValidateSet('forward_plus', 'gl_compatibility')][string]$Renderer = 'forward_plus',
    [ValidateSet('wave','guard','burn','reverse','repeat','super','next')][string]$Scenario = 'wave',
    [string]$Config,
    [string]$Stage,
    [switch]$ReduceFlashes
)
$ErrorActionPreference = 'Stop'
$Project = (Resolve-Path -LiteralPath $Project).Path
$Output = [IO.Path]::GetFullPath($Output)
if ($Output.StartsWith($Project + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
    $Output -eq $Project) { throw 'Choose a local output directory outside the repository.' }
$env:APPDATA = "$Output/profile"
$null = New-Item -ItemType Directory -Force $env:APPDATA
$frames = 40..81
$steps = '10:down:S','13:down:D','16:up:S','17:down:J','21:up:D','21:up:J'
$end = 485
$extra = @()
switch ($Scenario) {
    'wave'    { $steps += '84:down:D','115:up:D','116:down:K','120:up:K' }
    'guard'   { $steps += '39:down:Right','65:up:Right' }
    'burn'    { $steps = '10:down:S','13:down:A','16:up:S','17:down:K','21:up:A','21:up:K' }
    'reverse' { $steps = '10:down:Down','13:down:Left','16:up:Down','17:down:Comma','21:up:Left','21:up:Comma' }
    'repeat'  {
        $steps += '74:down:D','97:up:D','105:down:S','108:down:D','111:up:S','112:down:J','116:up:D','116:up:J'
        $frames += 135..175
    }
    'super'   {
        $steps = '15:down:Period','18:up:Period','19:down:S','22:up:S','22:down:A','25:up:A','25:down:D','25:down:J','29:up:D','29:up:J'
        $extra += '--power=3000','--super-pause-audit'
        $frames = 18..90
    }
    'next'    {
        $extra += '--hp=1','--ui-shot-frames=405,530,590,636,651,680,699'
        $end = 820
    }
}
if ($Stage) { $extra += "--ui-auto-stage=$Stage"; $end += 505 }
if ($Config) { $extra += "--combat-visuals=$((Resolve-Path -LiteralPath $Config).Path)" }
if ($ReduceFlashes) { $extra += '--reduce-combat-flashes' }
$arguments = @('--path',$Project,'--rendering-method',$Renderer,'--fixed-fps','60','--audio-driver','Dummy',
    '--log-file',"$Output/engine.log",'--','--combat-visual-audit','--visual-audit',"--ui-shot-dir=$Output",
    '--ui-initial-window=1280x720','--ui-logic',"--ui-quit-frame=$end",'--ui-auto-start=duel',
    '--ui-p2-default',"--ui-shot-logic=$($frames -join ',')")
foreach ($step in $steps) { $extra += "--ui-logic-key=$step" }
& $Godot @arguments @extra *> "$Output/output.log"
if ($LASTEXITCODE) { throw "Godot exited with $LASTEXITCODE" }
$lines = Get-Content -LiteralPath "$Output/output.log"
if (-not ($lines -match '^\[VisualAudit\]') -or ($lines -match 'ERROR:|sidecar ignored') -or
    ($Config -and -not ($lines -match '^\[CombatVisual\]')) -or
    ($Stage -like 'stage3d-*' -and -not ($lines -match '^\[Stage3D\] id='))) {
    throw "Incomplete capture. Check $Output/output.log"
}

param(
    [Parameter(Mandatory)][string]$Godot,
    [Parameter(Mandatory)][string]$Output,
    [string[]]$Stage = @('wing-twin-dragon-tower','stage3d-alley','stage3d-forest','stage3d-third-heights'),
    [string[]]$Method = @('forward_plus','gl_compatibility'),
    [string[]]$Mode = @('control','ember','reduced')
)
$ErrorActionPreference = 'Stop'
foreach ($api in $Method) {
    $driver = if ($api -eq 'forward_plus') { 'vulkan' } else { 'opengl3' }
    foreach ($map in $Stage) {
        foreach ($pass in $Mode) {
            $dir = Join-Path $Output $api $map $pass
            if (Test-Path -LiteralPath $dir) { throw "Supply a fresh directory for $dir" }
            $dir = (New-Item -ItemType Directory -Path $dir).FullName
            $options = @('--path','.', '--audio-driver','Dummy','--rendering-method',$api,'--rendering-driver',$driver,
                '--disable-vsync','--log-file',"$dir/engine.log",'--fixed-fps','60',
                'res://tests/GodotHudAcceptance/Task4FxProbe.tscn','--','--ui-auto-start=pvp',
                "--ui-auto-stage=$map","--ui-shot-dir=$dir",'--ui-rounds=2','--ui-round-time=99',
                '--ui-p2-default','--power=1000','--hp=120','--ui-initial-window=1280x720')
            if ($pass -eq 'control') { $options += '--fx-control' }
            else { $options += '--combat-visuals=res://tests/CombatVisuals/ember.json' }
            if ($pass -eq 'reduced') { $options += '--reduce-combat-flashes' }
            Write-Output "$(Get-Date -Format T) $api $map $pass"
            & $Godot @options *> "$dir/output.txt"
            if ($LASTEXITCODE -or !(Test-Path "$dir/trace.json") -or
                (Get-ChildItem -LiteralPath $dir -Filter *.png).Count -ne 19 -or
                (Select-String -Path "$dir/output.txt" -Pattern 'ERROR:|Exception:|sidecar ignored|using 2D fallback')) {
                Get-Content "$dir/output.txt" -Tail 25
                throw "Capture failed at $dir"
            }
        }
    }
}

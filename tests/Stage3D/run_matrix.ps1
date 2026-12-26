param([Parameter(Mandatory)][string]$Godot, [Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$stages = @('wing-twin-dragon-tower','stage3d-alley','stage3d-forest','stage3d-third-heights')
foreach ($method in 'forward_plus','gl_compatibility') {
    $root = Join-Path $Output $method
    $driver = if ($method -eq 'forward_plus') { 'vulkan' } else { 'opengl3' }
    $engine = @('--path','.','--audio-driver','Dummy','--rendering-method',$method,'--rendering-driver',$driver,'--disable-vsync')
    foreach ($job in @('combat','blend','motion','contracts') + $stages) {
        $dir = Join-Path $root $job
        if(Test-Path $dir){throw "Use a fresh directory for $job"}
        New-Item -ItemType Directory $dir | Out-Null
        $env:COMBAT_OUTPUT = $dir
        [string[]]$case = switch ($job) {
            'combat' { 'res://tests/CombatVisuals/Probe.tscn' }
            'blend' { 'res://tests/CombatBlend/BlendProbe.tscn','--',"--blend-report=$dir" }
            'motion' { 'res://tests/Stage3D/StageMotionProbe.tscn','--','--motion-stage=stage3d-third-heights',"--motion-log=$dir/motion.json" }
            'contracts' { 'res://tests/Stage3D/StageContracts.tscn' }
            default {
                '--fixed-fps','60','res://tests/Stage3D/Stage3DProbe.tscn','--','--ui-auto-start=pvp',"--ui-auto-stage=$job","--ui-shot-dir=$dir",
                    '--ui-rounds=2','--ui-round-time=99','--power=1000','--trace-frames','--probe-buffer','--ui-initial-window=1280x720'
                if ($job -like 'stage3d-*') { '--expect-3d' }
            }
        }
        Write-Output "Running $method $job"
        & $Godot @engine --log-file "$dir/engine.log" @case *> "$dir/output.txt"
        Write-Output "$method $job exit=$LASTEXITCODE"
        if($LASTEXITCODE){ Get-Content "$dir/output.txt" -Tail 14; throw "$method $job" }
    }
    $folders = $stages | ForEach-Object { Join-Path $root $_ }
    python tests/Stage3D/compare.py @folders --output "$root/comparison.json"
    if($LASTEXITCODE){throw "$method frame comparison failed"}
}

param([Parameter(Mandatory)][string]$Godot, [Parameter(Mandatory)][string]$Output)
$ErrorActionPreference = 'Stop'
foreach ($method in 'gl_compatibility','forward_plus') {
    $driver = if ($method -eq 'forward_plus') { 'vulkan' } else { 'opengl3' }
    foreach ($color in 'black','white') {
        $dir = Join-Path $Output $method $color
        if(Test-Path $dir){throw "Use a new output path for $dir"}
        New-Item -ItemType Directory $dir | Out-Null
        Write-Output "$method $color"
        $options = @('--path','.','--audio-driver','Dummy','--rendering-method',$method,'--rendering-driver',$driver,
            '--disable-vsync','--log-file',"$dir/engine.log",'--fixed-fps','60','--script','res://tests/Stage3D/lighting_matte.gd',
            '--','--ui-auto-start=pvp','--ui-auto-stage=stage3d-forest',"--ui-shot-dir=$dir",
            '--ui-rounds=2','--ui-round-time=99','--power=1000','--probe-buffer','--ui-initial-window=1280x720',
            '--expect-3d','--lighting-captures')
        if ($color -eq 'white') { $options += '--white-matte' }
        & $Godot @options *> "$dir/output.txt"
        if($LASTEXITCODE -or !(Test-Path "$dir/views.json")) {
            Get-Content "$dir/output.txt" -Tail 20
            throw "$dir failed"
        }
    }
}

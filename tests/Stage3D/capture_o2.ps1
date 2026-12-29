param([Parameter(Mandatory)][string]$Godot, [Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
foreach ($method in 'forward_plus','gl_compatibility') {
    $driver = if ($method -eq 'forward_plus') { 'vulkan' } else { 'opengl3' }
    foreach ($quality in 'high','low') {
        foreach ($stage in 'stage3d-alley','stage3d-forest') {
            $dir = Join-Path $Output $method $quality $stage
            if(Test-Path $dir){throw "Supply a new folder for $dir"}
            New-Item -ItemType Directory $dir | Out-Null
            $options = @('--path','.','--audio-driver','Dummy','--rendering-method',$method,'--rendering-driver',$driver,
                '--disable-vsync','--log-file',"$dir/engine.log",'--fixed-fps','60','res://tests/Stage3D/Stage3DProbe.tscn',
                '--','--ui-auto-start=pvp',"--ui-auto-stage=$stage","--ui-shot-dir=$dir",
                '--ui-rounds=2','--ui-round-time=99','--power=1000','--probe-buffer','--ui-initial-window=1280x720',
                '--expect-3d','--lighting-captures')
            if ($quality -eq 'low') { $options += '--stage3d-low' }
            Write-Output "$(Get-Date -Format T) $method $quality $stage"
            & $Godot @options *> "$dir/output.txt"
            if($LASTEXITCODE -or !(Test-Path "$dir/views.json")) {
                Get-Content "$dir/output.txt" -Tail 20
                throw "$dir failed"
            }
        }
    }
}

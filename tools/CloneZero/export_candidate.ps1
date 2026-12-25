param(
    [Parameter(Mandatory=$true)][string]$Godot,
    [Parameter(Mandatory=$true)][string]$OutputDirectory
)
$ErrorActionPreference = 'Continue'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$candidatePath = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $candidatePath) {
    $leaf = Split-Path $candidatePath -Leaf
    if ($leaf -in @('windows','windows-rollback')) { throw 'Protected directory.' }
    $resolved = (Resolve-Path -LiteralPath $candidatePath).Path
    if ($resolved -eq $projectRoot -or $resolved.Length -lt 10) { throw 'Unsafe staging path.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
foreach ($color in @('blue-violet','red','gold')) {
    if (!(Test-Path -LiteralPath "$projectRoot/data/effects/kofxi-super-sparks/$color.png")) {
        throw "Missing approved $color texture."
    }
}
New-Item -ItemType Directory -Path $candidatePath | Out-Null

function Test-GodotMarker([string]$logPath, [string]$pattern) {
    if (-not (Test-Path -LiteralPath $logPath)) { return $false }
    $text = Get-Content -LiteralPath $logPath -Raw -ErrorAction SilentlyContinue
    if (-not $text) { return $false }
    $esc = [char]27
    $clean = $text -replace ([regex]::Escape($esc) + '\[[0-9;]*m'), ''
    return ($clean -match $pattern)
}

function Invoke-GodotLogged([string]$logPath, [string[]]$arguments, [string]$donePattern, [int]$timeoutSeconds) {
    $errLog = "$logPath.err"
    $proc = Start-Process -FilePath $Godot -ArgumentList $arguments -PassThru -RedirectStandardOutput $logPath -RedirectStandardError $errLog -WindowStyle Hidden
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    $done = $false
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        if (Test-GodotMarker $logPath $donePattern) { $done = $true; break }
        if ($proc.HasExited) { break }
    }
    if (-not $done -and (Test-GodotMarker $logPath $donePattern)) { $done = $true }
    Start-Sleep -Milliseconds 1500
    if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
    return $done
}

$importOk = Invoke-GodotLogged "$candidatePath/import.log" @('--headless','--editor','--path',$projectRoot,'--import') '\[ DONE \] loading_editor_layout' 600
if (-not $importOk) { throw 'Godot import did not reach completion marker.' }
$exportOk = Invoke-GodotLogged "$candidatePath/export.log" @('--headless','--path',$projectRoot,'--export-release','"Windows Desktop"',"$candidatePath/NewKOF.exe",'--quit') '\[ DONE \] savepack' 900
if (-not $exportOk -or -not (Test-Path -LiteralPath "$candidatePath/NewKOF.pck") -or -not (Test-Path -LiteralPath "$candidatePath/NewKOF.exe")) {
    throw 'Godot export did not produce NewKOF.exe/NewKOF.pck.'
}
python "$projectRoot/tools/check_windows_package.py" $candidatePath --source $projectRoot --report "$candidatePath/resource-verification.json"
if ($LASTEXITCODE -ne 0) { throw 'Exported resource verification failed.' }
Write-Output "Verified staging candidate: $candidatePath/NewKOF.exe"

# PowerShell 7. Offline synthetic trials only. No recording or activation.
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Directory,
    [Parameter(Mandatory)] [string] $Archive,
    [ValidateRange(1,16)] [int] $Workers = 6
)
$ErrorActionPreference = 'Stop'
$lab = Join-Path $PSScriptRoot 'bin\Release\net8.0\AdaptiveLab.dll'
$Directory = [IO.Path]::GetFullPath($Directory)
$Archive = (Resolve-Path -LiteralPath $Archive).Path
if ([IO.Path]::GetPathRoot($Directory) -ne 'D:\' -or [IO.Path]::GetPathRoot($Archive) -ne 'D:\' -or
    (Test-Path -LiteralPath $Directory)) { throw 'Use a fresh directory and local references on D:.' }

function Assert-Reference([string] $File, [string] $Hash) {
    if ((Get-FileHash -LiteralPath $File).Hash -ne $Hash) { throw "Wrong original package $File" }
}
$champion = "$Archive\models\active.nkai"
$sha = '59DA7E572FB664DB9366337E5D0F5C157C9F9B0018D7AF1743EB3B2EDF39474A'
$frozen = @(
    @("$Archive\experiment\train14\spacing.nkai", '1B44DC8E00D977EE6D7CF2BD2C568A798C9991F0933E2806012EDFB62B988C6E'),
    @("$Archive\experiment\train15\spacing.nkai", '3C5210FD782ABA432A2F3625D83D8EB0CAFB9CFD1E2A9E829D1C5CAE40280CC2'),
    @("$Archive\round5\train25\timing.nkai", '00DD1A77F1AD1BED795AA7FEAB2C6C0210AEFC64B0D43ACECC7B323DFE6AAAAB'),
    @("$Archive\round5\train26\timing.nkai", '770022A84A1BFAD6E8BFA2756B0FAF8B8750E01025237A1B97F41D8EA3BEB085')
)
Assert-Reference $champion $sha
foreach ($ref in $frozen) { Assert-Reference $ref[0] $ref[1] }
$logs = Join-Path $Directory logs
New-Item -ItemType Directory -Path $logs | Out-Null
function Invoke-FollowLab([string] $Task, [int] $Series, [string[]] $Flags, [string] $Tag='') {
    $output = "$logs\$Task$Tag-$init.json"
    & dotnet $lab $Task --lab $run --series $Series --seconds 30 --workers $Workers @Flags > $output
    if ($LASTEXITCODE -ne 0) { throw "Failed $Task in $run" }
    Write-Host "$Task$Tag-$init complete"
}
# Freeze both sets of fits before any independent challenge.
foreach ($i in 0,1) {
    $init = @(901,2901)[$i]
    $run = Join-Path $Directory "train$init"
    New-Item -ItemType Directory -Path $run | Out-Null
    Copy-Item -LiteralPath $champion -Destination "$run\active.nkai"
    Invoke-FollowLab follow 40 @('--games','240','--epochs','18','--init',"$init",'--shuffle',@(465,2465)[$i])
}
foreach ($i in 0,1) {
    $init = @(901,2901)[$i]
    $run = Join-Path $Directory "train$init"
    Invoke-FollowLab pressure 45 @('--pairs','12','--frozen4',$frozen[$i][0],'--frozen5',$frozen[2+$i][0])
    foreach ($arm in 'follow','follow-old','follow-new') {
        Invoke-FollowLab gate 1 @('--candidate',"$arm.nkai",'--check-only','1') "-$arm"
    }
    Invoke-FollowLab league 45 @('--a','follow.nkai','--b','follow-new.nkai','--pairs','12','--replay','offline.nkreplay')
    Invoke-FollowLab replay 45 @('--file','offline.nkreplay')
    Assert-Reference "$run\active.nkai" $sha
}
Assert-Reference $champion $sha
foreach ($ref in $frozen) { Assert-Reference $ref[0] $ref[1] }
& python -B "$PSScriptRoot\follow_report.py" $logs "$Directory\summary"
if ($LASTEXITCODE -ne 0) { throw 'Summary failed.' }

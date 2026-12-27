# One serial lane. Never count a failed preflight or a rejected run as an idle result.
[CmdletBinding()]
param(
    [ValidateSet('Grid','Soak','Baseline','Probe','Gap','Witness','Duplicate','Reject','Hands')][string]$Suite='Baseline',
    [string]$Candidate='D:\KOF-L4\out\spaced\NewKOF.exe',
    [string]$Tag="l5-$(Get-Date -Format yyyyMMdd-HHmmss-fff)",
    [switch]$ObserveWindows,
    [switch]$Compact,
    [ValidateRange(1,120)][int]$WaitMinutes=45,
    [ValidateRange(1024,65534)][int]$Port=29762
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\rollback_l4_env.ps1"
if ($Tag -notmatch '^[a-zA-Z0-9_-]+$' -or $Candidate -notlike 'D:\*') { throw 'Check tag or D: path' }
$base="$root\proof\$Tag"
New-Item -ItemType Directory -Path $base | Out-Null
if ($Compact) {
    # Set inheritance on this new, empty directory only. Never recompress old captures.
    compact.exe /C $base | Out-Null
    if ($LASTEXITCODE -or !((Get-Item $base).Attributes -band [IO.FileAttributes]::Compressed)) {
        throw 'NTFS compression unavailable. Stop before sampling.'
    }
}
Get-FileHash $Candidate,([IO.Path]::ChangeExtension($Candidate,'pck')),"$(Split-Path $Candidate)\data_NewKOF_windows_x86_64\NewKOF*.dll" | Export-Csv "$base\build.csv"
function Wait-IdleSlot([datetime]$Until) {
    while ((Get-Date) -lt $Until) {
        $free=[IO.DriveInfo]::new('D').AvailableFreeSpace
        if ($free -lt (1GB+64MB) -or (!$Compact -and $free -lt (3GB+64MB))) {
            throw 'D: space reserve hit. Keep the capture and stop.'
        }
        # A quiet process list only allows starting the real L4 preflight.
        if (!(Get-Process 'dotnet','testhost*','Godot*','NewKOF' -ErrorAction SilentlyContinue)) {return}
        Start-Sleep -Seconds 10
    }
    throw 'Timed out waiting for an idle preflight. Preserve this lane.'
}

function Confirm-WindowTrace([string]$EvidencePath) {
    if (!$ObserveWindows) { return }
    python.exe -B "$PSScriptRoot\rollback_l5_clocks.py" --require-windows --out "$EvidencePath\clocks.json" $EvidencePath >> "$EvidencePath.log"
    if ($LASTEXITCODE) {throw "Window observation failed: $EvidencePath"}
}

function Invoke-IdlePair([string]$Group,[string]$Link,[int]$Delay=2,[int]$Count=1,[string]$Fault='none') {
    $deadline=(Get-Date).AddMinutes($WaitMinutes)
    for ($i=1; ; $i++) {
        $name="$Tag-$i-$Group-$Link-$Delay-$fault"
        $path="$base\$name"
        Wait-IdleSlot $deadline
        "$(Get-Date -Format o) start $name free=$((Get-PSDrive D).Free)" | Tee-Object "$base\progress.log" -Append
        $options=@{
            Godot=$Candidate; Exported=$true; Evidence=$path; Port=$Port
            Delay=$Delay; Window=8; Network=$Link; Matches=$Count; Transport='redundant'
            ObserveWindows=$ObserveWindows.IsPresent; Trace=$true; NoShots=$true; RequireIdle=$true; Fault=$fault
            KeyProbe=($Group -eq 'Probe'); Witness=($Group -eq 'Witness')
        }
        try {
            & "$PSScriptRoot\run_rollback_pair.ps1" @options *> "$path.log"
        } catch {
            $msg=$_.Exception.Message
            $msg | Add-Content "$path.log"
            "$(Get-Date -Format o) rejected $name $msg" | Tee-Object "$base\progress.log" -Append
            if ($msg -like 'Background load during run*') {
                if ($Group -eq 'Reject') {
                    # A fast rejection often ends before eight samples. Keep the functional
                    # outcome, without counting this as an idle performance measurement.
                    if (!(Select-String -Path "$path.log" -SimpleMatch "PASS rejected $Fault" -Quiet)) {throw}
                    $path | Add-Content "$base\functional-only.txt"
                    return
                }
                python.exe -B "$PSScriptRoot\rollback_l4_summary.py" --out "$path\rejected" --require-post $path >> "$path.log"
                if ($LASTEXITCODE) {throw "Rejected run also failed validation: $name"}
            } elseif ($msg -notlike 'Busy host before launch*') {throw}
            if ((Get-Date) -gt $deadline) {throw "Idle timeout on $name"}
            Start-Sleep -Seconds 12
            continue
        }
        if ($Group -eq 'Reject') {
            $path | Add-Content "$base\fault-idle.txt"
            return
        }
        python.exe -B "$PSScriptRoot\rollback_l4_summary.py" --out "$path\summary" --require-idle --require-post $path >> "$path.log"
        if ($LASTEXITCODE) {throw "Audit failed: $name"}
        Confirm-WindowTrace $path
        $path | Add-Content "$base\accepted.txt"
        "$(Get-Date -Format o) pass $name" | Tee-Object "$base\progress.log" -Append
        return
    }
}
if ($Suite -in 'Grid','Baseline') {
    foreach ($d in 2,0,4) {Invoke-IdlePair Grid clean $d}
    foreach ($d in 4,2,0) {Invoke-IdlePair Grid loss $d}
    foreach ($d in 0,4,2) {Invoke-IdlePair Grid jitter $d}
}
if ($Suite -in 'Soak','Baseline') {Invoke-IdlePair Soak jitter 2 10}
if ($Suite -eq 'Gap') {Invoke-IdlePair Gap gap}
if ($Suite -eq 'Probe') {Invoke-IdlePair Probe clean}
if ($Suite -eq 'Witness') {Invoke-IdlePair Witness jitter}
if ($Suite -eq 'Duplicate') {Invoke-IdlePair Duplicate clean -Fault duplicate}
if ($Suite -eq 'Reject') {
    foreach ($fault in 'hash','version','manifest','bounds','leave','kill') {
        Invoke-IdlePair Reject clean -Fault $fault
    }
}
if ($Suite -eq 'Hands') {
    $deadline=(Get-Date).AddMinutes($WaitMinutes)
    for ($i=1; ; $i++) {
        Wait-IdleSlot $deadline
        $handsTag="$Tag-human-$i"
        $proof="$root\proof\$handsTag"
        "$(Get-Date -Format o) start $handsTag" | Tee-Object "$base\progress.log" -Append
        try {
            & "$PSScriptRoot\run_rollback_hands.ps1" -Candidate $Candidate -Port $Port -Tag $handsTag -Delay 2 -RequireIdle -Compact:$Compact -ObserveWindows:$ObserveWindows *> "$proof.log"
            Confirm-WindowTrace $proof
            $proof | Add-Content "$base\accepted.txt"
            break
        } catch {
            $_.Exception.Message | Add-Content "$proof.log"
            if ($_.Exception.Message -notlike 'Busy host. Retain *') {throw}
            Start-Sleep -Seconds 12
        }
    }
}

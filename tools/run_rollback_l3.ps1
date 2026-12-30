[CmdletBinding()]
param(
    [ValidateSet('Baseline','Grid','Soak','Audit','Cold','Parity')][string]$Suite = 'Grid',
    [switch]$RequireIdle,
    [switch]$L4,
    [string]$Candidate,
    [ValidateRange(1,50)][int]$Matches = 10,
    [ValidateRange(1024,65534)][int]$Port = 29731,
    [string]$Tag = (Get-Date -Format yyyyMMdd-HHmmss-fff)
)

$ErrorActionPreference = 'Stop'
if ($L4) {
    if ($Suite -in 'Baseline','Parity') { throw 'L4 uses traced runs.' }
    . "$PSScriptRoot\rollback_l4_env.ps1"
} else { . "$PSScriptRoot\rollback_l3_env.ps1" }
if (![regex]::IsMatch($Tag, '^[a-zA-Z0-9_-]+$')) { throw 'Use a simple run tag.' }
$failed = @()
function Invoke-FriendTrial([string]$Network,[int]$Delay,[int]$Count=1,[string]$Fault='none') {
    $build = if ($Suite -eq 'Baseline') { 'baseline' } else { 'candidate' }
    $name = "$Tag-$Suite-$Network-$Delay-$Fault"
    $evidence = "$root\proof\$name"
    if ((Test-Path $evidence) -or (Test-Path "$evidence.log")) { throw "Tag already used for $name" }
    $trace = $Suite -notin 'Baseline','Parity'
    $params = @{
        Godot = if ($L4 -and $Candidate) { $Candidate } else { "$root\out\$build\NewKOF.exe" }
        Exported = $true
        Evidence = $evidence
        Port = $Port
        Delay = $Delay
        Window = 8
        Network = $Network
        Matches = $Count
        Trace = $trace
        NoShots = $trace
        Cold = $Suite -eq 'Cold'
        MeasureLoad = $true
        RequireIdle = $RequireIdle.IsPresent
        Witness = $Suite -eq 'Audit'
        Fault = $Fault
    }
    Write-Host "$(Get-Date -Format s) $name"
    try {
        & "$PSScriptRoot\run_rollback_pair.ps1" @params *> "$evidence.log"
        if ($Fault -eq 'none') {
            if ($L4) {
                & python.exe -B "$PSScriptRoot\rollback_l4_summary.py" --out "$evidence\summary" --require-post $evidence >> "$evidence.log"
            } else {
                & python.exe -B "$PSScriptRoot\rollback_l3_summary.py" $evidence >> "$evidence.log"
            }
            if ($LASTEXITCODE) { throw 'Trace or offline reference validation failed.' }
        }
    }
    catch {
        $_ | Out-String | Add-Content "$evidence.log"
        $script:failed += $name
        Write-Warning "Preserved failure in $evidence.log"
    }
}

switch ($Suite) {
    'Baseline' { Invoke-FriendTrial clean 2 }
    'Parity' { Invoke-FriendTrial clean 2 }
    'Grid' {
        # Rotate the order to avoid putting D4 last for every link.
        foreach ($d in 2,0,4) { Invoke-FriendTrial clean $d }
        foreach ($d in 4,2,0) { Invoke-FriendTrial loss $d }
        foreach ($d in 0,4,2) { Invoke-FriendTrial jitter $d }
    }
    'Soak' { Invoke-FriendTrial jitter 2 $Matches }
    'Audit' {
        Invoke-FriendTrial jitter 2 1
        foreach ($fault in 'hash','bounds','version','manifest','kill','leave') {
            Invoke-FriendTrial clean 2 1 $fault
        }
    }
    'Cold' { Invoke-FriendTrial clean 2 }
}
if ($failed) { throw "Failed trials: $($failed -join ', ')" }

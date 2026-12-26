# Windows wall-clock load. GetSystemTimes kernel already includes idle.
if (-not ('RollbackLoad' -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class RollbackLoad {
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    public static long[] Read() {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) throw new InvalidOperationException();
        return new long[] { idle, kernel + user };
    }
}
"@
}

function Start-RollbackSampling($Folder) {
    'utc,phase,systemPercent,pairPercent,otherPercent,otherGodot,otherDotnet,p1WorkingBytes,p1PrivateBytes,p2WorkingBytes,p2PrivateBytes' | Set-Content "$Folder\load.csv"
    $script:sampleAt = [datetime]::UtcNow
    $script:cpuTicks = [RollbackLoad]::Read()
    $script:pairTicks = 0
    for ($second = 0; $second -lt 8; $second++) {
        Start-Sleep -Seconds 1
        Write-RollbackSample $Folder @()
    }
}

function Write-RollbackSample($Folder, $Pair) {
    $now = [datetime]::UtcNow
    if (($now - $script:sampleAt).TotalSeconds -lt 0.95) { return }
    $ticks = [RollbackLoad]::Read()
    $total = $ticks[1] - $script:cpuTicks[1]
    $cpu = 100 * (1 - ($ticks[0] - $script:cpuTicks[0]) / $total)
    $phase = 'pre'
    $self = 0
    if ($Pair.Count) {
        if ($Pair[0].HasExited -or $Pair[1].HasExited) { return }
        $phase = 'pair'
        $used = $Pair[0].TotalProcessorTime.Ticks + $Pair[1].TotalProcessorTime.Ticks
        $self = 100 * ($used - $script:pairTicks) / $total
        $script:pairTicks = $used
    }
    $script:cpuTicks = $ticks
    $script:sampleAt = $now
    $godot = @(Get-Process -Name 'Godot*','NewKOF' -ErrorAction SilentlyContinue | Where-Object Id -NotIn @($Pair.Id)).Count
    $dotnet = @(Get-Process -Name 'dotnet','testhost' -ErrorAction SilentlyContinue).Count
    $row = [string]::Format([cultureinfo]::InvariantCulture,'{0:o},{1},{2:F2},{3:F2},{4:F2},{5},{6}',
        $now,$phase,$cpu,$self,($cpu-$self),$godot,$dotnet)
    if ($Pair.Count) {
        foreach ($p in $Pair) {
            $p.Refresh()
            if ($p.HasExited) { return }
            $row += ",$($p.WorkingSet64),$($p.PrivateMemorySize64)"
        }
    } else { $row += ',,,,' }
    Add-Content "$Folder\load.csv" $row
}

function Test-RollbackIdle($Folder, $Phase) {
    $rows = @(Import-Csv "$Folder\load.csv" | Where-Object phase -eq $Phase)
    if ($rows.Count -lt 8 -or ($rows | Where-Object { [int]$_.otherGodot -gt 0 -or [int]$_.otherDotnet -gt 0 })) {
        return $false
    }
    $load = @($rows | ForEach-Object { [double]$_.otherPercent } | Sort-Object)
    return ($load[[math]::Ceiling($load.Count * 0.95) - 1] -le 20 -and ($load | Measure-Object -Average).Average -le 15)
}

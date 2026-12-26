param(
    [Parameter(Mandatory)][string]$Baseline,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "CombatReplay.csproj"
$source = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$baselineRoot = (Resolve-Path -LiteralPath $Baseline).Path
if ($baselineRoot -eq $source) { throw "Supply a separate clean baseline checkout." }
$dest = (New-Item -ItemType Directory -Force -Path $Output).FullName
$hashes = @()
foreach ($build in "base", "candidate") {
    $root = if ($build -eq "base") { $baselineRoot } else { $source }
    $artifacts = Join-Path $dest $build
    dotnet build $project -c Release "-p:CoreRoot=$root" "-p:ArtifactsPath=$artifacts" -p:UseSharedCompilation=false --nologo -v:q
    if ($LASTEXITCODE -ne 0) { throw "Build failed for $build" }
    $dll = Join-Path $artifacts "bin/CombatReplay/release/CombatReplay.dll"
    $modes = if ($build -eq "base") { "off" } else { "off", "on" }
    foreach ($mode in $modes) {
        $name = "$build-$mode"
        $file = Join-Path $dest "$name.jsonl"
        dotnet $dll $root $file $mode | Tee-Object -FilePath (Join-Path $dest "$name.log")
        if ($LASTEXITCODE -ne 0) { throw "Replay failed for $name" }
        $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        $hashes += $hash
        "$name $hash"
    }
}
if ($hashes.Count -ne 3 -or ($hashes | Select-Object -Unique).Count -ne 1) {
    throw "Core replay divergence. Compare the three JSONL traces."
}

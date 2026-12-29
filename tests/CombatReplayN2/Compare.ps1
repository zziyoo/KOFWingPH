param(
    [Parameter(Mandatory)][string]$L2Checkout,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference = "Stop"
$src = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$dest = (New-Item -ItemType Directory -Force -Path $Output).FullName
$project = Join-Path $PSScriptRoot 'CombatReplayN2.csproj'
function Export-CoreSnapshot([string]$repo, [string]$sha, [string]$folder) {
    $path = Join-Path $dest $folder
    if (Test-Path -LiteralPath $path) { throw "Choose fresh output. Already exists: $path" }
    New-Item -ItemType Directory -Path $path | Out-Null
    git -C $repo archive --format=tar -o "$path.tar" $sha core/BattleCore `
        data/characters/terry98-mvp-d-default/default.fighter.json `
        data/characters/terry98-mvp-d-mode1/mode1.fighter.json `
        data/characters/terry98-mvp-d-mode2/mode2.fighter.json
    if ($LASTEXITCODE) { throw "Cannot read $sha from $repo" }
    tar.exe -xf "$path.tar" -C $path
    if ($LASTEXITCODE) { throw "Cannot unpack $sha" }
    return $path
}
$base = Export-CoreSnapshot $src 'ab36d7a7d8ca81cbec74e57b03cc9ac9eeb4f356' 'n-snapshot'
$l2 = Export-CoreSnapshot $L2Checkout '338caaad3128935817ea2b2597fe750ad1aa7d56' 'l2-snapshot'
$hashes = @()
foreach ($lane in 'n-off','n2-off','n2-on','l2-confirmed') {
    $confirm = $lane -eq 'l2-confirmed'
    $root = if ($confirm) { $l2 } elseif ($lane -eq 'n-off') { $base } else { $src }
    if ($lane -ne 'n2-on') {
        $build = Join-Path $dest "build-$lane"
        dotnet build $project -c Release "-p:ArtifactsPath=$build" "-p:CoreRoot=$root" `
            "-p:L2Root=$l2" "-p:Confirmations=$confirm" -p:UseSharedCompilation=false --nologo -v:q
        if ($LASTEXITCODE) { throw "Build failed for $lane" }
    }
    $file = Join-Path $dest "$lane.jsonl"
    dotnet "$build/bin/CombatReplayN2/release/CombatReplayN2.dll" $root $src $file $lane `
        "$dest/n2-off.checkpoints" | Tee-Object -FilePath (Join-Path $dest "$lane.log")
    if ($LASTEXITCODE) { throw "Replay failed for $lane" }
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    $hashes += $hash
    "$lane $hash"
}
if (($hashes | Select-Object -Unique).Count -ne 1) { throw "Replay divergence. Compare the JSONL files." }
$visualA = (Get-FileHash -LiteralPath "$dest/n2-on.jsonl.poses" -Algorithm SHA256).Hash
$visualB = (Get-FileHash -LiteralPath "$dest/l2-confirmed.jsonl.poses" -Algorithm SHA256).Hash
if ($visualA -ne $visualB) { throw "Confirmed visual timeline diverged." }
"pose timeline $visualA"

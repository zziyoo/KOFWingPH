param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Fixture,
    [Parameter(Mandatory)][string]$History,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference='Stop'
$src = (Resolve-Path -LiteralPath $Source).Path
$fixtureDir = (Resolve-Path -LiteralPath $Fixture).Path
$old = (Resolve-Path -LiteralPath $History).Path
$out = (New-Item -ItemType Directory -Path $Output -Force).FullName
foreach ($project in 'CombatReplayN2','CombatReplay') {
    dotnet build "$src/tests/$project/$project.csproj" -c Release "-p:CoreRoot=$src" "-p:L2Root=$fixtureDir" -p:Confirmations=false "-p:ArtifactsPath=$out/build" -p:UseSharedCompilation=false -p:NuGetAudit=false --nologo -v:q
    if($LASTEXITCODE) { throw "Cannot build $project" }
    $dll = "$out/build/bin/$project/release/$project.dll"
    foreach ($side in 'off','on') {
        if ($project -eq 'CombatReplayN2') {
            $name = "n2-$side"
            $reference = "$old/$name.jsonl"
            dotnet $dll $src $src "$out/$name.jsonl" $name "$out/n2-off.checkpoints" > "$out/$name.log"
        } else {
            $name = "legacy-$side"
            $reference = "$old/base-off.jsonl"
            dotnet $dll $src "$out/$name.jsonl" $side > "$out/$name.log"
        }
        if($LASTEXITCODE) { throw "Cannot replay $name" }
        $hash = (Get-FileHash -LiteralPath "$out/$name.jsonl").Hash
        if($hash -ne (Get-FileHash -LiteralPath $reference).Hash) { throw "Replay mismatch $name" }
        "$name $hash"
    }
}
foreach ($file in 'n2-off.checkpoints','n2-on.jsonl.poses') {
    $hash = (Get-FileHash -LiteralPath "$out/$file").Hash
    if($hash -ne (Get-FileHash -LiteralPath "$old/$file").Hash){ throw "Timeline mismatch $file" }
    "$file $hash"
}

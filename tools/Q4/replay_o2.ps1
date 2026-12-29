param([Parameter(Mandatory)][string]$Work, [Parameter(Mandatory)][string]$Reference)
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../..").Path
$ref=(Resolve-Path $Reference).Path
$out=(New-Item -ItemType Directory -Path $Work).FullName
function Confirm-Reserve {
    foreach ($root in $src,$out) {
        if ((Get-Item $root).PSDrive.Free -lt 3GB) { throw "Less than 3 GiB free on $root" }
    }
}
Confirm-Reserve
if ((Get-Item $out).PSDrive.Free -lt 3.6GB) { throw 'Insufficient space for the four traces' }
git -C $src rev-parse HEAD > "$out/revision.txt"
& "$src/tests/BalanceO/CompareOffline.ps1" -Source $src -Fixture "$ref/ref" -History "$ref/history" -Output $out
foreach ($project in 'tools/RosterReplay','tests/BalanceO') {
    Confirm-Reserve
    $name=Split-Path $project -Leaf
    dotnet build "$src/$project/$name.csproj" -c Release "-p:ArtifactsPath=$out/build" -p:UseSharedCompilation=false -p:NuGetAudit=false --nologo -v:q
    if ($LASTEXITCODE) { throw "Build failed for $name" }
    $dll="$out/build/bin/$name/release/$name.dll"
    Confirm-Reserve
    if ($name -eq 'RosterReplay') {
        dotnet $dll $src "$out/roster.bin" "$ref/history/record.bin" > "$out/roster.log"
    } else {
        dotnet $dll $src > "$out/probe.json"
    }
    if ($LASTEXITCODE) { throw "Replay failed for $name" }
}
python -B "$PSScriptRoot/check_o2.py" $out $ref
if ($LASTEXITCODE) { throw 'O2 verification failed' }

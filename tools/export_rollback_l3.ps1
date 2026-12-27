[CmdletBinding()]
param([ValidateSet('baseline','candidate')][string]$Kind = 'candidate', [switch]$L4)
$ErrorActionPreference = 'Stop'
if ($L4) {
    if ($Kind -ne 'candidate') { throw 'Use the L3 export for the comparison.' }
    . "$PSScriptRoot\rollback_l4_env.ps1"
} else { . "$PSScriptRoot\rollback_l3_env.ps1" }
$project = if ($Kind -eq 'baseline') { "$root\base" } else { "$root\src" }
$export = "$root\out\$Kind"
$log = "$root\proof\export-$Kind-$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
if (Test-Path "$export\NewKOF.exe") { throw "Preserve existing output first: $export" }
if (!(Test-Path $gd) -or !(Test-Path "$root\bin\Godot\_sc_")) { throw "Use the self-contained Godot .NET editor under $root." }
if (!(Test-Path "$project\data\characters\terry98-mvp-d-default\default.fighter.json")) {
    throw 'Missing local Terry data. See docs/ROLLBACK_L3.md.'
}
if ($Kind -eq 'baseline' -and ((git -C $project rev-parse HEAD) -ne '338caaad3128935817ea2b2597fe750ad1aa7d56' -or
    (git -C $project status --porcelain --untracked-files=no))) { throw 'Baseline must be an unmodified L2 checkout.' }
New-Item -ItemType Directory -Force -Path $export,$log | Out-Null
Push-Location $project
try {
    git rev-parse HEAD | Set-Content "$log\commit.txt"
    dotnet build NewKOF.csproj -p:UseSharedCompilation=false *> "$log\editor-build.log"
    if ($LASTEXITCODE) { throw "Editor build failed. See $log" }
    & $gd --headless --path $project --import --log-file "$log\import.log" *> "$log\import.out"
    if ($LASTEXITCODE) { throw "Import failed. See $log" }
    & $gd --headless --path $project --export-release 'Windows Desktop' "$export\NewKOF.exe" --log-file "$log\export.log" *> "$log\export.out"
    if ($LASTEXITCODE -or !(Test-Path "$export\NewKOF.pck")) { throw "Export failed. See $log" }
    $dll = "$export\data_NewKOF_windows_x86_64\NewKOF.BattleCore.dll"
    $attributes = [Reflection.Assembly]::LoadFile($dll).GetCustomAttributesData()
    $flags = ($attributes | Where-Object { $_.AttributeType.Name -eq 'DebuggableAttribute' }).ConstructorArguments.Value
    $config = ($attributes | Where-Object { $_.AttributeType.Name -eq 'AssemblyConfigurationAttribute' }).ConstructorArguments.Value
    "$Kind $flags $config" | Tee-Object -FilePath "$log\configuration.txt"
    if ($config -ne 'ExportRelease' -or ($Kind -eq 'candidate' -and ($flags -band 256))) {
        throw 'Check ExportRelease compiler settings.'
    }
    Get-FileHash -LiteralPath "$export\NewKOF.exe","$export\NewKOF.pck",$dll,"$export\data_NewKOF_windows_x86_64\NewKOF.dll" |
        Export-Csv "$log\artifacts.csv"
} finally { Pop-Location }

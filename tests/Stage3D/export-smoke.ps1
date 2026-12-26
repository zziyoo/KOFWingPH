#Requires -Version 7.4
# Isolated Windows x64 smoke package for the two 3D stages. Never installs a game.
# Requires PowerShell 7.4+, Python 3.11+, .NET 8 and portable Godot 4.7.2 Mono
# with official Windows release template in editor_data/export_templates.
# Build and launch from the checkout with pwsh -NoProfile -File tests/Stage3D/export-smoke.ps1
# -Godot <console.exe> -OutputDirectory D:\KOF3D\export\smoke. Use -Phase Build only
# to defer launching. For -Phase Launch only this script, package-info.json and package/ are needed.
[CmdletBinding()]
param(
    [string]$Godot,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateSet('Both','Build','Launch')][string]$Phase = 'Both'
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($OutputDirectory)
if ($root -notmatch '^D:\\') { throw 'Use an isolated output directory on D:' }
$package = "$root\package"
if ($Phase -ne 'Launch') {
    $source = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
    if ($root.StartsWith($source + '\', [StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $root)) {
        throw 'Use a fresh output directory outside the checkout.'
    }
    $engine = (Resolve-Path -LiteralPath $Godot).Path
    $editor = Split-Path $engine
    if ($editor -notmatch '^D:\\' -or !(Test-Path -LiteralPath "$editor\_sc_")) {
        throw 'Use a portable Mono editor (_sc_) on D: to isolate the export cache.'
    }
    $stage = "$root\isolated-source"
    $assembled = "$root\publish"
    New-Item -ItemType Directory $stage, $assembled, $package | Out-Null
}
[IO.Directory]::CreateDirectory("$root\tmp") | Out-Null
$env:TEMP = "$root\tmp"
$env:TMP = $env:TEMP
$env:APPDATA = "$root\profile\Roaming"
$env:LOCALAPPDATA = "$root\profile\Local"
$env:GODOT_USER_HOME = "$root\user"
$env:DOTNET_CLI_HOME = "$root\cli"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:PYTHONPYCACHEPREFIX = "$root\pycache"
$env:__GL_SHADER_DISK_CACHE_PATH = "$root\shadercache"
$env:NUGET_SCRATCH = $env:TEMP
$env:NuGetAudit='false'
$env:NUGET_HTTP_CACHE_PATH = "$root\nugethttp"
$env:NUGET_PLUGINS_CACHE_PATH = "$root\nugetplugins"
if ($env:NUGET_PACKAGES -notmatch '^D:\\') { $env:NUGET_PACKAGES = "$root\nuget" }
$maps = @('stage3d-alley','stage3d-forest')
if ($Phase -ne 'Launch') {
    $version = (& $engine --version | Out-String).Trim()
    if ($version -ne '4.7.2.stable.mono.official.ed1daf0bf') { throw "Unexpected editor $version" }
    $templates = "$editor\editor_data\export_templates\4.7.2.stable.mono"
    $template = (Get-FileHash "$templates\windows_release_x86_64.exe").Hash
    if ($template -ne '16E0EC3CFD398B938F514DE95FF2474B532B5061ADA78F92226DBA3F7584D55D') {
        throw 'Windows release template SHA-256 mismatch'
    }
    # Copy runtime inputs only. Leave all build trees, private effects, hidden fighters,
    # unrelated maps, audio, tests, tools, docs and source art outside the isolated editor.
    function Copy-SmokeInput([string]$relative) {
        $target = Join-Path $stage $relative
        [IO.Directory]::CreateDirectory((Split-Path $target)) | Out-Null
        Copy-Item -LiteralPath (Join-Path $source $relative) -Destination $target
    }
    $files = @(
        'NewKOF.csproj','NewKOF.sln','project.godot','export_presets.cfg','icon.svg','icon.svg.import',
        'core/BattleCore/BattleCore.csproj','scenes/Boot.tscn','scenes/Game.tscn','scenes/Battle.tscn',
        'data/localization/en.json','data/localization/zh_CN.json',
        'data/presentation/TerryDefault.json','data/presentation/TerryMode2.json',
        'data/ui/fonts/LICENSE.txt','data/ui/fonts/NotoSansSC-OFL.txt'
    )
    foreach ($name in $files) { Copy-SmokeInput $name }
    foreach ($folder in 'scripts','core/BattleCore','data/ui','data/characters/terry98-mvp-d-default','data/characters/terry98-mvp-d-mode2') {
        foreach ($file in Get-ChildItem "$source/$folder" -Recurse -File) {
            $relative = [IO.Path]::GetRelativePath($source, $file.FullName).Replace('\','/')
            if ($relative -match '/(obj|bin|build)/') { continue }
            if ($relative -match '^(scripts|core)/.+\.cs(\.uid)?$' -or
                $relative -match '^data/ui/(terry-(full|portrait)\.png|wing/(menu-gears|select-brush|title-galaxy)\.png|fonts/[^/]+\.ttf)(\.import)?$' -or
                $relative -match '^data/characters/[^/]+/(binding\.json|manifest\.json|(default|mode2)\.fighter\.json|atlas-\d+\.png(\.import)?)$') {
                Copy-SmokeInput $relative
            }
        }
    }
    $roster = Get-Content "$source/data/roster.json" -Raw | ConvertFrom-Json
    $roster.characters = @($roster.characters | Where-Object { $_.fighterId -in 'TerryStrongRisingTackle','TerryStrongRisingTackleMode2' })
    if ($roster.characters.Count -ne 2) { throw 'Required two Terry profiles missing' }
    $roster | ConvertTo-Json -Depth 12 | Set-Content "$stage/data/roster.json" -Encoding utf8NoBOM
    foreach ($id in $maps) {
        Copy-SmokeInput "data/stages/$id.json"
        $data = Get-Content "$stage/data/stages/$id.json" -Raw | ConvertFrom-Json
        foreach ($path in @($data.thumbnail, $data.stage3d.scene, $data.stage3d.background, $data.stage3d.foreground)) {
            if (!$path) { continue }
            if ($path -notmatch '^res://data/(stage3d|stages/thumbs)/[a-zA-Z0-9_/-]+\.(glb|png|tscn)$') { throw "Unexpected input $path" }
            Copy-SmokeInput $path.Substring(6)
            if ($path.EndsWith('.tscn')) {
                # The wet-road overlay has one shader and one texture dependency.
                if ($path -ne 'res://data/stage3d/alley/wet.tscn') { throw "Check dependencies for $path" }
                foreach ($file in 'road_mask.png','road_mask.png.import','wet.gdshader','wet.gdshader.uid') {
                    if ($file -notmatch '\.(uid|import)$' -or (Test-Path "$source/data/stage3d/alley/$file")) {
                        Copy-SmokeInput "data/stage3d/alley/$file"
                    }
                }
            } else {
                Copy-SmokeInput ($path.Substring(6) + '.import')
            }
        }
    }

    # Restrict non-resource files to game data. A blanket *.json,*.txt would include
    # intermediate assembly manifests with local paths produced by dotnet publish.
    $preset = Get-Content "$stage/export_presets.cfg" -Raw
    $preset = $preset -replace '(?m)^include_filter="[^"]+"', 'include_filter="data/*.json,data/ui/fonts/*.txt"'
    $preset = $preset -replace '(?m)^exclude_filter="', 'exclude_filter="core/*,'
    $preset | Set-Content -Encoding utf8NoBOM "$stage/export_presets.cfg"
    Push-Location $stage
    try {
        & $engine --headless --editor --path . --import --log-file "$root/import.log" *> "$root/import.txt"
        if ($LASTEXITCODE) {
            Write-Warning "Godot import exited $LASTEXITCODE. Retrying in the same isolated project."
            & $engine --headless --editor --path . --import --log-file "$root/retry.log" *> "$root/retry.txt"
            if ($LASTEXITCODE -or (Select-String -Path "$root/retry.txt" -Pattern '^ERROR:')) {
                throw "Import retry failed. See $root/retry.txt"
            }
        }
        & $engine --headless --path . --export-release 'Windows Desktop' "$assembled/NewKOF.exe" --quit --log-file "$root/export.log" *> "$root/export.txt"
        if ($LASTEXITCODE -or (Select-String -Path "$root/import.txt","$root/export.txt" -Pattern '^ERROR:') -or !(Test-Path "$assembled/NewKOF.pck")) { throw "Export failed. See $root/export.txt" }
    }
    finally { Pop-Location }
    $runtime = 'data_NewKOF_windows_x86_64'
    [IO.Directory]::CreateDirectory("$package\$runtime") | Out-Null
    Copy-Item -LiteralPath "$assembled\NewKOF.exe","$assembled\NewKOF.pck" -Destination $package
    foreach ($file in Get-ChildItem "$assembled\$runtime" -File) {
        if ($file.Extension -in '.dll','.exe','.json') { Copy-Item $file.FullName "$package\$runtime" }
    }
    foreach ($dll in 'NewKOF.dll','NewKOF.BattleCore.dll') {
        $build = if ($dll -eq 'NewKOF.dll') {
            "$stage\.godot\mono\temp\bin\ExportRelease\win-x64\$dll"
        } else { "$stage\core\BattleCore\bin\ExportRelease\net8.0\$dll" }
        if ((Get-FileHash $build).Hash -ne (Get-FileHash "$package\$runtime\$dll").Hash) {
            throw "Assembly export mismatch $dll"
        }
    }
    # Reuse only the PCK directory reader from the existing local package checker.
    # This deliberately reduced smoke build does not qualify as an official package.
    @'
import hashlib, json, re, sys
from pathlib import Path
sys.path.insert(0, sys.argv[1])
from check_windows_super_sparks import read_directory
root = Path(sys.argv[2])
package = root / 'package'
stage = root / 'isolated-source'
pack = (package / 'NewKOF.pck').read_bytes()
rows = read_directory(pack)

def require(valid, message):
    if not valid:
        raise ValueError(message)

def read(name):
    offset, length, digest, flags = rows[name]
    blob = pack[offset:offset+length]
    require(not flags and hashlib.md5(blob, usedforsecurity=False).digest() == digest, name)
    return blob

def sha(blob):
    return hashlib.sha256(blob).hexdigest()

for name in rows:
    content = read(name)
    require(name.startswith(('.godot/', 'scripts/', 'data/', 'scenes/')) or name in
            ('project.binary', 'icon.svg', 'icon.svg.import'), 'unexpected ' + name)
    if name.startswith('scripts/'):
        require(name.endswith('.cs') and len(content) <= 2, 'source code in package ' + name)
    if name.startswith('data/'):
        require(name.startswith(('data/stage3d/', 'data/stages/', 'data/ui/', 'data/characters/terry98-mvp-d-',
            'data/localization/', 'data/presentation/')) or name == 'data/roster.json', 'non-runtime data ' + name)
        if name.endswith('.json'):
            require((stage/name).read_bytes() == content, 'changed JSON ' + name)
    if name.endswith(('.import', '.remap')):
        paths = re.findall(rb'(?m)^path(?:\.[^=]+)?="res://([^"]+)"', content)
        require(paths and all(path.decode() in rows for path in paths), 'unresolved remap ' + name)
require(len(json.loads(read('data/roster.json'))['characters']) == 2, 'unexpected roster')
maps = {}
for ident in ['stage3d-alley', 'stage3d-forest']:
    manifest = 'data/stages/' + ident + '.json'
    metadata = json.loads(read(manifest))
    name = metadata['stage3d']['scene'].removeprefix('res://')
    thumb = metadata['thumbnail'].removeprefix('res://')
    remap = read(name + '.import')
    target = re.search(rb'(?m)^path="res://([^"]+\.scn)"', remap).group(1).decode()
    require(len(read(target)) > 1024 and thumb + '.import' in rows, 'missing set ' + name)
    resources = [name, thumb, manifest]
    if 'foreground' in metadata['stage3d']:
        wet = metadata['stage3d']['foreground'].removeprefix('res://')
        require(wet + '.remap' in rows and 'data/stage3d/alley/road_mask.png.import' in rows and
                any(k.startswith('data/stage3d/alley/wet.gdshader') for k in rows), 'missing road overlay')
        resources.extend([wet, 'data/stage3d/alley/road_mask.png', 'data/stage3d/alley/wet.gdshader'])
    maps[ident] = dict(imported=target, importedSha256=sha(read(target)),
        inputs={k:sha((stage/k).read_bytes()) for k in resources})
files = {p.relative_to(package).as_posix():sha(p.read_bytes()) for p in sorted(package.rglob('*')) if p.is_file()}
report = dict(editor=sys.argv[3], templateSha256=sys.argv[4], pckEntries=len(rows), maps=maps,
              runtimeFiles=len(files), runtimeBytes=sum((package/n).stat().st_size for n in files),
              sha256=files)
(root/'package-info.json').write_text(json.dumps(report, indent=2), encoding='utf8')
(root/'pck-files.txt').write_text('\n'.join(sorted(rows))+'\n', encoding='utf8')
'@ | python - "$source/tools" $root $version $template
    if ($LASTEXITCODE) { throw 'Package verification failed' }
    Write-Output "Standalone test package verified $package"
}

if ($Phase -ne 'Build') {
    $info = Get-Content "$root/package-info.json" -Raw | ConvertFrom-Json
    $entries = $info.sha256.PSObject.Properties
    foreach ($file in $entries) {
        if ((Get-FileHash -LiteralPath "$package/$($file.Name)").Hash -ne $file.Value) {
            throw "Changed package file $($file.Name)"
        }
    }
    if ((Get-ChildItem -LiteralPath $package -File -Recurse).Count -ne $info.runtimeFiles) {
        throw 'Extra files in package directory'
    }
    if (Test-Path -LiteralPath "$root/shots") { throw 'Use a fresh launch directory' }
    $runs = foreach ($id in $maps) {
        $shots = "$root/shots/$id"
        $log = "$root/$id.log"
        New-Item -ItemType Directory $shots | Out-Null
        # Run only the packaged executable, with no editor, --path or --main-pack.
        $arguments = @(
            '--audio-driver','Dummy','--rendering-method','forward_plus','--rendering-driver','vulkan',
            '--log-file', ('"' + $log + '"'), '--fixed-fps','60','--disable-vsync','--',
            '--power=1000', '--ui-auto-start=pvp', "--ui-auto-stage=$id", '--ui-initial-window=1280x720',
            '--ui-flow-audit', '--ui-quit-frame=510', ('"--ui-shot-dir=' + $shots + '"'),
            '--ui-shot-logic=32,95,165','--ui-logic-key=35:down:D','--ui-logic-key=80:up:D',
            '--ui-logic-key=46:down:Left','--ui-logic-key=64:up:Left',
            '--ui-logic-key=89:down:J','--ui-logic-key=94:up:J'
        )
        $localRuntime = @{ DOTNET_ROOT = "$package\data_NewKOF_windows_x86_64"; DOTNET_MULTILEVEL_LOOKUP = '0' }
        $process = Start-Process -Environment $localRuntime -FilePath "$package/NewKOF.exe" -ArgumentList $arguments -WorkingDirectory $package -WindowStyle Hidden -PassThru
        if (!$process.WaitForExit(100000)) { $process.Kill(); throw "Launch timeout $id" }
        if ($process.ExitCode -ne 0) { throw "$id exit $($process.ExitCode)" }
        $text = Get-Content $log -Raw
        if ($text -notmatch '4\.7\.2\.stable\.mono\.official\.ed1daf0bf' -or $text -notmatch 'Vulkan .*Forward\+' -or
            $text -notmatch "\[Stage3D\] id=$id scene=res://data/stage3d/" -or
            $text -match 'ERROR:|SCRIPT ERROR|Exception:|using 2D fallback|skipping optional decor|missing thumbnail') {
            throw "Invalid standalone renderer or stage. Inspect $log"
        }
        $live = @([regex]::Matches($text, '(?m)^\[FlowAudit\] (.+)$') | ForEach-Object {
            $_.Groups[1].Value | ConvertFrom-Json
        } | Where-Object {
            $_.screen -eq 'Battle' -and $_.mode -eq 'Duel' -and $_.stage -eq $id -and
            !$_.paused -and !$_.intro -and $_.phase -eq 'RoundInProgress'
        })
        $images = @(Get-ChildItem -LiteralPath $shots -Filter '*.png')
        # Both fighters must move inward before the hit. Checking only the final
        # positions would falsely count knockback as player-two input.
        $approach = $live | Where-Object {
            $_.logic -lt 89 -and $_.x[0] -gt $live[0].x[0] -and $_.x[1] -lt $live[0].x[1]
        } | Select-Object -First 1
        if ($images.Count -ne 3 -or $live.Count -lt 4 -or $live[-1].logic -lt 165 -or
            !$approach -or $live[-1].health[1] -ge $live[0].health[1]) {
            throw "Missing captures, movement or live damage on $id"
        }
        [ordered]@{
            stage = $id
            exitCode = $process.ExitCode
            gpu = @($text -split '\r?\n' | Where-Object { $_ -like 'Vulkan *' })[0]
            fromFrame = $live[0].logic
            throughFrame = $live[-1].logic
            firstX = $live[0].x
            approachFrame = $approach.logic
            approachX = $approach.x
            firstHealth = $live[0].health
            lastX = $live[-1].x
            finalHealth = $live[-1].health
            png = @($images | ForEach-Object { [ordered]@{ file = $_.Name; sha256 = (Get-FileHash $_.FullName).Hash } })
        }
    }
    $runs | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8NoBOM "$root/launch.json"
    Write-Output "Verified both exported matches. Evidence in $root/launch.json"
}

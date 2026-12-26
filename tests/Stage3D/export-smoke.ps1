#Requires -Version 7.4
# Isolated Windows x64 smoke package for selected 3D stages. Never installs a game.
# Requires PowerShell 7.4+, Python 3.11+, .NET 8 and portable Godot 4.7.2 Mono
# with official Windows release template in editor_data/export_templates.
# Build and launch from the checkout with pwsh -NoProfile -File tests/Stage3D/export-smoke.ps1
# -Godot <console.exe> -OutputDirectory D:\KOF-H3\export\smoke. Use -Phase Build only
# to defer launching. For -Phase Launch only this script, package-info.json and package/ are needed.
# Default selection matches H2. Pass -StageId "id1,id2" for other authorized stages.
# No wildcards or local previews. Launch checks every stage recorded in the package.
[CmdletBinding()]
param(
    [string]$Godot,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateSet('Both','Build','Launch')][string]$Phase = 'Both',
    [string[]]$StageId = @('stage3d-alley','stage3d-forest')
)
$ErrorActionPreference = 'Stop'
if ($Phase -eq 'Launch' -and $PSBoundParameters.ContainsKey('StageId')) {
    throw 'Use -StageId at build time. Standalone launch reads the package manifest.'
}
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
if ($Phase -ne 'Launch') {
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
    # Resolve only declared assets. Never copy an art folder wholesale. Shared
    # dependencies may be visited by several stages but stay in each stage's report.
    @'
import json, os, re, shutil, struct, sys
from pathlib import Path
from urllib.parse import unquote

source, target = (Path(arg).resolve() for arg in sys.argv[1:3])
ids = [s.strip() for s in sys.argv[3].split(',')]
if not ids or len(set(ids)) != len(ids):
    raise ValueError('Select one or more distinct 3D stage IDs')
if any(key.lower() == 'all' or not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_-]*', key) for key in ids):
    raise ValueError('Explicit stage IDs required. Wildcards are disabled.')
catalog = {}
for path in sorted((source/'data/stages').glob('*.json')):
    if path.resolve() != path:
        raise ValueError(f'Unexpected link {path}')
    meta = json.loads(path.read_text(encoding='utf-8-sig'))
    key = meta.get('stageId')
    if key not in ids or 'stage3d' not in meta:
        continue
    if key in catalog:
        raise ValueError(f'Duplicate stage ID {key!r} in {path.name}')
    if meta.get('localPreviewOnly') or meta['stage3d'].get('localPreviewOnly'):
        raise ValueError(f'Local preview excluded from export: {key}')
    catalog[key] = (path, meta)

def dependencies(path):
    if path.suffix in ('.tscn', '.tres', '.gdshader', '.gdshaderinc'):
        text = path.read_text(encoding='utf-8-sig')
        yield from re.findall(r'(?m)^\s*\[ext_resource\b[^\n]*?\bpath="([^"]+)"', text)
        yield from re.findall(r'(?m)^\s*#include\s+"([^"]+)"', text)
    elif path.suffix in ('.gltf', '.glb'):
        if path.suffix == '.glb':
            with path.open('rb') as f:
                magic, version, total, length, kind = struct.unpack('<4sIII4s', f.read(20))
                if (magic, version, total, kind) != (b'glTF', 2, path.stat().st_size, b'JSON'):
                    raise ValueError(f'Expected a glTF 2 binary: {path}')
                doc = json.loads(f.read(length))
        else:
            doc = json.loads(path.read_text(encoding='utf-8-sig'))
        for field in ('buffers', 'images'):
            for obj in doc.get(field, []):
                uri = obj.get('uri', '')
                if uri and not uri.startswith('data:'):
                    yield unquote(uri)

def copy_resource(ref, owner, inputs):
    if ref.startswith('res://'):
        path = source / ref[6:]
    elif owner and not Path(ref).anchor and ':' not in ref:
        path = owner.parent / ref
    else:
        raise ValueError(f'Expected a local resource: {ref}')
    path = Path(os.path.abspath(path))
    name = path.relative_to(source).as_posix()
    if not name.startswith(('data/stage3d/', 'data/stages/thumbs/')) or path.suffix not in (
            '.glb', '.gltf', '.bin', '.png', '.jpg', '.jpeg', '.webp', '.tscn', '.tres',
            '.gdshader', '.gdshaderinc'):
        raise ValueError(f'Unsupported stage resource {name}')
    if path.resolve(strict=True) != path:
        raise ValueError(f'Unexpected link {path}')
    if name in inputs:
        return
    inputs.append(name)
    (target/name).parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(path, target/name)
    for ext in ('.import', '.uid'):
        sidecar = source/(name+ext)
        if sidecar.is_file():
            if sidecar.resolve() != sidecar:
                raise ValueError(f'Unexpected link {sidecar}')
            shutil.copyfile(sidecar, target/(name+ext))
    for dep in dependencies(path):
        copy_resource(dep, path, inputs)

selected = {}
for ident in ids:
    if ident not in catalog:
        raise ValueError(f'Unknown 3D stage {ident!r}')
    path, meta = catalog[ident]
    manifest = path.relative_to(source).as_posix()
    (target/manifest).parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(path, target/manifest)
    inputs = [manifest]
    data = meta['stage3d']
    copy_resource(meta['thumbnail'], None, inputs)
    for field in ('scene', 'background', 'foreground'):
        if field == 'scene' or field in data:
            ref = data[field]
            if not ref.startswith('res://data/stage3d/') or not ref.endswith(('.glb', '.gltf', '.tscn')):
                raise ValueError(f'Unsupported stage resource {ref}')
            copy_resource(ref, None, inputs)
    # Converted IKEMEN artwork is separate from the 3D scene. Do not copy
    # the SFF, portrait, unused frames or neighboring files.
    for layer in meta.get('layers', []):
        images = layer.get('frames') if layer.get('type') == 'anim' else [layer]
        if not images:
            raise ValueError(f'{ident}: empty layer animation')
        for image in images:
            ref = image.get('sprite', '')
            if (not isinstance(ref, str) or not ref.startswith('res://data/stage3d/')
                    or not ref.endswith(('.png', '.jpg', '.jpeg', '.webp')) or '..' in ref):
                raise ValueError(f'{ident}: unexpected layer texture {ref!r}')
            copy_resource(ref, None, inputs)
    selected[ident] = inputs
(target.parent/'stage-inputs.json').write_text(json.dumps(selected, indent=2), encoding='utf8')
'@ | python - $source $stage ($StageId -join ',')
    if ($LASTEXITCODE) { throw 'Stage dependency check failed' }

    # Restrict non-resource files to game data. A blanket *.json,*.txt would include
    # intermediate assembly manifests with local paths produced by dotnet publish.
    $preset = Get-Content "$stage/export_presets.cfg" -Raw
    $preset = $preset -replace '(?m)^include_filter="[^"]+"', 'include_filter="data/*.json,data/ui/fonts/*.txt"'
    $preset = $preset -replace '(?m)^exclude_filter="', 'exclude_filter="core/*,'
    $preset | Set-Content -Encoding utf8NoBOM "$stage/export_presets.cfg"
    Push-Location $stage
    try {
        $version = (& $engine --version | Out-String).Trim()
        if ($version -ne '4.7.2.stable.mono.official.ed1daf0bf') { throw "Unexpected editor $version" }
        # Wait on the editor itself, including when called from a GUI-subsystem
        # executable. Never let import and export write to the same cache together.
        $editorExe = $engine -replace '_console\.exe$', '.exe'
        if (!(Test-Path -LiteralPath $editorExe)) { $editorExe = $engine }
        function Invoke-SmokeEditor([string]$name, [string[]]$options) {
            $log = "$root/$name.log"
            $arguments = @('--headless','--path','.', '--log-file', ('"' + $log + '"')) + $options
            $job = Start-Process -FilePath $editorExe -ArgumentList $arguments -WorkingDirectory $stage `
                -PassThru -WindowStyle Hidden -RedirectStandardOutput "$root/$name.txt" -RedirectStandardError "$root/$name.err"
            if (!$job.WaitForExit(240000)) { $job.Kill(); throw "Godot $name timed out" }
            if ($job.ExitCode -ne 0) { return $job.ExitCode }
            if (!(Test-Path -LiteralPath $log) -or
                (Select-String -Path $log,"$root/$name.txt","$root/$name.err" -Pattern '^ERROR:|^SCRIPT ERROR')) {
                throw "Invalid Godot $name log. Inspect $log"
            }
            return 0
        }
        $code = Invoke-SmokeEditor 'import' @('--editor','--import')
        if ($code) {
            Write-Warning "Godot import exited $code. Retrying in the same isolated project."
            $code = Invoke-SmokeEditor 'retry' @('--editor','--import')
            if ($code) { throw "Import retry exited $code. See $root/retry.log" }
        }
        $code = Invoke-SmokeEditor 'export' @('--export-release','"Windows Desktop"',('"' + $assembled + '/NewKOF.exe"'),'--quit')
        if ($code -or !(Test-Path "$assembled/NewKOF.pck")) { throw "Export failed ($code). See $root/export.log" }
    }
    finally { Pop-Location }
    $runtime = 'data_NewKOF_windows_x86_64'
    [IO.Directory]::CreateDirectory("$package\$runtime") | Out-Null
    Copy-Item -LiteralPath "$assembled\NewKOF.exe","$assembled\NewKOF.pck" -Destination $package
    Copy-Item -LiteralPath "$source\THIRD_PARTY_NOTICES.txt" -Destination $package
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
for mode in ('default', 'mode2'):
    prefix = 'data/characters/terry98-mvp-d-' + mode + '/'
    sprites = json.loads(read(prefix + 'manifest.json'))['sprites']
    pages = {row['region']['page'] for row in sprites if row.get('region')}
    require(pages and all(prefix + f'atlas-{page:03d}.png.import' in rows for page in pages),
            'missing fighter texture for ' + mode)
selected = json.loads((root/'stage-inputs.json').read_text(encoding='utf8'))
require({n for n in rows if n.startswith('data/stages/') and n.endswith('.json')} ==
        {inputs[0] for inputs in selected.values()}, 'unexpected stage catalog')
maps = {}
for ident, resources in selected.items():
    metadata = json.loads(read(resources[0]))
    require(metadata['stageId'] == ident, 'wrong stage ' + ident)
    name = metadata['stage3d']['scene'].removeprefix('res://')
    remap = read(name + ('.remap' if name.endswith('.tscn') else '.import'))
    target = re.search(rb'(?m)^path="res://([^"]+\.scn)"', remap).group(1).decode()
    require(read(target), 'empty scene ' + name)
    for resource in resources[1:]:
        # External glTF buffers and shader includes are consumed at import.
        if resource.endswith(('.png', '.jpg', '.jpeg', '.webp')):
            require(resource + '.import' in rows, f'{ident} missing texture import {resource}')
        elif not resource.endswith(('.bin', '.gdshaderinc')):
            require(any(resource + ext in rows for ext in ('.import', '.remap', '')),
                    f'{ident} missing {resource}')
    maps[ident] = dict(scene=metadata['stage3d']['scene'], imported=target, importedSha256=sha(read(target)),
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
    $maps = @($info.maps.PSObject.Properties.Name)
    if (!$maps.Count -or ($maps -cnotmatch "^[A-Za-z0-9][A-Za-z0-9_-]*$")) { throw "Invalid stage list in package manifest" }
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
        $localRuntime = @{
            DOTNET_ROOT = "$package\data_NewKOF_windows_x86_64"
            DOTNET_ROOT_X64 = "$package\data_NewKOF_windows_x86_64"
            DOTNET_MULTILEVEL_LOOKUP = '0'
        }
        $process = Start-Process -Environment $localRuntime -FilePath "$package/NewKOF.exe" -ArgumentList $arguments -WorkingDirectory $package -WindowStyle Hidden -PassThru
        if (!$process.WaitForExit(100000)) { $process.Kill(); throw "Launch timeout $id" }
        if ($process.ExitCode -ne 0) { throw "$id exit $($process.ExitCode)" }
        $text = Get-Content $log -Raw
        $scene = $info.maps.$id.scene ?? "res://data/stage3d/"
        if ($text -notmatch '4\.7\.2\.stable\.mono\.official\.ed1daf0bf' -or $text -notmatch 'Vulkan .*Forward\+' -or
            !$text.Contains("[Stage3D] id=$id scene=$scene") -or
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
    ConvertTo-Json -InputObject @($runs) -Depth 6 | Set-Content -Encoding utf8NoBOM "$root/launch.json"
    # Small portable report, keeping local paths and the full runtime inventory
    # in the build directory. A Launch-only run may be checking a legacy H2 package.
    [ordered]@{
        purpose = 'Windows x64 standalone smoke package with two Terry profiles and dummy audio.'
        godot = $info.editor
        releaseTemplateSha256 = $info.templateSha256
        exeSha256 = $info.sha256.'NewKOF.exe'
        pckSha256 = $info.sha256.'NewKOF.pck'
        noticesSha256 = $info.sha256.'THIRD_PARTY_NOTICES.txt'
        pckEntries = $info.pckEntries
        runtimeFiles = $info.runtimeFiles
        runtimeBytes = $info.runtimeBytes
        runtimeManifestSha256 = (Get-FileHash "$root/package-info.json").Hash
        scriptSha256 = (Get-FileHash $PSCommandPath).Hash
        maps = $info.maps
        initialWindow = '1280x720'
        fixedFps = 60
        initialPower = 1000
        runs = @($runs)
    } | ConvertTo-Json -Depth 10 | Set-Content -Encoding utf8NoBOM "$root/evidence.json"
    Write-Output "Verified $($maps.Count) exported matches. Evidence in $root/evidence.json"
}

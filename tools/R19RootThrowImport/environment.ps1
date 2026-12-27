# Dot-source in the selected checkout. The locally staged CPython, Pillow and
# NuGet packages are prerequisites. This file never copies private inputs.
$w = 'D:/KOF-F5'
$env:TEMP = "$w/tmp"
$env:TMP = $env:TEMP
$env:TMPDIR = $env:TEMP
$env:DOTNET_CLI_HOME = "$w/dotnet"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$env:DOTNET_TieredCompilation = '0'
$env:COMPlus_TieredCompilation = '0'
$env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
$env:MSBUILDDISABLENODEREUSE = '1'
$env:UseSharedCompilation = 'false'
$env:NuGetAudit = 'false'
$env:NUGET_PACKAGES = "$w/nuget/packages"
$env:NUGET_HTTP_CACHE_PATH = "$w/nuget/cache"
$env:NUGET_SCRATCH = "$w/nuget/tmp"
$env:NUGET_PLUGINS_CACHE_PATH = "$w/nuget/plugins"
$env:APPDATA = "$w/roaming"
$env:LOCALAPPDATA = "$w/local"
$env:XDG_CACHE_HOME = "$w/cache"
$env:XDG_DATA_HOME = "$w/data"
$env:XDG_CONFIG_HOME = "$w/config"
$env:PYTHONPATH = "$pwd/tools/MugenImporter"
$env:PYTHONUSERBASE = "$w/old/pyuser"
$env:PYTHONUTF8 = '1'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:PYTHONPYCACHEPREFIX = "$w/pycache"
$env:PIP_CACHE_DIR = "$w/pip"
$env:GOPATH = "$w/go"
$env:GOCACHE = "$w/gocache"
$env:GOMODCACHE = "$w/go/pkg/mod"
$env:GOTMPDIR = $env:TEMP
$env:GOENV = "$w/goenv"
$env:Path = "$w/python;$w/python/Scripts;$env:Path"
New-Item -ItemType Directory -Force $env:TEMP,$env:DOTNET_CLI_HOME,"$w/out","$w/logs" | Out-Null
if (!(Test-Path -LiteralPath "$w/python/python.exe")) { throw 'Expected a local Python under D:/KOF-F5/python' }

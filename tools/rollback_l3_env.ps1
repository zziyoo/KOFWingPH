# Dot-source before invoking any L3 tool in this PowerShell session.
param([ValidateSet('D:\KOF-L3','D:\KOF-L4')][string]$RollbackRoot = 'D:\KOF-L3')
$root = $RollbackRoot
foreach ($name in 'tmp','home','cache','roaming','local','nuget','proof','out','bin') {
    New-Item -ItemType Directory -Force -Path "$root\$name" | Out-Null
}
$env:TEMP = $env:TMP = $env:TMPDIR = "$root\tmp"
$env:DOTNET_CLI_HOME = $env:USERPROFILE = $env:HOME = $env:XDG_CONFIG_HOME = "$root\home"
$env:NUGET_PACKAGES = "$root\nuget"
$env:NUGET_HTTP_CACHE_PATH = "$root\cache\nuget"
$env:NUGET_PLUGINS_CACHE_PATH = "$root\cache\plugins"
$env:NUGET_SCRATCH = "$root\tmp\NuGetScratch"
$env:APPDATA = "$root\roaming"
$env:LOCALAPPDATA = $env:XDG_DATA_HOME = "$root\local"
$env:MSBUILDUSEREXTENSIONSPATH = "$root\local\MSBuild"
$env:XDG_CACHE_HOME = "$root\cache"
$env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = "$root\cache\dotnet"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = $env:MSBUILDDISABLENODEREUSE = '1'
$env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = $env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = $env:DOTNET_NOLOGO = 'true'
$env:PYTHONUSERBASE = "$root\home\python"
$env:PYTHONPYCACHEPREFIX = "$root\cache\py"
$env:PIP_CACHE_DIR = "$root\cache\pip"
$env:PYTHONDONTWRITEBYTECODE = $env:PYTHONUTF8 = '1'
if (Test-Path "$root\bin\python\python.exe") { $env:PATH = "$root\bin\python;$env:PATH" }
$gd = "$root\bin\Godot\Godot_v4.7.2-stable_mono_win64_console.exe"

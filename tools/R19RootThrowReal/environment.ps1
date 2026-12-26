# Dot-source from a private F6 checkout. Python and the complete .NET SDK
# (including the target runtime) are copied locally before running any gates.
$w = 'D:/KOF-F6'
foreach ($tool in 'sdk/dotnet.exe','python/python.exe') {
    if (!(Test-Path -LiteralPath "$w/$tool")) { throw "Missing private tool $tool" }
}
$settings = @{
    TEMP='tmp'; TMP='tmp'; TMPDIR='tmp'; HOME='home'; USERPROFILE='home'
    APPDATA='roaming'; LOCALAPPDATA='local'; XDG_CACHE_HOME='cache'
    XDG_DATA_HOME='data'; XDG_CONFIG_HOME='config'; GODOT_USER_HOME='godot'
    DOTNET_ROOT='sdk'; DOTNET_CLI_HOME='dotnet'; NUGET_PACKAGES='nuget/packages'
    NUGET_HTTP_CACHE_PATH='nuget/cache'; NUGET_SCRATCH='nuget/tmp'
    NUGET_PLUGINS_CACHE_PATH='nuget/plugins'; PYTHONPYCACHEPREFIX='pycache'
    PYTHONUSERBASE='old/pyuser'; PIP_CACHE_DIR='pip'; R19_LIVE_OUTPUT='out/media'
    GOPATH='go'; GOCACHE='gocache'; GOMODCACHE='go/pkg/mod'; GOTMPDIR='tmp'
}
foreach ($key in $settings.Keys) {
    $location = "$w/$($settings[$key])"
    [IO.Directory]::CreateDirectory($location) | Out-Null
    [Environment]::SetEnvironmentVariable($key,$location,'Process')
}
$env:GOENV="$w/goenv"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_UI_LANGUAGE='en'
$env:DOTNET_CLI_USE_MSBUILD_SERVER='0'
$env:MSBUILDDISABLENODEREUSE='1'
$env:DOTNET_MULTILEVEL_LOOKUP='0'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1'
$env:NuGetAudit='false'
$env:UseSharedCompilation='false'
$env:DOTNET_TieredCompilation='0'
$env:COMPlus_TieredCompilation='0'
$env:PYTHONUTF8='1'
$env:PYTHONDONTWRITEBYTECODE='1'
$env:PYTHONPATH="$w/live/tools/MugenImporter"
$env:Path="$w/sdk;$w/python;$w/python/Scripts;$env:Path"

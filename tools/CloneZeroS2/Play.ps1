# Private keyboard launcher. No installation, registry or roster changes.
[CmdletBinding()]
param([switch]$Check)
$ErrorActionPreference = 'Stop'
$root = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if ((Get-PSDrive D).Free -lt 3GB) { throw 'D has less than 3 GiB free.' }
Push-Location -LiteralPath $root
try {
    . D:/KOF-D8/env.ps1
    . D:/KOF-Q/env.ps1
    $live = Join-Path $PSScriptRoot 'Live/bin/Release/net8.0/Live.dll'
    $dir = Join-Path $root 'build/s2'
    if (!(Test-Path -LiteralPath $live) -or !(Test-Path -LiteralPath "$dir/private.json")) {
        throw 'Missing private build. See docs/clone-zero-s2/README.md.'
    }
    if ($Check) {
        dotnet $live $dir check 2> "$dir/check.log"
        if ($LASTEXITCODE -ne 0) { throw "Private duel smoke test failed. See $dir/check.log" }
    } else {
        Write-Output 'P1  WASD   U/I punch   J/K kick   O Start'
        Write-Output 'P2  arrows   numpad 4/5 punch   1/2 kick   6 Start'
        dotnet $live $dir play 2> "$dir/play.log"
        if ($LASTEXITCODE -ne 0) { throw "See $dir/play.log" }
    }
} finally {
    Pop-Location
}

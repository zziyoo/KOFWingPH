# PowerShell 7. Run inside an already isolated .NET environment.
# The F7 checkout supplies the reviewed native rows. Private inputs remain local.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$CandidateCore,
    [Parameter(Mandatory)][string]$F7Checkout,
    [Parameter(Mandatory)][string]$PrivateInputs,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateSet('Current','Historical')][string]$EncodingMode='Current'
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$false
$root=[IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $root) { throw 'Choose a new private output directory.' }
$source=(Resolve-Path -LiteralPath $F7Checkout).Path
$core=(Resolve-Path -LiteralPath $CandidateCore).Path
$private=(Resolve-Path -LiteralPath $PrivateInputs).Path
$inputs=Get-Content -LiteralPath $private -Raw | ConvertFrom-Json
foreach ($field in 'F3','F4','F5','F6','Image','Wake') {
    if (-not $inputs.$field -or -not (Test-Path -LiteralPath $inputs.$field)) { throw "Missing $field." }
}
New-Item -ItemType Directory -Path $root | Out-Null
$assembly=Join-Path $root 'NewKOF.BattleCore.dll'
Copy-Item -LiteralPath $core -Destination $assembly
Write-Output "Assembly SHA256 $((Get-FileHash $assembly).Hash)"
$projectText=@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <AssemblyName>BattleCore.Tests</AssemblyName>
    <OutputType>Exe</OutputType>
    <UseAppHost>false</UseAppHost>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="NewKOF.BattleCore">
      <HintPath>../NewKOF.BattleCore.dll</HintPath>
      <Private>true</Private>
    </Reference>
  </ItemGroup>
</Project>
"@
$executables=@{}
foreach ($name in 'Contracts','Live','Import') {
    $dir=Join-Path $root $name
    New-Item -ItemType Directory -Path $dir | Out-Null
    Set-Content -LiteralPath "$dir/Probe.csproj" -Value $projectText -Encoding utf8NoBOM
    foreach ($item in Get-ChildItem "$source/tools/R19RootThrow$name/Replay" -File -Filter '*.cs') {
        $code=Get-Content -LiteralPath $item.FullName -Raw
        if ($EncodingMode -eq 'Historical') {
            $code=$code.Replace('BattleCheckpoint.Write(', 'BattleCheckpoint.WriteHistorical(')
            if ($name -eq 'Contracts' -and $item.Name -eq 'Program.cs') {
                $hook='var restored=program==null ?'
                if (-not $code.Contains($hook)) { throw 'Review the updated verifier before continuing.' }
                $code=$code.Replace($hook,'Check(bytes.AsSpan().SequenceEqual(wire),"saved bytes"); '+$hook)
            }
        }
        Set-Content -LiteralPath "$dir/$($item.Name)" -Value $code -Encoding utf8NoBOM
    }
    dotnet build "$dir/Probe.csproj" -c Release -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1
    if ($LASTEXITCODE) { throw "Build failed for $name." }
    $executables[$name]="$dir/bin/Release/net8.0/BattleCore.Tests.dll"
}
$failed=[Collections.Generic.List[string]]::new()
function Invoke-ThrowVerifier([string]$Case,[string]$Project,[string[]]$Arguments) {
    dotnet $executables[$Project] @Arguments 1> "$root/$Case.log" 2> "$root/$Case.err"
    $status=$LASTEXITCODE
    if ($status) { $failed.Add($Case) }
    Write-Output "$Case exit $status"
    Get-Content "$root/$Case.log" -Tail 1
    Get-Content "$root/$Case.err" -Tail 4
}
Invoke-ThrowVerifier F7 Contracts @('--image',$inputs.Image,'wakeup',$inputs.Wake)
Invoke-ThrowVerifier F3 Live @('verify',$source,$inputs.F3)
Invoke-ThrowVerifier F4 Contracts @('verify',$source,$inputs.F4)
Invoke-ThrowVerifier Legacy Contracts @('legacy',$source,$inputs.F3)
Invoke-ThrowVerifier F5 Import @('verify',"$source/tools/R19RootThrowImport/fixtures/linked.json","$source/docs/r19-root-throw-import/site.json",$inputs.F5)
Invoke-ThrowVerifier F6 Contracts @('--image',$inputs.Image,'verify',$source,$inputs.F6)
if ($failed.Count) { throw "Verification failed $($failed -join ', ')." }

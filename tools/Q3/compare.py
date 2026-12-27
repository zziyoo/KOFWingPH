"""Build unmodified branch cores in private scratch, then check each transition with Q3."""
from pathlib import Path
import argparse, hashlib, io, json, os, shutil, subprocess as sp, zipfile

PINS = {
    "D11": "0caac4daee55f306abc0f2df338108e04e60872e",
    "D12": "c2da00f763cdfc2e9eaaa07abccf0972b6a0c456",
    "F8": "2c73f41c8a70a90a782658a65069aad4775c351e",
    "F9": "bfd8748047c4a2cccf6a96d1eb0b02ae4a6514af",
}
DLL = "NewKOF.BattleCore.dll"


def build(project):
    sp.run(["dotnet", "build", str(project), "-c", "Release", "-p:NuGetAudit=false",
            "-p:UseSharedCompilation=false", "-v:q"], check=True)


def run(lane, work, reader):
    if os.name == "nt" and shutil.disk_usage(work).free < 3 * 1024**3:
        raise RuntimeError("Insufficient space for the branch build")
    root = work / lane
    root.mkdir()
    paths = ["core/BattleCore"]
    if lane.startswith("D"):
        paths += ["tests/BattleCore.Tests/R19CommandBirthTests.cs",
                  "docs/r19-root-command-helper-source-birth/slice.json",
                  "docs/r19-root-command-projectile/shot.json"]
    if lane == "D12":
        paths += ["tests/BattleCore.Tests/R19CommandImpactTests.cs",
                  "docs/r19-root-command-impact/impact.json"]
    data = sp.check_output(["git", "archive", "--format=zip", PINS[lane], *paths])
    with zipfile.ZipFile(io.BytesIO(data)) as files:
        for name in files.namelist():
            if name.endswith((".cs", ".csproj", ".json", ".props")):
                files.extract(name, root)
    core = root / "core/BattleCore"
    build(core / "BattleCore.csproj")
    original = core / "bin/Release/net8.0" / DLL
    env = os.environ.copy()
    env.pop("NEWKOF_D10_SLICE", None)
    for mode, assembly in [("Write", original), ("Read", reader)]:
        if not assembly:
            continue
        path = root / "tests" / mode
        path.mkdir(parents=True)
        shutil.copyfile(Path(__file__).with_name("Transitions.cs"), path / "Transitions.cs")
        shutil.copyfile(assembly, path / DLL)
        project = path / "Probe.csproj"
        project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <AssemblyName>BattleCore.Tests</AssemblyName>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <DefineConstants>{lane};{mode}</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="NewKOF.BattleCore" HintPath="{DLL}" />
    <PackageReference Include="xunit" Version="2.9.2" />
    <Compile Include="../BattleCore.Tests/*.cs" />
  </ItemGroup>
</Project>""", encoding="utf8")
        build(project)
        out = path / "bin/Release/net8.0"
        if (out / DLL).read_bytes() != assembly.read_bytes():
            raise RuntimeError("Wrong assembly")
        sp.run(["dotnet", str(out / "BattleCore.Tests.dll"), lane], cwd=root, env=env, check=True)
    hashes = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(root.glob("*.json"))}
    return dict(source=PINS[lane], files=hashes)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--work", required=True, type=Path)
    parser.add_argument("--reader", required=True, type=Path)
    parser.add_argument("--lanes", nargs="+", choices=PINS, default=list(PINS))
    args = parser.parse_args()
    work = args.work.resolve()
    work.mkdir(parents=True, exist_ok=False)
    results = {lane: run(lane, work, args.reader.resolve()) for lane in args.lanes}
    (work / "summary.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf8")

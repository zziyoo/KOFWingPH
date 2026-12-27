"""Compare dual-format restores with a live writer built from the D13 git object."""
import argparse
import gzip
import hashlib
import io
import json
from pathlib import Path
import shutil
import subprocess as sp
import zipfile

D13 = "b4f6be1d2704bf4145a8eaf79e3d3afb4777fb20"
DLL = "NewKOF.BattleCore.dll"
ROOT = Path(__file__).resolve().parents[2]


def guard(path):
    for folder in (ROOT, path):
        if shutil.disk_usage(folder).free < 3 * 1024**3:
            raise RuntimeError(f"Less than 3 GiB free on {folder}")


def build(project):
    guard(project.parent)
    sp.run(["dotnet", "build", project, "-c", "Release", "-p:NuGetAudit=false",
            "-p:UseSharedCompilation=false", "-v:q"], check=True, cwd=project.parent)
    return project.parent / "bin/Release/net8.0"


def writer(work):
    paths = ["core/BattleCore", "tests/BattleCore.Tests/R19CommandBranchTests.cs",
             "docs/r19-root-command-helper-source-birth/slice.json",
             "docs/r19-root-command-projectile/shot.json", "docs/r19-root-command-impact/impact.json"]
    archive = sp.check_output(["git", "archive", "--format=zip", D13, *paths], cwd=ROOT)
    with zipfile.ZipFile(io.BytesIO(archive)) as files:
        files.extractall(work)
    return build(work / "core/BattleCore/BattleCore.csproj") / DLL


def probe(work, mode, assembly):
    project = work / "tests" / mode / "Probe.csproj"
    project.parent.mkdir()
    shutil.copyfile(Path(__file__).with_name("D13Wire.cs"), project.with_suffix(".cs"))
    shutil.copyfile(assembly, project.parent / DLL)
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <AssemblyName>BattleCore.Tests</AssemblyName>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <DefineConstants>{mode}</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="../BattleCore.Tests/R19CommandBranchTests.cs" />
    <Reference Include="NewKOF.BattleCore" HintPath="{DLL}" />
    <PackageReference Include="xunit" Version="2.9.2" />
  </ItemGroup>
</Project>""", encoding="utf8")
    out = build(project)
    if (out / DLL).read_bytes() != assembly.read_bytes():
        raise RuntimeError(f"Unexpected {mode} Core")
    guard(work)
    return json.loads(sp.check_output(["dotnet", out / "BattleCore.Tests.dll"], cwd=work))


def compare(work, reader):
    work.mkdir(parents=True)
    guard(work)
    original = writer(work)
    expected = probe(work, "D13", original)
    if len(expected) != 16 or sum(expected.values()) != 6936:
        raise RuntimeError(f"Incomplete D13 run: {expected}")
    hashes = {}
    for name in expected:
        with gzip.open(work / (name + ".gz"), "rb") as stream:
            hashes[name] = hashlib.file_digest(stream, "sha256").hexdigest()
    if probe(work, "Q4", reader) != expected:
        raise RuntimeError("Incomplete Q4 replay")
    total, cases = sum(expected.values()), len(expected)
    report = dict(source=D13, steps=expected, transitions=total, commonInitialStates=cases,
                  differentWirePairs=total, nextStepRejections=2 * cases, originalWireAndOutputsSHA256=hashes)
    (work / "summary.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf8")
    print(f"{cases} D13 routes, {total} transitions, {total} distinct-format checkpoint pairs, "
          f"{2 * cases} post-boundary refusals")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--reader", type=Path, required=True)
    args = parser.parse_args()
    compare(args.work.resolve(), args.reader.resolve(strict=True))

"""Compare real D10/F7 writer bytes and subsequent frames with a built candidate Core.

Run in a checkout containing the pinned Git objects. Supply a fresh scratch path,
the Release NewKOF.BattleCore.dll, and F7's locally compiled hidden real.json.
Private checkpoint bytes, binaries and source extracts stay under scratch.
"""
import argparse
import io
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import zipfile


PINS = {"D": "5d3a30836529da271ac2731bc7729cf41654d6f0",
        "F": "ae5f12f0718ee05d8f3e398becb83dd914bf4e8f"}
TESTS = ["R19CommandBirthTests", "R19HitContextTests", "R19LiteralLiveTests",
         "R19RootCommandHelperTests", "R19RootReversalTests"]
DLL = "NewKOF.BattleCore.dll"


def extract(branch, root):
    paths = ["core/BattleCore"]
    if branch == "D":
        paths.extend(["tools/MugenImporter/mugen_importer", "tools/R19E", "tests/fixtures",
                      "docs/r19-root-command-helper-source-birth/slice.json"])
        paths.extend(f"tests/BattleCore.Tests/{name}.cs" for name in TESTS)
    else:
        paths.append("tools/R19RootThrowImport/fixtures/linked.json")
    data = subprocess.check_output(["git", "archive", "--format=zip", PINS[branch], *paths])
    with zipfile.ZipFile(io.BytesIO(data)) as files:
        for name in files.namelist():
            if name.endswith((".cs", ".csproj", ".py", ".json", ".cns", ".cmd", ".props", ".txt")):
                files.extract(name, root)


def build(project):
    subprocess.run(["dotnet", "build", str(project), "-c", "Release", "-p:NuGetAudit=false",
                    "-p:UseSharedCompilation=false"], check=True)


def probe(branch, root, reader, verify, env):
    # Keep writer and reader build outputs separate, even if DLL timestamps coincide.
    run = root / "tests" / ("Read" if verify else "Capture")
    run.mkdir(parents=True)
    shutil.copyfile(reader, run / DLL)
    shutil.copyfile(Path(__file__).with_name("Wire.cs"), run / "Wire.cs")
    project = run / "Wire.csproj"
    includes = "".join(f'<Compile Include="../BattleCore.Tests/{t}.cs" />' for t in TESTS) if branch == "D" else ""
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <AssemblyName>BattleCore.Tests</AssemblyName>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <DefineConstants>{branch}{";VERIFY" if verify else ""}</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="NewKOF.BattleCore" HintPath="{DLL}" />
    <PackageReference Include="xunit" Version="2.9.2" />
    {includes}
  </ItemGroup>
</Project>""", encoding="utf8")
    build(project)
    out = run / "bin/Release/net8.0"
    if (out / DLL).read_bytes() != reader.read_bytes():
        raise RuntimeError("Wrong Core assembly in probe output")
    subprocess.run(["dotnet", str(out / "BattleCore.Tests.dll"), str(root / "wires")],
                   cwd=root, env=env, check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--work", required=True, type=Path)
    parser.add_argument("--reader", required=True, type=Path)
    parser.add_argument("--program", required=True, type=Path)
    parser.add_argument("--branch", choices=PINS)
    args = parser.parse_args()
    print("reader sha256", hashlib.sha256(args.reader.read_bytes()).hexdigest(), flush=True)
    work = args.work.resolve()
    work.mkdir(parents=True, exist_ok=False)
    git = subprocess.check_output(["git", "rev-parse", "--absolute-git-dir"], text=True).strip()
    for branch in [args.branch] if args.branch else ("F", "D"):
        print(branch, PINS[branch], flush=True)
        root = work / branch
        extract(branch, root)
        (root / "wires").mkdir()
        core = root / "core/BattleCore"
        build(core / "BattleCore.csproj")
        env = dict(os.environ, GIT_DIR=git, PYTHONPATH=str(root / "tools/MugenImporter"),
                   R19_REAL_PROGRAM=str(args.program.resolve()))
        # Pin the D6 fixture geometry and D10 command slice to the archived tests.
        env.pop("R19_D6_ARCHIVES", None)
        env.pop("NEWKOF_D10_SLICE", None)
        probe(branch, root, core / "bin/Release/net8.0" / DLL, False, env)
        if branch == "D" and not args.branch:
            env["Q_PAIR_F7"] = str(work / "F")
        else:
            env.pop("Q_PAIR_F7", None)
        probe(branch, root, args.reader.resolve(), True, env)


if __name__ == "__main__":
    main()

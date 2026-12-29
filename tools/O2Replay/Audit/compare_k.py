"""Compare two native Core layouts with the unprojected eefc11b K recorder.

Requires .NET 8, a current .NET SDK and Python 3.11. The caller supplies a private
output directory and two Release cores. Only summary JSON is distributable.
The old K baseline and the original RosterReplay assertion remain independent.
"""

import argparse
import hashlib
import os
from pathlib import Path
import shutil
import subprocess

project="""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup>
  <TargetFramework>net8.0</TargetFramework>
  <ImplicitUsings>enable</ImplicitUsings>
  <Nullable>enable</Nullable>
  <UseAppHost>false</UseAppHost>
</PropertyGroup>
<ItemGroup>
  <Reference Include="NewKOF.BattleCore"><HintPath>$(LocalCore)</HintPath><Private>true</Private></Reference>
</ItemGroup>
</Project>
"""
def make(folder,root):
    dest=Path(folder)
    dest.mkdir(exist_ok=True)
    src=(Path(root)/'tools/RosterReplay/Program.cs').read_text(encoding='utf-8-sig')
    def part(start,end):
        if src.count(start)!=1 or src.count(end)!=1: raise ValueError((start,end))
        return src[src.index(start):src.index(end)]
    body=part('using System.Reflection;', 'if (args.Length')+"""
public static class RosterSteps
{
    public static IEnumerable<(string label, int frame, ushort a, ushort b, byte[] wire, int life0, int life1,
      (string kind,int target,int amount,int frame,int id,int source,string? move,string? grab,int? projectile)[] events, string? reason, int prior0, int prior1)> Run(string[] args)
    {
"""+part('var data =', 'using var baseline =')+part('var expert =','    if (baseline != null && baseline.ReadString()')+part('    var pair =','        if (baseline != null)')+part('        var result =','        var hash =')+"""
        var bytes = JsonSerializer.SerializeToUtf8Bytes(result,options);
        yield return (label, state.Frame, (ushort)input.Player1, (ushort)input.Player2, bytes,
           result.State.Fighters[0].Health, result.State.Fighters[1].Health,
           result.Events.Select(e => (e.Type.ToString(),e.TargetFighterId,e.Amount,e.Frame,e.EventId,e.SourceFighterId,e.MoveId,e.ThrowId,e.ProjectileId)).ToArray(),
           result.State.Round.IsFinished ? result.State.Round.Reason.ToString() : null, state.Fighters[0].Health,state.Fighters[1].Health);
        state=result.State;
    }
}
    }
}
"""
    (dest/'Steps.csproj').write_text(project,encoding='utf8')
    (dest/'RosterSteps.cs').write_text(body,encoding='utf8')



def main():
    parser = argparse.ArgumentParser(description="Compare independently generated K steps in two assembly contexts.")
    parser.add_argument("base", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("record", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--base-core", type=Path)
    parser.add_argument("--candidate-core", type=Path)
    parser.add_argument("--candidate-record", type=Path)
    cfg = parser.parse_args()
    base, candidate, archive = (p.resolve(strict=True) for p in (cfg.base, cfg.candidate, cfg.record))
    work = cfg.output.resolve()
    record = cfg.candidate_record.resolve(strict=True) if cfg.candidate_record else work/"candidate.bin"
    if hashlib.sha256(archive.read_bytes()).hexdigest() != "982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0":
        raise ValueError("Expected O2 K record.bin")
    def core(root, path):
        return (path or root/"core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll").resolve(strict=True)
    old, new = core(base,cfg.base_core), core(candidate,cfg.candidate_core)
    template = Path(__file__).resolve().with_name("RosterDelta.cs")
    work.mkdir(parents=True, exist_ok=False)
    os.chdir(work)
    # Use one immutable copy for both candidate recording and replay builds.
    pinned = []
    for name, source in (("baseline",old),("candidate",new)):
        folder = work/name
        folder.mkdir()
        pinned.append(shutil.copyfile(source,folder/"NewKOF.BattleCore.dll"))
    old,new=pinned

    def build(folder, dll):
        command = ["dotnet","build",folder,"-c","Release","-m:1","-p:UseSharedCompilation=false","-p:NuGetAudit=false"]
        if dll:
            command.append(f"-p:LocalCore={dll}")
        subprocess.run(command,check=True)

    # Always use the original private-field writer. A candidate may independently
    # carry an O2 compatibility writer that hides fields from this diagnostic.
    make("left",base)
    make("right",base)
    build("left",old)
    build("right",new)
    host=Path("host")
    host.mkdir()
    (host/"Host.csproj").write_text(project.split("<ItemGroup>")[0].replace("<TargetFramework>", "<OutputType>Exe</OutputType><TargetFramework>")+"</Project>",encoding="utf8")
    shutil.copyfile(template, host/"Program.cs")
    build("host",None)
    rel="bin/Release/net8.0/"
    if not cfg.candidate_record:
        capture=Path("capture")
        capture.mkdir()
        (capture/"RosterReplay.csproj").write_text(project.replace("<TargetFramework>", "<OutputType>Exe</OutputType><TargetFramework>"), encoding="utf8")
        shutil.copyfile(base/"tools/RosterReplay/Program.cs",capture/"Program.cs")
        build("capture",new)
        with Path("capture.log").open("wb") as log:
            subprocess.run(["dotnet",capture/rel/"RosterReplay.dll",candidate,record],stdout=log,check=True)
    return subprocess.run(["dotnet",host/rel/"Host.dll","left/"+rel+"Steps.dll","right/"+rel+"Steps.dll",
                           base,candidate,archive,"result.json",record]).returncode


if __name__=="__main__":
    raise SystemExit(main())

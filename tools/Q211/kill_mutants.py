"""Run with the same 22 arguments as RouteCheck --active-intercept (Linux)."""
from pathlib import Path
import resource
import shutil
from subprocess import run, PIPE, STDOUT
import sys
from tempfile import TemporaryDirectory

# Each edit is applied alone. Move its witness to the front without changing
# the inputs, assertions, prior-session RED check or comparison order in Step.
EDITS=(
    ('result from scan', 'ff-step',696,'AirIntercept',
     'if(dx<0 || dy<0)continue;', 'if(run.Far?.ActiveTick==2 || dx<0 || dy<0)continue;'),
    ('phantom reach', 'ff-five',696,'AirIntercept',
     'if(dx<0 || dy<0)continue;', 'if(dx < -1.1f || dy<0)continue;'),
    ('wrong gap after pursuit', 'ff-near',800,'Reselect',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX),',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX)+(a.Pursuit?.Run==null?0:1),'),
    ('sixth scan', 'ff-four',677,'RunWhiff',
     'ActiveLimit(bool lateBrake)=>lateBrake?3:2;', 'ActiveLimit(bool lateBrake)=>lateBrake?3:3;')
)


def replace(file,old,new):
    source=file.read_text()
    if source.count(old)!=1:
        raise ValueError('mutation site changed '+file.name)
    file.write_text(source.replace(old,new))


def exercise(args,edits=EDITS,option='--active-intercept',boundary=lambda _:687):
    if len(args)!=22 or args[14]!=option:
        raise ValueError('expected RouteCheck '+option+' arguments')
    resource.setrlimit(resource.RLIMIT_CORE,(0,0))
    root=Path(__file__).resolve().parents[2]
    core=Path('core/BattleCore')
    cli=Path('tools/Q175/RouteCheck')
    with TemporaryDirectory(prefix='active-intercept-') as private:
        temp=Path(private)
        # Only source and project files. Original archives, traces and linked
        # products remain in their existing private directories.
        for folder in (core,cli):
            for f in (root/folder).rglob('*'):
                rel=f.relative_to(root)
                if f.suffix in ('.cs','.csproj') and not {'bin','obj'}.intersection(rel.parts):
                    (temp/rel).parent.mkdir(parents=True,exist_ok=True)
                    shutil.copyfile(f,temp/rel)
        for label,case,t,module,old,new in edits:
            path=core/'Combat'/('SourceActualNeutralProgram.'+module+'.cs')
            program=cli/'Program.cs'
            replace(temp/path,old,new)
            replace(temp/program,'foreach(var name in cases)',
                    f'foreach(var name in cases.OrderByDescending(n=>n=="{case}"))')
            run(['dotnet','build',str(temp/cli),'-c','Release','-p:RunAnalyzers=false',
                 '-p:NuGetAudit=false','--verbosity','quiet'],check=True)
            test=run(['dotnet',str(temp/cli/'bin/Release/net8.0/RouteCheck.dll'),*args],
                     stdout=PIPE,stderr=STDOUT,text=True,timeout=600)
            prefix=f'InvalidDataException: {case} seat0 t{t}\n'
            red=f'RED {case} seat0 prior rejects at t{boundary(case)}'
            if test.returncode==0 or prefix not in test.stdout or red not in test.stdout:
                raise RuntimeError(f'{label} survived or failed elsewhere\n'+test.stdout[-2000:])
            print('killed',label,case,t,flush=True)
            for rel in (path,program):
                shutil.copyfile(root/rel,temp/rel)


if __name__=='__main__':
    exercise(sys.argv[1:])

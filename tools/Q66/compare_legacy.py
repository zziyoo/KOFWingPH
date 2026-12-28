"""Replay the frozen Q63 checks against both Core builds. Publish only a digest."""
from hashlib import sha256
from io import BytesIO
from pathlib import Path
import re
import subprocess
import sys
from tempfile import TemporaryDirectory
from xml.sax.saxutils import quoteattr
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
BASE = '5c883fefeadaf2c054ff000c54a216c21ca12421'
SUITE = 'tools/Q63/ActualMixedSessionCheck'
INPUTS = ('d75e83a6b9bdb50dac77dbac8abd0afdc70e0009743ab4c789354f991b9fe896',
          'ad68574e2fe44ebdb309736bcb68c336e1533f07412dc1bc71026704ec85023a')


def git(*args):
    return subprocess.check_output(['git', *args], cwd=ROOT)


def instrument():
    # Keep all assertions and both restore loops. Observe each transition
    # once, including the walking/attack prefix before rejected contact five.
    source = git('show', BASE + ':' + SUITE + '/Program.cs').decode('utf-8-sig')
    at = source.index('static void Check(')
    source = source[:at] + """
using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(
    System.Security.Cryptography.HashAlgorithmName.SHA256);
int records=0;
void Add(byte[] data)
{
    Span<byte> size=stackalloc byte[4];
    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(size,data.Length);
    hash.AppendData(size);
    hash.AppendData(data);
}
void Observe(BattleStepResult result)
{
    Add(BattleCheckpoint.Write(result.State));
    Add(JsonSerializer.SerializeToUtf8Bytes(result.Events));
    records++;
}
""" + source[at:]
    for line, name in [('state=r.State;', 'r'), ('cap=tail.State;', 'tail')]:
        if source.count(line) != 1:
            raise ValueError('unrecognized restore loop')
        source = source.replace(line, f'Observe({name});' + line)
    return source + """
Check(records==steps && steps==5880,"Q63 observation count");
Console.WriteLine("Q63 SHA256 "+Convert.ToHexString(hash.GetHashAndReset()));
"""


def run(inputs):
    if tuple(sha256(f.read_bytes()).hexdigest() for f in inputs) != INPUTS:
        raise ValueError('Q63 requires both exact original session products')
    with TemporaryDirectory() as work:
        scratch = Path(work).resolve()
        with ZipFile(BytesIO(git('archive', '--format=zip', BASE, 'core/BattleCore'))) as archive:
            archive.extractall(scratch / 'frozen')
        program = instrument()
        result = []
        for tag, tree in [('Q65', scratch / 'frozen'), ('candidate', ROOT)]:
            runner = scratch / tag
            runner.mkdir()
            reference = quoteattr(str(tree / 'core/BattleCore/BattleCore.csproj'))
            project = git('show', BASE + ':' + SUITE + '/ActualMixedSessionCheck.csproj').decode('utf-8-sig')
            project = project.replace('"../../../core/BattleCore/BattleCore.csproj"', reference)
            (runner / 'LegacyCheck.csproj').write_text(project, encoding='utf-8')
            (runner / 'Program.cs').write_text(program, encoding='utf-8')
            log = subprocess.check_output(['dotnet', 'run', '-c', 'Release', '-p:NuGetAudit=false',
                                           '--project', runner, '--', *inputs], cwd=ROOT, text=True)
            digest, = re.findall(r'^Q63 SHA256 ([A-F0-9]{64})$', log, re.M)
            print(tag, digest, flush=True)
            result.append(digest)
        if result[0] != result[1]:
            raise ValueError('legacy checkpoint/event bytes changed')


if __name__ == '__main__':
    run([Path(s).resolve() for s in sys.argv[1:]])

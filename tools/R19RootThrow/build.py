"""Build a disposable observer from the immutable Ikemen tree, never edit a checkout."""
import io
import os
from pathlib import Path
import shutil
import subprocess
import sys
import zipfile

HERE = Path(__file__).resolve().parent
PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"


def build(repo, out, bash, extend=None):
    out.mkdir(parents=True, exist_ok=False)
    with zipfile.ZipFile(io.BytesIO(subprocess.check_output(
            ["git", "-C", repo, "archive", "--format=zip", PIN]))) as z:
        z.extractall(out)
    edits = {
        "system": [('func (s *System) action() {\n\tif s.matchPaused() {\n\t\treturn\n\t}', 'defer finishThrow()')],
        "input": [('// Convert bool slice back to named inputs', 'buttons = keyThrow(char,buttons)')],
        "char": [
            ('func (cl *CharList) action() {', 'startThrow()'),
            ('c.stchtmp = true', 'traceThrow("request",c,c.ss.prevno)'),
            ('func (c *Char) stateChange2() bool {\n\tif c.stchtmp && !c.hitPause() {\n\t\tc.ss.sb.init(c)', 'traceThrow("init",c)'),
            ('p2s = true', 'traceThrow("p2",getter,c.id,hd.attr,hd.p2getp1state,hitResult)'),
            ('if !c.checkHitByAllSlots(getter.playerNo, getter.id, ghd.attr, attrsca, -1, -1) {',
             'traceThrow("immune",c,getter.id,ghd.attr)'),
            ('c.addTarget(getter.id)\n\t\tgetter.ghv.addId(c.id, c.gi().data.airjuggle)',
             'traceThrow("acquire",c,getter.id,hd.attr,hitResult,hd.id)'),
            ('t.bindPos = [...]float32{x, y, z}', 'traceThrow("bound",t,c.id,x,y)'),
            ('t.lifeAdd(-dmg, true, true)', 'traceThrow("paid",t,c.id,add,dmg,kill)'),
        ],
        "bytecode": [('\n\t\t\tif sc.Run(c, ps) {', 'recordThrow(c,sc)')],
    }
    for file, pairs in edits.items():
        path = out / "src" / (file + ".go")
        text = path.read_text(encoding="utf-8")
        for key, line in pairs:
            if text.count(key) != 1:
                raise ValueError((key, text.count(key)))
            if file == "bytecode":
                text = text.replace(key, "\n\t\t\t" + line + key)
            else:
                text = text.replace(key, key + "\n\t" + line)
        path.write_text(text, encoding="utf-8", newline="\n")
    shutil.copyfile(HERE / "observe.go.txt", out / "src/observe_throw.go")
    if extend is not None:
        extend(out / "src")
    env = dict(os.environ, BUILD_FFMPEG="no", DEBUG_BUILD="1")
    subprocess.run([bash, "./build/build.sh", "Win64"], cwd=out, env=env, check=True)


if __name__ == "__main__":
    build(sys.argv[1], Path(sys.argv[2]), sys.argv[3])

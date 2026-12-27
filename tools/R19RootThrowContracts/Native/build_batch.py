"""Instrument a private copy of the pinned F3 observer with one initial native save."""
from pathlib import Path
import os
import subprocess
import sys


def replace_once(raw, old, new):
    if raw.count(old) != 1:
        raise ValueError(old)
    return raw.replace(old, new)


def build(folder, bash):
    engine = folder / "engine"
    path = engine / "src/observe_throw.go"
    raw = path.read_text(encoding="utf-8")
    raw = replace_once(raw, "var audit struct {", """var opening *GameState
var sequence []struct { Frames int; Inputs [][2]int; Restore bool }
var openingClock int32
var audit struct {""")
    raw = replace_once(raw, "step>1500", "step>5200")
    raw = replace_once(raw, ' if step-epoch>=audit.Frames-1{stream.Close();os.Exit(0)}', """
 if step == epoch {
  if more,err:=os.ReadFile("sequence.json");err==nil{
   if err=json.Unmarshal(more,&sequence);err!=nil{panic(err)}
   sys.savePool.curStateID=2
   sys.savePool.Free(2)
   opening=NewGameState()
   opening.SaveState(2)
   openingClock=gameClock
  }
 }
 if step-epoch>=audit.Frames-1{
  if len(sequence)==0 {stream.Close();os.Exit(0)}
  audit=sequence[0]
  sequence=sequence[1:]
  sys.loadPool.curStateID=2
  sys.loadPool.Free(2)
  opening.LoadState(2)
  // Only reset the observer's row counter. No engine time, character or pad history writes.
  step=epoch
  if sys.gameTime()!=openingClock+1{panic("clock on native load")}
  for i:=0;i<2;i++{traceThrow("end",sys.chars[i][0],epoch,openingClock,sys.gameTime())}
 }
""")
    path.write_bytes(raw.encode())
    subprocess.run([bash, "./build/build.sh", "Win64"], cwd=engine, check=True,
                   env=dict(os.environ, BUILD_FFMPEG="no", DEBUG_BUILD="1", GOMAXPROCS="2"))


if __name__ == "__main__":
    build(Path(sys.argv[1]).resolve(), sys.argv[2])

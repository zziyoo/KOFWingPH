#!/usr/bin/env python3
"""Check exact native referee fade hold vs button skip, not source State180 completion."""
from pathlib import Path
import argparse
import importlib.util
import subprocess
import tempfile

CASES=r'''
 {
  s:=setup();l:=s.chars[1][0];l.life=0;l.setSCF(SCF_ko|SCF_over_ko);end(s)
  h:=&Char{};s.chars[0]=append(s.chars[0],h)
  s.intro=-126;s.flags=GSF_roundnotover
  for i:=0;i<5;i++{s.stepRoundState()}
  Test("F33 RoundNotOver holds actual start-of-fade boundary, not source helper liveness or WinKO",
       s.finishType==FT_KO&&s.intro==-126&&!s.fightScreen.round.fadeOut.isActive()&&!h.destroyed&&s.chars[0][0].ss.no==180)
  s.flags=0;s.stepRoundState()
  Test("F33 dropping RoundNotOver starts fade at the real boundary without implicit Helper destruction",
       s.intro==-127&&s.fightScreen.round.fadeOut.isActive()&&!h.destroyed)
 }
 {
  s:=setup();l:=s.chars[1][0];l.life=0;l.setSCF(SCF_ko|SCF_over_ko);end(s)
  s.flags=GSF_roundnotover|GSF_roundnotskip
  s.button=true;s.stepRoundState()
  Test("F33 RoundNotSkip separately rejects host button skip even when RoundNotOver is set",!s.winskipped&&s.intro>-100)
  s.flags=GSF_roundnotover;s.stepRoundState()
  Test("F33 removing RoundNotSkip lets actual host button skip notwithstanding RoundNotOver",
       s.winskipped&&s.intro==-127&&s.fightScreen.round.fadeOut.isActive())
 }
 fmt.Println("4/4 F33 actual native fade/skip separation; authored screen timing and no full render")
'''
def main():
 p=argparse.ArgumentParser(description=__doc__)
 p.add_argument('template',type=Path);p.add_argument('reference',type=Path);p.add_argument('--go',required=True)
 a=p.parse_args();spec=importlib.util.spec_from_file_location('ref_f26',a.template)
 m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
 text=m.program(a.reference)
 key=' fmt.Printf("%d/%d exact native source microcases'
 assert text.count(key)==1
 text=text.replace(key,CASES+key)
 with tempfile.TemporaryDirectory(prefix='newkof-f33-exit-')as td:
   file=Path(td)/'probe.go';file.write_text(text,encoding='utf-8')
   subprocess.run([a.go,'run',str(file)],check=True)
if __name__=='__main__':main()

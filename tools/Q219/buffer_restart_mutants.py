"""Mutate the command clock and the live release separately. Same args as RouteCheck."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise

CLOCK=('Input','SourceReleaseClock')
TIMERS=(
    ('keep the completed turn','restart',518,CLOCK,
     'if(completed || start<0','if(start<0'),
    ('discard the last valid turn','tail25',518,CLOCK,
     'frame-t<=window','frame-t<window'),
    ('reuse a stale turn','tail26',519,CLOCK,
     'frame-t<=window','frame-t<=window+1'),
    ('clear before the pre-turn boundary','turn24',506,CLOCK,
     'frame-start>=window','frame-start>=window-1'),
)
HOST=(
    ('use the held back timestamp alone','restart',518,'Release',
     '!FreshRelease(chain,edge,frame,out bool complete)','!FreshRelease(chain,edge,frame,out bool complete) || edge.Time>0'),
    ('ignore the consumed button on FF','earliest',503,'BufferRestart',
     't==actor.Frame,t==chain.Ready','t==actor.Frame,false'),
    ('charge an extra approach step','miss',518,'BufferRestart',
     'edge.Time!=frame-walk.Start','edge.Time+1!=frame-walk.Start'),
    ('switch to the far owner on release','near',518,'Reselect',
     'if(near)\n        {','if(near && !sequence.CanBufferRestart)\n        {'),
)


def main():
    def expected(case,t):
        return f'InvalidDataException: Command drift {case} seat0 t{t}\n'
    exercise(sys.argv[1:],TIMERS,'--buffer-restart',wall_cases=True,component_failure=expected)
    exercise(sys.argv[1:],HOST,'--buffer-restart',lambda k:503 if k=='earliest' else 518,wall_cases=True)


if __name__=='__main__':
    main()

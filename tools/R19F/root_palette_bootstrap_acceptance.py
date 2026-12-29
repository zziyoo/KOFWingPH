"""Owned palette providers using real selected ACTs and source-opening controllers."""
import argparse
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import zipfile

from component_acceptance import ROOT
from root_integer_acceptance import generate as integer_recipe


def with_base_palette_sprite(body):
    data=bytearray(body)
    count=struct.unpack_from('<I',data,20)[0]
    first=struct.unpack_from('<I',data,24)[0]
    assert count and first==512
    record=first
    while (following:=struct.unpack_from('<I',data,record)[0]):record=following
    length=struct.unpack_from('<I',data,first+4)[0]
    copy=data[first:first+32+length]
    struct.pack_into('<I',copy,0,0)
    struct.pack_into('<HHH',copy,12,0,0,0)
    struct.pack_into('<I',data,record,len(data))
    struct.pack_into('<I',data,20,count+1)
    return bytes(data+copy)


def generate(out: Path, case="one"):
    out.mkdir(parents=True,exist_ok=False)
    base=integer_recipe(out/"bank","persistent").parent
    opening_input=case.startswith("input-")
    config=case.startswith("input-preintro-config")
    dynamic=case.startswith("input-preintro-config-exit")
    parent_writes=case.startswith("input-preintro-config-parent")
    own_projection=case.startswith("input-preintro-config-projection-")
    nested_projection=case.startswith("input-preintro-config-nested-projection-")
    direct_projection=case.startswith("input-preintro-config-direct-projection-")
    own_hit_eligibility=case.startswith("input-preintro-config-not-hit-by-")
    count_case=case.removeprefix("input-preintro-config-global-bars-retained-count-") if case.startswith("input-preintro-config-global-bars-retained-count-") else None
    screen_case=count_case[7:] if count_case and count_case.startswith("screen-") else None
    if screen_case:count_case="active"
    local_power={
        "input-preintro-config-power-true":"(3**5)=243",
        "input-preintro-config-power-false":"(3**5)=244",
        "input-preintro-config-power-signed":"((-2)**5)=-32",
        "input-preintro-config-power-zero":"(0**0)=1",
        "input-preintro-config-power-old":"(3**5)=243",
        "input-preintro-config-power-unknown":"(3**5)=243",
        "input-preintro-config-power-overflow":"(2**31)=0",
        "input-preintro-config-power-overflow-in-range-exponent":"(3**30)=0",
        "input-preintro-config-power-negative-exponent":"(2**-1)=0",
        "input-preintro-config-power-float":"(3.0**5)=243",
        "input-preintro-config-power-computed":"((1+2)**5)=243",
        "input-preintro-config-power-min-token":"(-2147483648**1)=-2147483648",
        "input-preintro-config-power-late":"(3**5)=243",
    }.get(case)
    selected=2 if case in ("input-preintro-config-power-false","two","no-writer","reset-two","input-cool","input-preintro-cool","input-preintro-config-cool","input-preintro-config-exit-cool","input-preintro-config-parent-cool") else 1
    archive=out/"owned.zip"
    with zipfile.ZipFile(base/"original.zip") as old, zipfile.ZipFile(archive,"x",compression=zipfile.ZIP_DEFLATED) as new:
        for key in old.namelist():
            raw=old.read(key)
            if key.endswith(".def"):
                raw+=b"\npal1=warm.act\npal2=cool.act\n"
                if case in ("input-preintro-config-power-old","input-preintro-config-power-unknown"):
                    marker=b"mugenversion=1.0"
                    assert raw.count(marker)==1
                    raw=raw.replace(marker,b"mugenversion=06,14,2004" if case.endswith("old") else
                                    b"mugenversion=1.0\nikemenversion=0.99")
                if case in ("input-constants-body","input-constants-action"):
                    raw=raw.replace(b"cns=lantern.cns",b"cns=data-only.cns")
            elif key.endswith(".sff"):
                raw=with_base_palette_sprite(raw)
            elif key.endswith(".air"):
                raw+=b"\n[Begin Action 9904]\n1800,0,0,0,2\n"
                if config:
                    raw+=b"\n[Begin Action 9905]\n"+(b"1800,0,0,0,-1\n" if case=="input-preintro-config-visible" or own_projection else b"-1,0,0,0,-1\n")
                if opening_input:raw=raw.replace(b"[Begin Action 9904]\n",b"[Begin Action 9904]\nLoopStart\n")
                if count_case:raw+=b"\n[Begin Action 3391]\n1800,0,0,0,2\n1800,1,0,0,3\n[Begin Action 3392]\n1800,2,0,0,2\n1800,4,0,0,-1\n"
                if screen_case:
                    raw=raw.replace(b"1800,0,0,0,2\n1800,1,0,0,3\n[Begin Action 3392]\n1800,2,0,0,2\n1800,4,0,0,-1",b"1800,0,22,84,2\n1800,1,24,85,3\n[Begin Action 3392]\n1800,2,18,39,2\n1800,4,22,84,-1")
                    if screen_case.startswith("air-loop-"):
                        kind,position=screen_case.split("-")[2:]
                        action,first,last=(b"3391",b"1800,0,22,84,2",b"1800,1,24,85,3") if kind=="finite" else (b"3392",b"1800,2,18,39,2",b"1800,4,22,84,-1")
                        assert position in ("first","second","end")
                        marker=first if position=="first" else last
                        replacement=marker+b"\nLoopStart" if position=="end" else b"LoopStart\n"+marker
                        assert raw.count(marker)==1;raw=raw.replace(marker,replacement,1)
                    if screen_case=="air-extra":raw=raw.replace(b"1800,2,18,39,2",b"1800,2,18,39,2,,AS140D100")
                    if screen_case=="air-flip":raw=raw.replace(b"1800,2,18,39,2",b"1800,2,18,39,2,H")
                    if screen_case=="air-interpolate":raw=raw.replace(b"1800,2,18,39,2",b"Interpolate Offset\n1800,2,18,39,2")
                if screen_case: # Both empty trailing AIR fields are omissions, not authored blend/rotation.
                    raw=raw.replace(b"1800,1,24,85,3\n",b"1800,1,24,85,3,,\n")
                if nested_projection or direct_projection:raw+=b"\n[Begin Action 9906]\n1800,0,0,0,-1\n"
            elif key.endswith(".cns"):
                text=raw.decode()
                if case=="reset-two":text=text.replace("intpersistindex=31","intpersistindex=32")
                text,count=re.subn(r"(?s)\[State -2, actual mode activation\].*?(?=\[State -2, real resettable slot writer\])","",text)
                assert count==1
                phase=1 if case=="other-opening-writer" else 2
                text=text.replace("trigger1=1\nvar(20)=1",f"trigger1=RoundState={phase}\nvar(20)=1")
                text=text.replace("trigger1=GameTime>=4","triggerall=RoundState=2\ntrigger1=GameTime>=4")
                creator=f"""[State -2, source palette chooser]
type=Helper
triggerall=RoundState={2 if case=='during-live' else 1}
triggerall=Alive && !IsHelper
triggerall=Var(31)=0
trigger1=NumHelper(77)=0
id=77
stateno=705
keyctrl=0
pausemovetime=0
supermovetime=0
"""
                if case.startswith("input-preintro"):
                    creator=creator.replace("triggerall=RoundState=1\ntriggerall=Alive && !IsHelper\ntriggerall=Var(31)=0\ntrigger1=NumHelper(77)=0",
                        "trigger1=RoundsExisted=0 && RoundState=0 && NumHelper(77)=0 && !IsHelper && Alive")
                    if case=="input-preintro-age-one":
                        creator=creator.replace("RoundsExisted=0","RoundsExisted=1")
                    if case=="input-preintro-unretained":
                        text=text.replace("intpersistindex=31","intpersistindex=32")
                    if case=="input-preintro-foreign-global":
                        text=text.replace("trigger1=GameTime>=4","trigger1=RoundsExisted=0 && GameTime>=4",1)
                if case=='unresolved-command':
                    creator=creator.replace('trigger1=NumHelper(77)=0','trigger1=NumHelper(77)=0 && Command="release lantern"')
                if config and case!="input-preintro-config-missing":
                    cfg="""[State -2, an independent configuration owner]
type=Helper
trigger1=Alive && !IsHelper && NumHelper(94)=0
id=94
stateno=706
keyctrl=0
postype=p1
pos=0,9999
pausemovetime=2147483647
supermovetime=2147483647
"""
                    if case.endswith("-zero-budget"):
                        cfg=cfg.replace("pausemovetime=2147483647","pausemovetime=0").replace("supermovetime=2147483647","supermovetime=0")
                    if case.endswith("-split-budget"):
                        cfg=cfg.replace("supermovetime=2147483647","supermovetime=0")
                    creator=creator+cfg if case=="input-preintro-config-reverse" else cfg+creator
                text=text.replace("[Statedef -1]",creator+"[Statedef -1]")
                text=text.split("[State 17, initially enter source AIR]")[0]
                text+="""[State 17, use the actual selected mode after opening]
type=ChangeAnim
trigger1=Time=0
value=ifelse(Var(31)=4,9901,9902)
[State 17, immutable ground entry]
type=VelSet
trigger1=Time=0
x=0
y=0
[Statedef 705]
type=S
movetype=I
physics=N
anim=9904
[State 705, private same-number helper slot is not the root]
type=VarSet
trigger1=1
var(31)=99
[State 705, source author first palette branch]
type=ParentVarSet
triggerall=Time=0
trigger1=PalNo=1
var(31)=4
"""
                if case!='no-writer':
                    second=1 if case=='overlap' else 2
                    text+=f"""[State 705, source author second palette branch]
type=ParentVarSet
triggerall=Time=0
trigger1=PalNo={second}
var(31)=7
"""
                text+="""[State 705, one real controller phase]
type=DestroySelf
trigger1=Time=0
"""
                if opening_input:
                    # All variants are independent authored CNS inputs; no sidecar mutation.
                    ordinary=0 if case=="input-zero-clock" else 2
                    super_clock=0 if case=="input-zero-clock" else 2147483647
                    marker="id=77\nstateno=705\nkeyctrl=0\npausemovetime=0\nsupermovetime=0"
                    creation=f"id=77\nstateno=705\npostype=p1\nkeyctrl=1\npersistent=0\npausemovetime={ordinary}\nsupermovetime={super_clock}"
                    if case=="input-bad-budget":creation=creation.replace("pausemovetime=2","pausemovetime=-1")
                    positions={"input-offstage-logic":"1000,9999","input-offstage-y":"0,9999",
                               "input-offstage-overrange":"0,1000001","input-offstage-wrong-side":"0,9999",
                               "input-preintro":"0,9999","input-preintro-cool":"0,9999",
                               "input-preintro-replacement":"0,9999"}
                    if case in positions:
                        placement="postype="+("p2" if case=="input-offstage-wrong-side" else "p1")
                        creation=creation.replace("postype=p1",placement+"\npos="+positions[case],1)
                    assert text.count(marker)==1
                    text=text.replace(marker,creation)
                    cmds="""[Command]
name="opening select"
command=x
time=1
buffer.time=1
buffer.hitpause=0
buffer.pauseend=0
[Command]
name="opening forward"
command=/$F
time=1
buffer.time=1
buffer.hitpause=0
buffer.pauseend=0
"""
                    if case=="input-remap":cmds="[Remap]\nx=y\n"+cmds
                    if case=="input-buffered":cmds=cmds.replace("buffer.time=1","buffer.time=2",1)
                    text=cmds+text.split("[State 705, private same-number helper slot is not the root]")[0]
                    if case!="input-omitted-control":
                        old_header="[Statedef 705]\ntype=S\nmovetype=I\nphysics=N\n"
                        assert text.count(old_header)==1
                        text=text.replace(old_header,old_header+"ctrl=0\n",1)
                    text=text.replace('ifelse(Var(31)=4,9901,9902)','ifelse(Var(31)<6,9901,9902)')
                    # Source control is locked during this bounded opening; the
                    # shared -1 runs on keyctrl helpers and must be ineligible.
                    text=text.replace('type=ChangeState\ntriggerall=statetype=S','type=ChangeState\ntriggerall=ctrl\ntriggerall=statetype=S')
                    text=text.replace('trigger1=ctrl && command=', 'trigger1=command=')
                    if case=="input-preempt":
                        text=text.replace('triggerall=ctrl\ntriggerall=statetype=S','triggerall=statetype=S',1)
                    if case=="input-birth-no-command":
                        text=text.replace('trigger1=command="reverse lantern"','trigger1=Time=0',1)
                    if case=="input-birth-command-or":
                        text=text.replace('trigger1=command="reverse lantern"',
                                          'trigger1=command="reverse lantern" || Time=0',1)
                    if case=="input-birth-rng":
                        text=text.replace('trigger1=command="reverse lantern"',
                                          'trigger1=Random>=0 && command="reverse lantern"',1)
                    text+="""[State 705, independently remember requested opening mode]
type=VarSet
trigger1=Command="opening select" && Command="opening forward"
var(31)=1
"""
                    if config and not dynamic:
                        selector="94" if selected==1 else "94,0"
                        if case=="input-preintro-config-index":selector="94,1"
                        value=f"Helper({selector}), Var(4)"
                        if case=="input-preintro-config-capture-native-list":
                            value="HitDefAttr = A, NP, SP"
                        text+=f"""[State 705, capture the actual own earlier configuration actor]
type=VarSet
trigger1=1
var(6)={value}
"""
                    deadline=11 if case=="input-too-long" else 3
                    ready=f"Time={deadline}"
                    if dynamic:
                        text="""[Defaults]
command.time=15
command.buffer.time=1
[Command]
name="begin immediately"
command=s
time=1
"""+text
                        if case=="input-preintro-config-exit-start-wrong":text=text.replace("command=s\ntime=1","command=y\ntime=1",1)
                        if case=="input-preintro-config-exit-start-buffer":text=text.replace("command.buffer.time=1","command.buffer.time=2",1)
                        ready="Var(8)=1"
                        counter=7
                        decision=f"""[State 705, author chooses when to retire]
type=VarSet
triggerall=RoundState>=1
trigger1=Command="begin immediately"
trigger2=Var({counter}) >= (Helper(94), Var(4))*60+1
var(8)=1
"""
                        if case=="input-preintro-config-exit-inline":
                            decision=decision.replace('Command="begin immediately"\ntrigger2=', 'Command="begin immediately" || ')
                        if case=="input-preintro-config-exit-expr-helper":
                            decision=decision.replace("Helper(94)","Helper(93+1)")
                        if case=="input-preintro-config-exit-expr-index":
                            decision=decision.replace("Helper(94)","Helper(94,1-1)")
                        if case=="input-preintro-config-exit-expr-slot":
                            decision=decision.replace("Var(4)","Var(2+2)")
                        if case=="input-preintro-config-exit-unparsed-shape":
                            decision=decision.replace(f"Var({counter}) >= (Helper(94), Var(4))*60+1",
                                                      "HitDefAttr = A, NP, SP")
                        if case=="input-preintro-config-exit-stage-two":
                            decision=decision.replace("var(8)=1","trigger3=RoundState>=2\nvar(8)=1")
                        clocks="""[State 705, reset actual phase-zero counter]
type=VarSet
trigger1=RoundState=0
var(7)=0
[State 705, update source counter after exit check]
type=VarAdd
trigger1=RoundState>=1
var(7)=1
"""
                        text+=clocks+decision if case=="input-preintro-config-exit-counter-order" else decision+clocks
                    for palette,normal,requested in ((1,4,6),(2,5,8)):
                        for pred,mode in (("=0",normal),(">0",requested)):
                            if case=="input-overlap" and pred==">0":pred="=0"
                            if case=="input-gap" and palette==1 and pred==">0":continue
                            text+=f"""[State 705, own palette and input completion]
type=ParentVarSet
triggerall={ready}
triggerall=PalNo={palette}
trigger1=Var(31){pred}
var(31)={mode}
"""
                    text+=f"""[State 705, retire after the authored input deadline]
type=DestroySelf
trigger1={ready}
"""
                if config and case!="input-preintro-config-missing":
                    first,last=((0,0) if selected==1 else (1,1)) if dynamic else ((3,7) if selected==1 else (0,11))
                    if local_power is not None:first,last=local_power,0
                    born="Time=0" if case=="input-preintro-config-power-late" else "1"
                    text+=f"""[Statedef 706]
anim=9905
ctrl=0
[State 706, source-derived initial real zero or nonzero]
type=VarSet
trigger1={born}
var(4)={first}
[State 706, source mutates the configuration during controller execution]
type=VarSet
trigger1=Time>=2
var(4)={last}
"""
                    if case.startswith("input-preintro-config-global-bars-"):
                        kind=case.removeprefix("input-preintro-config-global-bars-")
                        text=text.replace("[Statedef -1]", """[State -2, actual HUD enable]
type=VarSet
triggerall=RoundState=2
trigger1=GameTime>=12
var(25)=1
[State -2, actual HUD disable]
type=VarSet
triggerall=RoundState=2
trigger1=GameTime>=18
var(25)=0
[Statedef -1]""",1)
                        if kind.startswith("retained-"):
                            text=text.replace("intpersistindex=31","intpersistindex=15")
                            start=text.index("[State -2, actual HUD enable]")
                            stop=text.index("[Statedef -1]",start)
                            clear="[State -2, clear only when root ordinarily runs]\ntype=VarSet\ntrigger1=1\nvar(25)=0\n"
                            flag="[State -2, set during the actual opening phases]\ntype=VarSet\ntrigger1=RoundState=[0,1]\nignorehitpause=1\nvar(25)=1\n"
                            if kind=="retained-extra":flag=flag.replace("ignorehitpause", "trigger2=NumExplod(58)=1\nignorehitpause")
                            if kind=="retained-no-clear":clear=""
                            if kind=="retained-wrong-clock":clear+="ignorehitpause=1\n"
                            text=text[:start]+(flag+clear if kind=="retained-reversed" else clear+flag)+text[stop:]
                        if kind=="round-carry":text=text.replace("intpersistindex=31","intpersistindex=25")
                        if kind=="late-action-writer":
                            text=text.replace("[State 410, actual action exit]","[State -2, this row is really in an action]\ntype=VarSet\ntrigger1=1\nvar(25)=0\n[State 410, actual action exit]",1)
                        if kind=="born-only":
                            text=text.replace("trigger1=GameTime>=12\nvar(25)=1","trigger1=GameTime>=12\nvar(25)=0",1)
                        predicate={"local":"Var(25)=1","opponent":"Enemy,Var(25)=1",
                                   "undeclared":"Root,Var(50)=1",
                                   "threshold":"Root,Var(25)>=1"}.get(kind,"Root,Var(25)=1")
                        extra={"enabled":"enabled=1","combined":"flag2=NoShadow",
                               "persistent":"persistent=0"}.get(kind,"")
                        bar_row=f"""[State -2, label only; executing object owns this source row]
type=AssertSpecial
trigger1={predicate}
flag=NoBarDisplay
ignorehitpause=1
{extra}
"""
                        text+=bar_row*(2 if kind=="repeated" else 1)
                    if own_projection or own_hit_eligibility:
                        first_flag="globalnoshadow" if case.endswith("-global") else "NoShadow"
                        trigger="Time=0" if case.endswith("-late") else "1"
                        second_flag="" if case.endswith("-single") else "flag2=Invisible\n"
                        extra_field="enabled=1\n" if case.endswith("-enabled") else ""
                        text+=f"""[State 706, source helper suppresses its own projection]
type=AssertSpecial
trigger1={trigger}
flag={first_flag}
{second_flag}{extra_field}"""
                    if own_hit_eligibility:
                        variant=case.rsplit("-",1)[1]
                        guard="trigger1=1" if variant!="late" else "trigger1=Time=1"
                        optional={"explicit":"time=1",
                                  "duration":"time=2",
                                  "slot":"value2=SCA,AA,AT,AP",
                                  "ignored":"ignorehitpause=1",
                                  "overwrite":"[State 706, competing protection writer]\ntype=NotHitBy\ntrigger1=1\nvalue=SCA,AP"}.get(variant,"")
                        attr={"badattr":"SCA,AA,AT,XZ","mixed":"S,SA,NT,HP"}.get(variant,"SCA,AA,AT,AP")
                        text+=f"""[State 706, protection owned by this exact configuration instance]
type=NotHitBy
{guard}
value={attr}
{optional}
"""
                    if parent_writes:
                        am,pm=(41,43) if selected==1 else (52,54)
                        transient=31 if case=="input-preintro-config-parent-mode-owner" else 28
                        condition="Time=2" if case=="input-preintro-config-parent-conditional" else "1"
                        text+=f"""[State 706, actual native parent scratch slot]
type=ParentVarSet
trigger1={condition}
var({transient})={am}
[State 706, actual native persistent root slot]
type=ParentVarSet
trigger1=1
var(33)={pm}
"""
                        if case=="input-preintro-config-parent-competing":
                            text=text.replace("[State -2, an independent configuration owner]",
                                "[State -2, conflicting live parent write]\ntype=VarSet\ntrigger1=RoundState=2\nvar(28)=19\n[State -2, an independent configuration owner]")
                    if case=="input-preintro-config-unsupported":
                        text+="[State 706, unproved behavior]\ntype=VarRandom\ntrigger1=1\nv=4\nrange=0,30\n"
                if case=="input-constants-body":
                    text,body=text.split("[Statedef 705]",1)
                    new.writestr("Neutral/data-only.cns","[Data]\nintpersistindex=31\n[Statedef 705]"+body)
                if case=="input-constants-action":
                    own=re.search(r"(?ms)^\[Statedef 411\]\n.*?(?=^\[Statedef )",text)
                    assert own is not None
                    new.writestr("Neutral/data-only.cns","[Data]\nintpersistindex=31\n"+own[0])
                    text=text[:own.start()]+text[own.end():]
                if nested_projection or direct_projection:
                    nested_creator="""[State -2, independent parent outside the opening]
type=Helper
triggerall=RoundState=2
triggerall=Alive && !IsHelper
trigger1=NumHelper(95)=0
helpertype=normal
id=95
stateno=713
keyctrl=0
postype=p1
pos=2,0
pausemovetime=1
supermovetime=2
"""
                    if direct_projection:
                        nested_creator=nested_creator.replace("NumHelper(95)","NumHelper(96)").replace("id=95","id=96").replace("stateno=713","stateno=714").replace("pos=2,0","pos=14,0")
                    assert text.count("[Statedef -1]")==1
                    text=text.replace("[Statedef -1]",nested_creator+"\n[Statedef -1]",1)
                    actor_body="""
[Statedef 713]
type=S
movetype=I
physics=N
ctrl=0
anim=9905
[State 713, create actual nested child]
type=Helper
trigger1=Time=0
persistent=0
helpertype=normal
id=96
stateno=714
keyctrl=0
postype=p1
pos=14,0
pausemovetime=1
supermovetime=2
[Statedef 714]
type=S
movetype=I
physics=N
ctrl=0
anim=9906
"""
                    text+=actor_body[actor_body.index("[Statedef 714]"):] if direct_projection else actor_body
                    if case.endswith("-pair") or direct_projection:text+="""
[State 714, own timed projection]
type=AssertSpecial
trigger1=Time=1
flag=Invisible
flag2=NoShadow
"""
                    if direct_projection and case.endswith("-timed-hit"):
                        text+="[State 714, own timed hit eligibility]\ntype=NotHitBy\ntrigger1=Time=1\nvalue=S,SA,NT,HP\n"
                    if direct_projection and case.endswith(("-changestate","-selfstate")):
                        kind=case.rsplit("-",1)[1]
                        text+=f"[State 714, restart the same authored state]\ntype={kind}\ntrigger1=Time=2\nvalue=714\n"
                if count_case:
                    from source_effect_count_fixture import compose
                    text=compose(text,count_case)
                    if screen_case:
                        from source_screen_effect_fixture import constrain
                        text=constrain(text,"projected" if screen_case.startswith("air-") else screen_case)
                raw=text.encode()
            new.writestr(key,raw)
        new.writestr("Neutral/warm.act",bytes(v for n in range(256) for v in (n,n//3,n//6)))
        new.writestr("Neutral/cool.act",bytes(v for n in range(256) for v in (n//6,n//3,n)))
    domain=json.loads((base/"domain.json").read_text())
    domain["rootPaletteBootstrap"]=77
    if config:domain["rootOpeningConfigHelper"]=94
    if case.startswith("input-preintro-config-global-bars-"):domain["rootIntegerSlots"]=[25,30,31]
    if dynamic:domain["rootOpeningRetirement"]=True
    if parent_writes and case!="input-preintro-config-parent-non-native":
        domain["rootIntegerSlots"]=[31,33] if case=="input-preintro-config-parent-mode-owner" else [28,31,33]
    domain_path=out/"domain.json";domain_path.write_text(json.dumps(domain))
    target=out/"generated"
    fighter_id="ReturnPilotReplacement" if case=="input-preintro-replacement" else "ReturnPilot"
    cmd=[sys.executable,"-m","mugen_importer.combat","--archive",str(archive),"--def-file","lantern.def",
        "--source-domain",str(domain_path),"--policy",str(base/"clock"/"base"/"policy.json"),"--fighter-id",fighter_id,
        "--visual-id",("visual" if screen_case else f"owned-f54-palette-bootstrap-{selected}"),"--load-resources","--output",str(target)]
    if case!="missing-selection":cmd+=["--act-selection",str(selected)]
    subprocess.run(cmd,cwd=ROOT,env={**os.environ,"PYTHONPATH":str(ROOT/"tools/MugenImporter")},check=not config)
    return target


if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument('--out',type=Path,required=True)
    p.add_argument('--case',default='one')
    a=p.parse_args()
    print(generate(a.out,a.case))

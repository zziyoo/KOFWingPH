"""Verify the audited High Angle helper bases and ground guard phases in the actual package."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id",required=True)
    parser.add_argument("--bindings",type=Path,required=True)
    parser.add_argument("--guard-only",action="store_true")
    parser.add_argument("--guard-distance",choices=("mid","near"),default="mid")
    options = parser.parse_args()
    keys = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    profile = json.loads((ROOT/"data/characters/terry98-mvp-d-default/default.fighter.json").read_text(encoding="utf-8-sig"))
    definitions = {move["moveId"]:move for move in profile["moves"]}
    pck = hashlib.sha256((ROOT/"build/windows-mvp-e/NewKOF.pck").read_bytes()).hexdigest()
    cases = [(seat,button,maximum,False) for seat in (0,1) for button in ("B","D") for maximum in (False,True)]
    cases += [(0,"B",False,True),(0,"D",True,True),(1,"B",True,True),(1,"D",False,True)]
    results = []
    for seat,button,maximum,guard in cases:
        if options.guard_only and not guard:continue
        name = f"p{seat+1}-{button}-{'max' if maximum else 'normal'}-{'guard' if guard else 'hit'}"
        log = ROOT/f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists():raise FileExistsError(log)
        folder = ROOT/f"docs/mvp-e/e5/r11/{options.run_id}/{name}"
        folder.mkdir(parents=True,exist_ok=True)
        events=[]
        def hold(a,b,action,player=seat,menu=False):
            key=keys[f"p{player+1}"][action][0]
            prefix="--ui-key" if menu else "--ui-logic-key"
            events.extend((f"{prefix}={a}:down:{key}",f"{prefix}={b}:up:{key}"))
        hold(45,46,"Left",1,True)
        forward="Right" if seat==0 else "Left"
        if guard and options.guard_distance=="near":hold(100,130,forward)
        if maximum:
            for action in ("LightPunch","LightKick","HeavyPunch"):hold(220,225,action)
        if guard:
            hold(270,850,"Down",1-seat);hold(270,850,forward,1-seat)
        for a,b,action in ((300,308,"Down"),(304,312,forward),(312,320,"Down"),(316,324,forward),
                          (320,324,"LightKick" if button=="B" else "HeavyKick")):
            hold(a,b,action)
        args=[str(ROOT/"build/windows-mvp-e/NewKOF.exe"),"--disable-vsync","--fixed-fps","60","--log-file",str(log),"--",
            "--ui-auto-start=pvp","--ui-auto-stage=wing-cathedral","--ui-initial-window=1280x720","--power=3000",
            f"--ui-shot-dir={folder}","--ui-shot-logic=350,400,450,500,560,640,740","--ui-quit-frame=1450",
            "--move-audit","--sprite-frame-audit","--projectile-contact-audit","--scripted-pause-audit","--power-audit",*events]
        log.with_suffix(".args.json").write_text(json.dumps({"pck_sha256":pck,"arguments":args},indent=2)+"\n",encoding="utf-8")
        code=subprocess.run(args,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode
        text=log.read_text(encoding="utf-8-sig")
        def rows(tag):return [dict(re.findall(r"(\w+)=([^ ]*)",line)) for line in text.splitlines() if line.startswith(tag)]
        actor=[r for r in rows("[MoveAudit]") if r["fighter"]==str(seat)]
        victim=[r for r in rows("[MoveAudit]") if r["fighter"]==str(1-seat)]
        moves=sorted({r["move"] for r in actor if r["move"]!="-"})
        expected="TerryMaxHighAngleGeyser3150" if maximum else "TerryPowerHighAngleGeyser"+("3100" if button=="B" else "3110")
        actor_by_tick={int(row["logic"]):row for row in actor}
        contacts=[r for r in rows("[ProjectileContactAudit]") if r["owner"]==str(seat) and r["move"]==expected]
        changes=[{"tick":int(after["logic"]),"damage":int(before["health"])-int(after["health"]),
                  "before":before["state"],"after":after["state"],"vx":int(after["vx"])/65536,"vy":int(after["vy"])/65536}
                 for before,after in zip(victim,victim[1:]) if int(after["health"])<int(before["health"])]
        result={"case":name,"status":"verified","pck_sha256":pck,"moves":moves,"helper_contacts":contacts,"health_changes":changes,
                "log_sha256":hashlib.sha256(log.read_bytes()).hexdigest(),"scope":"fixed60 Vulkan actual default/default PvP, saved-key inputs; separate from mode2 Power Geyser acceptance"}
        try:
            assert code==0 and "Vulkan " in text and actor
            assert {r["id"] for r in actor}=={"TerryStrongRisingTackle"}
            assert expected in moves and changes,(expected,moves)
            assert contacts,"no actual High Angle helper contact"
            if guard:
                assert all(c["after"]=="Blockstun" and c["vy"]==0 for c in changes),changes
                helper_ticks={int(c["logic"]) for c in contacts}
                assert all(c["damage"]==(9 if c["tick"] in helper_ticks else 7) for c in changes),changes
                for change in changes:
                    if change["tick"] in helper_ticks:continue
                    active=int(actor_by_tick[change["tick"]]["elapsed"])-definitions[expected]["startupFrames"]
                    attack=next(a for a in definitions[expected]["attacks"] if a["firstActiveFrame"]<=active<=a["lastActiveFrame"])
                    velocity=attack["blockKnockback"]
                    assert abs(change["vx"])==velocity["numerator"]/velocity["denominator"],change
                    pause=int(actor_by_tick[change["tick"]]["stop"])
                    assert pause==attack["hitstopByOutcome"]["block"]["attackerFrames"],change
                    change["contact_group"]=attack["contactGroup"]
                    change["active_frame"]=active
                    change["attacker_hitstop"]=pause
                if options.guard_distance=="near":
                    assert changes[0].get("contact_group")==1 and changes[0]["vx"]==0,changes
                assert any(abs(c["vx"])==10.5 for c in changes[1:]),changes
            else:
                allowed={59,61} if maximum else {96,99}
                assert all(c["after"]=="AirHitstun" and int(c["damage"]) in allowed for c in contacts),contacts
            if maximum:assert "TerryMaxActivate750" in moves
        except AssertionError as error:result.update(status="FAILED",reason=str(error))
        results.append(result)
        (ROOT/f"docs/mvp-e/e5/r11/{options.run_id}-results.json").write_text(json.dumps(results,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
        print(name,result["status"],result.get("reason",""),flush=True)
    if any(r["status"]!="verified" for r in results):raise SystemExit(1)


if __name__=="__main__":main()

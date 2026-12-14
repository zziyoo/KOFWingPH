"""Saved-key Vulkan cancel tests: normal/special normals allowed, specials/supers rejected."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    parser.add_argument("--bindings", type=Path, required=True)
    options = parser.parse_args()
    keys = json.loads(options.bindings.read_text(encoding="utf-8-sig"))
    pck = hashlib.sha256((ROOT/"build/windows-mvp-e/NewKOF.pck").read_bytes()).hexdigest()
    profile = json.loads((ROOT/"data/characters/terry98-mvp-d-default/default.fighter.json").read_text(encoding="utf-8-sig"))
    totals = {m["moveId"]:m["startupFrames"]+m["activeFrames"]+m["recoveryFrames"] for m in profile["moves"]}
    cases = ((0,"normal",False,False),(1,"normal",True,True),(0,"6A",True,False),
             (1,"3C",False,False),(0,"wave",False,False),(1,"wave",True,False),
             (0,"super",False,False),(1,"super",True,False))
    results = []
    for seat, starter, maximum, guard in cases:
        name = f"p{seat+1}-{starter}-{'max' if maximum else 'normal'}-{'guard' if guard else 'hit'}"
        log = ROOT/f"local-mugen/r11-{options.run_id}-{name}.log"
        if log.exists(): raise FileExistsError(log)
        folder = ROOT/f"docs/mvp-e/e5/r11/{options.run_id}/{name}"
        folder.mkdir(parents=True, exist_ok=True)
        events = []
        forward, back = ("Right","Left") if seat == 0 else ("Left","Right")
        def hold(a,b,action,player=seat,menu=False):
            key = keys[f"p{player+1}"][action][0]
            prefix = "--ui-key" if menu else "--ui-logic-key"
            events.extend((f"{prefix}={a}:down:{key}",f"{prefix}={b}:up:{key}"))
        hold(45,46,"Left",1,True)
        hold(100,135,forward)
        if maximum:
            for action in ("LightPunch","LightKick","HeavyPunch"):hold(220,225,action)
        if guard:
            hold(270,650,"Down",1-seat);hold(270,650,forward,1-seat)
        def geyser(start,button="LightPunch"):
            hold(start,start+4,"Down");hold(start+4,start+8,back)
            hold(start+8,start+12,forward);hold(start+8,start+12,button)
        if starter == "normal":
            hold(300,304,"HeavyPunch");geyser(308)
            first = "TerryStandHeavyPunch215"
        elif starter == "6A":
            hold(298,306,forward);hold(300,304,"LightPunch");geyser(314)
            first = "TerryBackKnuckle300"
        elif starter == "3C":
            hold(298,306,"Down");hold(298,306,forward);hold(300,304,"HeavyPunch");geyser(308)
            first = "TerryRisingUpper310"
        elif starter == "wave":
            hold(300,304,"Down");hold(302,308,forward);hold(304,308,"LightPunch");geyser(326,"HeavyPunch")
            first = "TerryPowerWave1000"
        else:
            geyser(300);geyser(360,"HeavyPunch")
            first = "TerryMaxPowerGeyser3050Weak" if maximum else "TerryPowerGeyserWeak3000"
        target = "TerryMaxPowerGeyser3050Weak" if maximum else "TerryPowerGeyserWeak3000"
        args = [str(ROOT/"build/windows-mvp-e/NewKOF.exe"),"--disable-vsync","--fixed-fps","60","--log-file",str(log),"--",
            "--ui-auto-start=pvp","--ui-auto-stage=wing-cathedral","--power=3000","--ui-initial-window=1280x720",
            f"--ui-shot-dir={folder}","--ui-shot-logic=305,325,345,380,450,560,620","--ui-quit-frame=1320",
            "--move-audit","--command-audit","--power-audit","--reentry-audit","--projectile-contact-audit",*events]
        log.with_suffix(".args.json").write_text(json.dumps({"pck_sha256":pck,"arguments":args},indent=2)+"\n",encoding="utf-8")
        code = subprocess.run(args,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode
        text = log.read_text(encoding="utf-8-sig")
        def rows(tag):return [dict(re.findall(r"(\w+)=([^ ]*)",line)) for line in text.splitlines() if line.startswith(tag)]
        actor = [r for r in rows("[MoveAudit]") if int(r["fighter"]) == seat]
        moves = sorted({r["move"] for r in actor if r["move"]!="-"})
        transitions = [{"tick":int(after["logic"]),"from":before["move"],"from_phase":before["state"],
            "from_elapsed":int(before["elapsed"]),"to":after["move"]}
            for before,after in zip(actor,actor[1:]) if before["move"]!=after["move"]]
        result = {"case":name,"status":"verified","pck_sha256":pck,"moves":moves,"transitions":transitions,
                  "log_sha256":hashlib.sha256(log.read_bytes()).hexdigest(),
                  "scope":"fixed60 actual exported Vulkan, saved physical-key events; no direct move/state injection or OS timing claim"}
        try:
            assert code==0 and "Vulkan " in text
            assert actor and {r["id"] for r in actor}=={"TerryStrongRisingTackle"}
            assert first in moves,(first,moves)
            if starter in ("normal","6A","3C"):
                actual = [r for r in transitions if r["from"]==first and r["to"]==target]
                assert actual and actual[0]["from_phase"] in ("Active","Recovery"),transitions
                assert actual[0]["from_elapsed"] < totals[first]-1,"natural exit is not a cancel"
                result["accepted_cancel"] = actual[0]
                victim = [r for r in rows("[MoveAudit]") if int(r["fighter"])==1-seat]
                expected_states = ("Blockstun",) if guard else ("Hitstun","AirHitstun")
                assert any(r["state"] in expected_states and int(r["logic"])<actual[0]["tick"] for r in victim),"starter did not contact before cancel"
            elif starter=="wave":
                assert not any("Geyser" in move or "Buster" in move for move in moves),moves
                assert any(r.get("move")==first for r in rows("[ProjectileContactAudit]")),"wave did not actually contact"
            else:
                assert "TerryPowerGeyserStrong3010" not in moves and "TerryMaxPowerGeyser3050Strong" not in moves,moves
            if maximum:assert "TerryMaxActivate750" in moves
        except AssertionError as error:result.update(status="FAILED",reason=str(error))
        results.append(result)
        (ROOT/f"docs/mvp-e/e5/r11/{options.run_id}-results.json").write_text(json.dumps(results,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
        print(name,result["status"],result.get("reason",""),flush=True)
    if any(r["status"]!="verified" for r in results):raise SystemExit(1)


if __name__=="__main__":main()

"""Private source parameters for the generic Trip receiver-clock comparison."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import re
import struct

from mugen_importer.combat import archive_inputs
from mugen_importer.common_states import compile_library, PIN, FILE, require
from mugen_importer.source_ir import build_ir
from mugen_importer.ground_body_product import node, evaluate, split_values, literal

ZERO = "1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4"
KRIZ = "f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2"


def bits(value):
    return struct.unpack("<I", struct.pack("<f", float(value)))[0]


def extract(archives, engine, trip):
    raw = (engine / FILE).read_bytes()
    require(sha256(raw).hexdigest() == PIN[FILE], "original native common")
    char = (engine / "src/char.go").read_bytes()
    require(sha256(char).hexdigest() == PIN["src/char.go"], "original native char host")
    common = raw.decode("utf-8")
    native = char.decode("utf-8")
    def number(text, pattern):
        result = re.findall(pattern, text, re.M)
        require(len(result) == 1, "native source constant " + pattern)
        return literal(result[0])
    default_hit = number(native, r"^\s*air_hittime:\s+(\d+),\s*$")
    default_recover = number(native, r"^\s*fall_recovertime:\s+(\d+),\s*$")
    ground = number(native, r"^\s*cm\.air\.gethit\.trip\.groundlevel = ([\d.]+)$")
    threshold = number(native, r"^\s*cm\.down\.friction_threshold = ([\d.]+)$")
    require("if time = 0 {\n\thitVelSet{x: 1; y: 1}\n} else {\n\tvelAdd{y: getHitVar(yAccel)}\n}" in common
            and "if abs(vel x) < const(movement.down.friction.threshold) {" in common,
            "unproved native Trip receiver order")
    require("c.ss.no == 5110 && c.ss.time >= 1 && c.ghv.down_recovertime <= 0" in native,
            "native living getup")
    packs = {}
    for digest in (ZERO, KRIZ):
        archive, = [a for a in archives.glob("*.zip") if sha256(a.read_bytes()).hexdigest() == digest]
        src, air, missing, prov = archive_inputs(archive, ikemen_root=engine if digest == KRIZ else None)
        require(not missing and prov["zipSha256"] == digest, "original source owner")
        ir = build_ir(src, air)
        cns = prov["dependencies"]["cns"]
        data, = [dict(s["entries"]) for s in ir["otherSections"] if s["file"] == cns and s["title"] == "data"]
        down = literal(data["liedown.time"])
        tracks = {}
        for n in (5070, 5170, 5110, 5120):
            a, = [a for a in ir["actions"] if a["action"] == n]
            require(a["loop_start"] is None and all(f["x"] == f["y"] == 0 and not f["flip"]
                       for f in a["frames"]), "unproved receiver AIR")
            tracks[n] = [f["time"] for f in a["frames"]]
        if digest == ZERO:
            selected = {s["number"]: s for s in ir["states"] if s["number"] in (5070, 5071, 5110, 5120)}
            require(len(selected) == 4 and all(s["file"] == prov["dependencies"]["stcommon"] for s in selected.values()),
                    "authored common ownership")
            fly = selected[5071]["controllers"]
            require([c["type"] for c in fly] == ["destroyself", "hitvelset", "veladd", "changestate"] and
                    dict(fly[2]["entries"]).get("trigger1") == "1" and
                    dict(fly[2]["entries"]).get("y").lower() == "gethitvar(yaccel)",
                    "authored same-tick gravity")
            ground_ = dict(fly[3]["entries"])  # repeated trigger1; last is Pos Y >= 15
            require(ground_["value"] == "5110" and ground_["trigger1"] == "Pos Y >= 15", "authored landing")
            friction, = [dict(c["entries"]) for c in selected[5110]["controllers"] if c["type"] == "velmul"]
            require(friction["trigger1"] == "1", "authored slide")
            require(not any(c["type"] == "velset" and "x" in dict(c["entries"]) for c in selected[5110]["controllers"]),
                    "authored velocity clamping")
            gravity_on_entry=True
            clamp=None
            slide=literal(friction["x"])
            wake=selected[5120]["controllers"]
            nb=[dict(c["entries"]) for c in wake if c["type"]=="nothitby"]
            require([(a.get("value",a.get("value2")),a["trigger1"],a["time"]) for a in nb]==
                [("SCA","1","1"),(", NT,ST,HT","AnimTime = -1","13"),("SCA","AnimTime = -1","4")],"authored wake exclusions")
            landing=selected[5110]["controllers"]
            cue,=[c for c in landing if c["type"]=="playsnd"]
            cd=dict(cue["entries"])
            require(cd["value"]=="S7,6" and cd["volume"]=="-200","authored ground cue")
            effect,=[c for c in landing if c["type"]=="gamemakeanim"]
            require(dict(effect["entries"])["value"]=="60 + (sysvar(1) > 5) + (sysvar(1) > 14)","authored ground effect")
            policy=dict(WakeBeforeReturn=True,WakeBodyProtection=4,WakeThrowProtection=13,
                LandingSoundSite=cue["line"],LandingEffectSite=effect["line"],
                LandingSoundGain=literal(cd["volume"]),LandingVolume=literal(data["volume"]))
        else:
            lib=compile_library(src,air,ir,standing_only=True)
            require(all(s in lib["selected"] for s in (5070,5071,5110,5120)), "public common shadowing")
            gravity_on_entry=False
            clamp=bits(threshold)
            slide=literal(".85")
            require("velMul{x: .85}" in common, "public common slide")
            require("notHitBy{value: , NT,ST,HT; time: 12}" in common and
                "notHitBy{value2: SCA; time: 3}" in common and
                "playSnd{value: F7, ($vely > const240p(5)) + ($vely > const240p(14))}" in common,
                "public wake exclusions and ground cue")
            policy=dict(WakeBeforeReturn=False,WakeBodyProtection=3,WakeThrowProtection=12,
                LandingSoundSite=0,LandingEffectSite=0,LandingSoundGain=0,LandingVolume=100)
        packs[digest] = dict(ReceiverArchive=digest, GravityOnEntry=gravity_on_entry,
            FrictionThreshold=clamp, Friction=bits(slide), GroundY=bits(ground),
            DownFrames=down, LandingDuration=sum(tracks[5170]), WakeDuration=sum(tracks[5120]), Tracks=tracks, **policy)
    result=[]
    source_wire=trip.read_bytes()
    require(sha256(source_wire).hexdigest()==
            "f2fc076c21ec1154e01bededb51c49ce3ca4c11ed60c2eeccb6b074ed352deac",
            "unlinked sweep source product")
    for row in json.loads(source_wire):
        owner=row["archive"]
        require(owner in packs, "unknown attack owner")
        receiver=KRIZ if owner == ZERO else ZERO
        p=row["hit"]["fields"]
        value=lambda v: evaluate(node(v),{})
        x,y=(value(v) for v in p["ground.velocity"])
        profile=dict(SourceOwner="zero" if owner==ZERO else "kriz",
            VelocityX=bits(x),VelocityY=bits(y),Gravity=bits(value(p["yaccel"])),
            Shake=value(p["pausetime"][1]),Hit=1+(value(p["air.hittime"]) if "air.hittime" in p else default_hit),
            RecoveryAllowed=bool(value(p["fall.recover"])),
            RecoveryTime=value(p["fall.recovertime"]) if "fall.recovertime" in p else default_recover,
            **packs[receiver])
        result.append(profile)
    require(len(result)==2 and {r["ReceiverArchive"] for r in result}=={ZERO,KRIZ}, "both receivers")
    return json.dumps(result,sort_keys=True,separators=(",",":")).encode()


if __name__=="__main__":
    p=ArgumentParser(description=__doc__)
    for key in ("archives","engine","trip","out"):p.add_argument("--"+key,type=Path,required=True)
    a=p.parse_args()
    require(not a.out.resolve().is_relative_to(Path(__file__).resolve().parents[2]),"private receiver product only")
    wire=extract(a.archives,a.engine,a.trip)
    with a.out.open("xb") as f:f.write(wire)
    print("receiver", len(wire), sha256(wire).hexdigest())

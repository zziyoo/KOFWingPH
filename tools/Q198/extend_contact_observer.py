"""Read-only extension of the authenticated Q192 native observer for contact
multipliers, guard flags and target ledgers; no hit/guard/state mutation."""
import hashlib,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q192'))
from extend_selector_observer import extend as q192
PIN='d37b651809b9067a501bbf9f56226a16d8bb782d7bedf19af20b5bcdee4e3fa8'
def extend(data):
    prior=q192(data)
    if hashlib.sha256(prior).hexdigest()!=PIN:raise ValueError('Unverified Q192 observer')
    text=prior.decode();old='\tif tag == "preCollision" {'
    new='''\tif tag == "preCollision" || tag == "postCollision" {
        r["contactMulBits"],r["contactBase"],r["contactPowerMax"] = math.Float32bits(c.attackMul[0]),c.gi().attackBase,c.powerMax
        r["contactAutoGuard"],r["contactUnguardable"] = c.asf(ASF_autoguard),c.asf(ASF_unguardable)
        r["contactNoKO"],r["contactNoGuardKO"],r["contactGlobalNoKO"] = c.asf(ASF_noko),c.asf(ASF_noguardko),sys.gsf(GSF_globalnoko)
        r["contactKill"],r["contactGuardKill"] = c.hitdef.kill,c.hitdef.guard_kill
        r["contactRawDamage"],r["contactRawChip"] = c.hitdef.hitdamage,c.hitdef.guarddamage
        r["contactTargets"],r["contactHitDefTargets"],r["contactHitDefBuffer"] = c.targets,c.hitdefTargets,c.hitdefTargetsBuffer
        r["contactLocalScaleBits"] = math.Float32bits(c.localscl)
    }
'''+old
    if text.count(old)!=1:raise ValueError('Unproved native contact hook')
    return text.replace(old,new).encode()
if __name__=='__main__':
    src,dst=map(Path,sys.argv[1:]);data=extend(src.read_bytes())
    with dst.open('xb')as f:f.write(data)
    print(hashlib.sha256(data).hexdigest())

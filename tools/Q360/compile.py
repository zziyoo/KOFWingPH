import hashlib,json,pathlib,sys
from mugen_importer.action_bank import compile_bank,encode
root=pathlib.Path(sys.argv[1]).resolve()
for seat,file in [(3,'V1.3克隆Zero（2000版）(3).zip'),(0,'Krizalid(3).zip'),(1,'Kyo-OrochiType(3).zip')]:
    base=root/'banks'/str(seat)
    d=json.loads((base/'source-action-bank.json').read_bytes())
    bank=compile_bank(root/file,root/'engine',d['definition'])
    site=next(c for s in bank['states'] if s['state']==800 for c in s['controllers'] if c['kind']=='hitdef')
    assert site['barrier'] is None, (seat,site['barrier'])
    assert site['values']['attr']['value']=='S,NT' and 'p1stateno' in site['values'] and 'p2stateno' in site['values'],(seat,site['values'].keys())
    expected={3:{820,822},0:{820,821,822},1:{820,840,845}}[seat]
    available={s['state'] for s in bank['states'] if s['header']['movetype']['value']=='H'}
    # 821 in Krizalid is reached by the issuer's later TargetState, not by the initial throw.
    if seat==0:expected.remove(821)
    assert expected<=available,(seat,expected-available)
    if seat==3:
        assert site['values']['p1stateno']['value']=='810' and site['values']['p2stateno']['value']=='820' and site['values']['numhits']['value']=='0'
        assert any(s['state']==820 and s['header']['movetype']['value']=='H' for s in bank['states'])
        bind=[c for s in bank['states'] if s['state']==810 for c in s['controllers'] if c['kind']=='targetbind']
        assert len(bind)==7 and all(c['barrier'] is None for c in bind),[c['barrier'] for c in bind]
        screen=next(c for s in bank['states'] if s['state']==820 for c in s['controllers'] if c['kind']=='screenbound')
        assert screen['barrier'] is None,screen['barrier']
        assert all(c["barrier"] is None for s in bank["states"] if s["state"]==810 for c in s["controllers"] if c["kind"] in ("envshake","targetlifeadd"))
    wire=encode(bank);manifest=json.loads((base/'source-unified-root.json').read_bytes())
    manifest['products']['source-action-bank.json']=hashlib.sha256(wire).hexdigest()
    out=root/'multi-throw-banks'/str(seat);out.mkdir(parents=True,exist_ok=True)
    for name in ['source-command-bank.json','source-ordered-selection.json','source-ordered-negative.json']:
        (out/name).write_bytes((base/name).read_bytes())
    (out/'source-action-bank.json').write_bytes(wire)
    (out/'source-unified-root.json').write_text(json.dumps(manifest,separators=(',',':')),encoding='utf8')
    print('compiled original',seat,'throw',site['values']['attr']['value'],site['values']['p1stateno']['kind'],site['values']['p2stateno']['kind'])

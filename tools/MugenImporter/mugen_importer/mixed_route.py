"""Rebuild the independently verified two-bank mixed battle from exact original archives."""
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory
import os
import shutil
import subprocess
import sys

ROOT=Path(__file__).resolve().parents[3]
TOOLS=ROOT/'tools'
PROFILE='zero-krizalid-ground-contact'
ISSUER='1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4'
RECEIVER='f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2'
PRODUCTS={
    'air.json':'c3cb61c2b7f9f32492052d84ed0b6cbe597d0fe211b063477493193220cdfc22',
    'attack.json':'9d5a7927281f16cbb2df8bd000f91519b7b38fa2289f3ca296609e3982a2dc2d',
    'battle.json':'45c9ac2eb06ad2647af2073204f4e8ac48d53df980cb3180c8bda4fd90aec5a5',
    'body.json':'373d3b88af0dd7c96753998dcbb189d92a359a758d33e8b837c0938793abe5da',
    'borrow-0.json':'ef1af45bbfcb71790d8331b99db10216806b7e5b400dc93d7d92a64d952b7665',
    'borrow-globals.json':'33d5c3c52f2099dc187647c5c52381ac93c1b789f23aaf81c73283b00bb4abc6',
    'commands.json':'c4d234dcf5fb1db7b381ab73d35c27bcbc3e6aed8a5ef57887e763f69fe877df',
    'crouch.json':'c9ede99137a577c72cb0956e2ac3502b191582df6637e73ff446ac49fd6290fb',
    'exchange.json':'8ac83b99605ecbf355b9b68d636af421cc2f48903735fb51888f1b9b7b3b96a4',
    'flight.json':'bf01eaaf8889b0069c05ed8c3cdd572334212338e0cad1f142e160125ddfd008',
    'grapple.json':'ba1e945c0af2bd0eade32855fce98c81473d2f29cbb3d39e5dd44b073e82bcf0',
    'jump.json':'3f684bd140b83c07ad6038b28404274dac1adf12a7bcfd0499111a936ed66335',
    'knockout.json':'d7d713381625001cb6a0a473f69dbb43746cf038e7b9c0ebda802a05bb0cf632',
    'landing.json':'29ed46f6a0ee5d2ea23f238e006dcefdb0dd82503cf790154ea722249c3cf4a2',
    'match.json':'6443ac57e432cd10e1caacb4c9f93858a65e6b177beeba741c8c312aacb61e7a',
    'mixed.json':'18cf4181b5e9098ea29c025670c80087e03ce69b3056b281ed5da3c5dadb85b7',
    'motion.json':'923b50bad8ee0109aa17b8f3c6d9e54019a94a8f96319bbedd9713a2fb426ca4',
    'normals.json':'0e96fc4ac9b730f6c6b04b4d9a5fddd7d11a202c356c98781b5d874b489756e2',
    'owned_ko.json':'3609e86545abde70cd58527e5b13bde499a4868e371d9e3765af238145c7e0e8',
    'peer.json':'ad68574e2fe44ebdb309736bcb68c336e1533f07412dc1bc71026704ec85023a',
    'peer_victory.json':'1bbb7978a71f5f9fe1b833bf5ed7ac9c518b11b7f4cecea56590319826ef204f',
    'receiver.json':'cadffd4312d9a1a551e9bf923c40019ce838c05a678f0e4086abf904e702cf6b',
    'recovery.json':'2d0fea1ff5ab33da5be12a5aeb901940b39beefb450d1d37410157ee04b1dce2',
    'roll.json':'977bc78c43c462af07d9b1089de077a82e796c4d21e1df0eb7ca69aef451e1e0',
    'root.json':'2f5610133a1d2c04889b7d1be5a9225ac9f9b3fc21c7ff8cfb20cb373d1b0f9a',
    'session.json':'d10bafe30ec0e62efb607848a42fdc7aab702fcb1d1a94752d151f9419db2cbc',
    'special.json':'8e5e8f1b9fb9d63cccc16ea264fef6bcae7a3b091e4c903f0c78fa8b2d5f6345',
    'throw.json':'303ffc5bf8ebfaa89feadae82267219cf5bee500fab39704b26d8fdbfbe41e4a',
    'victory.json':'f343ac6c6e1ba7c731c1609f9c1ee0f10918f8909665cfa069e4308db64c17dd',
}

def compile_products(issuer,receiver,engine):
    # The legacy source compilers take a directory. Supply ONLY the two
    # admitted originals, copied from the explicit semantic role inputs.
    # The native reports and prior generated products are never inputs.
    with TemporaryDirectory(prefix='mixed-source-') as temp:
        p=Path(temp); archives=p/'archives';archives.mkdir(mode=0o700)
        for src,name,digest in ((issuer,'issuer.zip',ISSUER),(receiver,'receiver.zip',RECEIVER)):
            target=archives/name
            shutil.copyfile(src,target)
            if sha256(target.read_bytes()).hexdigest()!=digest:raise ValueError('source identity changed during pair compile')
        products=p/'base'
        env=dict(os.environ,PYTHONPATH=str(TOOLS/'MugenImporter'),PYTHONDONTWRITEBYTECODE='1',PYTHONHASHSEED='0')
        def run(script,out,*extra,with_engine=True):
            args=[sys.executable,str(TOOLS/script),'--archives',str(archives),'--out',str(out)]
            if with_engine:args+=['--engine',str(engine)]
            result=subprocess.run([*args,*map(str,extra)],cwd=ROOT,env=env,capture_output=True,text=True)
            if result.returncode:raise ValueError('mixed source compiler refused '+script)
        run('Q69/owned_battle.py',products)
        run('Q40/product.py',products/'peer.json','--session200')
        for script,name in (('Q69/mixed_battle.py','mixed'),('Q74/round_session.py','session'),('Q74/peer_roll.py','roll')):
            run(script,products/(name+'.json'))
        for folder,names in (('Q80',('match','knockout','victory','jump','air')),('Q86',('owned_ko','peer_victory')),
                ('Q92',('commands','normals','crouch')),('Q98',('special','grapple','recovery')),('Q105',('throw','flight','landing'))):
            for name in names:run(folder+'/'+name+'.py',products/(name+'.json'))
        run('Q269/exchange.py',p/'exchange.json','--products',products)
        run('Q270/trip.py',p/'trip.json','--products',products,'--exchange',p/'exchange.json')
        run('Q270/attack.py',p/'attack.json','--products',products,'--trip',p/'trip.json')
        run('Q270/receiver.py',p/'receiver.json','--trip',p/'trip.json')
        run('Q271/borrow.py',p/'borrow-0.json','--products',products)
        run('Q271/borrow_globals.py',p/'borrow-globals.json','--products',products,with_engine=False)
        result=subprocess.run([sys.executable,str(TOOLS/'Q273/generate.py'),'--issuer',str(archives/'issuer.zip'),
            '--receiver',str(archives/'receiver.zip'),'--engine',str(engine),'--out',str(p/'body.json'),
            '--issuer-sha',ISSUER,'--receiver-sha',RECEIVER,'--entry','231'],cwd=ROOT,env=env,capture_output=True,text=True)
        if result.returncode:raise ValueError('mixed source borrowed-body compiler refused')
        return {name:(products/name if (products/name).is_file() else p/name).read_bytes() for name in PRODUCTS}

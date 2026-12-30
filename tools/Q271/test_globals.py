import hashlib,os,unittest
from pathlib import Path
from borrow_globals import compile_slide, generate

class BorrowedGlobalTests(unittest.TestCase):
    def site(self, **kw):
        p=dict(value="S7,5",channel="29",lowpriority="1")
        p.update(kw)
        return dict(line=699,type="playsnd",entries=[
            ("type","PlaySnd"),("triggerall","P2MoveType = H"),
            ("trigger1","P2StateNo = 232"),*p.items()])
    def test_slide_sound_preserves_channel_and_priority(self):
        self.assertEqual(compile_slide(self.site())["effect"],
            dict(group=7,sample=5,channel=29,lowPriority=True))
    def test_reject_unlinked_parameters(self):
        for bad in (dict(lowpriority="0"),dict(value="7,5"),dict(channel="-1"),dict(loop="1")):
            with self.assertRaises(ValueError):compile_slide(self.site(**bad))
    @unittest.skipUnless(os.getenv("Q271_GLOBAL_PRIVATE"),"private original data")
    def test_original_source(self):
        p=Path(os.environ["Q271_GLOBAL_PRIVATE"])
        data=generate(p/"originals",p/"products-v2")
        self.assertEqual(hashlib.sha256(data).hexdigest(),"33d5c3c52f2099dc187647c5c52381ac93c1b789f23aaf81c73283b00bb4abc6")
        self.assertEqual(data,generate(p/"originals",p/"products-v2"))

if __name__=="__main__":unittest.main()

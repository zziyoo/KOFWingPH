import unittest
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections
class DiagnosticTest(unittest.TestCase):
    def lower(self,body):
        return controller(read_sections('[State -2,debug]\ntrigger1=1\n'+body)[0])['effect']
    def test_redirect_delimiter(self):
        r=self.lower('type=DisplayToClipboard\ntext="x=%d, y=%d"\nparams=P2BodyDist X,enemynear,vel X*20\n')
        self.assertEqual('displaytoclipboard',r['kind'])
        self.assertEqual(2,len(r['params']))
        self.assertEqual('redirect',r['params'][1]['args'][0]['kind'])
    def test_ambiguous_or_redirect_target_not_admitted(self):
        self.assertEqual('unsupported',self.lower('type=AppendToClipboard\ntext="x"\nredirectid=1')['kind'])
        self.assertEqual('unsupported',self.lower('type=DisplayToClipboard\ntext="x"\nparams=enemynear')['kind'])

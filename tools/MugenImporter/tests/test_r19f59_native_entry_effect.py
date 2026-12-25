import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_effect_entry_acceptance import generate

class NativeEntryEffect(unittest.TestCase):
 def test_unified_opening_keeps_each_creator_and_actual_round_count_predicates(self):
  with tempfile.TemporaryDirectory() as t:
   p=generate(Path(t)/'case');r=json.loads((p/'import-report.json').read_text(encoding='utf-8'))
   self.assertFalse(r['gaps'],r['gaps'])
   creators=[edge for edge in r['objectGraph']['edges'] if edge['kind']=='creates-effect' and edge['target']=='air:8637']
   self.assertEqual(['state:5900','state:5900'],[edge['source'] for edge in creators])
   self.assertEqual(2,len({edge['site']['controllerLine'] for edge in creators}))
   self.assertTrue(all(edge['source']!='state:controller' for edge in r['objectGraph']['edges']))
   entry=json.loads((p/'source-object-plan.json').read_text(encoding='utf-8'))['nativeRoundEntry']
   self.assertEqual([1,1],[e['beforeInstruction'] for e in entry['effectSteps']])
   for effect in entry['effectSteps']:
    self.assertEqual('group',effect['condition']['kind'])
    self.assertEqual('512000',effect['values']['screenscalex']['value'])
    self.assertEqual('10240',effect['values']['screenscaley']['value'])
 def test_bare_and_explicit_wildcards_generate_the_same_owned_selector(self):
  conditions = []
  for case in ('barecount', 'explicitwildcard'):
   with tempfile.TemporaryDirectory() as t:
    p = generate(Path(t)/'case', case)
    report = json.loads((p/'import-report.json').read_text(encoding='utf-8'))
    self.assertFalse(report['gaps'], report['gaps'])
    steps = json.loads((p/'source-object-plan.json').read_text(encoding='utf-8'))['nativeRoundEntry']['effectSteps']
    self.assertEqual(2, len(steps))
    def visit(node):
     yield node
     for arg in node['args']:
      yield from visit(arg)
    for step in steps:
     selectors = [n for n in visit(step['condition']) if n['kind'] == 'numexplod']
     self.assertEqual([{'kind':'numexplod','value':'','args':[{'kind':'number','value':'-1','args':[]}]}], selectors)
    conditions.append([step['condition'] for step in steps])
  self.assertEqual(conditions[0], conditions[1])
 def test_bad_count_selectors_return_localized_diagnostics_not_an_aborted_character(self):
  for case in ('varcount','twocount','emptycount','belowwildcard','computedwildcard'):
   with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
    p=generate(Path(t)/'case',case);r=json.loads((p/'import-report.json').read_text(encoding='utf-8'))
    errors=[g for g in r['gaps'] if g.get('field')=='trigger' and 'NumExplod' in g.get('reason','')]
    self.assertTrue(any(g.get('file')=='Neutral/lantern.cns' and g.get('controllerLine',0)>0 for g in errors),r['gaps'])
    self.assertIn('objectGraph',r);self.assertFalse((p/'source-object-plan.json').exists())
 def test_unproved_scope_random_resources_and_operands_fail_closed(self):
  for case in ('redirect','random','randomparam','scale','field','palette','missing','persistent','copy','world'):
   with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
    p=generate(Path(t)/'case',case);r=json.loads((p/'import-report.json').read_text(encoding='utf-8'))
    self.assertTrue(r['gaps']);self.assertFalse((p/'source-object-plan.json').exists())

if __name__=='__main__':unittest.main()

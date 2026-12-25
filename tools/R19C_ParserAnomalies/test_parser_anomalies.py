"""Original HitDefAttr AST and independent truth-table regression cases."""
import json
import re
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
FIXTURES = ROOT / 'tests' / 'fixtures' / 'r19c-parser-anomalies'
sys.path.insert(0, str(ROOT / 'tools' / 'MugenImporter'))
from mugen_importer.expressions import parse_expression, evaluate  # noqa: E402

STATE_BITS = {'S': 1, 'C': 2, 'A': 4}
ATTACK_BITS = {
    'NA': 64, 'NT': 128, 'NP': 256, 'SA': 512, 'ST': 1024, 'SP': 2048,
    'HA': 4096, 'HT': 8192, 'HP': 16384,
    'AA': 4672, 'AT': 9344, 'AP': 18688,
}
SHORTHAND = {'N': ('NA', 'NT', 'NP'), 'S': ('SA', 'ST', 'SP'),
             'H': ('HA', 'HT', 'HP'), 'A': ('HA', 'HT', 'HP')}


class CanonicalError(AssertionError):
    pass


def parse_attr_literal(text):
    """Strict reference literal: <SCA letters> [, <attack token>]..."""
    parts = [part.strip() for part in text.split(',')]
    if not parts or not re.fullmatch(r'[SCA]+', parts[0]):
        raise CanonicalError(f'bad state mask segment: {text!r}')
    state_flags = ''.join(ch.upper() for ch in parts[0])
    state_bits = 0
    for ch in state_flags:
        state_bits |= STATE_BITS[ch]
    attack_tokens = []
    attack_bits = 0
    for token in parts[1:]:
        upper = token.upper()
        if upper in SHORTHAND:
            expanded = SHORTHAND[upper]
            attack_tokens.extend(expanded)
            for item in expanded:
                attack_bits |= ATTACK_BITS[item]
        elif upper in ATTACK_BITS:
            attack_tokens.append(upper)
            attack_bits |= ATTACK_BITS[upper]
        else:
            raise CanonicalError(f'bad attack token: {token!r}')
    return state_flags, state_bits, attack_tokens, attack_bits


def canonical_redirect(target):
    if not isinstance(target, dict) or target.get('kind') != 'call' or \
            target.get('value', '').lower() != 'enemynear':
        raise CanonicalError(f'redirect target is not enemynear: {target!r}')
    args = target.get('args', [])
    if len(args) != 1 or args[0].get('kind') != 'call' or args[0].get('value', '').lower() != 'var':
        raise CanonicalError(f'enemynear redirect argument is not var(n): {target!r}')
    var_args = args[0].get('args', [])
    if len(var_args) != 1 or var_args[0].get('kind') != 'number' or \
            not str(var_args[0].get('value')).isdigit():
        raise CanonicalError(f'var redirect index is not an integer literal: {args[0]!r}')
    return {'call': 'enemynear', 'argument': {'call': 'var', 'index': int(var_args[0]['value'])}}


def canonicalize_shared(node):
    """Accept only the full reference AST shape; reject partial/arbitrary nodes."""
    if not isinstance(node, dict):
        raise CanonicalError('not an AST document')
    negated = False
    while node.get('kind') == 'unary':
        if node.get('value') != '!':
            raise CanonicalError(f'unexpected unary operator {node.get("value")!r}')
        negated = not negated
        args = node.get('args', [])
        if len(args) != 1:
            raise CanonicalError('unary node must have exactly one argument')
        node = args[0]
    if node.get('kind') != 'binary' or node.get('value') not in ('=', '!='):
        raise CanonicalError(f'expected HitDefAttr comparison, got {node.get("kind")!r}')
    args = node.get('args', [])
    if len(args) != 2:
        raise CanonicalError('comparison must have exactly two arguments')
    left, right = args
    redirect = None
    if left.get('kind') == 'redirect':
        rargs = left.get('args', [])
        if len(rargs) != 2:
            raise CanonicalError('redirect must wrap target call and member symbol')
        target, member = rargs
        if member.get('kind') != 'symbol' or member.get('value', '').lower() != 'hitdefattr':
            raise CanonicalError(f'redirected member is not hitdefattr: {member!r}')
        redirect = canonical_redirect(target)
    elif left.get('kind') == 'symbol' and left.get('value', '').lower() == 'hitdefattr':
        pass
    else:
        raise CanonicalError(f'left side is not a plain/redirected hitdefattr: {left!r}')
    raw = None
    if right.get('kind') in ('string', 'symbol', 'attr-mask', 'attribute-mask'):
        if isinstance(right.get('value'), str):
            raw = right['value']
    if raw is None:
        raise CanonicalError(f'right side is not a literal attribute mask: {right!r}')
    state_flags, state_bits, attack_tokens, attack_bits = parse_attr_literal(raw)
    return {
        'kind': 'hitdefattr-compare', 'operator': node['value'], 'negated': negated,
        'redirect': redirect, 'stateFlags': state_flags, 'stateBits': state_bits,
        'attackTokens': attack_tokens, 'attackBits': attack_bits,
    }


def evaluate_canonical(canonical, row, *, ignore_redirect=False):
    subject = row['self'] if (canonical['redirect'] is None or ignore_redirect) else row['enemy']
    hitdef_state = STATE_BITS[subject['stateType']]
    hitdef_attack = ATTACK_BITS[subject['attack']]
    matched = ((hitdef_state & canonical['stateBits']) != 0 and
               (hitdef_attack & canonical['attackBits']) != 0)
    value = subject['moveType'] == 'A' and matched
    negate = canonical['negated'] ^ (canonical['operator'] == '!=')
    return not value if negate else value


def read_controller(path, header_line):
    raw = re.split(r'\r\n|\n|\r', path.read_text(encoding='latin1'))
    entries = []
    line_no = header_line
    while line_no < len(raw):
        line = raw[line_no - 1].strip()
        if line_no > header_line and line.startswith('['):
            break
        if '=' in line and not line.startswith(';'):
            key, value = line.split('=', 1)
            entries.append((line_no, key.strip().lower(), value.strip()))
        line_no += 1
    return entries


class FixtureContractTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.expected = json.loads((FIXTURES / 'expected.json').read_text(encoding='utf-8'))
        cls.primary = [c for c in cls.expected['cases'] if c['id'].startswith('case-')]
        cls.control = next(c for c in cls.expected['cases'] if c['id'].startswith('control'))
        cls.all_cases = cls.primary + [cls.control]

    def trigger_entries(self, case):
        entries = read_controller(FIXTURES / case['file'], case['controllerLine'])
        return [(line, key, value) for line, key, value in entries if key.startswith('trigger')]

    def test_exactly_five_primary_sites_and_one_control(self):
        self.assertEqual(5, len(self.primary))
        self.assertEqual(5, len({c['file'] for c in self.primary}))
        self.assertEqual('control-02', self.control['id'])
        for case in self.all_cases:
            self.assertTrue((FIXTURES / case['file']).is_file())
            self.assertNotIn('terry', case['syntax'].lower())

    def test_line_numbers_match_minimal_fixtures(self):
        for case in self.all_cases:
            lines = re.split(r'\r\n|\n|\r', (FIXTURES / case['file']).read_text(encoding='latin1'))
            self.assertTrue(lines[case['controllerLine'] - 1].startswith('[State'), case['id'])
            triggers = self.trigger_entries(case)
            available = {line for line, _, _ in triggers}
            for expected_line in case['triggerLines']:
                self.assertIn(expected_line, available, case['id'])

    def test_reference_canonical_ast_contains_all_semantic_components(self):
        for case in self.all_cases:
            canonical = case['expectedCanonicalAst']
            self.assertEqual('hitdefattr-compare', canonical['kind'], case['id'])
            self.assertEqual('=', canonical['operator'], case['id'])
            self.assertEqual(case['negated'], canonical['negated'], case['id'])
            self.assertEqual(case['stateFlags'], canonical['stateFlags'], case['id'])
            self.assertEqual(case['attackTokens'], canonical['attackTokens'], case['id'])
            self.assertEqual(sum(STATE_BITS[ch] for ch in case['stateFlags']),
                             canonical['stateBits'], case['id'])
            bits = 0
            for token in canonical['attackTokens']:
                bits |= ATTACK_BITS[token]
            self.assertEqual(bits, canonical['attackBits'], case['id'])
            if case['redirectIndex'] is None:
                self.assertIsNone(canonical['redirect'], case['id'])
            else:
                self.assertEqual({'call': 'enemynear',
                                  'argument': {'call': 'var', 'index': case['redirectIndex']}},
                                 canonical['redirect'], case['id'])

    def test_reference_runtime_truth_tables_include_redirect_and_negation(self):
        for case in self.all_cases:
            canonical = case['expectedCanonicalAst']
            self.assertTrue(case['truthTable'], case['id'])
            redirect_mattered = False
            for row in case['truthTable']:
                got = evaluate_canonical(canonical, row)
                self.assertEqual(row['expected'], got,
                                 f"{case['id']} self={row['self']} enemy={row['enemy']}")
                if canonical['redirect'] is not None:
                    if evaluate_canonical(canonical, row, ignore_redirect=True) != got:
                        redirect_mattered = True
            if canonical['redirect'] is not None:
                self.assertTrue(redirect_mattered, f"{case['id']} lacks a redirect-sensitive row")

    def test_expected_mask_tokens_cover_observed_syntax(self):
        for case in self.all_cases:
            parsed = re.search(r'HitDefAttr\s*=\s*([A-Za-z]+)\s*,\s*(.+)$', case['syntax'], re.I)
            self.assertIsNotNone(parsed, case['id'])
            self.assertEqual(case['stateFlags'], parsed.group(1).upper())
            tokens = [t.strip().upper() for t in parsed.group(2).split(',')]
            self.assertEqual(case['attackTokens'], tokens)
            self.assertEqual(case['negated'], case['syntax'].lstrip().startswith('!'))
            self.assertEqual(case['redirectIndex'] is not None,
                             'enemynear' in case['syntax'].lower())

    def test_single_token_hitdefattr_still_parses_as_comparison(self):
        node = parse_expression('HitDefAttr = SCA').document()
        self.assertEqual(('binary', '='), (node['kind'], node['value']))
        self.assertEqual('hitdefattr', node['args'][0]['value'])


class SharedParserStrictTests(unittest.TestCase):
    """Each test asserts the full reference AST plus shared offline evaluation."""

    @classmethod
    def setUpClass(cls):
        cls.expected = json.loads((FIXTURES / 'expected.json').read_text(encoding='utf-8'))
        cls.cases = {c['id']: c for c in cls.expected['cases']}

    def check_full_contract(self, case_id):
        case = self.cases[case_id]
        expected_ast = case['expectedCanonicalAst']
        raw = re.split(r'\r\n|\n|\r', (FIXTURES / case['file']).read_text(encoding='latin1'))
        expressions = []
        for line in case['triggerLines']:
            key, value = raw[line - 1].split('=', 1)
            self.assertIn('hitdefattr', value.lower(), case_id)
            expressions.append(value.strip())
        self.assertTrue(expressions, case_id)
        for value in expressions:
            expr = parse_expression(value)
            canonical = canonicalize_shared(expr.document())
            self.assertEqual(expected_ast, canonical, f'{case_id}: {value}')
            for row in case['truthTable']:
                def fact(subject):
                    return (subject['moveType'], STATE_BITS[subject['stateType']] | ATTACK_BITS[subject['attack']])
                facts = {'self': fact(row['self']), ('enemynear', 0): fact(row['enemy'])}
                index = case['redirectIndex']
                scalars = {} if index is None else {f'var({index})': 0}
                self.assertEqual(row['expected'], evaluate(expr, scalars, hitdef_facts=facts),
                                 f'{case_id} shared offline evaluation: {value}')

    def test_case_01_full_ast_and_runtime(self):
        self.check_full_contract('case-01')

    def test_case_02_full_ast_and_runtime(self):
        self.check_full_contract('case-02')

    def test_case_03_full_ast_and_runtime_both_triggers(self):
        self.check_full_contract('case-03')

    def test_case_04_full_ast_and_runtime(self):
        self.check_full_contract('case-04')

    def test_case_05_full_ast_and_runtime(self):
        self.check_full_contract('case-05')

    def test_control_two_token_silent_redirect_is_rejected(self):
        self.check_full_contract('control-02')


if __name__ == '__main__':
    unittest.main()

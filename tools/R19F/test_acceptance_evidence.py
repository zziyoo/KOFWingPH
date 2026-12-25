import unittest
from acceptance_suite import project_stack


class AcceptanceEvidence(unittest.TestCase):
    def test_framework_inlining_does_not_erase_project_frames_or_changes(self):
        frame='   at NewKOF.BattleCore.Data.Load() in WORKSPACE/core/Data.cs:line N'
        self.assertEqual(project_stack(frame),project_stack('   at System.IO.File.ReadAllText()\n'+frame+'\n   at System.Reflection.Invoke()'))
        self.assertNotEqual(project_stack(frame),project_stack(frame.replace('Data.Load','Data.Other')))
        with self.assertRaises(ValueError):project_stack('   at System.IO.File.ReadAllText()')

    def test_same_host_core_jobs_pin_jit_without_discarding_project_helpers(self):
        from pathlib import Path
        from acceptance_suite import test_environment
        inherited = {'COMPlus_TieredCompilation':'1', 'DOTNET_TieredCompilation':'1', 'PATH':'existing'}
        for name in ('baseline','candidate'):
            env = test_environment(inherited, Path(name), ['dotnet','test','tests/BattleCore.Tests'])
            self.assertEqual('0',env['DOTNET_TieredCompilation'])
            self.assertEqual('0',env['COMPlus_TieredCompilation'])
            self.assertEqual('existing',env['PATH'])
        self.assertEqual('1',test_environment(inherited,Path('candidate'),['python','probe.py'])['DOTNET_TieredCompilation'])
        self.assertEqual('1',inherited['DOTNET_TieredCompilation'])
        test='   at NewKOF.Tests.Buster.Case() in WORKSPACE/tests/Buster.cs:line N'
        helper='   at NewKOF.Tests.Buster.<>c__DisplayClass.<Case>g__Read|0(String name) in WORKSPACE/tests/Buster.cs:line N'
        self.assertNotEqual(project_stack(helper+'\n'+test),project_stack(test))

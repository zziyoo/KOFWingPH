import unittest
from acceptance_suite import project_stack


class AcceptanceEvidence(unittest.TestCase):
    def test_framework_inlining_does_not_erase_project_frames_or_changes(self):
        frame='   at NewKOF.BattleCore.Data.Load() in WORKSPACE/core/Data.cs:line N'
        self.assertEqual(project_stack(frame),project_stack('   at System.IO.File.ReadAllText()\n'+frame+'\n   at System.Reflection.Invoke()'))
        self.assertNotEqual(project_stack(frame),project_stack(frame.replace('Data.Load','Data.Other')))
        with self.assertRaises(ValueError):project_stack('   at System.IO.File.ReadAllText()')

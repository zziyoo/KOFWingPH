import copy
import unittest

from windows_whole_acceptance import FIX, parse_air, project_owned_actions


def sprite(image):
    return {'group':200,'image':image,'region':{'page':0,'x':image*8,'y':0,'w':8,'h':8}}


class PreviewProjectionTests(unittest.TestCase):
    def setUp(self):
        self.actions,errors=parse_air((FIX/'owned.air').read_text(encoding='utf-8'))
        self.assertFalse(errors)
        self.original=copy.deepcopy(self.actions)

    def test_alias_only_repairs_visual_missing_data_all_owned_fields_unchanged(self):
        preview,mapping=project_owned_actions(self.actions,[sprite(0),sprite(1)])
        self.assertEqual([[200,0],[200,1],[200,2]],[row['authored'] for row in mapping])
        self.assertEqual([200,1],mapping[-1]['previewArtwork'])
        self.assertEqual([False,False,True],[row['reused'] for row in mapping])
        for action in preview:
            for frame in action['frames']:
                self.assertEqual(frame.pop('sprite_index'),0 if frame['image']==0 else 1)
        self.assertEqual(self.original,preview)
        self.assertEqual(self.original,self.actions)

    def test_uses_exact_verified_art_when_present(self):
        _,mapping=project_owned_actions(self.actions,[sprite(2),sprite(1),sprite(0)])
        self.assertEqual(0,mapping[-1]['spriteIndex'])
        self.assertEqual([200,2],mapping[-1]['previewArtwork'])
        self.assertFalse(mapping[-1]['reused'])

    def test_other_missing_or_unusable_art_fails_closed(self):
        with self.assertRaisesRegex(ValueError,'no approved preview artwork'):
            project_owned_actions(self.actions,[sprite(1)])
        unavailable=sprite(1)
        del unavailable['region']
        with self.assertRaisesRegex(ValueError,'no usable atlas region'):
            project_owned_actions(self.actions,[sprite(0),unavailable])


if __name__=='__main__':
    unittest.main()

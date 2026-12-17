import unittest
from sound import credits


class SoundTests(unittest.TestCase):
    def test_catalog(self):
        self.assertIn("1826",credits("beethoven-9",True)["track"]["origin"])
        self.assertEqual(credits("off",False)["effects"],"off")
        for track in ("other","../track.mp3","https://example.org/file",None):
            with self.assertRaises(ValueError):
                credits(track,False)

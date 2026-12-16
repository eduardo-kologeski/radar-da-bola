import json
import unittest
from pathlib import Path
from timeline import timeline


class TimelineTests(unittest.TestCase):
    def test_retrospective(self):
        path = Path(__file__).parent / "examples" / "lanus.json"
        script = json.loads(path.read_text(encoding="utf8"))
        tokens = " ".join(s[2] for s in script["scenes"]).split()
        cues = [{"text": word, "start": i + 0.1, "end": i + 0.6}
                for i, word in enumerate(tokens)]
        scenes = timeline(script, cues, len(tokens))
        self.assertEqual(scenes[0]["start"], 0)
        self.assertEqual(scenes[-1]["end"], len(tokens))
        for a, b in zip(scenes, scenes[1:]):
            self.assertEqual(a["end"], b["words"][0]["start"])
        with self.assertRaises(ValueError):
            timeline(script, cues[:-1], len(tokens))
        cues[1]["start"] = 0
        with self.assertRaises(ValueError):
            timeline(script, cues, len(tokens))

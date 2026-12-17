"""Local tests requiring the optional report environment and rendered cues."""
import json
import unittest
import numpy as np
from check_report import compare
from report import OUT, frame
from neural import LINES


class ReportTests(unittest.TestCase):
    def test_dropouts(self):
        sample = np.sin(np.arange(24000)*.08)*5000
        self.assertEqual(compare(sample,sample*.7,24000),[])
        broken = sample.copy()
        broken[6000:12000] = 0
        self.assertEqual(compare(sample,broken,24000),[6000])
        with self.assertRaises(ValueError):
            compare(sample,broken[:-2400],24000)

    def test_all_scenes(self):
        scenes = json.loads((OUT/"scenes.json").read_text())
        self.assertEqual(len(scenes),len(LINES))
        self.assertTrue(65 <= scenes[-1]["end"] <= 90)
        previous = 0.
        for s,line in zip(scenes,LINES):
            self.assertEqual([w["text"] for w in s["words"]],line.split())
            for word in s["words"]:
                self.assertTrue(previous <= word["start"] < word["end"] <= s["end"])
                previous = word["end"]
            for p in (.08,.55,.94):
                t = s["start"]+(s["end"]-s["start"])*p
                self.assertEqual(frame(scenes,t).size,(1080,1920))


if __name__ == "__main__":
    unittest.main()

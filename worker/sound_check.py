"""Local audio integration test with NumPy, excluded from lightweight CI."""
from pathlib import Path
import tempfile
import unittest
import wave

import numpy as np
from sound import envelope, mix_voice


class DuckingTests(unittest.TestCase):
    def test_speech_and_release(self):
        audio=np.zeros(72000)
        audio[24000:48000]=1500
        gain=envelope(audio,24000)
        self.assertEqual(gain[3000],1.)
        self.assertAlmostEqual(gain[25000],.24,places=2)
        self.assertGreater(gain[65000],.98)

    def test_output_has_exact_length(self):
        with tempfile.TemporaryDirectory() as name:
            source=Path(name)/"source.wav"
            out=Path(name)/"mix.wav"
            with wave.open(str(source),"wb") as f:
                f.setparams((1,2,24000,0,"NONE",""))
                f.writeframes(np.full(48000,1800,dtype="<i2").tobytes())
            mix_voice(source,[{"start":0}],out,"beethoven-9",True)
            with wave.open(str(out)) as f:
                self.assertEqual(f.getnframes(),48000)
                self.assertLess(np.abs(np.frombuffer(f.readframes(48000),"<i2")).max(),30000)


if __name__=="__main__":
    unittest.main()

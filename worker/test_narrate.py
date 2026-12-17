from pathlib import Path
import tempfile
import unittest
from narrate import parse, produce


class NarrationTests(unittest.TestCase):
    def setUp(self):
        self.plan={"version":1,"review":{"confirmed":True},"scenes":[
            {"template":"score","role":"placar","narration":"Grêmio venceu."}]}

    def test_limits(self):
        for options in ({"speed":10},{"pause_ms":-1},{"output":"../x"}):
            with self.assertRaises(ValueError):
                parse(self.plan,options)
        self.plan["review"]["confirmed"]=False
        with self.assertRaises(ValueError):
            parse(self.plan,{})

    def test_recovery(self):
        with tempfile.TemporaryDirectory() as tmp:
            def write(output,pronunciations,**kwargs):
                self.assertEqual(pronunciations["grêmio"],"ɡrˈemjʊ")
                output.mkdir()
                (output/"voice.wav").write_bytes(b"fixture")
            options={"pronunciations":{"Grêmio":"ɡrˈemjʊ"}}
            with self.assertRaises(ValueError):
                produce(self.plan,options,write,Path(tmp))
            self.assertEqual(list(Path(tmp).iterdir()),[])
            def retry(output,**kwargs):
                write(output,**kwargs)
                (output/"scenes.json").write_text("[]")
            out=produce(self.plan,options,retry,Path(tmp))
            self.assertTrue((out/"voice.wav").exists())

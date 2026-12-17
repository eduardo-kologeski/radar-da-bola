import unittest
import film_jobs
import voice_jobs
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch
import json


class FilmTests(unittest.TestCase):
    def test_contract(self):
        style={"id":"score","role":"placar","version":1,"animation":"zoom","accent":"#ffdb57",
               "minSeconds":2,"maxSeconds":35}
        payload={"version":1,"templates":[style],"game":{
            "home":"A","away":"B","round":1,"date":"2025-03-01","homeGoals":0,"awayGoals":2}}
        film_jobs.validate(payload)
        for change in ({"animation":"execute"},{"id":"../x"},{"accent":"url(x)"},{"maxSeconds":1000}):
            with self.assertRaises(ValueError):
                film_jobs.validate(dict(payload,templates=[dict(style,**change)]))

    def test_route(self):
        self.assertIsNone(film_jobs.ROUTE.fullmatch("/v1/films/../models"))
        self.assertIsNone(film_jobs.ROUTE.fullmatch("/v1/films/"+"a"*64+"/manifest"))

    def test_film_requires_exact_audio_and_rights(self):
        style={"id":"headline","role":"abertura","version":1,"minSeconds":2,"maxSeconds":20,
               "accent":"#58c9ff","animation":"slide"}
        scene={"template":"headline","role":"abertura","version":1,"narration":"Exemplo de teste"}
        voice={"plan":{"version":1,"scenes":[scene]*6,"review":{"confirmed":True}},"options":{}}
        job=voice_jobs.identify(voice)
        payload={"game":{"home":"A","away":"B","homeGoals":1,"awayGoals":0,
                         "round":2,"date":"2025-03-12"},
                 "templates":[style]*6,"version":1,"voice":voice,"voiceId":job,"previous":[{},{}],
                 "track":"off","effects":False}
        film_jobs.validate(payload)
        with self.assertRaises(ValueError):
            film_jobs.validate(dict(payload,voiceId="../audio"))
        with self.assertRaises(ValueError):
            film_jobs.validate(dict(payload,track="external"))
        with TemporaryDirectory() as tmp,patch.object(voice_jobs,"ROOT",Path(tmp)):
            self.assertEqual(film_jobs.start(payload)[0],409)
            folder=Path(tmp)/job
            folder.mkdir()
            (folder/"voice.wav").touch()
            (folder/"scenes.json").write_text(json.dumps([{"start":0,"end":22}]*6))
            self.assertEqual(film_jobs.start(payload)[0],422)
            payload.update(source="https://raw.githubusercontent.com/openfootball/football.json/master/2025/br.1.json",
                           references=["https://a.test","https://b.test"])
            key=film_jobs.identifier(payload)
            manifest=folder/"manifest.json"
            manifest.write_text(json.dumps(payload))
            self.assertFalse(film_jobs.licensed(folder,key))
            rights=folder/"credits.json"
            rights.write_text(json.dumps(film_jobs.credits("off",False)))
            self.assertTrue(film_jobs.licensed(folder,key))
            for change in ({"references":["https://a.test"]},{"source":"https://fake.test"}):
                altered=dict(payload,**change)
                manifest.write_text(json.dumps(altered))
                self.assertFalse(film_jobs.licensed(folder,film_jobs.identifier(altered)))
            manifest.write_text(json.dumps(payload))
            rights.write_text("{}")
            self.assertFalse(film_jobs.licensed(folder,key))
        voice["options"]["speed"]=.88
        with self.assertRaises(ValueError):
            film_jobs.validate(payload)

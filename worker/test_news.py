import unittest
from importlib.util import find_spec
import film_jobs, voice_jobs


class NewsTests(unittest.TestCase):
    def test_news_without_fake_score(self):
        style={"id":"headline","role":"abertura","version":1,"minSeconds":2,"maxSeconds":35,
               "accent":"#53efa4","animation":"slide"}
        scene={"template":"headline","role":"abertura","version":1,"narration":"Exemplo de teste"}
        voice={"plan":{"version":1,"scenes":[scene]*6,"review":{"confirmed":True}},"options":{}}
        news={"team":"Internacional","coach":"João Silva","date":"2026-12-15"}
        payload={"appointment":news,"version":1,"game":None,"templates":[style]*6,
                 "track":"off","effects":False,"voice":voice,"voiceId":voice_jobs.identify(voice),
                 "source":"https://a.test","references":["https://a.test","https://b.test"]}
        film_jobs.validate(payload)
        for field in ({"game":{}},{"source":"https://other.test"},{"appointment":{}},{"previous":[{},{}]}):
            with self.assertRaises(ValueError):
                film_jobs.validate(dict(payload,**field))
        if find_spec("PIL") and find_spec("font_roboto"):
            from composition import frame
            for i in range(6):
                image=frame(None,style,4,10,news=news,index=i,preview=False)
                self.assertEqual(image.size,(1080,1920))

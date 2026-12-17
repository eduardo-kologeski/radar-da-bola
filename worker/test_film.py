import unittest
import film_jobs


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

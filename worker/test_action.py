import unittest
from importlib.util import find_spec


@unittest.skipUnless(find_spec("PIL") and find_spec("font_roboto"), "Requer ambiente de renderização")
class ActionTests(unittest.TestCase):
    def test_movement_and_illustrative_kits(self) -> None:
        from composition import frame
        from figures import KITS
        game={"home":"Grêmio","away":"Palmeiras","homeGoals":3,"awayGoals":2,
              "round":36,"date":"2025-11-25"}
        for role in ("abertura","placar","retrospecto","análise","encerramento"):
            template={"accent":"#53efa4","id":"example","animation":"fade","role":role}
            def field(t: float):
                return frame(game,template,t,10).crop((70,750,975,1260))
            first=field(2)
            last=field(8)
            self.assertNotEqual(first.tobytes(),last.tobytes())
            for team in ("Grêmio","Palmeiras"):
                color=bytes.fromhex(KITS[team][0][1:])
                self.assertIn(color*4,last.tobytes())

    def test_defensive_cover_follows_voice(self) -> None:
        from composition import frame
        game={"home":"Grêmio","away":"Palmeiras","homeGoals":3,"awayGoals":2,
              "round":36,"date":"2025-11-25"}
        style={"accent":"#53efa4","id":"question","animation":"fade","role":"encerramento"}
        def crop(cue: float) -> bytes:
            return frame(game,style,8,12,words=[{"text":"volante","start":cue}]).crop((200,750,650,975)).tobytes()
        self.assertNotEqual(crop(4),crop(9))

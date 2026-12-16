"""Combine measured word boundaries with an editorial scene list."""
import math


def timeline(script: dict, words: list[dict], duration: float) -> list[dict]:
    if script.get("version") != 1 or not script.get("scenes"):
        raise ValueError("Roteiro incompatível")
    if not math.isfinite(duration) or duration <= 0:
        raise ValueError("Duração inválida")
    offset = 0
    previous = 0
    scenes = []
    for kind, title, speech in script["scenes"]:
        tokens = speech.split()
        cues = words[offset:offset + len(tokens)]
        if not tokens or [cue["text"] for cue in cues] != tokens:
            raise ValueError(f"Transcrição divergente em {title}")
        for cue in cues:
            if not previous <= cue["start"] < cue["end"] <= duration:
                raise ValueError("Marcas de tempo inválidas")
            previous = cue["end"]
        start = cues[0]["start"] if scenes else 0
        if scenes:
            scenes[-1]["end"] = start
        scenes.append({"type": kind, "title": title, "start": start,
                       "end": duration, "words": cues})
        offset += len(tokens)
    if offset != len(words):
        raise ValueError("Palavras excedentes")
    return scenes

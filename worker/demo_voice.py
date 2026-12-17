"""Offline Portuguese synthesis. Word offsets are events from eSpeak NG."""
import ctypes as c
import json
import re
import wave
from pathlib import Path

import espeakng_loader
from timeline import timeline


class Event(c.Structure):
    _fields_ = [(key, c.c_int) for key in
                ("type", "uid", "position", "length", "ms", "sample")] + [
                    ("user", c.c_void_p), ("id", c.c_int64)]


def narrate(script: dict, speed: int, out: Path) -> None:
    lib = c.CDLL(str(espeakng_loader.get_library_path()))
    rate = lib.espeak_Initialize(2, 0, str(espeakng_loader.get_data_path()).encode(), 0)
    if rate <= 0 or lib.espeak_SetVoiceByName(b"pt-br"):
        raise RuntimeError("Voz pt-br indisponível")
    lib.espeak_SetParameter(1, speed, 0)
    pcm = bytearray()
    events = []

    @c.CFUNCTYPE(c.c_int, c.c_void_p, c.c_int, c.POINTER(Event))
    def receive(buf, count, items):
        if buf:
            pcm.extend(c.string_at(buf, count * 2))
        for item in items:
            if not item.type:
                break
            if item.type == 1:
                events.append((item.position - 1, item.ms / 1000))
        return 0

    lib.espeak_SetSynthCallback(receive)
    words = []
    for _, _, speech in script["scenes"]:
        events.clear()
        pcm.extend(bytes(int(rate * .32) * 2))
        base = len(pcm) / (2 * rate)
        raw = speech.encode()
        if lib.espeak_Synth(raw, len(raw)+1, 0, 1, 0, 1, None, None):
            raise RuntimeError("Erro de síntese")
        end = len(pcm) / (2 * rate)
        for token in re.finditer(r"\S+", speech):
            start = next((base + t for pos, t in events
                          if token.start() <= pos < token.end()), None)
            if start is None:
                raise ValueError((token.group(), token.start(), events))
            if words:
                words[-1]["end"] = min(words[-1]["end"], start)
            words.append({"text": token.group(), "start": start, "end": end})
    pcm.extend(bytes(rate * 2))
    duration = len(pcm) / (2 * rate)
    print(duration, len(words))
    scenes = timeline(script, words, duration)
    out.mkdir(exist_ok=True)
    (out / "scenes.json").write_text(json.dumps(scenes), encoding="utf8")
    with wave.open(str(out / "voice.wav"), "wb") as f:
        f.setparams((1, 2, rate, 0, "NONE", ""))
        f.writeframes(pcm)


if __name__ == "__main__":
    source = Path(__file__).parent / "examples/lanus.json"
    narrate(json.loads(source.read_text(encoding="utf8")), 156, Path("storage"))

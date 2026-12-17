"""Local integration check comparing decoded AAC with pre-encode PCM."""
from pathlib import Path
import json
import subprocess
import wave

import imageio_ffmpeg
import numpy as np

OUT = Path("storage/v2")


def compare(original: np.ndarray, decoded: np.ndarray, rate: int) -> list[int]:
    if abs(len(original)-len(decoded)) > rate*.05:
        raise ValueError("Duração do áudio divergente")
    size = rate//4
    bad = []
    for pos in range(0, min(len(original),len(decoded))-size+1, size):
        a = original[pos:pos+size].astype(float)
        b = decoded[pos:pos+size].astype(float)
        if np.mean(a*a) < 150**2:
            continue
        correlation = np.dot(a,b)/max(1.,np.linalg.norm(a)*np.linalg.norm(b))
        if correlation < .85:
            bad.append(pos)
    return bad


if __name__ == "__main__":
    cues = json.loads((OUT/"scenes.json").read_text())
    with wave.open(str(OUT/"stadium.wav")) as f:
        rate = f.getframerate()
        original = np.frombuffer(f.readframes(f.getnframes()),"<i2")
    ff = imageio_ffmpeg.get_ffmpeg_exe()
    path = str(OUT/"gremio-v2.mp4")
    audio = subprocess.check_output([ff,"-v","error","-xerror","-i",path,
                                     "-vn","-ar",str(rate),"-ac","1","-f","s16le","-"])
    decoded = np.frombuffer(audio,"<i2")
    bad = compare(original,decoded,rate)
    print("Palavras:",sum(len(s["words"]) for s in cues))
    print("Duração AAC:",len(decoded)/rate,"Divergências (s):",[n/rate for n in bad])
    if bad:
        raise ValueError("Verificar áudio")
    subprocess.run([ff,"-v","error","-xerror","-i",path,"-f","null","-"],check=True)

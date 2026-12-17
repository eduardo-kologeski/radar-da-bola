"""Theme from Beethoven IX, IV (Schott, 1826), transposed, looped and synthesized."""
import wave
from pathlib import Path
import numpy as np


def theme(sr: int, samples: int) -> np.ndarray:
    track = np.zeros(samples,dtype=float)
    # Two phrases from the public-domain Freude theme. Units are eighth notes.
    a = [64,64,65,67,67,65,64,62,60,60,62,64]
    notes = (a + [64,62,62] + a + [62,60,60])
    lengths = ([2]*12 + [3,1,4])*2
    pos = 0
    while pos < len(track):
        for pitch, length in zip(notes, lengths):
            n = round(sr * .24 * length)
            segment = track[pos:pos+n]
            t = np.arange(len(segment)) / sr
            phase = 2 * np.pi * 440 * 2**((pitch-69)/12) * t
            segment += (np.sin(phase)+.28*np.sin(phase*2))*np.exp(-4*t)*np.minimum(1,t*80)
            segment *= np.minimum(1, (n/sr-t)*40)
            pos += n
    return track


def mix(out: Path, scenes: list) -> None:
    with wave.open(str(out / "voice.wav")) as src:
        sr = src.getframerate()
        speech = np.frombuffer(src.readframes(src.getnframes()), "<i2").astype(float)
    track = theme(sr,len(speech))
    track *= 780
    rng = np.random.default_rng(2017)
    for scene in scenes:
        start = int(scene["start"]*sr)
        n = int(.34*sr)
        t = np.arange(n)/sr
        noise = np.convolve(rng.normal(size=n), np.ones(12)/12, mode="same")
        track[start:start+n] += noise*np.sin(np.pi*t/.34)**3*3400
    track[-sr:] *= np.linspace(1,0,sr)
    speech *= 27000 / max(abs(speech).max(), 1)
    with wave.open(str(out / "mix.wav"), "wb") as dest:
        dest.setparams((1, 2, sr, 0, "NONE", ""))
        dest.writeframes(np.clip(speech+track,-32000,32000).astype("<i2").tobytes())

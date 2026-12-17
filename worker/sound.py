"""Approved, offline soundtrack and effects. No file paths from job input."""
import wave
from pathlib import Path

TRACKS = {
    "off": {"name":"Sem trilha","origin":"none"},
    "beethoven-9": {
        "name":"Sinfonia nº 9, IV, tema da Alegria",
        "origin":"Ludwig van Beethoven, Schott, 1826",
        "rights":"public-domain score, local synthesis, no external recording",
    }
}


def credits(track: str, effects: bool) -> dict:
    if not isinstance(track,str) or track not in TRACKS or type(effects) is not bool:
        raise ValueError("Recurso sem autorização")
    return {"track":TRACKS[track],"effects":"local filtered noise" if effects else "off"}


def envelope(speech, rate: int):
    """20 ms RMS detector, 60 ms look-ahead, soft release after speech."""
    import numpy as np
    step=rate//50
    blocks=np.pad(speech.astype(float),(0,(-len(speech))%step)).reshape(-1,step)
    rms=np.sqrt(np.mean(blocks*blocks,axis=1))
    speaking=np.flatnonzero(rms>220)
    gain=np.ones(len(blocks))
    for i in speaking:
        gain[max(0,i-3):i+5]=.24
    for i in range(1,len(gain)):
        gain[i]=min(gain[i],gain[i-1]+.045)
    return np.interp(np.arange(len(speech)),np.arange(len(gain))*step,gain)


def mix_voice(voice: Path, scenes: list, target: Path, track: str, effects: bool) -> dict:
    rights=credits(track,effects)
    import numpy as np
    from demo_mix import theme
    with wave.open(str(voice)) as src:
        sr=src.getframerate()
        if sr!=24000 or src.getnchannels()!=1 or src.getsampwidth()!=2:
            raise ValueError("Perfil de voz inválido")
        speech=np.frombuffer(src.readframes(src.getnframes()),"<i2").astype(float)
    peak=np.max(np.abs(speech))
    if peak<100:
        raise ValueError("Narração silenciosa")
    speech*=24500/peak
    bed=np.zeros_like(speech)
    if track=="beethoven-9":
        bed=theme(sr,len(speech))*1800*envelope(speech,sr)
    if effects:
        rng=np.random.default_rng(17)
        for scene in scenes:
            start=int(scene["start"]*sr)
            n=min(len(speech)-start, int(.32*sr))
            if n<32:
                continue
            noise=np.convolve(rng.normal(size=n),np.ones(12)/12,mode="same")
            bed[start:start+n]+=noise*np.sin(np.linspace(0,np.pi,n))**3*2500
    n=min(sr,len(bed))
    bed[-n:]*=np.linspace(1,0,n)
    output=speech+bed
    output*=min(1,29000/np.max(np.abs(output)))
    with wave.open(str(target),"wb") as dest:
        dest.setparams((1,2,sr,0,"NONE",""))
        dest.writeframes(output.astype("<i2").tobytes())
    return rights

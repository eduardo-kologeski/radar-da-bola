"""Second cut of the Lanús retrospective. Run after neural.py."""
from functools import lru_cache
from math import ceil, sin
from pathlib import Path
import json
import subprocess
import wave

import imageio_ffmpeg
import numpy as np
from PIL import Image, ImageDraw
from demo import font, GREEN, GOLD, DARK
from demo_mix import mix
from pitch import replay, clamp

OUT = Path("storage/v2")


@lru_cache(None)
def artwork(tile):
    # Original generated illustration atlas, 2 columns by 2 rows.
    atlas = Image.open(OUT/"art.png").convert("RGB")
    w,h = atlas.width//2,atlas.height//2
    x,y = (tile%2)*w, (tile//2)*h
    return atlas.resize((1240,1920),Image.Resampling.LANCZOS,(x+10,y+3,x+w-10,y+h-3))


@lru_cache(None)
def shade():
    mask = Image.new("L",(1,1920))
    mask.putdata([int(221*max(clamp((300-y)/310),clamp((y-870)/450))) for y in range(1920)])
    return mask.resize((1080,1920))


def moment(scene, word):
    return next(w["start"] for w in scene["words"] if w["text"].lower().strip(".,!?")==word)


def frame(scenes, t):
    i = max(j for j,s in enumerate(scenes) if s["start"]<=t)
    s = scenes[i]
    elapsed = t-s["start"]
    p = elapsed/(s["end"]-s["start"])
    label = ["LIBERTADORES • 2017","LANÚS • ARGENTINA","27′  |  FERNANDINHO",
             "41′  |  LUAN","LEITURA DO JOGO","72′  |  JOSÉ SAND","FIM DE JOGO","COMENTE"][i]
    title = ["O TRI DO GRÊMIO","29 NOV 2017","A ARRANCADA","POR COBERTURA",
             "DUAS ESCOLHAS","PÊNALTI","TRICAMPEÃO","QUAL FOI O GOLAÇO?"][i]
    replay_time = None
    tile = [(2 if p<.37 else 1),(0 if p<.59 else 2),1,1,(2 if p<.5 else 0),0,
            (1 if p<.39 else 3),(1 if p<.65 else 3)][i]
    if i in (2,3,5):
        finish = moment(s,{2:"um",3:"dois",5:"o"}[i])
        begin = s["start"] if i!=5 else moment(s,"josé")-1.8
        if begin<=t<finish+.23:
            replay_time = clamp((t-begin)/(finish-begin))
        elif t>=finish:
            title = ["","", "LANÚS   0 × 1   GRÊMIO","LANÚS   0 × 2   GRÊMIO","","LANÚS   1 × 2   GRÊMIO"][i]
    if i==4:
        cut = moment(s,"luan")
        replay_time = clamp((t-s["start"])/(cut-s["start"]) if t<cut else (t-cut)/(s["end"]-cut))
        title = "VELOCIDADE" if t<cut else "TOQUE POR CIMA"
    if replay_time is None:
        img = Image.new("RGB",(1080,1920))
        img.paste(artwork(tile),(-80+int(76*sin(t*.57)),0))
    else:
        action = (2 if t<cut else 3) if i==4 else i
        img = replay(action,replay_time,t)
    img.paste(DARK,(0,0,1080,1920),shade())
    d = ImageDraw.Draw(img)

    def text(x,y,msg,size,color="white",limit=875):
        size = min(size,int(size*limit/max(font(size).getlength(msg),1)))
        d.text((int(x),int(y)),msg,font=font(size),anchor="mm",fill=color,stroke_width=1)
    if i in (0,6,7) or (i in (2,3) and replay_time is None):
        for k in range(64):
            x = int((k*157+44*sin(k+t*2))%1080)
            y = int((k*251+t*(160+k*2))%1320)
            d.line((x,y,x+10*sin(k+t*5),y+14),[GREEN,"#76cdff",GOLD][k%3],5)
    d.rounded_rectangle((66,96,968,200),22,DARK)
    d.ellipse((93,118,151,176),outline=GREEN,width=5)
    d.arc((102,127,142,167),int(t*180),int(t*180+235),GREEN,5)
    text(322,150,"RADAR DA BOLA",38)
    text(743,150,"RECRIAÇÃO 2D" if replay_time is not None else "ILUSTRAÇÃO IA",32,GREEN)
    d.rounded_rectangle((195,1110,845,1190),18,DARK)
    text(520,1156,label,45,GREEN)
    text(520,1257,title,98+int(9*clamp(elapsed*3)),GOLD)
    words = s["words"]
    j = max((k for k,w in enumerate(words) if w["start"]<=t),default=0)
    group = words[j//3*3:j//3*3+3]
    size = 75
    while sum(font(size).getlength(w["text"])+30 for w in group)>890:
        size-=2
    x = 516-sum(font(size).getlength(w["text"])+30 for w in group)/2
    for w in group:
        length = font(size).getlength(w["text"])+30
        active = w["start"]<=t<w["end"]
        if active:
            d.rounded_rectangle((x,1382,x+length,1490),18,GREEN)
        text(x+length/2,1435,w["text"],size,DARK if active else "white")
        x+=length
    d.line((96,1575,936,1575),"#415957",7)
    d.line((96,1575,96+840*t/scenes[-1]["end"],1575),GREEN,7)
    if elapsed<.22:
        x = int(elapsed*6500)
        d.polygon([(x-350,0),(x-140,0),(x,1920),(x-210,1920)],GREEN)
    return img


def atmosphere(scenes):
    mix(OUT,scenes)
    with wave.open(str(OUT/"mix.wav")) as f:
        sr = f.getframerate()
        pcm = np.frombuffer(f.readframes(f.getnframes()),"<i2").astype(float)
    rng = np.random.default_rng(1983)
    crowd = rng.normal(size=len(pcm))
    crowd = np.convolve(crowd,np.ones(14)/14,mode="same")-np.convolve(crowd,np.ones(96)/96,mode="same")
    seconds = np.arange(len(pcm))/sr
    level = np.full(len(pcm),360.)
    for idx, word in [(2,"um"),(3,"dois"),(5,"o"),(6,"taça")]:
        delta = seconds-moment(scenes[idx],word)
        level += 2350*np.exp(-np.abs(delta-.26)*1.18)
        hit = (delta>-.28)&(delta<-.15)
        level[hit] += 4000*np.exp(-(delta[hit]+.28)*43)
    pcm += crowd*level
    pcm[-sr//2:] *= np.linspace(1,0,sr//2)
    with wave.open(str(OUT/"stadium.wav"),"wb") as f:
        f.setparams((1,2,sr,0,"NONE",""))
        f.writeframes(np.clip(pcm,-31000,31000).astype("<i2").tobytes())


if __name__ == "__main__":
    scenes = json.loads((OUT/"scenes.json").read_text())
    atmosphere(scenes)
    cmd = [imageio_ffmpeg.get_ffmpeg_exe(),"-loglevel","error","-y","-f","rawvideo",
           "-pix_fmt","rgb24","-s","1080x1920","-r","30","-i","-","-i",str(OUT/"stadium.wav"),
           "-c:v","libx264","-threads","3","-preset","ultrafast","-crf","19","-pix_fmt","yuv420p",
           "-af","loudnorm=I=-16:TP=-1.5:LRA=9","-ar","48000","-c:a","aac","-b:a","160k",
           "-movflags","+faststart",str(OUT/"gremio-v2.mp4")]
    with subprocess.Popen(cmd,stdin=subprocess.PIPE) as proc:
        for n in range(ceil(30*scenes[-1]["end"])):
            img = frame(scenes,n/30)
            if n%300==0:
                print(n,flush=True)
            proc.stdin.write(img.tobytes())
        proc.stdin.close()
        if proc.wait():
            raise RuntimeError("Renderização interrompida")

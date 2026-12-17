"""Render the 2017 retrospective locally using original vector illustrations."""
from functools import lru_cache
from math import cos, sin, pi, ceil
from pathlib import Path
import json
import subprocess
import sys

import imageio_ffmpeg
from PIL import Image, ImageDraw, ImageFont
from demo_mix import mix

OUT = Path("storage")
FONT = Path(sys.prefix) / ("Lib/site-packages" if sys.platform == "win32" else
                          f"lib/python{sys.version_info.major}.{sys.version_info.minor}/site-packages")
FONT = FONT / "font_roboto/files/Roboto-Bold.ttf"
GREEN, GOLD, WHITE, BLUE, DARK = "#42f6ad", "#ffda49", "#f6fff9", "#58c9ff", "#051916"
SCENES = [
    ("LIBERTADORES", "14 MINUTOS", "29 NOV 2017"),
    ("27′   /   1º TEMPO", "FERNANDINHO", "0     1"),
    ("41′   /   1º TEMPO", "LUAN", "0     2"),
    ("ENTRE OS GOLS", "14 MINUTOS", "27′        41′"),
    ("LEITURA TÁTICA", "RISCO E ESPAÇO", "HIPÓTESE"),
    ("27′   /   2º TEMPO", "JOSÉ SAND", "1     2"),
    ("GRÊMIO", "TRICAMPEÃO", "2017"),
    ("SUA VEZ", "QUEM DECIDIU?", "COMENTE")
]


@lru_cache(None)
def font(size: int):
    return ImageFont.truetype(str(FONT), size)


def frame(scenes: list, t: float) -> Image.Image:
    i = max(k for k, item in enumerate(scenes) if item["start"] <= t)
    scene = scenes[i]
    elapsed = t - scene["start"]
    p = elapsed / (scene["end"] - scene["start"])
    ease = 1 - (1 - min(1, elapsed * 2))**3
    label, head, stat = SCENES[i]
    accent = BLUE if i in (1,2,6) else GREEN
    img = Image.new("RGB", (1080,1920), DARK)
    d = ImageDraw.Draw(img)

    def text(x, y, value, size, color=WHITE, width=890):
        f = font(size)
        if f.getlength(value) > width:
            f = font(int(size * width / f.getlength(value)))
        d.text((round(x),round(y)), value, font=f, fill=color, anchor="mm")

    def disk(x, y, r, fill, line=None, stroke=3):
        d.ellipse((x-r,y-r,x+r,y+r), fill, line, stroke)

    for j in range(-10,14):
        x = j*125 + (t*26)%125
        d.line((x,0,x-940,1920), "#0b2a25", 2)
    for j in range(5):
        disk(540,850,160+j*115+int(t*26)%115,None,"#10332e")
    d.polygon([(0,570),(1080,470),(1080,1120),(0,1220)], "#0b3933")
    for j in range(8):
        d.line((0,590+j*80,1080,490+j*80),"#12443b",2)
    disk(136,152,48,None,GREEN,5)
    disk(136,152,26,None,GREEN,3)
    disk(136,152,7,GREEN)
    d.line((136,152,136+46*cos(t*3),152+46*sin(t*3)),GREEN,5)
    text(371,154,"RADAR DA BOLA",46)
    text(842,154,"ARQUIVO   /   17",29,BLUE)
    text(540,304,label,44,accent)
    text(540-220*(1-ease),423,head,112)
    y = 846 + 14*sin(2*t)
    if i in (1,2,5):
        for k, (team, color) in enumerate([("LANÚS","#ab3157"),("GRÊMIO","#137eb2")]):
            x = 315+k*450+(2*k-1)*(1-ease)*280
            d.rounded_rectangle((x-192,y-196,x+192,y+196),36,color)
            text(x,y-122,team,49)
            text(x,y+54,stat.split()[k],int(165+65*ease+7*sin(t*3)))
        disk(540,y,54,DARK)
        text(540,y,"×",75)
        text(540,1130,"GOL DE PÊNALTI" if i==5 else "GOL DO GRÊMIO",39,GOLD)
    elif i == 4:
        d.rectangle((120,620,960,1080),"#156346",WHITE,4)
        d.line((540,620,540,1080),WHITE,4)
        disk(540,850,82,None,WHITE)
        for x,sign in [(120,1),(960,-1)]:
            d.line([(x,730),(x+sign*124,730),(x+sign*124,970),(x,970)],WHITE,4)
        q = (1-cos(elapsed*1.45))/2
        for j in range(3):
            yy = 704+j*145
            xx = 330+230*q+45*(j%2)
            d.line((330,yy,xx,yy),GOLD,7)
            disk(xx,yy,24,"#a82452",WHITE)
            disk(730-115*q,yy+44,24,BLUE,WHITE)
        d.line((688,790,267,790),GOLD,6)
        d.polygon([(252,790),(288,775),(288,805)],GOLD)
        disk(688-420*q,790,16,WHITE,DARK)
        text(540,1140,"HIPÓTESE  •  ILUSTRAÇÃO",36,GOLD)
    elif i == 3:
        q = min(1,elapsed/3)
        text(540,775,f"{round(q*14):02d} MIN",172,GOLD)
        d.line((190,952,890,952),DARK,24)
        d.line((190,952,190+700*q,952),GREEN,24)
        for x, number in [(190,"27′"),(890,"41′")]:
            disk(x,952,25,WHITE)
            text(x,1030,number,55)
    elif i == 7:
        for j,name in enumerate(["FERNANDINHO","LUAN"]):
            xx = 540 + (1-2*j)*33*sin(t*2)
            yy = 735+j*220
            d.rounded_rectangle((xx-396,yy-85,xx+396,yy+85),30,[BLUE,GOLD][j])
            text(xx,yy,name,83,DARK)
        text(540,1140,stat,42)
    else:
        radius = int((188+40*p)*ease)+1
        for j in range(3):
            r = radius+45+j*32
            a = int(60*t*(-1)**j)
            d.arc((540-r,y-r,540+r,y+r),a,a+235,accent,9)
        disk(540,y,radius,WHITE)
        def pentagon(x, cy, r):
            return [(x+r*cos(t*.48+j*2*pi/5),cy+r*sin(t*.48+j*2*pi/5)) for j in range(5)]
        points = pentagon(540,y,radius*.41)
        d.polygon(points,DARK)
        for point, edge in zip(points,pentagon(540,y,radius)):
            d.line([point,edge],DARK,9)
            disk(*edge,radius*.18,DARK)
        text(540,1190,stat,50,GOLD)
        if i == 6:
            for j in range(72):
                x = (j*277+50*sin(t+j))%1080
                yy = 530+(j*113+elapsed*175)%590
                d.rectangle((x,yy,x+10,yy+22),[BLUE,WHITE,GOLD][j%3])
    words = scene["words"]
    active = max((n for n,w in enumerate(words) if w["start"] <= t),default=0)
    first = active//3*3
    group = words[first:first+3]
    size = 77
    while sum(font(size).getlength(w["text"]) + 36 for w in group)>880:
        size -= 2
    x = (1040-sum(font(size).getlength(w["text"])+36 for w in group))/2
    for j,word in enumerate(group):
        length = font(size).getlength(word["text"])+36
        lit = word["start"] <= t < word["end"]
        if lit:
            d.rounded_rectangle((x,1330,x+length,1450),20,GOLD)
        text(x+length/2,1390,word["text"],size,DARK if lit else WHITE)
        x += length
    text(514,1554,"FINAL  •  LANÚS   /   ARGENTINA",32,accent)
    for j in range(8):
        x = 112+j*102
        d.line((x,1620,x+92,1620),"#244440",9)
        if j<=i:
            d.line((x,1620,x+92*(p if i==j else 1),1620),accent,9)
    if elapsed < .32:
        x = int(elapsed/.32*1600)
        d.polygon([(x-560,0),(x-190,0),(x,1920),(x-370,1920)],accent)
    return img


if __name__ == "__main__":
    scenes = json.loads((OUT / "scenes.json").read_text())
    mix(OUT, scenes)
    cmd = [imageio_ffmpeg.get_ffmpeg_exe(), "-loglevel","error","-y",
           "-f","rawvideo","-pix_fmt","rgb24","-s","1080x1920","-r","30","-i","-",
           "-i",str(OUT/"mix.wav"),"-c:v","libx264","-threads","4","-preset","ultrafast",
           "-crf","18","-pix_fmt","yuv420p","-c:a","aac","-b:a","160k",
           "-ar","48000","-movflags","+faststart",str(OUT/"gremio.mp4")]
    with subprocess.Popen(cmd,stdin=subprocess.PIPE) as proc:
        for n in range(ceil(30*scenes[-1]["end"])):
            picture = frame(scenes,n/30)
            if n in (60,410,1050,1430,1920,2150):
                picture.resize((360,640)).save(OUT/f"preview{n}.png")
            proc.stdin.write(picture.tobytes())
        proc.stdin.close()
        if proc.wait():
            raise RuntimeError("Falha no FFmpeg")

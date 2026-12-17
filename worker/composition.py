"""Native vertical motion graphics. All image inputs are generated procedurally."""
from functools import lru_cache
from importlib.util import find_spec
from math import cos, sin, pi
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

INK, WHITE, MINT, GOLD = "#041912", "#f4fff8", "#53efa4", "#ffdb57"
FONT = Path(find_spec("font_roboto").origin).parent / "files/Roboto-Bold.ttf"


@lru_cache(maxsize=160)
def font(size: int):
    return ImageFont.truetype(str(FONT), size)


def ease(x: float) -> float:
    return 1 - (1 - min(1., max(0., x))) ** 3


def label(d, x, y, value, size, ink=WHITE, width=840, anchor="mm"):
    value = str(value)
    size = min(size, int(size * width / max(1, font(size).getlength(value))))
    d.text((round(x),round(y)),value,fill=ink,font=font(max(12,size)),anchor=anchor)


@lru_cache(maxsize=1)
def stadium():
    im = Image.new("RGB",(1080,1920),INK)
    d = ImageDraw.Draw(im)
    for row in range(28):
        for col in range(57):
            x = 19*col+(row%2)*9
            y = int(270+row*11+62*sin(pi*x/1080))
            c = ["#1f483d","#286553","#164634","#39705b","#143327"][(col*13+row*row+col*row)%5]
            d.rectangle((x,y,x+11,y+5),c)
    for x in (80,835):
        for i in range(7):
            for j in range(3):
                a,b=x+i*24,240+j*20
                d.rounded_rectangle((a,b,a+17,b+12),4,"#c8f5df")
    d.polygon([(0,500),(1080,500),(1080,1440),(0,1440)],"#0d4d37")
    for i in range(12):
        x=90*i
        d.polygon([(x,500),(x+45,500),(2*x-450,1440),(2*x-540,1440)],"#11563f")
    d.line((540,500,540,1440),"#34805f",4)
    d.ellipse((182,727,898,1117),outline="#34805f",width=4)
    for y in range(1210,1440):
        shade=(1440-y)/230
        d.line((0,y,1080,y),(int(4+9*shade),int(25+52*shade),int(18+37*shade)))
    return im


def ball(d, x, y, r, angle):
    d.ellipse((x-r,y-r,x+r,y+r),WHITE,INK,4)
    def pentagon(radius):
        return [(x+radius*cos(angle+i*2*pi/5),y+radius*sin(angle+i*2*pi/5)) for i in range(5)]
    inner=pentagon(r*.39)
    d.polygon(inner,INK)
    for a,b in zip(inner,pentagon(r*.97)):
        d.line((a,b),INK,5)
        px,py=x+.87*(b[0]-x),y+.87*(b[1]-y)
        d.ellipse((px-.12*r,py-.12*r,px+.12*r,py+.12*r),INK)


def caption(d, words, t):
    group=[]
    for word in words:
        if len(group)==3 or sum(len(w["text"])+1 for w in group)+len(word["text"])>26:
            if any(w["start"]<=t<w["end"] for w in group):
                break
            group=[]
        group.append(word)
    if not any(w["start"]<=t<w["end"] for w in group):
        return
    size=72
    while size>20 and sum(font(size).getlength(w["text"])+30 for w in group)>870:
        size-=2
    widths=[font(size).getlength(w["text"])+30 for w in group]
    x=510-sum(widths)/2
    for word,w in zip(group,widths):
        active=word["start"]<=t<word["end"]
        if active:
            d.rounded_rectangle((x,1370,x+w,1486),18,GOLD)
        label(d,x+w/2,1428,word["text"],size,INK if active else WHITE)
        x+=w


def frame(game: dict, template: dict, elapsed: float, duration: float,
          *, previous=None, words=(), start=0., preview=True,standings=None,partial=False):
    im=stadium().copy()
    d=ImageDraw.Draw(im)
    accent=template["accent"]
    role=template["role"]
    t=elapsed+start
    enter=ease(elapsed/.56)
    motion=template["animation"]
    dx=int(-920*(1-enter)) if motion=="slide" else 0
    scale=.6+.4*enter if motion=="zoom" else 1
    x=520+dx
    label(d,358,141,"RADAR DA BOLA",49,WHITE,380)
    label(d,824,141,"SÉRIE A  /  "+game["date"][:4],30,MINT,288)
    d.ellipse((60,99,144,183),outline=MINT,width=4)
    d.ellipse((80,119,124,163),outline=MINT,width=3)
    d.line((102,141,102+42*cos(t*3),141+42*sin(t*3)),MINT,5)
    for i in range(6):
        pos=(t*240+i*233)%1340-200
        d.line((pos,488,pos+150,488),accent,6)
    home,away=game["home"],game["away"]
    a,b=game["homeGoals"],game["awayGoals"]
    label(d,520,403,f"RODADA {game['round']:02d}",43)
    d.rounded_rectangle((x-451,561,x+451,1204),45,INK)
    if role=="classificação":
        label(d,x-383,635,"TOP 5  •  PARCIAL" if partial else "TOP 5",37,accent,420,"lm")
        for off,name in [(145,"J"),(250,"SG"),(357,"PTS")]:
            label(d,x+off,635,name,32,accent)
        for index,row in enumerate(standings):
            y=735+index*96
            left=x+round(950*(1-ease((elapsed-.3-index*.12)/.58)))
            d.line((left-400,y-48,left+400,y-48),"#1d4136",3)
            label(d,left-368,y,index+1,37,MINT)
            label(d,left-312,y,row["team"],42,WHITE,391,"lm")
            for off,key in [(145,"games"),(250,"difference"),(357,"points")]:
                label(d,left+off,y,row[key],41,accent if key=="points" else WHITE,88)
    elif role=="placar":
        label(d,x,675,home.upper(),75,WHITE,782)
        label(d,x,1080,away.upper(),75,WHITE,782)
        label(d,x,882,f"{a} × {b}",int((225+6*sin(t*3))*scale),accent)
        d.line((x-235*enter,766,x+235*enter,766),"#275146",4)
        d.line((x-235*enter,991,x+235*enter,991),"#275146",4)
    elif role=="retrospecto":
        if previous is None:
            heading="GOLS NA PARTIDA"
            rows=[(home,a),(away,b)]
        elif previous["games"]:
            heading=previous["team"].upper()
            rows=[("Gols marcados",previous["scored"]),("Gols sofridos",previous["conceded"])]
        else:
            heading=previous["team"].upper()
            rows=[]
        label(d,x,666,heading,int(61*scale),accent,786)
        if not rows:
            label(d,x,858,"Sem jogos anteriores",54)
        for i,(name,value) in enumerate(rows):
            y=805+i*171
            label(d,x-363,y,name,51,WHITE,600,"lm")
            label(d,x+350,y,value,68,accent,96,"rm")
            d.rounded_rectangle((x-360,y+59,x+360,y+92),15,"#203e38")
            ratio=ease((elapsed-.24-i*.2)/1.1)*value/max(1,rows[0][1],rows[1][1])
            if ratio:
                d.rounded_rectangle((x-360,y+59,x-360+720*ratio,y+92),15,accent)
        if previous and rows:
            label(d,x,1145,f"{previous['points']} PTS EM {previous['games']} JOGOS ANTERIORES",34)
    else:
        ball(d,x,760+12*sin(3*t),int(115*scale),t*1.6)
        if role=="abertura":
            title,detail="BRASILEIRÃO",home+" × "+away
        elif role=="análise":
            title,detail=("EMPATE","Um ponto para cada equipe") if a==b else ("VITÓRIA",home if a>b else away)
        else:
            title,detail="QUAL FOI O LANCE","decisivo para você?"
        label(d,x,976,title,int(88*scale),accent,788)
        label(d,x,1090,detail,59,WHITE,790)
    if motion=="fade" and enter<1:
        im=Image.blend(stadium(),im,enter)
        d=ImageDraw.Draw(im)
    if preview:
        label(d,520,1386,"PRÉVIA  /  "+template["id"].upper(),40,WHITE)
    else:
        caption(d,words,t)
    label(d,520,1550," • ".join([game["date"],"OPENFOOTBALL"]),32,MINT)
    d.line((92,1620,948,1620),"#25483d",8)
    d.line((92,1620,92+856*elapsed/duration,1620),accent,8)
    if elapsed<.22:
        edge=int(6900*elapsed)
        d.polygon([(edge-470,0),(edge-180,0),(edge,1920),(edge-290,1920)],accent)
    return im

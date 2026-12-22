"""Native vertical motion graphics. All image inputs are generated procedurally."""
from figures import KITS, arrow, player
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


def action(d: ImageDraw.ImageDraw, game: dict, role: str, previous: dict | None,
           elapsed: float, duration: float, words: list, start: float, accent: str,
           dx: int, scale: float) -> None:
    home,away=game["home"],game["away"]
    a,b=game["homeGoals"],game["awayGoals"]
    attack,defense=(home,away) if a>=b else (away,home)
    if previous:
        attack=previous["team"]
        defense=away if attack==home else home
    t=elapsed
    p=t/duration
    tactical=role in ("análise","encerramento")
    alt=KITS.get(attack,("",))[0]==KITS.get(defense,("?",))[0]
    d.rounded_rectangle((64+dx,540,976+dx,737),35,INK)
    if tactical:
        wide=role=="encerramento"
        label(d,520+dx,597,"SIMULAÇÃO TÁTICA   /   "+attack.upper(),36,accent)
        label(d,520+dx,675,"PONTA LIVRE" if wide else "CORREDOR INTERNO",int(63*scale))
        def cue(token: str,ratio: float) -> float:
            return next((w["start"]-start for w in words if w["text"].lower().strip(".,?!")==token),duration*ratio)
        follow=cue("fechar",.15) if wide else cue("lateral",.42)
        receive=cue("livre",.5) if wide else cue("recebe",.77)
        move=ease((t-follow)/max(.3,(receive-follow)*.65))
        run=ease((t-follow-(receive-follow)*.38)/max(.3,(receive-follow)*.68))
        f=max(0.,min(1.,(t-receive+.85)/.95))
        winger=(565+135*move+36*sin(t*1.4),1210+32*move)
        mid=(339+(125 if wide else 407)*run,972-88*run)
        marker=(599-42*move,1043+(-99 if wide else 152)*move)
        cover=recover=0.
        if wide:
            cover=ease((t-cue("volante",.61))/3)
            marker=(marker[0]+8*cover,marker[1]+239*cover)
        elif t>receive+1.8:
            # Rewind the passing lane and show the defender recovering on an early pass.
            rewind=ease((t-cue("segredo",.72))/1.6)
            recover=ease((t-cue("cedo",.91))/1.35)
            f=min(1.,1-rewind+recover)
            marker=(marker[0]+115*recover,marker[1]-253*recover)
        target=winger if wide else mid
        d.line((977,784,977,1284,72,1284,72,784,977,784),"#7bb899",3)
        d.line((977,855,838,855,838,1102,977,1102),"#7bb899",3)
        if move>.03 and cover<.5:
            y=1236 if wide else 900
            d.polygon([(318,y-22),(811,y-81),(811,y+58),(318,y+22)],"#27805a")
            if f<1:
                arrow(d,(232,1090),(727,y),GOLD)
        actors=[(159+15*sin(t*2),1108,attack,9,1),(*mid,attack,8,1),
                (*winger,attack,7,1),(*marker,defense,2,-1),(875,1055+28*cos(t),defense,4,-1)]
        if wide:
            holding=(255+333*cover,905+43*cover)
            if .02<cover<.98:
                arrow(d,(262,946),(576,946),GOLD)
            if cover>.1:
                d.ellipse((holding[0]-58,holding[1]-14,holding[0]+58,holding[1]+14),outline=GOLD,width=5)
            actors.append((*holding,defense,5,-1))
        for x,y,club,n,side in sorted(actors,key=lambda item:item[1]):
            player(d,x,y,144 if y<1100 else 169,t*7+n,club,n,side,alt and side<0)
        bx=211+(target[0]+39-211)*f
        by=1090+(target[1]-15-1090)*f
        if recover>0:
            bx=211+(marker[0]-250)*recover
            by=1090+(marker[1]-1105)*recover
        d.ellipse((bx-23,by+10,bx+23,by+19),INK)
        ball(d,bx,by-40*sin(pi*f)-6*abs(sin(t*6)),20,t*5)
        note="COBERTURA DO VOLANTE" if cover>.1 else "PASSE ANTECIPADO" if recover>0 else "MOVIMENTAÇÃO ILUSTRATIVA"
        label(d,520,1321,note,30,GOLD)
        return
    if previous:
        label(d,520+dx,596,attack.upper(),54,accent)
        if previous["games"]:
            stats=[f'{previous["points"]} pontos em {previous["games"]} jogos',
                   f'{previous["scored"]} gols marcados',f'{previous["conceded"]} gols sofridos']
            if previous["games"]==1:
                stats[0]=stats[0].replace("1 jogos","1 jogo")
            if previous["points"]==1:
                stats[0]=stats[0].replace("1 pontos","1 ponto")
            if previous["scored"]==1:
                stats[1]="1 gol marcado"
            if previous["conceded"]==1:
                stats[2]="1 gol sofrido"
            idx=sum(t>=next((w["start"]-start for w in words if w["text"].lower()==token),duration*part)
                    for token,part in (("marcou",.6),("sofreu",.8)))
            detail=stats[idx]
        else:
            detail="Sem jogos anteriores"
        label(d,520+dx,676,detail,51)
        # A shot on a practice goal illustrates the previous matches as a group.
        for i in range(14):
            d.line((621+26*i,819,621+26*i,1092),"#7bbaa3",3)
        for i in range(12):
            d.line((621,819+i*24,959,819+i*24),"#7bbaa3",3)
        d.line((621,1092,621,819,959,819,959,1092),WHITE,13)
        d.line((545,1095,987,1095,1040,1186,502,1186,545,1095),"#78ba9a",5)
        kick=next((w["start"]-start for w in words if w["text"].lower()=="marcou"),duration*.57)
        u=min(1.,max(0.,t-kick))
        x=108+251*min(1.,t/kick) if kick>0 else 359
        player(d,x,1243,419,min(t,kick+.25)*8+u,attack,8,1)
        bx=x+110+417*u
        by=1201-220*u-130*sin(pi*u)+min(74,170*max(0.,t-kick-1)**2)
        d.ellipse((bx-40,1236-155*u,bx+40,1248-155*u),INK)
        ball(d,bx,by-16*abs(sin(t*4))*(1-u),int(45-18*u),min(t,kick+1.5)*6)
        label(d,520,1318,"ILUSTRAÇÃO  •  RETROSPECTO",31,MINT)
        return
    else:
        label(d,520+dx,591,"BRASILEIRÃO" if role=="abertura" else "PLACAR FINAL",36,accent)
        label(d,316+dx,667,home.upper(),47,WHITE,325)
        label(d,724+dx,667,away.upper(),47,WHITE,325)
        label(d,520+dx,667,"×" if role=="abertura" else f"{a}–{b}",int(64*scale),GOLD,118)
        attack,defense=home,away
        alt=KITS.get(attack,("",))[0]==KITS.get(defense,("?",))[0]
    # Tracking shot: the turf scrolls beneath the running players.
    for i in range(5):
        x=(i*300-216*t)%1500-220
        d.line((x,1262,x+165,1262),"#54a67f",7)
    h=366+58*sin(pi*p)
    if role=="placar":
        h=448-115*p
    x=236+176*p+28*sin(2.6*t)
    right=824-92*p+35*sin(t*2.2)
    player(d,right,1162,h*.86,t*8+2,defense,6,-1,alt)
    player(d,x,1224,h,t*8,attack,9,1)
    bx=x+115+37*sin(t*4)
    if role=="placar":
        bx+=(right-108-bx)*(.5-.5*cos(p*4*pi))
    d.ellipse((bx-50,1221,bx+50,1234),INK)
    ball(d,bx,1184-38*abs(sin(t*4)),44,t*5)
    label(d,520,1318,"ILUSTRAÇÃO  •  DUELO",31,MINT)


def training(d: ImageDraw.ImageDraw, news: dict, index: int, t: float, duration: float) -> None:
    team=news["team"]
    p=t/duration
    titles=["NOVO TÉCNICO","DISTÂNCIA ENTRE LINHAS","PASSE LONGO","SAÍDA EM TRIÂNGULO","COBERTURA","O QUE MUDAR PRIMEIRO?"]
    d.rounded_rectangle((65,540,975,725),32,INK)
    label(d,520,593,titles[index],45,MINT)
    label(d,520,666,news["coach"] if index==0 else team.upper(),58)
    if index in (0,5):
        for i in range(3):
            player(d,165+i*305+95*p,1150+65*(i%2),352+65*(i%2),7*t+i,team,i+6,1)
        ball(d,190+655*p,1210-60*abs(sin(5*t)),41,t*6)
        label(d,520,1318,"FUTEBOL BRASILEIRO",32,MINT)
        return
    d.rectangle((75,767,978,1270),outline="#72b899",width=4)
    d.line((535,770,535,1270),"#72b899",4)
    move=ease(p*1.7)
    far=index in (1,2)
    depth=340+move*380 if far else 700-move*298
    points=[(168,1110),(depth,935),(540+move*238 if far else 525,1206)]
    if index==4:
        points=[(204+move*340,1200),(395,993),(540+move*240,908)]
    for j,a in enumerate(points):
        arrow(d,a,points[(j+1)%3],GOLD if j==0 else MINT)
    for j,(x,y) in enumerate(points):
        player(d,x,y,166,6*t+j,team,5+j,1)
    u=p*3
    a,b=points[int(u)%3],points[(int(u)+1)%3]
    q=u%1
    ball(d,a[0]+(b[0]-a[0])*q+32,a[1]+(b[1]-a[1])*q-17-48*sin(pi*q),19,6*t)
    label(d,520,1318,"SIMULAÇÃO TÁTICA",34,GOLD)


def frame(game: dict | None, template: dict, elapsed: float, duration: float,
          *, news=None,index=0,previous=None, words=(), start=0., preview=True,standings=None,partial=False):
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
    label(d,824,141,"NOTÍCIAS" if news else "SÉRIE A  /  "+game["date"][:4],30,MINT,288)
    d.ellipse((60,99,144,183),outline=MINT,width=4)
    d.ellipse((80,119,124,163),outline=MINT,width=3)
    d.line((102,141,102+42*cos(t*3),141+42*sin(t*3)),MINT,5)
    for i in range(6):
        pos=(t*240+i*233)%1340-200
        d.line((pos,488,pos+150,488),accent,6)
    label(d,520,403,news["team"].upper() if news else f"RODADA {game['round']:02d}",43)
    if news:
        training(d,news,index,elapsed,duration)
    elif role=="classificação":
        d.rounded_rectangle((x-451,561,x+451,1204),45,INK)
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
    else:
        action(d,game,role,previous,elapsed,duration,words,start,accent,dx,scale)
    if motion=="fade" and enter<1:
        im=Image.blend(stadium(),im,enter)
        d=ImageDraw.Draw(im)
    if preview:
        label(d,520,1386,"PRÉVIA  /  "+template["id"].upper(),40,WHITE)
    else:
        caption(d,words,t)
    label(d,520,1550,news["date"]+"  •  APURAÇÃO" if news else " • ".join([game["date"],"OPENFOOTBALL"]),32,MINT)
    d.line((92,1620,948,1620),"#25483d",8)
    d.line((92,1620,92+856*elapsed/duration,1620),accent,8)
    if elapsed<.22:
        edge=int(6900*elapsed)
        d.polygon([(edge-470,0),(edge-180,0),(edge,1920),(edge-290,1920)],accent)
    return im

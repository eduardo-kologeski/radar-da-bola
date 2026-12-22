"""Original articulated football figures. Colors are illustrative, without badges."""
from math import sin, cos, pi, atan2
from PIL import ImageDraw

NIGHT="#0a1828"
WHITE="#faf9ed"
KITS={
    "Grêmio":("#259ee5",NIGHT,"tri"),"Palmeiras":("#006b49",WHITE,"solid"),
    "Flamengo":("#e52940",NIGHT,"hoops"),"Fluminense":("#8e2344","#09604c","tri"),
    "Internacional":("#e72132",WHITE,"solid"),"Corinthians":(WHITE,NIGHT,"solid"),
    "Santos":(WHITE,NIGHT,"solid"),"Vasco da Gama":(NIGHT,WHITE,"sash"),
    "São Paulo":(WHITE,"#df1c32","band"),"Botafogo":(NIGHT,WHITE,"stripes"),
    "Cruzeiro":("#164be0",WHITE,"solid"),"Bahia":(WHITE,"#2376de","solid"),
    "Atlético Mineiro":(NIGHT,WHITE,"stripes"),"Athletico Paranaense":("#e52431",NIGHT,"stripes"),
    "Red Bull Bragantino":(WHITE,"#dc192f","solid"),"Mirassol":("#ffdb34","#087e44","solid"),
    "Ceará":(WHITE,NIGHT,"stripes"),"Fortaleza":("#e93048","#2c56aa","tri"),
    "Juventude":("#109856",WHITE,"stripes"),"Sport Recife":("#db1832",NIGHT,"hoops"),
    "Vitória":("#da2035",NIGHT,"hoops"),"Chapecoense":("#008949",WHITE,"solid"),
    "Coritiba":(WHITE,"#0d6535","band"),"Remo":("#12274b",WHITE,"solid")
}


def player(d: ImageDraw.ImageDraw, x: float, y: float, h: float, phase: float,
           club: str, number: int, direction: int, alternate: bool=False) -> None:
    shirt,trim,pattern=KITS.get(club,("#7564ee" if direction==1 else "#ff8048",WHITE,"solid"))
    if alternate:
        shirt,trim,pattern=trim,shirt,"solid"
    skin=["#bc7147","#f1ad76","#8d4b36","#e39760"][number%4]
    hair=["#2c1d28","#432728","#171625"][number%3]
    k=h/200
    bounce=abs(sin(phase))*5
    def pt(u: float,v: float) -> tuple[int,int]:
        return round(x+direction*k*u), round(y-k*(v+bounce))
    def line(points: list, color: str, width: int) -> None:
        d.line([pt(*q) for q in points],color,max(1,round(k*width)),joint="curve")
    def box(u: float,v: float,w: float,z: float,color: str,r: int=0) -> None:
        a,b=pt(u,v)
        d.rounded_rectangle((a-w*k,b-z*k,a+w*k,b+z*k),round(r*k),color)
    def oval(u: float,v: float,w: float,z: float,color: str) -> None:
        a,b=pt(u,v)
        d.ellipse((a-w*k,b-z*k,a+w*k,b+z*k),color)
    d.ellipse((x-47*k,y-5*k,x+47*k,y+8*k),"#07513e")
    for sign in (-1,1):
        s=sign*sin(phase)
        heel=sign*cos(phase)
        foot=30*s-9
        height=7+18*max(0,heel)-bounce
        knee=(sign*8+13*s+9,37+9*max(0,s))
        line([(sign*11,67),knee,(foot,height)],NIGHT,19)
        line([(sign*11,67),knee,(foot,height)],skin,14)
        line([knee,(foot,height)],WHITE,13)
        line([(foot-6,height),(foot+13,height)],NIGHT,12)
        line([(foot-6,height-4),(foot+13,height-4)],"#ffc543",3)
        elbow=(sign*40,99+s*11)
        hand=(sign*(42-12*s),82+19*s)
        line([(sign*21,122),elbow,hand],NIGHT,18)
        line([(sign*21,122),elbow,hand],skin,14)
        oval(*hand,9,10,skin)
        line([(sign*20,121),(sign*35,106+s*8)],shirt,23)
        line([(sign*39,111+s*8),(sign*28,102+s*8)],trim,4)
    box(0,67,30,15,NIGHT,6)
    box(0,67,27,12,trim if shirt==NIGHT else NIGHT,4)
    box(0,102,29,30,NIGHT,10)
    box(0,102,27,28,shirt,8)
    if pattern in ("tri","stripes"):
        for u in (-13,13):
            box(u,102,9,27,WHITE if pattern=="tri" else trim)
            box(u,102,6,27,trim)
    elif pattern=="hoops":
        for v in (87,110):
            box(0,v,27,6,trim)
    elif pattern=="sash":
        line([(-23,80),(23,124)],trim,12)
    elif pattern=="band":
        box(0,103,27,7,trim)
        box(0,97,27,3,NIGHT)
    else:
        line([(-22,81),(-22,115)],trim,3)
    line([(-14,129),(0,118),(14,129)],WHITE,4)
    oval(0,134,11,11,skin)
    # Rounded head, ears, directional gaze and three different haircuts.
    oval(4,162,35,34,NIGHT)
    box(4,161,32,31,skin,25)
    oval(-26,155,7,9,skin)
    oval(34,155,6,8,skin)
    box(3,183,34,14,hair,14)
    for j in range(5):
        oval(-22+12*j,185+4*sin(j+number),11,10+number%4,hair)
    box(-23,174,7,12,hair,6)
    for u in (1,24):
        line([(u-6,171),(u+5,169)],hair,4)
        if phase%(8*pi)>.24:
            oval(u,160,6,8,WHITE)
            oval(u+2,160,3.5,6,NIGHT)
            oval(u+3,163,1.3,1.3,WHITE)
        else:
            line([(u-5,160),(u+5,160)],hair,3)
    line([(8,145),(16,144),(21,147)],"#682f2b",3)


def arrow(d: ImageDraw.ImageDraw, a: tuple,b: tuple,color: str) -> None:
    dx,dy=b[0]-a[0],b[1]-a[1]
    theta=atan2(dy,dx)
    for j in range(0,18,2):
        d.line([(a[0]+dx*i/20,a[1]+dy*i/20) for i in (j,j+1)],color,7)
    d.polygon([b]+[(b[0]-32*cos(theta+i),b[1]-32*sin(theta+i)) for i in (-.5,.5)],color)

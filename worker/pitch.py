"""Stylized pitch, running figures and ball trajectories in screen space."""
from math import sin, pi, cos
from PIL import Image, ImageDraw


def clamp(x):
    return max(0., min(1., x))


def player(d, x, y, jersey, phase, size, dive=0.):
    stride = sin(phase)
    skin = "#c78051"
    outline = "#09212a"

    def pt(u, v):
        return (x+size*(u+v*dive), y-size*v)

    def stroke(points, ink, width):
        d.line([pt(*point) for point in points], ink, max(1, int(width*size)), joint="curve")

    def disk(u,v,r,fill):
        a,b = pt(u,v)
        d.ellipse((a-r*size,b-r*size,a+r*size,b+r*size),fill)

    d.ellipse((x-40*size,y-7*size,x+40*size,y+7*size),"#09583b")
    lift = 4*abs(stride)
    for sign in (-1,1):
        s = sign*stride
        foot = 23*s
        height = 3+13*max(0,sign*cos(phase))
        stroke([(sign*7,49+lift),(s*17,26),(foot,height)],outline,16)
        stroke([(sign*7,49+lift),(s*17,26),(foot,height)],skin,11)
        stroke([(s*17,23),(foot,height)],"#fafaff",10)
        stroke([(foot,height),(foot+sign*9,height)],outline,8)
        stroke([(sign*17,82+lift),(sign*26,62+lift),(sign*27-12*s,52+lift+10*s)],skin,11)
    stroke([(0,46+lift),(0,60+lift)],outline,38)
    stroke([(0,54+lift),(0,87+lift)],jersey,41)
    if jersey=="#43bcff":
        for off in [-12, 6]:
            stroke([(off,54+lift),(off,87+lift)],outline,8)
            stroke([(off+5,54+lift),(off+5,87+lift)],"white",3)
    disk(0,100+lift,14,skin)
    disk(0,106+lift,13,outline)


def replay(index, progress, t):
    img = Image.new("RGB",(1080,1920),"#106647")
    d = ImageDraw.Draw(img)
    white = "#bce4bd"
    for k in range(10):
        y = 320+k*172
        d.rectangle((0,y,1080,y+86),"#11714b")
    d.line((0,390,1080,390),white,6)
    d.line((235,390,103,740,977,740,845,390),white,6)
    d.arc((378,634,702,816),15,165,white,6)
    d.line((0,1020,1080,1020),white,6)
    d.ellipse((325,900,755,1140),outline=white,width=6)
    for x in range(370,720,17):
        d.line((x,290,x+10,390),"#9bd6ae",2)
    for y in range(290,391,14):
        d.line((370,y,710,y),"#9bd6ae",2)
    d.line((370,390,370,286,710,286,710,390),"white",10)
    pen = index == 5
    lob = index == 3
    q = clamp(progress/.78)
    shot = clamp((progress-.78)/.22)
    y = (748-125*q) if pen else 1085-400*q
    x = 535 if pen else (530+143*sin(q*pi*3) if lob else 290+173*q)
    phase = t*13 if q < 1 else 1.5
    for k in range(0 if pen else 3):
        yy = 981-141*k+q*37
        xx = (480+110*(k%2) if lob else 650+k*91) + 52*sin(q*4+k)
        player(d,xx,yy,"#992447",phase+k,yy/1050)
    keeper = clamp((q-.51)*2.3) if not pen else 0
    player(d,540-65*shot,406+125*keeper,"#ffc239",t*8,.78,-.69*shot)
    player(d,x,y,"#992447" if pen else "#43bcff",phase,1.1 if pen else y/920)
    bx,by = x+39,y-20
    if lob and progress < .19:
        bx += 370*(1-progress/.19)
        by += 80*(1-progress/.19)
    bx += (655-bx)*shot
    by += (365-by)*shot
    d.ellipse((bx-15,by-5,bx+15,by+5),"#083a2b")
    by -= (194 if lob else 35)*sin(pi*shot)
    r = 16-5*shot
    d.ellipse((bx-r,by-r,bx+r,by+r),"white","#12222a",2)
    d.ellipse((bx-5,by-5,bx+5,by+5),"#12222a")
    return img

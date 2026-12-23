"""Shared vinyl swatches and screen-printed panels. Pixel coordinates start at top left."""
import sys
from pathlib import Path
import numpy as np
from math import cos, sin, pi, radians
sys.path.append(str(Path(sys.base_prefix)/'Lib/site-packages'))
from PIL import Image, ImageDraw, ImageFont

palette = dict(red='#d93c39', gold='#ffbb26', blue='#2079c1', milk='#ffedbd',
               ink='#19273e', teal='#139791', trim='#842735', silver='#a5afae',
               orange='#ee6927', navy='#244677', lamp='#eeeeee', tape='#dfd5ba')
prints = 'net crest fan door dial sign floor climb slide wall bunting cone'.split()
P = palette


def uv(name, u, v):
    if name in palette:
        i = list(palette).index(name)
        return ((i % 4 + .05 + .9*u)/4, 1-(i//4+.10+.80*v)/12)
    i = prints.index(name)+4
    return ((i % 4 + .04 + .92*u)/4, 1-(i//4+.04+.92*v)/4)


def draw_tile(name, n):
    k = n/500
    im = Image.new('RGB', (n,n), P['blue'])
    d = ImageDraw.Draw(im)
    def pts(a): return [(round(x*k),round(y*k)) for x,y in a]
    def width(t): return max(1,round(t*k))
    def box(x,y,w,h,col,r=0):
        d.rounded_rectangle(pts([(x,y),(x+w,y+h)]),width(r) if r else 0,col)
    def circle(x,y,r,c):
        d.ellipse(pts([(x-r,y-r),(x+r,y+r)]),c)
    def poly(a,c): d.polygon(pts(a),c)
    def line(a,c,t): d.line(pts(a),c,width(t),joint='curve')
    def label(x,y,s,size,c,font='impact'):
        f = ImageFont.truetype('C:/Windows/Fonts/'+font+'.ttf',width(size))
        l,t,r,b = d.textbbox((0,0),s,font=f)
        d.text((x*k-(l+r)/2,y*k-(t+b)/2),s,c,font=f)
    def star(x,y,r,c,angle=0):
        poly([(x+sin(i*pi/5+angle)*r*(.46 if i%2 else 1),
               y-cos(i*pi/5+angle)*r*(.46 if i%2 else 1)) for i in range(10)],c)
    gold,red,blue,cream,ink = [P[a] for a in ('gold','red','blue','milk','ink')]
    if name=='net':
        box(0,0,500,500,red)
        for i,c in enumerate([P['trim'],gold,cream,ink]):
            a=29+i*10
            box(a,a,500-2*a,500-2*a,c,104-i*7)
        for i in range(-70,571,32):
            for j in (-1,1):
                line([(x,250+j*(x-i)) for x in range(64,437,3)
                      if 64<=250+j*(x-i)<=436 and
                      max(0,abs(250-x)-108)**2+max(0,abs(x-i)-108)**2<78**2],
                     '#566b82',6)
        for x in (47,453):
            for y in range(139,380,55):
                circle(x,y,7,cream)
                circle(x,y,4,ink)
    if name=='crest':
        box(0,0,500,500,gold)
        for a,b,c in [(30,455,red),(46,438,cream),(59,424,blue)]:
            poly([(a,105),(250,54+a-30),(500-a,105),(478-a,295),
                  (385-a/2,375),(250,b),(115+a/2,375),(22+a,295)],c)
        for i,c in [(0,P['navy']),(-10,P['orange']),(-22,gold)]:
            poly([(136,185+i),(197,229+i),(250,143+i),(303,229+i),
                  (364,185+i),(333,290+i),(167,290+i)],c)
            for x,y in [(136,185),(250,143),(364,185)]: circle(x,y+i,15,c)
        box(167,284,166,19,cream,8)
        star(250,349,38,cream)
        for x in (96,404): star(x,152,20,cream)
    if name=='fan':
        box(0,0,500,500,ink)
        for i in range(6):
            a=i*pi/3
            poly([(250+cos(a+q)*r,250+sin(a+q)*r) for r,q in
                  [(18,0),(190,0),(202,.5),(155,.65),(50,.44)]],P['navy'])
        for r in range(60,235,32):
            d.ellipse(pts([(250-r,250-r),(250+r,250+r)]),outline=P['silver'],width=width(8))
        for i in range(8):
            a=pi*i/4
            line([(250,250),(250+230*cos(a),250+230*sin(a))],P['silver'],9)
        circle(250,250,51,ink)
        circle(250,250,40,gold)
        star(250,250,32,red)
    if name=='door':
        box(0,0,500,500,ink)
        for i in range(10):
            box(49+i*17,51+i*13,402-i*34,494,'#24416a' if i%2==0 else P['navy'],95-i*7)
        box(209,122,82,378,ink,40)
        box(226,133,48,367,'#102033',23)
        for x in (136,364):
            for y in (237,322):
                s=1 if x<250 else -1
                poly([(x+s*48,y),(x-s*17,y-30),(x-s*17,y-9),(x-s*54,y-9),
                      (x-s*54,y+9),(x-s*17,y+9),(x-s*17,y+30)],gold)
    if name=='dial':
        box(0,0,500,500,cream)
        for a,b,c in [(154,212,red),(214,253,gold),(255,386,P['teal'])]:
            d.arc(pts([(54,54),(446,446)]),a,b,c,width(49))
        for i in range(21):
            a=radians(154+11.6*i)
            line([(250+r*cos(a),250+r*sin(a)) for r in (191,150 if i%5==0 else 171)],ink,6 if i%5==0 else 3)
        label(250,159,'AIR',55,ink)
        label(250,356,'%',51,ink)
        for x,t in [(110,'0'),(390,'100')]: label(x,364,t,36,ink)
        for x in (52,448): circle(x,249,8,P['silver'])
    if name=='sign':
        box(0,0,500,500,ink)
        box(24,28,452,444,cream,50)
        box(31,53,438,394,'#117876',40)
        # Condense along X for the long sign.
        temp=Image.new('RGB',(1400,300),'#117876')
        ImageDraw.Draw(temp).text((700,138),'EXIT / SORTIE',font=ImageFont.truetype(
            'C:/Windows/Fonts/impact.ttf',234),anchor='mm',fill='#fff5cb')
        im.paste(temp.resize((width(408),width(317)),Image.Resampling.LANCZOS),pts([(46,90)])[0])
    if name in ('floor','wall','slide','climb','cone','bunting'):
        box(0,0,500,500,dict(wall=gold,floor=blue,climb=blue,slide=gold,cone=blue,bunting=red)[name])
        if name=='wall':
            for x in range(20,480,115):
                poly([(x,45),(x+57,200),(x+115,45)],P['orange'])
            for x in (100,250,400): star(x,327 if x!=250 else 269,64 if x==250 else 39,cream,.14)
        if name=='bunting':
            for y in (54,436): box(0,y,500,10,cream)
            for i in range(4):
                x=20+115*i
                poly([(x,69),(x+115,69),(x+57,383)],gold if i%2 else cream)
                star(x+57,164,34,red)
        if name=='cone':
            for x in (105,250,395):
                star(x,317 if x!=250 else 194,55,cream)
            box(0,428,500,22,gold)
        if name in ('climb','slide'):
            for x in (47,436): box(x,0,17,500,cream)
            for y in [175,255,335]:
                s=1 if name=='slide' else -1
                poly([(250+x, y+s*t*.69) for x,t in [(-98,-35),(0,14),(98,-35),(98,1),
                     (0,58),(-98,1)]],P['orange'] if s==1 else cream)
    # Heat-sealed lines, little gathers in the vinyl, chipped ink and embedded dirt.
    y,x=np.mgrid[0:n,0:n]/n
    x=(x-.04)/.92
    y=(y-.04)/.92
    edge=np.minimum(x,1-x)
    if name in ('net','crest','door','wall','bunting','cone'): edge=np.minimum(edge,np.minimum(y,1-y))
    f=np.ones_like(x)
    rng_wear=np.random.default_rng(814)
    if name in ('wall','floor','climb','slide','cone','bunting','net','crest','door'):
        f-=.32*np.exp(-np.maximum(0,edge)*19)
        f+=.14*np.exp(-((edge-.032)*135)**2)-.18*np.exp(-((edge-.042)*155)**2)
        f+=.09*np.sin(135*y+16*np.sin(46*y)+31*x)*np.exp(-abs(edge)*11)
        if name!='floor': f-=.07*y**4
        # Faint rubbed streaks and creases radiating away from the seam.
        f+=.055*np.sin(168*y+3*np.cos(49*y)+35*x)*np.exp(-abs(edge)*7)
        if name in ('floor','wall','climb','slide','net'):
            for i in range(23):
                u0,v0=rng_wear.uniform(0,1,2)
                r=(x-u0)*19
                s=(y-v0)*104+r*1.65
                f-=.143*np.exp(-r*r-s*s)
                f+=.085*np.exp(-r*r-(s-1.6)**2)
    rng=np.random.default_rng(411)
    for i in range(64):
        a,b=rng.uniform(0,500,2)
        line([(a,b),(a+rng.uniform(-6,6),b+rng.uniform(0,4))],cream if i%2 else '#805345',1)
    if name=='floor':
        # Fade gathers and a constant gutter through the repeat boundary.
        seam=np.clip(np.minimum(y,1-y)*12,0,1)
        f=(1-seam)*(1-.32*np.exp(-np.maximum(0,edge)*19))+seam*f
    return np.clip(np.asarray(im)*f[:,:,None],0,255)


def atlas(size):
    n=size//4
    rgb=np.zeros((size,size,3))
    rng=np.random.default_rng(240)
    for i,name in enumerate(palette):
        color=Image.new('RGB',(1,1),P[name]).getpixel((0,0))
        start,stop=(i//4)*n//3,(i//4+1)*n//3
        y,x=np.mgrid[start:stop,0:n]
        v=((y-start)/(stop-start)-.1)/.8
        gain=(1.04-.62*v.clip(0,1))
        rgb[start:stop,i%4*n:i%4*n+n]=gain[:,:,None]*color
    for i,name in enumerate(prints,4):
        tile=draw_tile(name,max(1024,n) if name in ('crest','net','door','fan') else n)
        if len(tile)>n:
            tile=np.asarray(Image.fromarray(tile.astype('u1')).resize((n,n),Image.Resampling.LANCZOS))
        rgb[i//4*n:i//4*n+n,i%4*n:i%4*n+n]=tile
    for scale,amp in [(22,.010),(88,.006)]:
        cloud=Image.fromarray(rng.normal(1,amp,(scale,scale)).astype('f')).resize((size,size),Image.Resampling.BICUBIC)
        rgb[n:]*=np.asarray(cloud)[n:,:,None]
    rgb[n:]+=rng.normal(0,1.3,(size-n,size,1))
    # Match the floor's UV endpoints and padding, also at coarse LODs.
    floor=rgb[2*n:3*n,2*n:3*n]
    for j in range(round(.09*n)):
        w=np.clip((.09-j/n)*30,0,1)
        mid=(floor[j]+floor[-1-j])*.5
        floor[j]+=w*(mid-floor[j])
        floor[-1-j]+=w*(mid-floor[-1-j])
    return np.clip(rgb,0,255).astype('u1')

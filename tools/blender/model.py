"""Parametric welded skins. Coordinates are Blender XYZ, +Y faces the buyer."""
from pathlib import Path
from math import sin, cos, pi, tau, copysign
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
AXLE = (0, 6.62, 3.52)
LAMPS = [(-1.69,6.65,2.38),(1.69,6.65,2.38)]
PIVOTS = {'GaugeNeedle': AXLE}
parts = []
group = 'Castle'


def grid(nx, ny, point, paint, reverse=False):
    """Weld normals across the seam, split UVs later. Caps collapse to fans."""
    vertices, faces, index = [], [], {}
    def vertex(i,j):
        p=tuple(round(float(x),8) for x in point(i,j))
        if p not in index:
            index[p]=len(vertices)
            vertices.append(p)
        return index[p]
    ids=[[vertex(i,j) for i in range(nx+1)] for j in range(ny+1)]
    for j in range(ny):
        for i in range(nx):
            key,coords=(paint, None) if isinstance(paint,str) else paint(i,j)
            for corners in [[(0,0),(1,0),(1,1)],[(0,0),(1,1),(0,1)]]:
                if reverse: corners.reverse()
                tri=tuple(ids[j+b][i+a] for a,b in corners)
                if len(set(tri))<3: continue
                tex=[coords(a,b) if coords else ((i+a)/nx,1-(j+b)/ny) for a,b in corners]
                faces.append((tri,key,tex))
    parts.append((group,np.array(vertices),faces))


def lathe(x,y,profile,n,colors,phase=0,art=None,warp=None):
    def point(i,j):
        r,z=profile[j]
        a=phase+tau*i/n
        if warp: return warp(a,r,z)
        return x+r*cos(a),y+r*sin(a),z
    def paint(i,j):
        if art:
            tile,j0,j1,step=art
            if j0<=j<j1:
                return tile,lambda a,b: ((i%step+a)/step,1-(j-j0+b)/(j1-j0))
        return (colors if isinstance(colors,str) else colors[j]),None
    grid(n,len(profile)-1,point,paint)


def tube(path,radius,n,col,axis=(0,0,1),closed=False):
    """Rounded piping swept in a plane, using its fixed normal."""
    pts=np.asarray(path,float)
    axis=np.array(axis,float)
    tangents=np.roll(pts,-1,axis=0)-np.roll(pts,1,axis=0)
    if not closed:
        tangents[0]=pts[1]-pts[0]
        tangents[-1]=pts[-1]-pts[-2]
    side=np.cross(tangents,axis)
    side/=np.linalg.norm(side,axis=1)[:,None]
    def point(i,j):
        j%=len(path)
        r=radius if np.isscalar(radius) else radius[j]
        return pts[j]+r*(axis*cos(tau*i/n)+side[j]*sin(tau*i/n))
    grid(n,len(path)-int(not closed),point,col)


def cushion(center,half,col,n=16,ex=.32,buried=False):
    x,y,z=center
    w,d,h=half
    def power(x): return copysign(abs(x)**ex,x) if abs(x)>1e-10 else 0
    def point(i,j):
        a=tau*i/n
        r,t=[(0,-1),(.90,-1),(1,-.38),(1,.35),(.91,.91),(0,1)][j+2*buried]
        return x+w*r*power(cos(a)),y+d*r*power(sin(a)),z+h*t
    grid(n,5-2*buried,point,col)


def disc(center,r,normal,col,n=24):
    x,y,z=center
    grid(n,1,lambda i,j:(x+r*(1-j)*cos(tau*i/n),y,z+r*(1-j)*sin(tau*i/n)),
         lambda i,j:(col,lambda a,b:(.5+.5*(1-b)*cos(tau*(i+a)/n),
                                      .5-.5*(1-b)*sin(tau*(i+a)/n))),reverse=normal>0)


def panel(x,y,z,w,h,col,front=-1,bow=0,n=4,m=3):
    grid(n,m,lambda i,j:(x-front*w*(i/n-.5),y+front*bow*sin(pi*i/n)*sin(pi*j/m),
                          z+h*(j/m-.5)),col)


def miniature():
    """Author small parts in mm, convert the assembled surfaces to metres once."""
    global group
    group='Castle'
    cushion((0,0,28),(225,186,28),'blue',24,.23)
    cushion((0,190,20),(90,42,19),'red')
    for s in (-1,1):
        tube([(s*74,160,52),(s*74,195,46),(s*74,222,39),(s*74,224,20)],10,6,'gold',(1,0,0))
    # Bowed wall panels between corner towers, from the outside.
    for dx,dy,length in [(0,1,170),(1,0,132),(0,-1,170),(-1,0,132)]:
        def local(t,r,z): return -dy*t+dx*r,dx*t+dy*r,z
        distance=156 if dy else 192
        def wall(i,j):
            t=(2*i/8-1)*length
            bulge=7*sin(pi*j/5)*sin(pi*i/8)
            return local(t,distance+bulge,[42,70,87,176,190,207][j])
        def decal(i,j):
            if dy!=1 and j==2 and 1<=i<7:
                return 'net',lambda a,b:((i-1+a)/6,1-b)
            return ['red','gold','red','gold','red'][j],None
        grid(8,5,wall,decal)
        tube([local(t,distance-5,204-5*cos(t/length*pi/2)) for t in (-length,0,length)],
             16,8,'red',(dx,dy,0))
        # Pillow-shaped merlons, backs buried in the valance.
        for t in (-.62,0,.62):
            x,y,z=local(t*length,distance-7,210)
            w=length*.16
            cushion((x,y,z),(w if dy else 14,14 if dy else w,24),'red',8,.46,True)
    # Radial canopy and scalloped gold ridge button.
    for dx,dy in [(0,1),(1,0),(0,-1),(-1,0)]:
        def roof(i,j):
            a=2*i/8-1
            r=[1,.73,.38,0][j]
            return ((-dy*a+dx)*191*r,(dx*a+dy)*154*r,[200,225,247,255][j])
        grid(8,3,roof,lambda i,j:('milk' if i%2 else 'red',None))
    lathe(0,0,[(18,248),(15,260),(0,265)],8,'gold')
    panel(0,165,102,131,126,'door',1,3)
    arch=[(-72,172,46),(-71,172,116)]
    arch+=[(-71*cos(i*pi/12),172,116+64*sin(i*pi/12)) for i in range(1,13)]
    arch+=[(72,172,46)]
    tube(arch,16,10,'gold',(0,1,0))
    # Four oversize spires, pinched under the eaves and leaning slightly.
    for sx in (-1,1):
        for sy in (-1,1):
            x,y=sx*175,sy*137
            prof=[(37,34),(46,57),(43,77),(47,85),(49,151),(45,204),
                  (49,213),(50,225),(44,231),(47,238),(31,277),(6,326),(0,329)]
            def warp(a,r,z):
                q=1+.016*cos(4*a+.03*z)
                return x+q*r*cos(a)+sx*max(0,z-231)*.055,y+q*r*sin(a),z
            def coat(i,j):
                if 3<=j<5 and i<4:
                    return 'crest',lambda a,b:((i+a)/4,1-(j-3+b)/2)
                if 9<=j<11:
                    return 'cone',lambda a,b:((i%5+a)/5,1-(j-9+b)/2)
                return 'blue red trim gold gold red red gold milk blue blue blue'.split()[j],None
            grid(10,12,lambda i,j:warp(pi*.10+tau*i/10,*prof[j]),coat)
            x+=sx*5
            lathe(x,y,[(4,319),(3,363),(0,364)],5,'gold')
            def flag(i,j):
                return x-i*15,y+6*sin(1.7*i+sy)*min(1,i),360-23*j+2*sin(i*2+sx)+j*5*i
            for rev in (True,False):
                grid(3,1,lambda i,j:np.array(flag(i,j))+(0,.28 if rev else -.28,0),
                     'red',reverse=rev)
    group='Blower'
    tube([(0,-155,68),(0,-191,65),(0,-207,35)],18,8,'gold',(1,0,0))
    cushion((0,-210,28),(36,24,28),'orange',8,.57)
    disc((0,-235,29),22,-1,'fan',16)
    tube([(23*cos(tau*i/16),-233,29+23*sin(tau*i/16)) for i in range(16)],4,5,'ink',(0,1,0),True)
    for _,v,_ in parts: v*=.001


def room():
    global group
    group='Room'
    # First 16 strips are the deformable deck. Shared boundary valleys.
    for stripe in range(16):
        def floor(i,j):
            x=stripe-8+i/4
            y=-8+16*j/36
            return x,y,(-.072+.076*sin(pi*i/4)**.55+.006*sin(y*5+stripe)*sin(pi*i/4))
        grid(4,36,floor,lambda i,j:('floor',lambda a,b:((i+a)/4,1-(j%6+b)/6)))
    for dx,dy in [(0,1),(1,0),(0,-1),(-1,0)]:
        def local(t,r,z): return dy*t+dx*r,-dx*t+dy*r,z
        # A continuous liner, bowing into the room between welds.
        for bay in range(8):
            steps=2 if bay in (0,7) else 4
            def wall(i,j):
                z=[-.13,.67,1.08,1.34,4.55,5.08,6.53,7.88][j]
                r=[7.48,7.13,7.37,7.29,7.26,7.4,7.2,7.52][j]
                bulge=sin(pi*i/steps)**.61
                return local(-8+bay*2+2*i/steps,r-.19*bulge,z+.065*bulge*sin(bay+j))
            def tile(i,j):
                key=['blue','blue','red','wall','red','gold','bunting'][j]
                if j==3 and bay in (1,2,5,6): key='net'
                return key,lambda a,b:((i+a)/steps,1-b)
            grid(steps,7,wall,tile)
        for z,r,w,c in [(1.02,7.13,.185,'gold'),(5.34,7.18,.39,'blue'),(6.39,7.22,.19,'red')]:
            tube([local(t,r,z-.13*cos(pi*t/16)) for t in (-7.6,-4,0,4,7.6)],w,8,c,(dx,dy,0))
        def canopy(i,j):
            r=1-j/4
            a=i/12-1
            return local(a*r*8,r*8,9-1.42*r-.26*sin(pi*r)-.135*(i%2)*r)
        grid(24,4,canopy,lambda i,j:('red' if i%4<2 else 'milk',None))
        tube([local(7.92*t,7.92*t,8.91-1.42*t-.26*sin(pi*t)) for t in (0,.25,.5,.75,1)],
             .084,6,'gold',(0,0,1))
    lathe(0,0,[(0,8.55),(.41,8.58),(.61,8.9),(.45,9)],16,['gold','blue','gold'])
    for sx in (-1,1):
        for sy in (-1,1):
            x,y=sx*6.66,sy*6.66
            profile=[(1.09,-.11),(1.2,.46),(1,1.25),(1.13,1.48),(1.17,3.02),
                     (1.04,4.91),(1.24,5.14),(1.29,5.64),(1.04,5.83),(1.12,6.43),(.91,7.83)]
            angle=np.arctan2(-sy,-sx)
            lathe(x,y,profile,12,'red red blue gold gold red red gold blue blue'.split(),
                  angle-pi/3,('crest',3,5,4))
    # Two padded striped posts beside the play area.
    for x,y in [(-4.68,-2.36),(4.36,3.30)]:
        prof=[(.73,-.12),(.85,.32),(.69,.7),(.73,1.2),(.65,2.1),(.72,3.16),
              (.67,4.22),(.72,5.31),(.69,6.22),(.76,6.53),(.86,6.97),
              (.87,7.28),(.81,7.58),(.72,7.93),(.68,8.38)]
        lathe(x,y,prof,16,'blue blue gold red milk red milk red gold blue blue gold gold gold'.split(),
              warp=lambda a,r,z:(x+r*cos(a)+.15*sin(z*.44),y+r*sin(a),z+.095*cos(a)*sin(pi*z/8)))
    for x,y in [(-3.87,2.18),(-1.32,-4.24)]:
        prof=[(.68,-.10),(.72,.19),(.5,.36),(.44,.81),(.86,.85),
              (1.02,1.03),(.93,1.27),(.63,1.43),(0,1.51)]
        lathe(x,y,prof,20,'blue gold milk milk red red red gold'.split())
        for i in range(8):
            a=tau*i/8
            def spot(k,j):
                b=tau*k/10
                d=.127*(1-j)
                r=.786+d*.88*cos(b)
                w=d*sin(b)
                return x+r*cos(a)-w*sin(a),y+r*sin(a)+w*cos(a),1.355-d*.47*cos(b)-.106*abs(w)
            grid(10,1,spot,'milk')
    slide()
    exit_parts()


def slide():
    # A shallow runout, constant pitch and broad landing shared with the ascent.
    sections=[(1.03,-.11),(.89,.15),(.39,.27),(-.42,.54),(-1.4,1.03),(-2.4,1.53),
              (-3.4,2.03),(-4.4,2.53),(-4.84,2.64),(-5.65,2.64),(-6.47,2.58),(-6.62,-.13)]
    for x0,x1,key in [(1.59,4.18,'slide'),(4.18,5.98,'climb')]:
        def ramp(i,j):
            y,z=sections[j]
            return x0+(x1-x0)*i/6,y,z+.064*sin(pi*i/6)
        def paint(i,j):
            if j<10: return key,lambda a,b:((i+a)/6,1-(1.03-sections[j+b][0])/7.5)
            return ('blue' if key=='climb' else 'gold'),None
        grid(6,len(sections)-1,ramp,paint,reverse=True)
    for x,col in [(1.59,'red'),(4.18,'red'),(5.98,'gold')]:
        path=[(x,y,z+.16) for y,z in sections[:-1]]
        # Roll the toe down into the deck with a tapered, buried end.
        path[:1]=[(x,1.13,-.17),(x,1.13,.055),(x,1.065,.219)]
        if x==4.18:
            path=path[:10]+[(x,-4.73,2.64),(x,-4.95,2.36)]
        else:
            path+=[(x,-6.69,2.55),(x,-6.74,-.08)]
        tube(path,[.145,.219,.268]+[.295]*(len(path)-3),10,col,(1,0,0))
        if x==4.18: continue
        def flank(i,j):
            y,z=sections[i]
            return x+(-1 if x<2 else 1)*.14*sin(j*pi/2),y,-.18+(z+.18)*j/2
        grid(10,2,flank,lambda i,j:('wall' if i>=4 else 'red',lambda a,b:((i+a)/10,1-(j+b)/2)),
             reverse=x>2)
    for i in range(7):
        y=-.64-i*.59
        z=.54+(-.42-y)*.5
        tube([(4.25,y,z),(4.65,y,z+.08),(5.5,y,z+.08),(5.89,y,z)],.104,6,'gold',(0,0,1))
    tube([(1.6,-6.38,2.78),(3.8,-6.38,2.84),(6,-6.38,2.78)],.3,9,'red',(0,1,0))


def exit_parts():
    global group
    group='Exit'
    panel(0,6.94,1.26,2.68,2.65,'door',-1,.04,8,6)
    arch=[(-1.42,6.88,-.1),(-1.42,6.88,1.85)]
    arch+=[(-1.42*cos(i*pi/12),6.88,1.85+.80*sin(i*pi/12)) for i in range(1,13)]
    arch.append((1.42,6.88,-.1))
    tube(arch,.255,10,'gold',(0,1,0))
    cushion((0,6.73,2.49),(1.53,.21,.38),'red',16)
    panel(0,6.51,2.49,2.76,.64,'sign',-1,.022)
    gx,gy,gz=AXLE
    def rim(i,j):
        r,y=[(.54,7.38),(.74,6.83),(.745,6.65),(.681,6.58),(.622,6.595),(.605,6.68)][j]
        return r*cos(i*tau/32),y,gz+r*sin(i*tau/32)
    grid(32,5,rim,lambda i,j:(['ink','navy','gold','gold','ink'][j],None))
    disc((0,6.66,gz),.618,-1,'dial',48)
    group='GaugeNeedle'
    grid(1,1,lambda i,j:((i-.5)*(.105-.093*j),gy,gz-.15+.645*j),'trim')
    disc((0,gy-.021,gz),.089,-1,'ink',20)
    disc((0,gy-.023,gz),.052,-1,'silver',16)
    group='Lamps'
    for x,y,z in LAMPS:
        lathe(x,y,[(0,z-.2),(.158,z-.17),(.21,z),(.16,z+.17),(0,z+.20)],16,'lamp')


def build(prefix):
    parts.clear()
    (miniature if prefix=='castle' else room)()
    return parts


def deflate(prefix,p):
    q=p.copy()
    x,y,z=p.T
    if prefix=='castle':
        folds=.0038*np.sin(87*x+6*np.sin(21*y))+.0027*np.sin(126*y-47*x)+.002*np.cos(191*x+159*y)
        q[:,2]=z*.105+(.009+folds)*np.minimum(1,z/.04)
        # Loose fabric between the eaves and button gathers into broad pleats.
        inside=np.clip(1-(x/.18)**6-(y/.15)**6,0,1)
        q[:,2]+=.008*inside*np.clip((z-.2)/.022,0,1)*np.sin(x*69+22*y)
    else:
        # Keep the entire deck still. Bow the middle of each span more than its corners.
        q[:,2]=z-np.maximum(0,z-.08)*(.487+.037*np.cos(x*.79)*np.cos(y*.79))
    return q


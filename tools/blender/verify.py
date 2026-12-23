"""Independently read the packed Unity assets. No scene or source mesh needed."""
from pathlib import Path
import csv
import gzip
import io
import struct
import numpy as np

ROOT=Path(__file__).resolve().parents[2]
SPECS={'castle':(512,6000,'Castle CastleFlat Blower Patch0 Patch1'),
       'room':(2048,25000,'Room RoomFlat Exit GaugeNeedle Lamps')}


def load(prefix):
    size,budget,names=SPECS[prefix]
    def read(key):
        return gzip.decompress((ROOT/f'assets/{prefix}_{key}.bin.gz').read_bytes())
    raw=read('atlas')
    assert raw[:8]==b'BMA1'+struct.pack('<i',size)
    rgb=np.frombuffer(raw[8:],'u1').reshape(size,size,3)
    f=io.BytesIO(read('mesh'))
    meshes={}
    def number(): return struct.unpack('<I',f.read(4))[0]
    assert f.read(4)==b'BMV1' and number()==len(names.split())
    for expected in names.split():
        name=f.read(number()).decode()
        assert name==expected
        vc,ic=number(),number()
        assert 0<vc<65000 and 0<ic<3*budget and ic%3==0
        data=np.frombuffer(f.read(vc*32),'<f4').reshape(vc,8).astype(float)
        tri=np.frombuffer(f.read(ic*4),'<i4').reshape(-1,3)
        assert np.isfinite(data).all() and tri.min()==0 and tri.max()<vc
        assert np.allclose(np.linalg.norm(data[:,3:6],axis=1),1)
        assert np.all((data[:,6:]>=0)&(data[:,6:]<=1))
        a,b,c=data[tri,:3].transpose(1,0,2)
        normals=np.cross(b-a,c-a)
        assert np.all((normals[:,None,:]*data[tri,3:6]).sum(axis=2)>0),name
        meshes[name]=(data[:,[0,2,1]],data[:,6:],tri[:,[0,2,1]],data[:,[3,5,4]])
    assert not f.read() and sum(len(m[2]) for m in meshes.values())<budget
    return rgb,meshes


def attached(meshes,air):
    p,_,t,n=meshes['Castle']
    q,_,_,m=meshes['CastleFlat']
    v=q+air*(p-q)
    normals=m+air*(n-m)
    normals/=np.linalg.norm(normals,axis=1,keepdims=True)
    faces=set(map(tuple,t[:,[0,2,1]]))
    result={}
    with (ROOT/'assets/castle_patches.csv').open(encoding='ascii') as f:
        rows=csv.reader(f)
        assert next(rows)=='patch vertex i j k wi wj wk offset'.split()
        for name in ('Patch0','Patch1'):
            rest,_,tri,rn=meshes[name]
            pos,direction=np.empty_like(rest),np.empty_like(rn)
            supports=[]
            for i in range(len(rest)):
                key,index,a,b,c,x,y,z,d=next(rows)
                ids=list(map(int,(a,b,c)))
                w=np.array([float(x),float(y),float(z)])
                assert key==name and int(index)==i and tuple(ids) in faces
                assert w.min()>=0 and abs(w.sum()-1)<2e-8
                assert float(d)==(.00038 if i<16 else .00079)
                supports.append(set(np.array(ids)[w>0]))
                normal=w@normals[ids]
                direction[i]=normal/np.linalg.norm(normal)
                pos[i]=w@v[ids]+float(d)*direction[i]
            if air==1:
                # A strip may cross an edge only at a shared boundary.
                for corners in tri:
                    host=set.union(*(supports[i] for i in corners))
                    assert any(host.issubset(face) for face in faces)
                assert np.allclose(pos,rest,atol=2e-8,rtol=0) and np.allclose(direction,rn,atol=1e-6)
            a,b,c=pos[tri].transpose(1,0,2)
            assert np.all((np.cross(b-a,c-a)*direction[tri].mean(1)).sum(1)>0),(name,air)
            result[name]=(pos,direction)
        assert next(rows,None) is None
    return result


def check_space(p,q,t):
    # Vertical probes in Blender XY. With fixed XY their barycentric weights
    # are invariant, so the two endpoints also bound the space between.
    a,b,c=p[t].transpose(1,0,2)
    u,v=b-a,c-a
    det=u[:,0]*v[:,1]-u[:,1]*v[:,0]
    def heights(x,y):
        dx,dy=x-a[:,0],y-a[:,1]
        d=np.where(abs(det)>1e-10,det,1)
        s=(dx*v[:,1]-dy*v[:,0])/d
        r=(dy*u[:,0]-dx*u[:,1])/d
        hit=(s>=-1e-7)&(r>=-1e-7)&(s+r<=1.0000001)&(abs(det)>1e-10)
        weights=np.stack([1-s-r,s,r],axis=1)[hit]
        return np.array([(weights*verts[t[hit],2]).sum(axis=1) for verts in (p,q)])
    for x in (-1.6,0,1.6):
        for y in (3.,4.5):
            for i in range(9):
                angle=i*np.pi/4
                rad=.4 if i else 0
                h=heights(x+rad*np.cos(angle),y+rad*np.sin(angle))
                assert np.all(h.min(axis=1)<.02) and np.all(h.max(axis=1)>3.5)
                assert not np.any((h>.02)&(h<2.1))
    for x in (2.1,3.8,4.6,5.25):
        for y in (-5.85,-5.45,-5.1):
            h=heights(x,y)
            deck=h[:,(h[0]>2.5)&(h[0]<2.8)]
            roof=h[:,h[0]>7]
            assert deck.size and roof.size and np.all(roof.min(axis=1)-deck.max(axis=1)>1.9)
    print('Spawn and upper landing probes OK')


def check(prefix):
    rgb,meshes=load(prefix)
    for k,(v,uv,t,n) in meshes.items():
        print(k,len(v),len(t),'Unity bounds',v.min(0)[[0,2,1]].round(5),v.max(0)[[0,2,1]].round(5))
    print('Total',sum(len(m[2]) for m in meshes.values()))
    name=prefix.capitalize()
    p,uv,t,n=meshes[name]
    q,st,u,m=meshes[name+'Flat']
    assert p.shape==q.shape and np.array_equal(uv,st) and np.array_equal(t,u)
    # Only Z changes, so each cross product varies linearly over the entire
    # blend. A positive dot at both ends proves the winding cannot reverse.
    assert np.array_equal(p[:,:2],q[:,:2])
    def cross(v):
        a,b,c=v[t].transpose(1,0,2)
        return np.cross(b-a,c-a)
    f,g=cross(p),cross(q)
    assert np.all((f*g).sum(axis=1)>0)
    # Exact quadratic minimum of interpolated face dot interpolated vertex normal.
    def dot(a,b): return (a[:,None,:]*b[t]).sum(axis=2)
    a=dot(g-f,m-n)
    b=dot(g-f,n)+dot(f,m-n)
    s=np.clip(-b/(2*np.maximum(a,1e-30)),0,1)
    assert np.all((a*s+b)*s+dot(f,n)>0)
    if prefix=='castle':
        for air in np.linspace(1,0,21): attached(meshes,air)
        print('Patch bindings OK')
        assert np.isclose(np.ptp(p[:,0]),.45) and abs(p[:,2].min())<1e-7
        assert q[:,2].min()>=-1e-6 and q[:,2].max()<.06
    else:
        assert np.allclose(np.ptp(p[:,:2],axis=0),16) and p[:,2].max()==9
        assert 4.2<q[:,2].max()<5
        deck=np.unique(t[:4608])
        assert np.array_equal(p[deck],q[deck]) and np.max(p[deck,2])<.02
        assert np.min(q[p[:,2]>7.35,2])>3.5
        assert np.max(np.linalg.norm(meshes['GaugeNeedle'][0][:,[0,2]],axis=1))<.51
        x,y=(meshes['Lamps'][1]*2048).astype(int).T
        assert (np.ptp(rgb[y,x],axis=1)==0).all() and rgb[y,x].min()>185
        check_space(p,q,t)
        print('Floor indices',deck.min(),deck.max(),len(deck))
    print('Topology, UVs and continuous blend OK')


if __name__=='__main__':
    for prefix in SPECS: check(prefix)


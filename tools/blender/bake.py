"""Bake contact shading and export matched, pivot-local BMV1 pairs."""
import gzip
import struct
from math import pi, sqrt, cos, sin
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from model import build, deflate, ROOT, PIVOTS
from paint import palette, uv, atlas


def unit(a):
    return a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-20)


def crosses(p,t):
    a,b,c=p[t].transpose(1,0,2)
    return np.cross(b-a,c-a)


def normals(p,t):
    face=unit(crosses(p,t))
    smooth=np.zeros_like(p)
    for i in range(3):
        a,b,c=p[np.roll(t,-i,axis=1)].transpose(1,0,2)
        w=np.arccos(np.clip((unit(b-a)*unit(c-a)).sum(axis=1),-1,1))
        np.add.at(smooth,t[:,i],face*w[:,None])
    return face,unit(smooth)


def tree(parts):
    points,triangles=[],[]
    for name,p,faces in parts:
        if name.startswith('Patch') or name=='GaugeNeedle': continue
        triangles.extend(tuple(i+len(points) for i in t) for t,_,_ in faces)
        points.extend(p.tolist())
    return BVHTree.FromPolygons(points,triangles,all_triangles=True)


def occlusion(bvh,p,n,span):
    p,n=Vector(p),Vector(n)
    x=n.orthogonal().normalized()
    y=n.cross(x)
    total=0.
    for i in range(28):
        a=i*pi*(3-sqrt(5))
        r=sqrt((i+.5)/28)
        v=(x*cos(a)+y*sin(a))*r+n*sqrt(1-r*r)
        d=bvh.ray_cast(p+n*(span*.004),v,span)[3]
        if d is not None: total+=1-d/span
    return total/28


def unity(a):
    return a[0],a[2],a[1]


def relax(p,q,t):
    # With XY fixed the oriented area projected onto the rest normal is
    # linear in the three heights. Project only offending folds onto its
    # safe side. Shared cage vertices move together, including UV borders.
    rest=crosses(p,t)
    a,b,c=p[t].transpose(1,0,2)
    gradient=-np.stack([np.cross(c-b,rest)[:,2],np.cross(a-c,rest)[:,2],
                       np.cross(b-a,rest)[:,2]],axis=1)
    lower=.055*(rest*rest).sum(axis=1)
    for _ in range(120):
        delta=lower-(rest*crosses(q,t)).sum(axis=1)
        if delta.max()<1e-22: break
        for i in np.where(delta>0)[0]:
            g=gradient[i]
            q[t[i],2]+=1.03*delta[i]*g/(g@g)
    return q


def encode(prefix,name,parts,bvh):
    lookup,rows,indices={},[],[]
    twin=name==prefix.capitalize()
    for part,p,faces in parts:
        if part!=name: continue
        t=np.array([tri for tri,_,_ in faces])
        q=deflate(prefix,p) if twin else p
        if name=='Castle': q=relax(p,q,t)
        f,n=normals(p,t)
        g,m=normals(q,t)
        dots=(f*g).sum(axis=1)
        assert dots.min()>0,(name,p[0],dots.min())
        cross_p,cross_q=crosses(p,t),crosses(q,t)
        ao={}
        for j,(tri,col,tex) in enumerate(faces):
            ids=[]
            for k,(u,v) in zip(tri,tex):
                df,dm=cross_q[j]-cross_p[j],m[k]-n[k]
                slope=df@n[k]+cross_p[j]@dm
                s=np.clip(-slope/max(1e-30,2*(df@dm)),0,1)
                if (n[k]@f[j]<.29 or m[k]@g[j]<.08 or
                        (cross_p[j]+s*df)@(n[k]+s*dm)<.001*np.linalg.norm(cross_q[j])):
                    a,b=f[j],g[j]
                else: a,b=n[k],m[k]
                if col in palette:
                    token=(k,tuple(a))
                    if token not in ao:
                        span=.039 if prefix=='castle' else .83
                        ao[token]=occlusion(bvh,p[k],a,span)
                    u=.5
                    dirt=max(0,1-p[k,2]/(span*1.1))
                    v=min(1,.876*ao[token]+.25*dirt+.05)
                    if col=='lamp': v=.042
                st=uv(col,u,v)
                def row(position,normal):
                    return struct.pack('<8f',*unity(position-PIVOTS.get(name,0)),*unity(normal),*st)
                key=(row(p[k],a),row(q[k],b))
                if key not in lookup:
                    lookup[key]=len(rows)
                    rows.append(key)
                ids.append(lookup[key])
            indices.extend((ids[0],ids[2],ids[1]))
    for flat in range(1+int(twin)):
        key=(name+('Flat' if flat else '')).encode()
        print(key,len(rows),len(indices)//3,flush=True)
        chunk=struct.pack('<i',len(key))+key+struct.pack('<ii',len(rows),len(indices))
        yield chunk+b''.join(row[flat] for row in rows)+np.array(indices,'<i4').tobytes()


def bind_patches(nodes):
    # Work directly in packed Unity order, including UV splits.
    def arrays(chunk):
        start=4+struct.unpack_from('<i',chunk)[0]
        nv,ni=struct.unpack_from('<ii',chunk,start)
        v=np.frombuffer(chunk,'<f4',nv*8,start+8).reshape(-1,8)
        return v,np.frombuffer(chunk,'<i4',ni,start+8+32*nv).reshape(-1,3)
    v,t=arrays(nodes[0])
    lines=['patch,vertex,i,j,k,wi,wj,wk,offset']
    # Unroll the front tower bands in angle/height space. Clip each
    # triangle against both tape rectangles, retaining its barycentrics.
    def clip(poly,dist):
        out=[]
        for a,b in zip(poly[-1:]+poly[:-1],poly):
            da,db=a@dist,b@dist
            if (da<0)!=(db<0):
                out.append(a+(b-a)*da/(da-db))
            if db>=0: out.append(b)
        return out

    for idx,sx in enumerate((1,-1)):
        name=f'Patch{idx}'
        rows,indices,lookup=[],[],{}
        for k,offset in [(-1,.00038),(1,.00079)]:
            for ids in t:
                x,h,z=v[ids,:3].astype(float).T*1000
                if not (np.all(sx*x>120) and min(z)>130 and
                        np.all(np.isin(h.round(),[85,151,204])) and np.ptp(h)>50): continue
                angle=np.arctan2(z-137,x-sx*175)
                u=(angle-pi/2+sx*.29)*49
                y=h-127-idx*31
                along=.78*u+k*.626*y
                across=-k*.626*u+.78*y
                poly=list(np.eye(3))
                for d in (32.5-along,32.5+along,7.5-across,7.5+across):
                    poly=clip(poly,d)
                corners=[]
                for weights in poly:
                    normal=unit(weights@v[ids,3:6])
                    pos=weights@v[ids,:3]+normal*offset
                    key=(k,*pos.round(8))
                    if key not in lookup:
                        lookup[key]=len(rows)
                        lines.append(','.join(map(str,[name,len(rows),*ids,
                                     *(round(x,9) for x in weights),offset])))
                        rows.append(struct.pack('<8f',*pos,*normal,*uv('tape',.5,.11)))
                    corners.append(lookup[key])
                for j in range(2,len(corners)):
                    indices.extend((corners[0],corners[j-1],corners[j]))
        chunk=struct.pack('<i',len(name))+name.encode()+struct.pack('<ii',len(rows),len(indices))
        nodes.append(chunk+b''.join(rows)+np.array(indices,'<i4').tobytes())
    (ROOT/'assets/castle_patches.csv').write_text('\n'.join(lines)+'\n',encoding='ascii')


def bake(prefix,size):
    parts=build(prefix)
    bvh=tree(parts)
    nodes=[chunk for name in dict.fromkeys(k for k,_,_ in parts)
           for chunk in encode(prefix,name,parts,bvh)]
    if prefix=='castle': bind_patches(nodes)
    mesh=b'BMV1'+struct.pack('<i',len(nodes))+b''.join(nodes)
    rgb=b'BMA1'+struct.pack('<i',size)+atlas(size)[::-1].tobytes()
    out=ROOT/'assets'
    out.mkdir(exist_ok=True)
    for key,data in [('mesh',mesh),('atlas',rgb)]:
        (out/f'{prefix}_{key}.bin.gz').write_bytes(gzip.compress(data,mtime=0,compresslevel=6))


if __name__=='__main__':
    bake('castle',512)
    bake('room',2048)


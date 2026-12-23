"""Cycles inspection of the shipped streams. --draft writes smaller shots under _tmp."""
import sys
import bpy
import numpy as np
from math import radians
from mathutils import Vector, Matrix
from verify import load, ROOT, attached
from model import AXLE, LAMPS

draft='--draft' in sys.argv
requested=[arg for arg in sys.argv[1:] if not arg.startswith('-')]
out=ROOT/('_tmp' if draft else 'docs/preview')
out.mkdir(exist_ok=True,parents=True)


def obj(name,data,p):
    o=bpy.data.objects.new(name,data)
    sc.collection.objects.link(o)
    o.location=p
    return o


def aim(o,target):
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()


def light(p,w,col,size,target,angle=0):
    d=bpy.data.lights.new('Light','SPOT' if angle else 'AREA')
    d.energy=w
    d.color=col
    if angle:
        d.spot_size=radians(angle)
        d.spot_blend=.77
        d.shadow_soft_size=size
    else:
        d.size=size
        d.shape='DISK'
    aim(obj('Light',d,p),target)


def material(color,rough=.63,emission=0):
    mat=bpy.data.materials.new('Surface')
    bs=mat.node_tree.nodes['Principled BSDF']
    bs.inputs['Base Color'].default_value=(*color,1)
    bs.inputs['Roughness'].default_value=rough
    if emission:
        bs.inputs['Emission Color'].default_value=(*color,1)
        bs.inputs['Emission Strength'].default_value=emission
    return mat


def box(p,d,mat,bevel=.012):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p)
    o=bpy.context.object
    for v in o.data.vertices:
        v.co=Vector([a*s for a,s in zip(v.co,d)])
    o.data.materials.append(mat)
    if bevel:
        b=o.modifiers.new('Edges','BEVEL')
        b.width=bevel
        b.segments=2
    return o


def figure(x,y):
    # Plain articulated scale reference from the soles to 1.80 m.
    suit=material((.32,.39,.45))
    shoe=material((.067,.095,.126))
    head=material((.75,.71,.64))
    def limb(a,b,r,mat):
        v=Vector(b)-Vector(a)
        bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=14,
            location=Vector((x,y,0))+(Vector(a)+Vector(b))*.5)
        o=bpy.context.object
        o.rotation_euler=v.to_track_quat('Z','Y').to_euler()
        o.scale=(r,r,v.length/2)
        o.data.materials.append(mat)
        for f in o.data.polygons: f.use_smooth=True
    limb((0,0,1.49),(0,0,1.8),.117,head)
    limb((0,0,1.31),(0,0,1.6),.072,shoe)
    limb((0,0,.84),(0,0,1.54),.187,suit)
    limb((0,0,.78),(0,0,1.1),.162,shoe)
    for s in (-1,1):
        a,b,c=(s*.1,0,.96),(s*.136,.02*s,.52),(s*.157,s*.095,.10)
        limb(a,b,.099,suit)
        limb(b,c,.074,suit)
        limb((c[0],c[1],.07),(c[0],c[1],.206),.052,shoe)
        limb((b[0],b[1],.45),(b[0],b[1],.59),.065,shoe)
        limb((a[0],0,.84),(a[0],0,1),.076,shoe)
        box((x+c[0],y+c[1]+.045,.06),(.134,.258,.12),shoe,.046)
        limb((.179*s,0,1.47),(.236*s,-s*.057,1.115),.073,suit)
        limb((.236*s,-s*.057,1.165),(.26*s,.074-.081*s,.844),.06,suit)
        limb((.26*s,.074-.081*s,.929),(.26*s,.077-.081*s,.751),.051,head)


def assembly(prefix,air,patches):
    rgb,meshes=load(prefix)
    size=len(rgb)
    im=bpy.data.images.new(prefix,size,size,alpha=False)
    pixels=np.ones((size,size,4),dtype='f')
    pixels[:,:,:3]=rgb/255
    im.pixels.foreach_set(pixels.ravel())
    im.update()
    mat=material((1,1,1),.36 if prefix=='room' else .305)
    nt=mat.node_tree
    tex=nt.nodes.new('ShaderNodeTexImage')
    tex.image=im
    bs=nt.nodes['Principled BSDF']
    nt.links.new(tex.outputs[0],bs.inputs['Base Color'])
    bs.inputs['Coat Weight'].default_value=.10 if prefix=='room' else .21
    bs.inputs['Coat Roughness'].default_value=.24
    repairs=attached(meshes,air) if patches else {}
    for name,(p,uv,t,n) in meshes.items():
        if name.endswith('Flat') or name.startswith('Patch') and not patches: continue
        if name+'Flat' in meshes:
            q,_,_,m=meshes[name+'Flat']
            p=q+air*(p-q)
            n=m+air*(n-m)
            n/=np.linalg.norm(n,axis=1)[:,None]
        if name in repairs: p,n=repairs[name]
        me=bpy.data.meshes.new(name)
        me.from_pydata(p.tolist(),[],t.tolist())
        me.update()
        me.polygons.foreach_set('use_smooth',np.ones(len(t),dtype=bool))
        me.normals_split_custom_set_from_vertices(n.tolist())
        me.uv_layers.new().data.foreach_set('uv',uv[t].astype('f').ravel())
        me.materials.append(mat if name!='Lamps' else material((1,.78,.3),.25,4))
        o=obj(name,me,(0,0,0))
        if name=='Blower': o.scale.z=.36+.64*air
        if name=='GaugeNeedle':
            o.matrix_world=Matrix.Diagonal((1,1,.83+.17*air,1))@Matrix.Translation(AXLE)@Matrix.Rotation(radians(232*air-116),4,'Y')
        if name in ('Exit','Lamps'): o.scale.z=.83+.17*air


def studio(corridor,scale):
    ground=material((.102,.139,.184) if not corridor else (.05,.057,.063))
    if corridor:
        iron=material((.054,.063,.071),.46)
        wall=material((.136,.134,.118))
        for i in range(-4,5):
            for j in range(-4,5):
                box((i*.48,j*.48,-.04),(.478,.478,.08),ground,.004)
        for i in range(-3,4):
            box((.84,.49*i,1.05),(.14,.485,2.1),wall)
            box((.736,.49*i,.137),(.09,.479,.274),iron)
        for y in (-1.35,-.65,.85):
            box((.707,y,1.05),(.15,.115,2.1),iron)
        box((0,-1.92,1),(2,.1,2),wall)
        for i in range(7):
            box((.1,-1.862,.19+i*.205),(1.4,.05,.198),iron)
        box((.08,-1.82,.81),(.62,.04,.055),material((.88,.21,.065),.5,2))
        light((-.4,.73,.77),26,(1,.81,.54),.066,(0,0,.1),47)
        light((.2,-1,.88),6,(.33,.58,1),.38,(0,0,.3))
        light((-.12,-1.55,.61),3,(1,.20,.05),.35,(0,-1.9,.75))
    else:
        box((0,0,-.045),(100,100,.09),ground)
        light((-.61,.5,1.02),24,(1,.85,.69),.55,(0,0,.1))
        light((.83,.21,.56),10,(.63,.8,1),.63,(0,0,.14))
        light((.16,-.7,.86),25,(1,.9,.72),.44,(0,0,.23))
        if scale:
            figure(.58,-.09)
            light((-.84,.93,2.5),99,(.84,.9,1),1.2,(.4,0,1.12))


def lighting(air):
    for x,y,w,c in [(-3,3,1180,(1,.81,.59)),(3,-3,1100,(1,.89,.73)),
                    (-3,-3,790,(.63,.82,1)),(3,3,890,(1,.67,.43))]:
        light((x*.65,y*.65,6.65*(.52+.48*air)),w*(.32+.68*air),c,3.9,(x*.55,y*.55,0))
    light((0,0,2.3+air),420*(.28+.72*air),(1,.84,.72),3.7,(0,0,9))
    light((0,2.1,2.7),155,(1,.9,.83),4,(0,7,3))
    for x,y,z in LAMPS:
        light((x,y-.35,z*(.83+.17*air)),15,(1,.58,.15),.41,(x,7,2))


shots={
'castle-front': ((-.56,1.07,.56),(0,0,.161),55,1),
'castle-back': ((.65,-1.03,.47),(0,0,.164),56,1),
'castle-scale': ((-1.42,3.86,1.4),(.29,0,.871),55,1),
'castle-half': ((-.346,1.07,.449),(0,0,.102),62,.5),
'castle-flat': ((-.43,.91,.53),(0,0,.026),57,0),
'castle-corridor': ((-.43,1.16,.47),(.022,0,.165),42,1),
'room-wide': ((-5.42,5.68,4.52),(.36,-1.54,2.51),12.8,1),
'room-eye': ((-.84,5.84,1.62),(.35,-2.61,2.59),15,1),
'room-slide': ((-.17,3.79,3.63),(3.69,-2.39,1.30),18.6,1),
'room-exit': ((-.69,-.12,1.62),(0,6.7,2.13),25,1),
'room-half': ((-5.42,5.68,3.42),(.36,-1.54,1.78),13.5,.5),
'room-flat': ((-5.42,5.68,2.45),(.36,-1.54,1.34),13.5,0)}


def render(name,p,target,lens,air):
    global sc
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc=bpy.context.scene
    sc.render.engine='CYCLES'
    sc.cycles.samples=4 if draft else 16
    sc.cycles.use_denoising=True
    sc.cycles.max_bounces=4
    sc.render.resolution_percentage=46 if draft else 100
    sc.render.image_settings.color_mode='RGB'
    sc.world=bpy.data.worlds.new('Studio')
    sc.world.color=(.008,)*3 if name.endswith('corridor') else (.21,.245,.31)
    sc.view_settings.view_transform='AgX'
    sc.view_settings.look='AgX - Medium High Contrast'
    if name.startswith('room'): sc.view_settings.exposure=-1.24
    sc.render.use_stamp=False
    assembly(name.split('-')[0],air,name=='castle-half')
    if name.startswith('castle'): studio(name.endswith('corridor'),name.endswith('scale'))
    else:
        lighting(air)
        if name in ('room-wide','room-half','room-flat'): figure(-.46,.24)
    cam=bpy.data.cameras.new(name)
    sc.camera=obj(name,cam,p)
    aim(sc.camera,target)
    cam.lens=lens
    cam.clip_start=.015
    sc.render.resolution_x,sc.render.resolution_y=((1000,1200) if name=='castle-scale' else (1280,900))
    sc.render.filepath=str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)


if __name__=='__main__':
    for name,shot in shots.items():
        if not requested or name in requested: render(name,*shot)


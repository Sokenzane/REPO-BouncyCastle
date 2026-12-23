"""Render the baked miniature on the shared Sokenzane stage, keep the raw image and add the stamp."""
import os
import sys
from math import radians
from pathlib import Path
import bpy
import numpy as np
try:
    from PIL import Image, ImageDraw
except ImportError:
    sys.path.append(str(Path(sys.base_prefix)/'Lib/site-packages'))
    from PIL import Image, ImageDraw
from verify import load

ACCENT = (1.0, .80, .02)
STAMP = '#ffd21a'
root = Path(__file__).resolve().parents[2]
scratch = root/'_tmp'
scratch.mkdir(exist_ok=True)

# The shared script renders the mods named on its command line. Ask for none and use its stage.
sys.argv = [sys.argv[0], str(scratch), '-']
sys.dont_write_bytecode = True
sys.path.insert(0, str(root.parent/'_brand'))
import render3d as brand


def castle():
    rgb, meshes = load('castle')
    size = len(rgb)
    image = bpy.data.images.new('castle', size, size, alpha=False)
    pixels = np.ones((size, size, 4), dtype='f')
    pixels[:, :, :3] = rgb/255
    image.pixels.foreach_set(pixels.ravel())
    image.update()
    vinyl = brand.mat('vinyl', (1, 1, 1), rough=.32)
    tex = vinyl.node_tree.nodes.new('ShaderNodeTexImage')
    tex.image = image
    surface = vinyl.node_tree.nodes['Principled BSDF']
    vinyl.node_tree.links.new(tex.outputs[0], surface.inputs['Base Color'])
    surface.inputs['Coat Weight'].default_value = .2
    pivot = bpy.data.objects.new('Castle root', None)
    bpy.context.collection.objects.link(pivot)
    pivot.scale = (2.95, 2.95, 3.6)  # taller than in game, fills the frame at small sizes
    pivot.location = (.0, .06, brand.TOP)
    pivot.rotation_euler = (0, 0, radians(180+24))
    for name in ('Castle', 'Blower'):
        p, uv, t, n = meshes[name]
        me = bpy.data.meshes.new(name)
        me.from_pydata(p.tolist(), [], t.tolist())
        me.update()
        me.polygons.foreach_set('use_smooth', np.ones(len(t), dtype=bool))
        me.normals_split_custom_set_from_vertices(n.tolist())
        me.uv_layers.new().data.foreach_set('uv', uv[t].astype('f').ravel())
        me.materials.append(vinyl)
        o = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(o)
        o.parent = pivot


scene = brand.reset()
brand.stage(ACCENT)
castle()
render = scratch/'BouncyCastle-raw.png'
scene.render.filepath = str(render)
bpy.ops.render.render(write_still=True)

with Image.open(render) as source:
    raw = source.convert('RGB')
assert raw.size == (512, 512)
raw.info.clear()
out = root/'docs/icon'
out.mkdir(parents=True, exist_ok=True)
raw.save(out/'icon-512-raw.png')
render.unlink()
stamp = Image.new('RGBA', (1024, 1024))
d = ImageDraw.Draw(stamp)
for r, c in [(110, STAMP), (90, '#120f15')]:
    d.ellipse((904-r, 904-r, 904+r, 904+r), c)
d.polygon([(4*x, 4*y) for x, y in [(238,211),(220,211),(214,217),(214,223),
    (220,229),(230,229),(232,232),(230,235),(214,235),(214,241),(232,241),
    (238,235),(238,229),(232,223),(222,223),(220,220),(222,217),(238,217)]], '#f3e7cc')
icon = raw.resize((256, 256), Image.Resampling.LANCZOS)
badge = stamp.resize(icon.size, Image.Resampling.LANCZOS)
icon.paste(badge, mask=badge)
icon.save(root/'icon.png')

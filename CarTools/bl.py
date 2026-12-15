"""Blender side: mesh reduction, studio and quick review renders."""
import bpy, numpy as np, math
from mathutils import Vector

def to_mesh(name, V, F, N=None):
    m = bpy.data.meshes.new(name); m.vertices.add(len(V)); m.vertices.foreach_set('co', np.asarray(V, np.float32).ravel()); m.loops.add(3*len(F)); m.loops.foreach_set('vertex_index', np.asarray(F, np.int32).ravel())
    m.polygons.add(len(F)); m.polygons.foreach_set('loop_start', np.arange(len(F), dtype=np.int32)*3); m.update(calc_edges=True); m.polygons.foreach_set('use_smooth', np.ones(len(F), bool))
    if N is not None: m.normals_split_custom_set_from_vertices(np.asarray(N, np.float32).tolist())
    return m
def reduce(V, F, tris, seam=False):
    """Quadric edge collapse: keeps triangles where the surface curves."""
    if len(F) <= tris: return V, F
    o = bpy.data.objects.new('r', to_mesh('r', V, F)); bpy.context.collection.objects.link(o); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = tris/len(F); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); m = e.to_mesh(); m.calc_loop_triangles()
    W = np.empty(len(m.vertices)*3, np.float32); m.vertices.foreach_get('co', W); T = np.empty(len(m.loop_triangles)*3, np.int32); m.loop_triangles.foreach_get('vertices', T); W, T = W.reshape(-1, 3).astype(float), T.reshape(-1, 3)
    e.to_mesh_clear(); me = o.data; bpy.data.objects.remove(o); bpy.data.meshes.remove(me)
    if seam:
        E = np.sort(np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), 1); U, c = np.unique(E, axis=0, return_counts=True); W[np.unique(U[c == 1]), 1] = 0
    return W, T
def mat(name, col, rough=.5, metal=0, coat=0, alpha=1, emit=None, trans=0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal; b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = .03; b.inputs['Alpha'].default_value = alpha; b.inputs['Transmission Weight'].default_value = trans
    if emit: b.inputs['Emission Color'].default_value = (*emit[:3], 1); b.inputs['Emission Strength'].default_value = emit[3]
    return m
def add(name, V, F, N, m, mirror=False, loc=(0, 0, 0), rz=0):
    if mirror: V, N, F = V*[1, -1, 1], N*[1, -1, 1], F[:, ::-1]
    o = bpy.data.objects.new(name, to_mesh(name, V, F, N)); o.data.materials.append(m); o.location = loc; o.rotation_euler = (0, 0, rz); bpy.context.collection.objects.link(o); return o

def studio(res=(1280, 720), samples=48, ground=True):
    s = bpy.context.scene
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices()
    for d in p.devices: d.use = d.type == 'OPTIX'
    s.render.engine = 'CYCLES'; s.cycles.device = 'GPU'; s.cycles.samples = samples; s.cycles.use_denoising = True; s.cycles.max_bounces = 8; s.render.resolution_x, s.render.resolution_y = res; s.view_settings.view_transform = 'AgX'; s.view_settings.look = 'AgX - Medium High Contrast'
    w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.30, .32, .35, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .55
    def area(loc, size, power, target=(0, 0, .5)):
        l = bpy.data.lights.new('a', 'AREA'); l.shape = 'RECTANGLE'; l.size, l.size_y = size; l.energy = power; o = bpy.data.objects.new('a', l); o.location = loc; o.rotation_euler = (Vector(target)-Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); s.collection.objects.link(o)
    area((0, 0, 4.2), (6.5, 1.5), 420); area((0, 5, 2.2), (7, .7), 260); area((0, -5, 2.2), (7, .7), 260); area((6, 0, 2.5), (4, .8), 170); area((-6, 0, 2.5), (4, .8), 170)
    if ground: add('floor', np.array([[-30, -30, 0], [30, -30, 0], [30, 30, 0], [-30, 30, 0.]]), np.array([[0, 1, 2], [0, 2, 3]]), np.tile([0, 0, 1.], (4, 1)), mat('floor', (.16, .165, .17), .35))
VIEWS = {'front34': ((5.2, 4.1, 1.35), (0.0, 0, .52), 37), 'rear34': ((-5.4, 4.0, 1.5), (-.1, 0, .55), 37), 'side': ((-.1, 9, .75), (-.1, 0, .62), 33), 'front': ((8, 0, .8), (0, 0, .58), 18), 'rear': ((-8, 0, 1.0), (0, 0, .6), 18), 'top': ((-.1, .01, 9), (-.1, 0, 0), 35), 'chase': ((-6.5, 0, 2.4), (0, 0, 1.0), 60), 'low': ((4.2, 2.3, .35), (.6, .2, .55), 40), 'high': ((-3.6, 2.6, 2.6), (-.3, 0, .6), 42)}
VIEWS |= {'lampf': ((3.3, 1.25, .75), (1.95, .62, .58), 30), 'lampr': ((-3.7, 1.15, .95), (-2.3, .45, .68), 34), 'wheel': ((1.9, 2.6, .6), (1.35, .9, .36), 24), 'inside': ((1.5, 1.5, 1.75), (-.15, .15, .85), 32), 'nose': ((4.6, 1.0, .6), (2.0, .1, .42), 30), 'tail': ((-4.8, 1.0, .75), (-2.2, .05, .52), 34)}
def shoot(path, view):
    s = bpy.context.scene; loc, at, fov = VIEWS[view] if isinstance(view, str) else view; c = bpy.data.cameras.new('c'); c.angle = math.radians(fov); o = bpy.data.objects.new('c', c); o.location = loc; o.rotation_euler = (Vector(at)-Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); s.collection.objects.link(o); s.camera = o; s.render.filepath = path; bpy.ops.render.render(write_still=True)
def sheet(paths, out, cols=2):
    """Tile pictures into one for review."""
    I = []
    for p in paths: i = bpy.data.images.load(p); a = np.empty(len(i.pixels), np.float32); i.pixels.foreach_get(a); I.append(a.reshape(i.size[1], i.size[0], 4)); bpy.data.images.remove(i)
    h, w = I[0].shape[:2]; rows = -(-len(I)//cols); S = np.zeros((rows*h, cols*w, 4), np.float32); S[..., 3] = 1
    for k, a in enumerate(I): r, c = rows-1-k//cols, k % cols; S[r*h:r*h+h, c*w:c*w+w] = a
    i = bpy.data.images.new('s', cols*w, rows*h); i.pixels.foreach_set(S.ravel()); i.filepath_raw = out; i.file_format = 'PNG'; i.save()

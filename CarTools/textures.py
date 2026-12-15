"""Two shared textures for every car. CarPattern (512): R carbon twill, G honeycomb mesh, B fine grain, A flakes. CarTyre (1024x256): R tread height, G sidewall lettering and ribs."""
import os, numpy as np, bpy
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Cars', 'Textures'); os.makedirs(OUT, exist_ok=True); rng = np.random.default_rng(7)
def save(name, a):
    h, w = a.shape[:2]; i = bpy.data.images.new(name, w, h, alpha=True); i.colorspace_settings.name = 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'; i.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel()); i.filepath_raw = os.path.join(OUT, name+'.png'); i.file_format = 'PNG'; i.save(); print(name, a.shape, a.reshape(-1, a.shape[2]).mean(0).round(3))
n = 512; y, x = np.mgrid[0:n, 0:n]/n
c = 8; u, v = x*c, y*c; iu, iv = np.floor(u).astype(int), np.floor(v).astype(int); over = ((iu+iv) % 4) < 2                                                    # 2x2 twill: which tow is on top
fu, fv = u % 1-.5, v % 1-.5; R = np.where(over, .62+.30*np.cos(fu*np.pi)-.12*np.abs(np.sin(v*np.pi*6)), .22+.22*np.cos(fv*np.pi)-.08*np.abs(np.sin(u*np.pi*6)))
kx, ky = 6, 7; hx, hy = x*kx, y*ky; best = np.full((n, n), 9.); sec = best.copy()                                                                              # honeycomb: distance to the two nearest cell centres
for j in range(-1, ky+2):
    for i in range(-1, kx+2):
        d = np.hypot((hx-i-.5*(j % 2)), (hy-j)*.866/1.0); sec = np.where(d < best, best, np.minimum(sec, d)); best = np.minimum(best, d)
G = np.clip((sec-best-.13)/.07, 0, 1)
def tile(k): f = np.fft.fft2(rng.standard_normal((n, n))); r = np.hypot(np.fft.fftfreq(n)[:, None], np.fft.fftfreq(n)[None])*n; g = np.real(np.fft.ifft2(f*np.exp(-((r-k)/(k*.5))**2))); return (g-g.mean())/g.std()
B = np.clip(.5+.17*tile(60), 0, 1); A = np.clip(.5+.2*tile(150), 0, 1); save('CarPattern', np.stack([R, G, B, A], 2))
W, H = 1024, 256; T = np.zeros((H, W, 4)); T[..., 3] = 1; h2 = H//2; yy, xx = np.mgrid[0:h2, 0:W]; a = xx/W; t = (yy+.5)/h2                                      # lower half: tread, t across the tyre
s = np.abs(t-.5)*2; lug = ((a*24+s*1.1*np.sign(t-.5)*.6) % 1); T[:h2, :, 0] = np.where((lug < .10) & (s > .30), 0, 1)*np.where(((a*48+s*2) % 1 < .07) & (s <= .62) & (s > .04), .35, 1)
t = (yy+.5)/h2; side = .5+.10*((t > .86) & ((a*64) % 1 < .5))+.18*np.exp(-((t-.12)/.02)**2)+.12*np.exp(-((t-.80)/.012)**2)                                          # upper half: sidewall, t from rim to shoulder
def stamp(txt, size, cx, cy, sx):
    c = bpy.data.curves.new('t', 'FONT'); c.body = txt; c.size = size; c.align_x = c.align_y = 'CENTER'; c.space_character = 1.15; c.offset = size*.02; o = bpy.data.objects.new('t', c); bpy.context.collection.objects.link(o); m = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); m.calc_loop_triangles()
    P = np.array([v.co[:2] for v in m.vertices])*[sx, 1]+[cx, cy]
    for q in m.loop_triangles:
        A_, B_, C_ = P[list(q.vertices)]; lo = np.floor(np.minimum(np.minimum(A_, B_), C_)).astype(int); hi = np.ceil(np.maximum(np.maximum(A_, B_), C_)).astype(int)+1; gx, gy = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(max(lo[1], 0), min(hi[1], h2))); px, py = gx+.5, gy+.5
        e = lambda p, r: (r[0]-p[0])*(py-p[1])-(r[1]-p[1])*(px-p[0]); a1, a2, a3 = e(A_, B_), e(B_, C_), e(C_, A_); k = ((a1 >= 0) & (a2 >= 0) & (a3 >= 0)) | ((a1 <= 0) & (a2 <= 0) & (a3 <= 0)); side[gy[k], gx[k] % W] = 1
    bpy.data.objects.remove(o)
stamp('TARN GRIP', 62, 256, 62, 1.35); stamp('SPORT CONTOUR', 34, 768, 62, 1.5); T[h2:, :, 1] = side; save('CarTyre', T)

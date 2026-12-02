"""Procedural frozen ruined city -> OBJ + MTL (Y-up, meters)."""
import math, random
import numpy as np

random.seed(7)
np.random.seed(7)

# ---------------- mesh container ----------------
class Mesh:
    def __init__(self, name, mat):
        self.name, self.mat = name, mat
        self.v, self.f, self.fm = [], [], []
    def add(self, verts, faces, mat=None, fmats=None):
        base = len(self.v)
        self.v.extend([tuple(p) for p in verts])
        self.f.extend([tuple(i + base for i in face) for face in faces])
        self.fm.extend(fmats if fmats is not None else [mat or self.mat]*len(faces))
    def transform(self, M, t):
        if not hasattr(self, "local"): self.local = list(self.v)   # pre-tilt positions -> UVs follow the building
        V = np.array(self.v) @ M.T + t
        self.v = [tuple(p) for p in V]

BOX_F = [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]

def box(m, cx, cy, cz, sx, sy, sz, mat=None):
    x0,x1 = cx-sx/2, cx+sx/2; y0,y1 = cy, cy+sy; z0,z1 = cz-sz/2, cz+sz/2
    v = [(x0,y0,z0),(x1,y0,z0),(x1,y0,z1),(x0,y0,z1),
         (x0,y1,z0),(x1,y1,z0),(x1,y1,z1),(x0,y1,z1)]
    m.add(v, BOX_F, mat)

def prism(m, cx, cy, cz, r, h, n, rz=None, phase=0.0, wedge=1.0, mat=None):
    """n-gon prism (wedge<1 -> partial, broken slab)."""
    rz = rz or r
    k = max(2, int(round(n*wedge)))
    angs = [phase + 2*math.pi*wedge*i/(k if wedge<1 else n) for i in range(k if wedge<1 else n)]
    pts = [(cx+r*math.cos(a), cz+rz*math.sin(a)) for a in angs]
    if wedge < 1: pts = [(cx,cz)] + pts
    N = len(pts)
    v = [(x,cy,z) for x,z in pts] + [(x,cy+h,z) for x,z in pts]
    f = [tuple(reversed(range(N))), tuple(range(N,2*N))]
    for i in range(N):
        j=(i+1)%N
        f.append((i,j,j+N,i+N))
    m.add(v,f,mat)

def rot(ax, ay, az):
    cx,sx,cy,sy,cz,sz = math.cos(ax),math.sin(ax),math.cos(ay),math.sin(ay),math.cos(az),math.sin(az)
    Rx=np.array([[1,0,0],[0,cx,-sx],[0,sx,cx]])
    Ry=np.array([[cy,0,sy],[0,1,0],[-sy,0,cy]])
    Rz=np.array([[cz,-sz,0],[sz,cz,0],[0,0,1]])
    return Ry@Rz@Rx

# ---------------- building types ----------------
FH = 3.6  # floor height

def floor_alive(i, floors, break_at, jag):
    """Floors above break_at thin out randomly -> jagged broken top."""
    if i < break_at: return 1.0
    return max(0.0, 1.0 - (i-break_at)/max(1,jag) - random.random()*0.35)

def rect_tower(name, W, D, floors, break_frac=0.75, holes=0.06):
    m = Mesh(name, "concrete")
    break_at = int(floors*break_frac); jag = floors-break_at+1
    ncx, ncz = max(3,int(W/4)), max(3,int(D/4))
    cols = [(-W/2+0.3+k*(W-0.6)/ncx, zs*(D/2-0.3)) for k in range(ncx+1) for zs in (-1,1)]
    cols += [(xs*(W/2-0.3), -D/2+0.3+k*(D-0.6)/ncz) for k in range(1,ncz) for xs in (-1,1)]
    alive = [True]*len(cols)   # a column only continues if it existed on the floor below
    for i in range(floors):
        y = i*FH
        a = floor_alive(i, floors, break_at, jag)
        if i >= break_at:
            alive = [al and random.random() < a*0.9+0.05 for al in alive]
        frac = sum(alive)/len(alive)
        if frac < 0.08: break
        hole = random.random() < holes
        if frac > 0.85 and not hole:
            box(m, 0, y, 0, W, 0.45, D, 'concrete')
        elif frac > 0.25:  # partial broken slab, placed over the surviving columns
            xs = [cols[k][0] for k in range(len(cols)) if alive[k]]
            x0,x1 = min(xs), max(xs)
            box(m, (x0+x1)/2, y, 0, max(2,x1-x0+0.6), 0.45, D*random.uniform(0.4,1), 'concrete')
        if not hole and frac > 0.85 and random.random() > 0.08:
            box(m, 0, y+0.45, 0, W-1.6, FH-0.45, D-1.6, 'panel')
        for k,(cx,cz) in enumerate(cols):
            if alive[k]:
                box(m, cx, y+0.45, cz, 0.55, FH-0.45, 0.55, 'steel')
    return m

def round_tower(name, R, floors, sides=16, oval=1.0, break_frac=0.7):
    m = Mesh(name, "concrete")
    break_at = int(floors*break_frac); jag = floors-break_at+1
    alive = [True]*sides
    for i in range(floors):
        y = i*FH
        t = i/floors
        r = R*(1.0 + 0.12*math.sin(t*math.pi))
        a = floor_alive(i, floors, break_at, jag)
        if i >= break_at:
            alive = [al and random.random() < a*0.9+0.05 for al in alive]
        frac = sum(alive)/sides
        if frac < 0.1: break
        if frac > 0.85:
            prism(m, 0, y, 0, r, 0.45, sides, r*oval, mat='concrete')
            if random.random() > 0.1:
                prism(m, 0, y+0.45, 0, r-0.9, FH-0.45, sides, (r-0.9)*oval, mat='panel')
        else:
            # wedge slab starting at first surviving column
            first = next(k for k in range(sides) if alive[k])
            prism(m, 0, y, 0, r, 0.45, sides, r*oval, phase=2*math.pi*first/sides, wedge=max(0.3,frac), mat='concrete')
        for k in range(sides):
            if alive[k]:
                ang = 2*math.pi*k/sides
                box(m, (r-0.3)*math.cos(ang), y+0.45, (r-0.3)*oval*math.sin(ang), 0.5, FH-0.45, 0.5, 'steel')
    return m

def stepped_tower(name, W, D, floors):
    """Setback tower: stacked rect tower segments of decreasing size."""
    m = Mesh(name, "concrete")
    segs = [(1.0,0.45),(0.75,0.35),(0.5,0.2)]
    y0 = 0
    for si,(s,frac) in enumerate(segs):
        nf = max(4,int(floors*frac))
        last = si == len(segs)-1
        sub = rect_tower("tmp", W*s, D*s, nf, break_frac=0.6 if last else 1.0, holes=0.08)
        sub.transform(np.eye(3), np.array([0, y0, 0]))
        m.add(sub.v, sub.f, fmats=sub.fm)
        y0 += nf*FH
        if random.random() < 0.3 and not last: break
    return m

def ice_shard(name, L, R):
    m = Mesh(name, "ice")
    n = 6
    ring1 = [(R*math.cos(2*math.pi*i/n), L*0.15, R*math.sin(2*math.pi*i/n)*0.8) for i in range(n)]
    ring2 = [(R*0.9*math.cos(2*math.pi*i/n+0.2), L*0.7, R*0.9*math.sin(2*math.pi*i/n+0.2)*0.8) for i in range(n)]
    v = [(0,0,0)] + ring1 + ring2 + [(R*0.1,L,0)]
    f = []
    for i in range(n):
        j=(i+1)%n
        f.append((0,1+j,1+i))
        f.append((1+i,1+j,1+n+j,1+n+i))
        f.append((1+n+i,1+n+j,2*n+1))
    m.add(v,f)
    return m

def rubble(name, cx, cz, count, spread, scale):
    m = Mesh(name, "concrete")
    for _ in range(count):
        part = Mesh("r","concrete")
        s = scale*random.uniform(0.3,1.0)
        box(part, 0, -s*0.3, 0, s*random.uniform(1,3), s*random.uniform(0.3,1), s*random.uniform(1,2.5))
        part.transform(rot(random.uniform(-.6,.6),random.uniform(0,6.28),random.uniform(-.6,.6)),
                       np.array([cx+random.gauss(0,spread), random.uniform(-1,0.5), cz+random.gauss(0,spread)]))
        m.add(part.v, part.f, fmats=part.fm)
    return m

def ground(name, size, res):
    m = Mesh(name, "snow")
    v=[]; f=[]
    for i in range(res+1):
        for j in range(res+1):
            x = -size/2 + size*i/res; z = -size/2 + size*j/res
            h = 1.5*math.sin(x*0.03)*math.cos(z*0.025) + 0.8*math.sin(x*0.11+z*0.07)
            v.append((x, h-1.0, z))
    for i in range(res):
        for j in range(res):
            a=i*(res+1)+j; b=a+res+1
            f.append((a,a+1,b+1,b))
    m.add(v,f)
    return m

# ---------------- city layout ----------------
objects = []
placed = []
def free(x,z,r):
    return all((x-px)**2+(z-pz)**2 > (r+pr)**2 for px,pz,pr in placed)

idx = 0
attempts = 0
while idx < 22 and attempts < 2000:
    attempts += 1
    x, z = random.uniform(-150,150), random.uniform(-150,150)
    kind = random.choices(["rect","round","step"], [0.55,0.2,0.25])[0]
    floors = random.randint(18, 48)
    if kind == "round":
        R = random.uniform(7,12); fp = R
    else:
        W, D = random.uniform(14,26), random.uniform(14,26); fp = max(W,D)*0.7
    if not free(x,z,fp+4): continue
    placed.append((x,z,fp))
    idx += 1
    name = f"Building_{idx:02d}_{kind}"
    if kind=="rect":    b = rect_tower(name, W, D, floors, break_frac=random.uniform(0.55,0.9))
    elif kind=="round": b = round_tower(name, R, floors, oval=random.uniform(0.6,1.0))
    else:               b = stepped_tower(name, W, D, floors)

    # tilt: most lean 4-25 deg, a few strongly collapsed
    r = random.random()
    tilt = math.radians(random.uniform(55,78) if r < 0.12 else random.uniform(4,25) if r < 0.85 else random.uniform(0,3))
    sink = random.uniform(2, 12) if tilt < math.radians(40) else random.uniform(0,4)
    M = rot(tilt*random.choice([-1,1]), random.uniform(0,6.28), random.uniform(-0.15,0.15))
    b.transform(M, np.array([x, -sink, z]))
    objects.append(b)

    # snapped-off top section lying next to some towers
    if random.random() < 0.35:
        seg = rect_tower(name+"_brokenTop", random.uniform(10,18), random.uniform(10,18),
                         random.randint(6,14), break_frac=0.5)
        ang = math.radians(random.uniform(60,95))
        seg.transform(rot(ang, random.uniform(0,6.28), random.uniform(-.3,.3)),
                      np.array([x+random.uniform(-25,25), -2, z+random.uniform(-25,25)]))
        objects.append(seg)

    objects.append(rubble(name+"_rubble", x, z, random.randint(10,22), fp*0.9, 4))

# ice crystals (the big glassy shard in the middle of the reference)
for k in range(6):
    L = random.uniform(25,70) if k==0 else random.uniform(8,30)
    sh = ice_shard(f"IceCrystal_{k+1:02d}", L, L*random.uniform(0.18,0.3))
    sh.transform(rot(random.uniform(-.7,.7), random.uniform(0,6.28), random.uniform(-.7,.7)),
                 np.array([random.uniform(-90,90), -L*0.1, random.uniform(-90,90)]))
    objects.append(sh)

objects.append(ground("Ground_Snow", 400, 80))

# ---------------- write OBJ/MTL ----------------
UV_SCALE = {"concrete":4.0, "steel":2.0, "panel":4.0, "snow":8.0, "ice":6.0}   # metres per texture tile

def write(path, objs):
    vo = 1; to = 1
    tris = 0
    with open(path, "w") as fh:
        fh.write("# Frozen ruined city - procedural\n# Y-up, meters, box-projected UVs\nmtllib ruins.mtl\n")
        for o in objs:
            fh.write(f"o {o.name}\n")
            for p in o.v: fh.write(f"v {p[0]:.3f} {p[1]:.3f} {p[2]:.3f}\n")
            L = np.array(getattr(o, "local", o.v))
            # group faces by material so each object gets clean submeshes
            order = sorted(range(len(o.f)), key=lambda k: o.fm[k])
            cur = None; vts = []; flines = []
            for k in order:
                face = o.f[k]; mat = o.fm[k]
                if mat != "snow": face = face[::-1]          # outward-facing normals
                P = L[list(face)]
                n = np.cross(P[1]-P[0], P[2]-P[0]); a = np.abs(n)
                sc = UV_SCALE.get(mat, 4.0)
                if a[0] >= a[1] and a[0] >= a[2]: uv = P[:,[2,1]]*[np.sign(n[0]) or 1, 1]
                elif a[1] >= a[2]:                uv = P[:,[0,2]]
                else:                             uv = P[:,[0,1]]*[-(np.sign(n[2]) or 1), 1]
                uv = uv/sc
                if mat != cur:
                    flines.append(f"usemtl {mat}\n"); cur = mat
                idx = []
                for (u,v),vi in zip(uv, face):
                    vts.append(f"vt {u:.4f} {v:.4f}\n"); idx.append(f"{vi+vo}/{to}"); to += 1
                flines.append("f " + " ".join(idx) + "\n")
                tris += len(face)-2
            fh.writelines(vts); fh.writelines(flines)
            vo += len(o.v)
    return tris

with open("ruins.mtl","w") as fh:
    fh.write("""newmtl concrete
Kd 1 1 1
map_Kd textures/concrete_albedo.png
map_Bump textures/concrete_normal.png

newmtl steel
Kd 1 1 1
Ks 0.5 0.5 0.5
map_Kd textures/steel_albedo.png
map_Bump textures/steel_normal.png

newmtl panel
Kd 1 1 1
map_Kd textures/panel_albedo.png
map_Bump textures/panel_normal.png

newmtl snow
Kd 0.92 0.95 1.0

newmtl ice
Kd 0.55 0.78 0.92
Ks 0.9 0.95 1.0
Ns 200
d 0.6
""")

tris = write("frozen_ruins_city.obj", objects)

# individual-building library (each at origin, upright, unbroken tilt) for manual layout
lib=[]
random.seed(99)
lib.append(rect_tower("Lib_RectTower_A", 20, 16, 40, 0.7))
lib.append(rect_tower("Lib_RectTower_B", 24, 24, 28, 0.6))
lib.append(round_tower("Lib_RoundTower", 10, 36, oval=0.75))
lib.append(stepped_tower("Lib_SteppedTower", 24, 20, 45))
lib.append(rect_tower("Lib_BrokenSegment", 14, 14, 10, 0.5))
lib.append(ice_shard("Lib_IceCrystal", 40, 9))
for i,o in enumerate(lib):
    o.transform(np.eye(3), np.array([(i-2.5)*45, 0, 0]))
lt = write("ruins_parts_library.obj", lib)

print("objects", len(objects), "tris", tris, "| library tris", lt)

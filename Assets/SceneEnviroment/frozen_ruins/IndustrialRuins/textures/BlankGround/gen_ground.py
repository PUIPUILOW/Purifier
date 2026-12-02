"""Blank white ground with raised, stepped rectangular slabs (geometry) -> OBJ with UVs."""
import numpy as np, math, sys

rng = np.random.default_rng(int(sys.argv[1]) if len(sys.argv) > 1 else 3)

class Mesh:
    def __init__(s): s.v=[]; s.f=[]
    def quad(s, a,b,c,d):
        i=len(s.v); s.v += [a,b,c,d]; s.f.append((i,i+1,i+2,i+3))

def slab(m, x0, z0, x1, z1, y0, y1):
    """box without bottom; faces wound CCW seen from outside"""
    m.quad((x0,y1,z0),(x0,y1,z1),(x1,y1,z1),(x1,y1,z0))   # top
    m.quad((x0,y1,z0),(x1,y1,z0),(x1,y0,z0),(x0,y0,z0))   # -z side
    m.quad((x1,y1,z1),(x0,y1,z1),(x0,y0,z1),(x1,y0,z1))   # +z side
    m.quad((x0,y1,z1),(x0,y1,z0),(x0,y0,z0),(x0,y0,z1))   # -x side
    m.quad((x1,y1,z0),(x1,y1,z1),(x1,y0,z1),(x1,y0,z0))   # +x side

def snap(v, g=0.5): return round(v/g)*g
def jit(): return rng.uniform(-0.015, 0.015)            # avoid coplanar z-fighting

def density(x, z, size):
    """more slabs in patches and toward the edges of a central 'street' band"""
    edge = min(1.0, abs(x)/(size*0.18))**1.5
    patch = 0.5+0.5*math.sin(x*0.07+1.3)*math.cos(z*0.05+0.4)
    return 0.15 + 0.85*edge*patch

def build(size, n_clusters, base=True):
    m = Mesh()
    h = size/2
    if base:  # big flat floor split into a few quads (UV precision)
        step = size/8
        for i in range(8):
            for j in range(8):
                x0,z0 = -h+i*step, -h+j*step
                m.quad((x0,0,z0),(x0,0,z0+step),(x0+step,0,z0+step),(x0+step,0,z0))
    placed = 0
    while placed < n_clusters:
        cx, cz = rng.uniform(-h*0.95, h*0.95, 2)
        if rng.random() > density(cx, cz, size): continue
        placed += 1
        pieces = rng.integers(2, 9)
        for _ in range(pieces):
            w = snap(rng.choice([rng.uniform(0.5,2.5), rng.uniform(2,7)], p=[0.6,0.4]))
            d = snap(rng.choice([rng.uniform(0.5,2.5), rng.uniform(2,6)], p=[0.6,0.4]))
            w, d = max(w,0.5), max(d,0.5)
            if rng.random() < 0.15: w, d = (w*3, 0.5) if rng.random()<0.5 else (0.5, d*3)   # long thin strips
            x0 = snap(cx + rng.normal(0, 2.5)) + jit(); z0 = snap(cz + rng.normal(0, 2.5)) + jit()
            x1, z1 = x0+w+jit(), z0+d+jit()
            if abs(x0)>h or abs(x1)>h or abs(z0)>h or abs(z1)>h: continue
            y = 0.0
            t = rng.choice([0.06, 0.10, 0.15, 0.22, 0.35], p=[0.3,0.3,0.2,0.12,0.08]) + abs(jit())
            slab(m, x0, z0, x1, z1, y-0.02, y+t); y += t
            # stepped stacks: smaller pieces sitting on top, pushed toward one corner
            while rng.random() < 0.38 and (x1-x0) > 0.9 and (z1-z0) > 0.9:
                sx = snap(rng.uniform(0.3,0.8)*(x1-x0)); sz = snap(rng.uniform(0.3,0.8)*(z1-z0))
                sx, sz = max(sx,0.5), max(sz,0.5)
                if rng.random()<0.5: nx0 = x0+jit()+0.02
                else:                nx0 = x1-sx+jit()-0.02
                if rng.random()<0.5: nz0 = z0+jit()+0.02
                else:                nz0 = z1-sz+jit()-0.02
                x0,z0,x1,z1 = nx0, nz0, nx0+sx, nz0+sz
                t = rng.choice([0.06,0.12,0.2,0.3]) + abs(jit())
                slab(m, x0, z0, x1, z1, y-0.01, y+t); y += t
    return m

def write(m, path, mat="blank_white", uv_scale=4.0):
    V = np.array(m.v)
    with open(path,"w") as fh:
        fh.write("# blank white ground with raised slabs, Y-up metres\nmtllib blank_ground.mtl\n")
        fh.write(f"o {path.split('.')[0]}\n")
        for p in V: fh.write(f"v {p[0]:.3f} {p[1]:.3f} {p[2]:.3f}\n")
        lines=[f"usemtl {mat}\n"]; vt=[]; t=1
        for f in m.f:
            P = V[list(f)]; n = np.cross(P[1]-P[0], P[2]-P[0]); a = np.abs(n)
            if a[1] >= a[0] and a[1] >= a[2]: uv = P[:,[0,2]]
            elif a[0] >= a[2]: uv = P[:,[2,1]]
            else: uv = P[:,[0,1]]
            idx=[]
            for (u,v),vi in zip(uv/uv_scale, f):
                vt.append(f"vt {u:.4f} {v:.4f}\n"); idx.append(f"{vi+1}/{t}"); t+=1
            lines.append("f "+" ".join(idx)+"\n")
        fh.writelines(vt); fh.writelines(lines)
    return len(m.f)*2

if __name__ == "__main__":
    big = build(300, 1100)
    print("field tris", write(big, "blank_ground_field.obj"))
    tile = build(40, 24)
    print("tile tris", write(tile, "blank_ground_tile40m.obj"))
    with open("blank_ground.mtl","w") as fh:
        fh.write("newmtl blank_white\nKd 1 1 1\nmap_Kd textures/blank_albedo.png\nmap_Bump textures/blank_normal.png\n")

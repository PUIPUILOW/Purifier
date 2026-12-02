"""Textures for skybox v2:
 - planet_texture.png : pale map-pattern surface (roads, tiles, grid, rings) in light tints
 - subway_texture.png : octilinear transit-map lines + station dots (grayscale, for sky overlay)
"""
import numpy as np, math, random
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import gaussian_filter, zoom

rng = np.random.default_rng(21); random.seed(21)

def fbm2(n, scales=(4,8,16,32,64,128,256)):
    out = np.zeros((n,n))
    for i,s in enumerate(scales):
        out += zoom(rng.random((s,s)), n/s, order=3)[:n,:n] / (i+1)**0.9
    out -= out.min(); return out/out.max()

def curve(p0,p1,w,n=80):
    c1=(p0[0]+(p1[0]-p0[0])*.33+rng.normal(0,w), p0[1]+(p1[1]-p0[1])*.33+rng.normal(0,w))
    c2=(p0[0]+(p1[0]-p0[0])*.66+rng.normal(0,w), p0[1]+(p1[1]-p0[1])*.66+rng.normal(0,w))
    t=np.linspace(0,1,n)[:,None]
    P=(1-t)**3*np.array(p0)+3*(1-t)**2*t*np.array(c1)+3*(1-t)*t**2*np.array(c2)+t**3*np.array(p1)
    return [tuple(p) for p in P]

# ===================== planet =====================
S = 4096
# large-scale albedo swirls (like the marbled planet in the reference)
alb = fbm2(S)
warp = gaussian_filter(rng.random((S//8,S//8)),3); warp = zoom(warp,8,order=1)
alb = 0.6*alb + 0.4*np.roll(alb, int(S*0.05), axis=0)*warp/warp.max()

# road network (lines darker than surface)
roads = Image.new("L",(S,S),0); d = ImageDraw.Draw(roads)
for _ in range(9000):
    x,y = rng.uniform(0,S,2); L = rng.uniform(25,120); a = rng.uniform(0,6.28); pts=[(x,y)]
    for _ in range(rng.integers(3,9)):
        a += rng.normal(0,0.6); x += L/4*math.cos(a); y += L/4*math.sin(a); pts.append((x,y))
    d.line(pts, fill=int(rng.uniform(80,160)), width=2)
for _ in range(50):
    d.line(curve(tuple(rng.uniform(0,S,2)),tuple(rng.uniform(0,S,2)),400), fill=180, width=4)
for p0,p1 in [((S*.55,-50),(S*.35,S+50)),((S*.75,-50),(S*.85,S+50)),((-50,S*.62),(S+50,S*.48)),((S*.1,S*.2),(S*.6,S*.9))]:
    d.line(curve(p0,p1,300,160), fill=220, width=16)
riv = curve((-50,S*.58),(S+50,S*.66),500,300)
riv = [(x,y+140*math.sin(i*.05)+40*math.sin(i*.17)) for i,(x,y) in enumerate(riv)]
d.line(riv, fill=255, width=26)
roads = np.array(roads.filter(ImageFilter.GaussianBlur(1.2))).astype(float)/255

# satellite-like tiles: patches of fine urban speckle in grid cells near centre
N=8; cs=S//N
tiles = np.zeros((S,S)); tint_idx = np.zeros((S,S),int)
for i in range(N):
    for j in range(N):
        dist = math.hypot(i-N/2+.5, j-N/2+.5)
        if rng.random() < 0.9*math.exp(-dist**2/8):
            sp = gaussian_filter(rng.random((cs,cs)), rng.uniform(0.8,2.0))
            sp = (sp-sp.min())/np.ptp(sp)
            blk = Image.fromarray((sp*255).astype(np.uint8)); bd = ImageDraw.Draw(blk)
            st = rng.integers(14,30)
            for k in range(0,cs,st): bd.line([(k,0),(k+rng.uniform(-60,60),cs)],fill=230,width=2); bd.line([(0,k),(cs,k+rng.uniform(-60,60))],fill=230,width=2)
            for _ in range(cs*cs//(st*st)*2):
                x,y=rng.integers(0,cs,2); w,h=rng.integers(3,st//2+3,2); bd.rectangle([x,y,x+w,y+h],fill=int(rng.choice([235,30])))
            t = np.array(blk).astype(float)/255
            if rng.random()<0.3: t = 1-t
            tiles[i*cs:(i+1)*cs, j*cs:(j+1)*cs] = t
            tint_idx[i*cs:(i+1)*cs, j*cs:(j+1)*cs] = rng.integers(1,4)

grid = Image.new("L",(S,S),0); g = ImageDraw.Draw(grid)
for k in range(N+1):
    g.line([(k*cs,0),(k*cs,S)],fill=255,width=5); g.line([(0,k*cs),(S,k*cs)],fill=255,width=5)
def dotted(cx,cy,r,step):
    for a in np.arange(0,2*math.pi,step):
        x,y=cx+r*math.cos(a),cy+r*math.sin(a); g.ellipse([x-4,y-4,x+4,y+4],fill=255)
dotted(S*.47,S*.52,S*.30,.008); dotted(S*.70,S*.70,S*.26,.009); dotted(S*.47,S*.52,S*.12,.02)
cx,cy=S*.47,S*.52; g.line([(cx-50,cy),(cx+50,cy)],fill=255,width=8); g.line([(cx,cy-50),(cx,cy+50)],fill=255,width=8)
grid = np.array(grid.filter(ImageFilter.GaussianBlur(1.0))).astype(float)/255

# compose colour: pale base, tinted tiles, blue-grey roads, white grid
base = np.array([0.86,0.90,0.95])
tints = [np.array([0.86,0.90,0.95]), np.array([0.82,0.90,0.92]), np.array([0.92,0.84,0.88]), np.array([0.80,0.85,0.93])]
col = base[None,None,:]*(0.82+0.18*alb[...,None])
tile_mask = gaussian_filter((tint_idx>0).astype(float),25)[...,None]*0.8
tint_col = np.stack([tints[k] for k in range(4)])[np.maximum(tint_idx,0)]
tint_col = np.stack([gaussian_filter(tint_col[...,c],25) for c in range(3)],-1)
col = col*(1-tile_mask) + tile_mask*(tint_col*(0.70+0.30*gaussian_filter(tiles,0.8)[...,None]))
col = col*(1-0.55*roads[...,None]) + np.array([0.32,0.42,0.58])*0.55*roads[...,None]
# accent: a few roads/river carry a faint rose tint, echoing the reference planet
col = col + (roads[...,None]>0.9)*np.array([0.10,-0.04,-0.02])
col = col*(1-0.7*grid[...,None]) + 0.7*grid[...,None]*np.array([0.97,0.99,1.0])
Image.fromarray((np.clip(col,0,1)*255).astype(np.uint8)).save("planet_texture.png")

# ===================== subway lines =====================
T = 4096
sub = Image.new("L",(T,T),0); sd = ImageDraw.Draw(sub)
stations = []
dirs8 = [(math.cos(k*math.pi/4), math.sin(k*math.pi/4)) for k in range(8)]
hub = np.array([T*0.5, T*0.5])
for line in range(16):
    # each line passes near the hub, like a transit map
    k = rng.integers(0,8); p = hub + rng.normal(0,T*0.06,2)
    pts_fwd=[tuple(p)]; pts_bwd=[tuple(p)]
    for pts,sign in ((pts_fwd,1),(pts_bwd,-1)):
        kk = k; q = p.copy()
        for seg in range(rng.integers(3,7)):
            L = rng.uniform(T*0.05, T*0.16)
            dx,dy = dirs8[kk%8]; q = q + sign*np.array([dx,dy])*L
            pts.append(tuple(q))
            if rng.random()<0.6: kk += rng.choice([-1,1])
    pts = pts_bwd[::-1] + pts_fwd[1:]
    # rounded corners: densify + slight smoothing
    P = np.array(pts); dense=[]
    for a,b in zip(P[:-1],P[1:]):
        for t in np.linspace(0,1,40,endpoint=False): dense.append(a+(b-a)*t)
    dense.append(P[-1]); dense=np.array(dense)
    from scipy.ndimage import uniform_filter1d
    dense = uniform_filter1d(dense, 25, axis=0, mode="nearest")
    sd.line([tuple(x) for x in dense], fill=200, width=4, joint="curve")
    # stations along line
    L = len(dense)
    for idx in sorted(rng.choice(L, rng.integers(5,12), replace=False)): stations.append(dense[idx])
    stations += [dense[0], dense[-1]]
# a couple of hollow terminal rings
for _ in range(4):
    x,y = stations[rng.integers(len(stations))]; sd.ellipse([x-26,y-26,x+26,y+26], outline=200, width=4)
glow = Image.new("L",(T,T),0); gd = ImageDraw.Draw(glow)
for x,y in stations:
    r = rng.uniform(7,13); sd.ellipse([x-r,y-r,x+r,y+r], fill=255); gd.ellipse([x-r*2.5,y-r*2.5,x+r*2.5,y+r*2.5], fill=255)
glow = glow.filter(ImageFilter.GaussianBlur(18))
lines_blur = sub.filter(ImageFilter.GaussianBlur(10))
a = np.array(sub).astype(float)/255*0.9 + np.array(glow).astype(float)/255*0.7 + np.array(lines_blur).astype(float)/255*0.5
Image.fromarray((np.clip(a,0,1)*255).astype(np.uint8)).save("subway_texture.png")
print("done")

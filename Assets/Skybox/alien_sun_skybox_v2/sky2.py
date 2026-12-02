"""Skybox v2: deep blue sky, giant pale 'alienated sun' half-hidden behind the atmosphere,
faint transit-map line pattern etched in the sky, streaky cirrus + horizon cloud bank."""
import numpy as np, math, sys
from PIL import Image

def load(p, mode):
    return np.array(Image.open(p).convert(mode)).astype(np.float32)/255
PT = load("planet_texture.png","RGB"); PS = PT.shape[0]
ST = load("subway_texture.png","L");   SS = ST.shape[0]

def norm(v): v=np.asarray(v,float); return v/np.linalg.norm(v)
def frame(c):
    e1 = norm(np.cross([0,1,0], c)); e2 = np.cross(c, e1); return e1, e2
def dirvec(el, az):
    el,az = math.radians(el), math.radians(az)
    return np.array([math.cos(el)*math.sin(az), math.sin(el), math.cos(el)*math.cos(az)])

# ---- celestial bodies: (centre dir, angular radius, opacity, texture rotation) ----
BIG   = dict(c=dirvec(19, 0),   r=math.radians(30), op=0.80, rot=0.35)
SMALL = dict(c=dirvec(36, -55), r=math.radians(3.2), op=0.55, rot=1.9)
LIGHT = norm([-0.6, 0.55, -0.3])   # light hitting the bodies (upper left, slightly from behind)

# ---- noise ----
rng = np.random.default_rng(5)
PERM = np.concatenate([rng.permutation(256)]*2); VALS = rng.random(256).astype(np.float32)
def vnoise(p):
    pi = np.floor(p).astype(np.int64); f = (p-pi).astype(np.float32); w = f*f*(3-2*f)
    x,y,z = pi[:,0]&255, pi[:,1]&255, pi[:,2]&255
    h = lambda a,b,c: VALS[PERM[PERM[PERM[x+a]+y+b]+z+c]&255]
    l = lambda a,b,t: a+(b-a)*t
    return l(l(l(h(0,0,0),h(1,0,0),w[:,0]),l(h(0,1,0),h(1,1,0),w[:,0]),w[:,1]),
             l(l(h(0,0,1),h(1,0,1),w[:,0]),l(h(0,1,1),h(1,1,1),w[:,0]),w[:,1]),w[:,2])
def fbm(p, o=6, lac=2.03):
    s=np.zeros(len(p),np.float32); a=.5; f=1.
    for i in range(o): s+=a*vnoise(p*f+i*17.3); f*=lac; a*=.5
    return s/(1-.5**o)
def sm(e0,e1,x): t=np.clip((x-e0)/(e1-e0),0,1); return t*t*(3-2*t)
def bilinear(T, x, y):
    n = T.shape[0]; x=np.clip(x,0,n-1.001); y=np.clip(y,0,n-1.001)
    x0,y0=x.astype(int),y.astype(int); fx,fy=(x-x0),(y-y0)
    if T.ndim==3: fx,fy=fx[:,None],fy[:,None]
    return T[y0,x0]*(1-fx)*(1-fy)+T[y0,x0+1]*fx*(1-fy)+T[y0+1,x0]*(1-fx)*fy+T[y0+1,x0+1]*fx*fy

ZEN = np.array([0.07,0.22,0.52]); MID = np.array([0.20,0.45,0.78]); HOR = np.array([0.66,0.80,0.92])

def body(d, col, B, haze_el):
    """Composite a sphere textured with the map pattern, washed out by atmosphere."""
    c = B["c"]; e1,e2 = frame(c)
    cosA = d@c; ang = np.arccos(np.clip(cosA,-1,1))
    near = ang < B["r"]*1.6
    if not near.any(): return col
    dn = d[near]; x = (dn@e1)/(dn@c)/math.tan(B["r"]); y = (dn@e2)/(dn@c)/math.tan(B["r"])
    rho2 = x*x+y*y; inside = rho2 < 1
    cn = col[near].copy()
    # outer atmospheric glow of the body
    rr = np.sqrt(rho2)
    halo = np.exp(-np.maximum(rr-1,0)/0.06)*0.30*sm(0.02, haze_el, dn[:,1])
    cn = cn + (np.array([0.85,0.92,1.0])-cn)*halo[:,None]*B["op"]
    if inside.any():
        xi,yi = x[inside], y[inside]; z = np.sqrt(1-xi*xi-yi*yi)
        # rotate sphere so texture isn't axis aligned, then lon/lat -> texture (curves near limb)
        cr,sr = math.cos(B["rot"]), math.sin(B["rot"])
        xr,yr = xi*cr-yi*sr, xi*sr+yi*cr
        lon = np.arctan2(xr, z); lat = np.arcsin(np.clip(yr,-1,1))
        u = lon/(math.pi/2)*0.88; v = lat/(math.pi/2)*0.88
        tex = bilinear(PT, (u*0.5+0.5)*(PS-1), (0.5-v*0.5)*(PS-1))
        n = np.stack([xi,yi,z],1)
        L = np.array([LIGHT@e1, LIGHT@e2, LIGHT@c])
        lam = np.clip(n@L,0,1)
        m = tex.mean(1,keepdims=True)
        tex = np.clip(m.mean() + (tex-m.mean())*1.5, 0, 1)          # more pattern contrast
        shade = 0.80+0.30*lam
        surf = 0.34 + 0.76*tex*shade[:,None]
        limb = (1-z)**4
        eli = dn[inside][:,1]
        ci = cn[inside]
        # atmospheric perspective: surface takes on the sky colour in front of it
        surf = surf*0.78 + ci*0.22
        surf = surf + (np.array([0.92,0.96,1.0])-surf)*limb[:,None]*0.45
        fade = sm(0.0, haze_el, eli)**1.3
        alpha = B["op"]*fade*sm(1.0,0.985,np.sqrt(xi*xi+yi*yi))
        mixc = ci*(1-alpha[:,None]) + surf*alpha[:,None]
        cn[inside] = mixc
    col[near] = cn
    return col

def sky(d):
    d = d/np.linalg.norm(d,axis=1,keepdims=True)
    el = d[:,1]; t = np.clip(el,0,1)[:,None]
    col = np.where(t<0.22, HOR+(MID-HOR)*sm(0,0.22,t), MID+(ZEN-MID)*sm(0.22,1.0,t))
    col = np.where((el<0)[:,None], HOR*0.95+np.array([0.03,0.03,0.04]), col)

    # 1) transit-map pattern etched faintly into the sky (dome projection -> perspective toward horizon)
    k = 0.28; up = np.maximum(el,0)+k
    su = d[:,0]/up; sv = d[:,2]/up
    span = 2.2
    pat = bilinear(ST, (su/span*0.5+0.5)*(SS-1), (sv/span*0.5+0.5)*(SS-1))
    pat *= sm(0.03,0.30,el)
    col = col + np.array([0.80,0.92,1.0])*pat[:,None]*0.11

    # 2) the alienated sun(s), behind clouds
    col = body(d, col, SMALL, 0.25)
    col = body(d, col, BIG, 0.40)

    # 3) streaky cirrus arcs sweeping across the sky (like the reference's ring-streaks)
    R = np.array([[0.94,0.0,0.34],[0.10,0.95,-0.28],[-0.32,0.30,0.90]])
    q = d@R.T
    lon = np.arctan2(q[:,0],q[:,2]); lat = np.arcsin(np.clip(q[:,1],-1,1))
    p = np.stack([np.cos(lon)*1.2, np.sin(lon)*1.2, lat*26],1).astype(np.float32)
    streak = fbm(p,5)
    streak = sm(0.55,0.82,streak)*sm(0.10,0.45,el)*0.45
    col = col + (np.array([0.92,0.96,1.0])-col)*streak[:,None]

    # 4) puffy cloud bank low on the horizon (in front of the planet)
    cp = (d*np.array([6.0,14.0,6.0])).astype(np.float32)
    c = fbm(cp,7)
    band = sm(-0.02,0.03,el)*(1-sm(0.12,0.30,el))
    cloud = sm(0.46,0.60,c + (0.10-el)*1.6)*band
    det = fbm((d*np.array([20.0,40.0,20.0])+5).astype(np.float32),4)
    lit = 0.80+0.25*det+0.12*sm(0.0,0.15,el)          # lumpy, brighter tops / bluish bottoms
    ccol = np.array([0.90,0.94,1.0])*lit[:,None] + np.array([-0.06,-0.03,0.0])*(1-sm(0.0,0.08,el))[:,None]
    col = col*(1-cloud[:,None]) + np.clip(ccol,0,1)*cloud[:,None]

    # 5) mid-sky wisps
    w = fbm((d*np.array([2.0,6.0,2.0])+3.1).astype(np.float32),6)
    wisp = sm(0.58,0.80,w)*sm(0.08,0.3,el)*(1-sm(0.6,0.9,el))*0.5
    col = col + (np.array([0.95,0.97,1.0])-col)*wisp[:,None]

    # horizon haze
    haze = np.exp(-np.abs(el)/0.05)*0.35
    col = col + (HOR-col)*haze[:,None]
    return np.clip(col,0,1)

def equirect(W, path):
    H=W//2; out=np.zeros((H,W,3),np.uint8); us=(np.arange(W)+.5)/W
    for y0 in range(0,H,48):
        vs=(np.arange(y0,min(H,y0+48))+.5)/H; U,V=np.meshgrid(us,vs)
        lon=(U-.5)*2*np.pi; lat=np.pi/2-V*np.pi
        d=np.stack([np.cos(lat)*np.sin(lon),np.sin(lat),np.cos(lat)*np.cos(lon)],-1).reshape(-1,3)
        out[y0:y0+len(vs)]=(sky(d)*255+.5).reshape(len(vs),W,3).astype(np.uint8)
    Image.fromarray(out).save(path)

def perspective(W,H,fov,look,path):
    look=norm(look); r=norm(np.cross(look,[0,1,0])); up=np.cross(r,look)
    tx=math.tan(math.radians(fov/2)); xs=np.linspace(-1,1,W)*tx; ys=np.linspace(1,-1,H)*tx*H/W
    X,Y=np.meshgrid(xs,ys); d=(look+X[...,None]*r+Y[...,None]*up).reshape(-1,3)
    Image.fromarray((sky(d)*255+.5).reshape(H,W,3).astype(np.uint8)).save(path)

if __name__=="__main__":
    if sys.argv[1]=="preview":
        perspective(1600,1000,80,dirvec(18,-8),"v2_preview_view.png")
        perspective(1600,1000,80,dirvec(30,150),"v2_preview_back.png")
    else:
        W=int(sys.argv[2]); equirect(W, f"skybox_v2_equirect_{W//1024}k.png")

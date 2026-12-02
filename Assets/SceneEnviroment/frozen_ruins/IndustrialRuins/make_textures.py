"""Tileable industrial PBR textures for URP Lit:
   <name>_albedo.png (sRGB) | <name>_normal.png (OpenGL / Unity) | <name>_metallic.png (R=metallic, A=smoothness)
   + fx_lightshaft.png / fx_mist.png for fake god rays & fog cards."""
import numpy as np, math, os
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter

N = 1024
rng = np.random.default_rng(42)
os.makedirs("textures", exist_ok=True)

def wnoise(sig, aniso=(1,1)):
    """periodic (wrap) noise in [0,1]"""
    g = gaussian_filter(rng.random((N,N)), (sig*aniso[0], sig*aniso[1]), mode="wrap")
    g -= g.min(); return g/g.max()
def fbm(sigs=(64,32,16,8,4,2), aniso=(1,1)):
    o = sum(wnoise(s,aniso)/(i+1) for i,s in enumerate(sigs)); o -= o.min(); return o/o.max()
def sm(e0,e1,x): t=np.clip((x-e0)/(e1-e0),0,1); return t*t*(3-2*t)
def wrapdraw(fn):
    """draw on a 3x3 canvas then take the centre -> seamless shapes across edges"""
    big = Image.new("L",(N*3,N*3),0); d = ImageDraw.Draw(big)
    for ox in (0,N,2*N):
        for oy in (0,N,2*N): fn(d, ox, oy)
    a = np.array(big)[N:2*N, N:2*N].astype(float)/255
    return a
def normal_from_height(h, strength):
    dx = (np.roll(h,-1,1)-np.roll(h,1,1))*0.5*strength
    dy = (np.roll(h,-1,0)-np.roll(h,1,0))*0.5*strength
    n = np.stack([-dx, dy, np.ones_like(h)], -1)          # OpenGL convention (Unity): green = up
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return ((n*0.5+0.5)*255).astype(np.uint8)
def save(name, albedo, height, metal, smooth, strength):
    Image.fromarray((np.clip(albedo,0,1)*255).astype(np.uint8)).save(f"textures/{name}_albedo.png")
    Image.fromarray(normal_from_height(height, strength)).save(f"textures/{name}_normal.png")
    ms = np.zeros((N,N,4),np.uint8)
    ms[...,0] = (np.clip(metal,0,1)*255).astype(np.uint8); ms[...,3] = (np.clip(smooth,0,1)*255).astype(np.uint8)
    Image.fromarray(ms, "RGBA").save(f"textures/{name}_metallic.png")
    return albedo, height

# ================= 1. board-formed concrete (4m tile) =================
def concrete():
    base = 0.50 + 0.12*fbm() + 0.06*fbm((3,2,1))
    # formwork: 2x4 panels per tile, seams + tie holes
    def seams(d,ox,oy):
        for k in range(0,N+1,N//2): d.line([(ox+k,oy),(ox+k,oy+N)],fill=255,width=4)
        for k in range(0,N+1,N//4): d.line([(ox,oy+k),(ox+N,oy+k)],fill=255,width=3)
    seam = wrapdraw(seams)
    def ties(d,ox,oy):
        for i in range(4):
            for j in range(4):
                x = ox + N/8 + i*N/4; y = oy + N/8 + j*N/4
                d.ellipse([x-9,y-9,x+9,y+9], fill=255)
    tie = gaussian_filter(wrapdraw(ties),1.5,mode="wrap")
    # board grain inside each panel (horizontal planks)
    grain = gaussian_filter(rng.random((N,N)),(0.6,25),mode="wrap"); grain=(grain-grain.mean())/grain.std()
    # cracks
    def cracks(d,ox,oy):
        r = np.random.default_rng(7)
        for _ in range(9):
            x,y = r.uniform(0,N,2); a = r.uniform(0,6.28); pts=[(ox+x,oy+y)]
            for _ in range(r.integers(10,30)):
                a += r.normal(0,0.5); x += 12*math.cos(a); y += 12*math.sin(a); pts.append((ox+x,oy+y))
            d.line(pts, fill=255, width=2)
    crack = gaussian_filter(wrapdraw(cracks),1.0,mode="wrap")
    # water stains streaking down (vertical anisotropy), concentrated under seams
    streak = fbm((6,3,2),aniso=(14,1))
    stain = sm(0.45,0.85,streak)*0.8 + sm(0.55,0.9,fbm())*0.4
    moss = sm(0.70,0.9,fbm((24,12,6)))  # dark grime patches
    alb = base[...,None]*np.array([1.0,0.99,0.96])
    alb = alb*(1-0.30*stain[...,None]) - 0.10*moss[...,None]*np.array([1,0.9,0.8])
    alb = alb*(1-0.45*seam[...,None])*(1-0.6*tie[...,None])*(1-0.3*crack[...,None])
    alb = alb + 0.015*grain[...,None]
    h = 0.4*fbm((4,2,1)) - 1.2*seam - 1.5*tie - 0.8*crack + 0.08*grain
    smooth = 0.18 + 0.12*stain - 0.08*moss
    return save("concrete", alb, h, np.zeros((N,N)), smooth, 6.0)

# ================= 2. rusty painted structural steel (2m tile) =================
def steel():
    paint = np.array([0.20,0.23,0.24])*(0.85+0.3*fbm())[...,None]
    rust_n = fbm((48,24,12,6,3))
    drip = fbm((5,3,2),aniso=(18,1))
    rust = sm(0.55,0.70, rust_n*0.75 + drip*0.4)
    rust_deep = sm(0.70,0.85, rust_n*0.75 + drip*0.4)
    rust_col = np.array([0.42,0.20,0.08])*(0.7+0.6*fbm((3,2,1)))[...,None]
    rust_dark = np.array([0.18,0.09,0.05])
    # plate seams + rivet rows every 1/2 tile (1 m)
    def plates(d,ox,oy):
        for k in range(0,N+1,N//2): d.line([(ox,oy+k),(ox+N,oy+k)],fill=255,width=4)
    seam = wrapdraw(plates)
    def rivets(d,ox,oy):
        for k in range(0,N,N//2):
            for x in range(0,N,N//10):
                for yy in (k+22, k-22):
                    d.ellipse([ox+x+N//20-8,oy+yy-8,ox+x+N//20+8,oy+yy+8],fill=255)
    riv = gaussian_filter(wrapdraw(rivets),2.5,mode="wrap")
    # scratches -> bare metal
    def scr(d,ox,oy):
        r = np.random.default_rng(3)
        for _ in range(160):
            x,y = r.uniform(0,N,2); a=r.normal(0.1,0.4); L=r.uniform(15,90)
            d.line([(ox+x,oy+y),(ox+x+L*math.cos(a),oy+y+L*math.sin(a))],fill=255,width=1)
    scratch = wrapdraw(scr)*(1-rust)
    alb = paint*(1-rust[...,None]) + rust_col*rust[...,None]
    alb = alb*(1-rust_deep[...,None]) + rust_dark*rust_deep[...,None]
    alb = alb*(1-scratch[...,None]) + np.array([0.55,0.55,0.56])*scratch[...,None]
    alb = alb*(1-0.5*seam[...,None]) + 0.08*riv[...,None]
    h = 0.6*rust*fbm((2,1)) - 0.3*rust + 1.6*riv - 1.0*seam - 0.2*scratch
    metal = 0.15*(1-rust) + 0.85*scratch
    smooth = 0.42*(1-rust) + 0.08*rust + 0.2*scratch
    return save("steel", alb, h, metal, smooth, 5.0)

# ================= 3. corrugated metal cladding (4m tile) =================
def panel():
    x = np.arange(N)/N
    corr = np.sin(x*2*math.pi*16)[None,:].repeat(N,0)          # 16 ridges per 4 m = 25 cm pitch
    cols = [np.array(c) for c in ([0.52,0.58,0.62],[0.60,0.62,0.60],[0.45,0.50,0.55],[0.66,0.66,0.62])]
    panel_col = np.zeros((N,N,3))
    pw, ph = N//4, N//2                                       # 1 m x 2 m sheets
    for i in range(4):
        for j in range(2):
            c = cols[rng.integers(len(cols))]*(0.9+0.2*rng.random())
            panel_col[j*ph:(j+1)*ph, i*pw:(i+1)*pw] = c
    def joins(d,ox,oy):
        for k in range(0,N+1,ph): d.line([(ox,oy+k),(ox+N,oy+k)],fill=255,width=6)
    join = wrapdraw(joins)
    shadow = np.roll(gaussian_filter(join,4,mode="wrap"),8,0)        # overlap shadow under each sheet
    def screws(d,ox,oy):
        for k in range(0,N,ph):
            for xx in range(0,N,N//16):
                for yy in (k+14, k+ph//2):
                    d.ellipse([ox+xx+N//32-5,oy+yy-5,ox+xx+N//32+5,oy+yy+5],fill=255)
    scw = gaussian_filter(wrapdraw(screws),1.2,mode="wrap")
    grime = sm(0.4,0.9,fbm((5,3,2),aniso=(16,1)))                    # vertical rain streaks
    rust = sm(0.62,0.78, fbm((40,20,10,5,2))*0.7 + gaussian_filter(join,10,mode="wrap")*0.8 + fbm((4,2),aniso=(10,1))*0.3)
    dent = gaussian_filter(rng.random((N,N)),30,mode="wrap"); dent=(dent-dent.mean())/dent.std()
    shade = 0.82+0.18*corr                                            # faint ridge shading baked in
    alb = panel_col*shade[...,None]
    alb = alb*(1-0.35*grime[...,None])
    alb = alb*(1-rust[...,None]) + np.array([0.40,0.20,0.09])*(0.7+0.5*fbm((3,2,1)))[...,None]*rust[...,None]
    alb = alb*(1-0.5*shadow[...,None])*(1-0.3*join[...,None]) + 0.05*scw[...,None]
    h = 1.0*corr + 0.6*dent + 0.8*scw - 1.5*shadow + 0.3*rust*fbm((2,1))
    metal = 0.25*(1-rust)
    smooth = 0.40*(1-rust)*(1-0.4*grime) + 0.08*rust
    return save("panel", alb, h, metal, smooth, 3.0)

# ================= FX textures =================
def fx():
    W,H = 512,1024
    x = np.linspace(-1,1,W)
    streaks = gaussian_filter(rng.random(W),3,mode="wrap"); streaks=(streaks-streaks.min())/np.ptp(streaks)
    streaks = 0.35+0.65*streaks**2
    across = np.exp(-(x/0.55)**2)*streaks
    y = np.linspace(0,1,H)
    along = sm(0.0,0.25,y)*(1-sm(0.6,1.0,y))**1.5
    a = across[None,:]*along[:,None]
    a = gaussian_filter(a,(2,1))
    img = np.zeros((H,W,4),np.uint8); img[...,:3]=255; img[...,3]=(np.clip(a,0,1)*255).astype(np.uint8)
    Image.fromarray(img,"RGBA").save("textures/fx_lightshaft.png")

    M = 1024
    g = sum(gaussian_filter(rng.random((M,M)),s,mode="wrap")/(i+1) for i,s in enumerate((96,48,24,12)))
    g=(g-g.min())/np.ptp(g)
    yy,xx = np.mgrid[-1:1:M*1j,-1:1:M*1j]
    edge = (1-sm(0.55,1.0,np.abs(xx)))*(1-sm(0.35,1.0,np.abs(yy)))
    a = sm(0.35,0.8,g)*edge
    img = np.zeros((M,M,4),np.uint8); img[...,:3]=255; img[...,3]=(a*255).astype(np.uint8)
    Image.fromarray(img,"RGBA").save("textures/fx_mist.png")

if __name__ == "__main__":
    res = {"concrete":concrete(), "steel":steel(), "panel":panel()}
    fx()
    # lit preview swatches (each tiled 2x2 to show seamlessness)
    L = np.array([-0.5,0.6,0.62]); L/=np.linalg.norm(L)
    tiles=[]
    for k in ("concrete","steel","panel"):
        a = np.array(Image.open(f"textures/{k}_albedo.png")).astype(float)/255
        n = np.array(Image.open(f"textures/{k}_normal.png")).astype(float)/255*2-1
        lit = a*(0.35+0.85*np.clip(n@L,0,1))[...,None]
        t = np.tile(lit,(2,2,1)); tiles.append(np.array(Image.fromarray((np.clip(t,0,1)*255).astype(np.uint8)).resize((700,700))))
    Image.fromarray(np.concatenate(tiles,1)).save("preview_materials.png")
    print("ok")

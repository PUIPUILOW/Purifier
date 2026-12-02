"""'Blank' white material: near-uniform matte off-white with very faint plaster grain and seams (tileable, 4 m)."""
import numpy as np, os
from PIL import Image
from scipy.ndimage import gaussian_filter

N = 1024; rng = np.random.default_rng(9)
os.makedirs("textures", exist_ok=True)
def wn(s):
    g = gaussian_filter(rng.random((N,N)), s, mode="wrap"); g-=g.min(); return g/g.max()
def fbm(sigs): o=sum(wn(s)/(i+1) for i,s in enumerate(sigs)); o-=o.min(); return o/o.max()

mottle = fbm((80,40,20))                     # huge soft variation
grain  = fbm((2,1)) ; pores = (rng.random((N,N)) > 0.9985).astype(float)
pores = gaussian_filter(pores, 0.8, mode="wrap"); pores /= pores.max()
seam = np.zeros((N,N))
for k in (0, N//2): seam[k:k+2,:] = 1; seam[:,k:k+2] = 1           # faint 2 m slab joints
seam = gaussian_filter(seam, 0.7, mode="wrap")

base = 0.86 + 0.035*(mottle-0.5) + 0.012*(grain-0.5)
alb = base[...,None]*np.array([1.0, 1.0, 1.01]) - 0.05*seam[...,None] - 0.08*pores[...,None]
Image.fromarray((np.clip(alb,0,1)*255).astype(np.uint8)).save("textures/blank_albedo.png")

h = 0.25*grain + 0.6*(mottle-0.5)*0.2 - 1.2*seam - 1.5*pores
dx = (np.roll(h,-1,1)-np.roll(h,1,1))*0.5*2.5; dy = (np.roll(h,-1,0)-np.roll(h,1,0))*0.5*2.5
n = np.stack([-dx, dy, np.ones_like(h)],-1); n/=np.linalg.norm(n,axis=-1,keepdims=True)
Image.fromarray(((n*0.5+0.5)*255).astype(np.uint8)).save("textures/blank_normal.png")

ms = np.zeros((N,N,4),np.uint8); ms[...,3] = (np.clip(0.10+0.04*(mottle-0.5),0,1)*255).astype(np.uint8)
Image.fromarray(ms,"RGBA").save("textures/blank_metallic.png")
print("ok")

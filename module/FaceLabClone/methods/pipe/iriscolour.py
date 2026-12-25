"""eye step of the game from the photos: only irises that are large enough and darker than the white of the eye count (a side look or a reflection is not an iris), larger ones count more"""
import numpy as np,tones
def choose(ph):
    M=[]
    for p in ph:
        r=tones.measure(p)
        if not r or r['iris'] is None or r['iris'].mean()>.55: continue
        px=max(np.linalg.norm(p['L'][33]-p['L'][133]),np.linalg.norm(p['L'][263]-p['L'][362]))/p['scale']; M.append((r['iris'],min(px,60.)**2))
    if not M: return 50,'brown (not seen clearly)'
    c=np.exp(np.average([np.log(np.clip(i,1e-3,1)) for i,_ in M],axis=0,weights=[w for _,w in M])); br,gr,l=c[2]/c[0],c[1]/c[0],c.mean()
    if br>.93 and (gr>.95 or l>.3): return 2,'blue'
    if br<.7 and gr>.7 and l>.18: return 40,'hazel green'
    return 50,'brown'

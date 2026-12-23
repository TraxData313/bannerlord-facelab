from embed import *
z=np.load(ICT); V=z['V'].astype(float); F=z['F']; s=.01; c=np.array([0,.10,1.66])-np.array([0,V[:9409,1].max()*s-.05,0])
# rough placement: eye line of ICT to the Bannerlord eye line
e=V[21451:24591].mean(0); P=(V-e)*s+[0,.115,1.683]; sk=F[(F<11248).all(1)]; ey=F[((F>=21451)&(F<24591)).all(1)]
parts=[(P[:11248],sk,np.array([.8,.65,.57])),(P[21451:24591],ey-21451,np.array([.95,.95,.95]))]
t,B,sp=embed(parts,0); np.savez(PREP+'/emb_ict.npz',tri=t,bary=B,spread=sp,F=sk,P=P); print('ict placed',(sp<1).sum(),np.median(sp[sp<1])*1000)
from PIL import Image; im=[]
for y in(0,35):
    a=render_grey(parts,mkcam(y),500,500)[0]; L=landmarks(a)[0].astype(int).clip(1,498); a=a.copy(); a[L[:,1],L[:,0]]=[0,60,255]; im.append(a)
Image.fromarray(np.hstack(im)).save(PREP+'/ict.png')

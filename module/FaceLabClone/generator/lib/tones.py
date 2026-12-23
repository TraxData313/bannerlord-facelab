"""skin, eye and hair colour of a person from their photos, measured against the white of the eye in the same photo (cancels exposure and colour cast)."""
import pickle,numpy as np,cv2,sys,os
from common import W
E1=[33,246,161,160,159,158,157,173,133,155,154,153,145,144,163,7]; E2=[263,466,388,387,386,385,384,398,362,382,381,380,374,373,390,249]
def measure(p):
    im=(p['rgb'].astype(np.float32)/255)**2.2; L=p['L'][:,:2]; h,w=im.shape[:2]; lum=im.mean(-1); whites=[]; iris=[]
    for ring,ic in((E1,468),(E2,473)):
        q=L[ring]; wd=np.linalg.norm(q[0]-q[8]); hg=np.linalg.norm(q[4]-q[12])
        if wd<22 or hg<.17*wd: continue
        a=np.zeros((h,w),np.uint8); cv2.fillPoly(a,[q.astype(np.int32)],1); a=cv2.erode(a,np.ones((3,3)))
        c=min((L[468],L[473]),key=lambda z:np.linalg.norm(z-q.mean(0))) if len(L)>=478 else q.mean(0); R=.21*wd; yy,xx=np.mgrid[:h,:w]; d=np.hypot(xx-c[0],yy-c[1])
        k=(a>0)&(d>1.2*R); v=im[k]
        if len(v)>12: t=np.quantile(v.mean(1),.75); whites.append(np.median(v[v.mean(1)>=t],0))
        k=(a>0)&(d<.85*R)&(d>.45*R); v=im[k]
        if len(v)>12: l=v.mean(1); iris.append(np.median(v[(l>np.quantile(l,.35))&(l<np.quantile(l,.9))],0))
    if not whites: return None
    wh=np.max(whites,0); sk=np.zeros((h,w),np.uint8); e=np.linalg.norm(L[33]-L[263])
    for c in(L[50],L[280],L[151]): cv2.circle(sk,tuple(int(x) for x in c),int(.13*e),1,-1)
    s=im[(sk>0)&(p['seg'][...,3]>.6)]; s=s[(s.mean(1)>np.quantile(s.mean(1),.4))] if len(s) else s; hk=p['seg'][...,1]>.85; hr=im[hk]
    if len(s)<50: return None
    return dict(white=wh,skin=np.median(s,0)/wh,iris=np.mean(iris,0)/wh if iris else None,hair=np.median(hr,0)/wh if len(hr)>800 else None)
def person(who):
    M=[measure(p) for p in pickle.load(open(W+f'/photosN_{who}.pkl','rb'))[1]]; M=[m for m in M if m]; md=lambda k:np.median([m[k] for m in M if m[k] is not None],0) if any(m[k] is not None for m in M) else None
    return dict(n=len(M),**{k:md(k) for k in('skin','iris','hair')},each=[m['skin'].round(2).tolist() for m in M])
SKIN=[(1.0,1.0,1.0),(.9,.8,.72),(.87,.76,.7),(.76,.64,.6),(.85,.82,.65),(.76,.7,.55),(.68,.6,.45),(.6,.52,.36),(.82,.7,.45),(.71,.59,.38),(.6,.48,.29),(.49,.37,.22),(.5,.4,.3),(.43,.33,.25),(.36,.27,.2),(.33,.25,.17),(.35,.25,.21),(.3,.21,.18),(.25,.15,.12),(.2,.12,.09)]
HAIR=[(.89,.89,.69),(.92,.71,.43),(.68,.65,.45),(.75,.53,.29),(.55,.54,.35),(.63,.4,.2),(.4,.4,.25),(.57,.27,.12),(.29,.29,.18),(.47,.17,.07),(.24,.24,.15),(.4,.13,.03),(.16,.16,.1),(.15,.1,.07),(.14,.14,.09),(.12,.08,.06),(.11,.11,.08),(.1,.07,.05),(.09,.09,.07),(.08,.05,.05),(.05,.06,.06),(.03,.03,.04),(.04,.05,.05),(.01,.015,.035)]
GLOSS=.55      # the game shows hair about twice as bright as its colour table says
def choose(who,sex,tag='_x',deep=0.):      # deep: how much deeper the real skin is than the one in these pictures (cleanskin.deeper)
    """(skin step, eye 0..63, hair 0..63 or None) and what was seen, in words"""
    r=person(who); say=[]
    t=np.load(W+f'/skin_{who}{tag}.npz')['tone'].mean(); x=np.sqrt(t*(r['skin'].mean() if r['skin'] is not None else t/.17))*np.exp(deep); l=np.clip(.81*(x/.55)**.6,.25,.81); q=l*np.array([1.11,.99,.89]); d=[np.abs(np.log(np.array(c)/q)).sum() for c in SKIN]; sk=1+int(np.argmin(d[1:])); say.append(f'skin step {sk} (measure {x:.2f})')
    eye=50; w='brown'
    if r['iris'] is not None:
        a,g,b=r['iris']; br,gr=b/a,g/a
        if br>.93: eye,w=2,'blue'
        elif br<.7 and gr>.7 and r['iris'].mean()>.18: eye,w=40,'hazel green'
    say.append('eyes '+w); hair=None
    if r['hair'] is not None:
        h=np.clip(r['hair'],.0005,1)**(1/2.2)*GLOSS; f=lambda c:np.array([np.log(np.mean(c))*.7,2*c[0]/sum(c),2*c[2]/sum(c)]); k=int(np.argmin([np.linalg.norm(f(np.array(c))-f(h)) for c in HAIR])); n=24 if sex=='female' else 48; hair=int(np.ceil(k/(n-1)*63)); say.append(f'hair step {k}')
    return sk,eye,hair,', '.join(say)
def key(k,skin,eye,hair,style=None,beard=None):
    v=int(k[:16],16)
    for at,x in((48,int(skin/23*63)),(42,eye),(30,hair),(0,style),(6,beard)):
        if x is not None: v=v&~(63<<at)|(x<<at)
    return '%016x'%v+k[16:]
if __name__=='__main__':
    for a in sys.argv[1:]: w,s_=a.split(':'); print(w,choose(w,s_))

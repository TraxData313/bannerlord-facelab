"""lids stay in front of the eyeball, at rest and through the blink; and the calm eyeball picture. Changes only what is packed, nothing in generator/lib"""
import numpy as np,torch; from scipy.spatial import cKDTree
STEPS=(0.,.2,.4,.6,.8,1.); GAP=.00035; CLOSE={1:86,-1:87}; BOTH=88      # blink frames of the game's heads: x>0 eye, x<0 eye, both
_b=np.array([(i,j,6-i-j) for i in range(7) for j in range(7-i)],float)/6
class Ball:
    """radius of an eyeball by direction, from its own points"""
    def __init__(s,Q,front): u=np.linalg.lstsq(np.c_[2*Q[front],np.ones(front.sum())],(Q[front]**2).sum(1),rcond=None)[0]; s.c=u[:3]; e=Q-s.c; s.r=np.linalg.norm(e,axis=1); s.t=cKDTree(e/s.r[:,None])
    def out(s,X): v=X-s.c; n=np.linalg.norm(v,axis=1); u=v/n[:,None]; d,i=s.t.query(u,k=4); w=1/(d+1e-3); w/=w.sum(1,keepdims=True); return n-(s.r[i]*w).sum(1),u
def fix(m,X0,B,rounds=60):
    """X0 skin, B eyeballs -> (skin at rest, extra for the closed frame), and how deep the ball was in mm (before, after)"""
    b=m.h.parts['base']; P=b['P'].astype(float); inv=np.asarray(m.inv); n=inv.max()+1; first=np.zeros(n,int); first[inv]=np.arange(len(inv)); F=np.unique(inv[b['F']],axis=0); F=F[(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2])]; Pu=P[first]; Xu=X0.detach().cpu().numpy().astype(float)[first]; E0=m.h.parts['eye']['P'].astype(float); d0=np.zeros((n,3)); d1=np.zeros((n,3)); say=[]
    for sg in(1,-1):
        k=E0[:,0]*sg>0; Q=E0[k]; fr=Q[:,1]>np.quantile(Q[:,1],.35); G,O=Ball(Q,fr),Ball(B[k],fr); mv=b['frames'][CLOSE[sg]][first].astype(float)-Pu; near=(cKDTree(Q).query(Pu)[0]<.007)&(Pu[:,0]*sg>0); T_=F[near[F].any(1)]; S=lambda V:(V[T_][:,None]*_b[None,:,:,None]).sum(2).reshape(-1,3)
        need=[]
        for x in STEPS: g,u=G.out(S(Pu+x*mv)); need.append(np.where((g>.00005)&(u[:,1]>.12),np.minimum(g,GAP),-9.))
        ti=np.repeat(np.arange(len(T_)),len(_b)); bc=np.tile(_b,(len(T_),1)); deep=lambda:max(float(np.max(np.where(q>-1,-O.out(S(Xu+d0+x*(mv+d1)))[0],-9.))) for x,q in zip(STEPS,need)); a=deep()
        for _ in range(rounds):
            bad=0
            for x,q in zip(STEPS,need):
                g,u=O.out(S(Xu+d0+x*(mv+d1))); v=q-g; h=np.where(v>1e-6)[0]
                if not len(h): continue
                bad+=len(h); A=np.zeros((n,3)); W=np.zeros(n); q2=(bc[h]**2).sum(1)
                for c in range(3): z=bc[h,c]*v[h]; np.add.at(A,T_[ti[h],c],(z*v[h]/q2)[:,None]*u[h]); np.add.at(W,T_[ti[h],c],z)
                st=A/np.maximum(W,1e-12)[:,None]*.6; y=(1-x)**2+x**2; d0+=st*(1-x)/y; d1+=st*x/y*(x>0)
            if not bad: break
        say.append((round(a*1000,2),round(deep()*1000,2)))
    return X0+torch.as_tensor(d0[inv],dtype=X0.dtype,device=X0.device),d1[inv],say,(np.linalg.norm(d0,axis=1).max()*1000,np.linalg.norm(d1,axis=1).max()*1000)
def calm(E):
    """the game paints the outer half of its eyeball blood red. Iris and pupil keep their place on the picture, beyond them the ball shows only the pale ring. Same material, so the eye colour slider keeps working"""
    E=dict(E); V=np.array(E['V']); u=V['uv0'].astype(float); q=u-.5; r=np.linalg.norm(q,axis=1); V['uv0']=(.5+q*(np.where(r>.185,.185+(r-.185)*.27,r)/np.maximum(r,1e-9))[:,None]).astype(V['uv0'].dtype); E['V']=V; return E
def packing(H,field,m,d1,pale):
    """wraps the packer: closed-lid extra on skin and lashes, calm eyeball. returns (field, undo)"""
    old=H.morph; tag=[None]; P=m.h.parts['base']['P'].astype(float); tr=cKDTree(P)
    def f(o,sn,tags,p): tag[0]=(tags,p); return field(o,sn,tags,p)
    def morph(E,tip,off=None):
        tags,p=tag[0]; E2,k=old(E,tip,off)
        if pale and 'face_eye_mesh' in tags: E2=calm(E2)
        if d1 is not None and 'face_eye_mesh' not in tags:
            d,i=tr.query(p,k=3); w=1/(d+1e-5)**2; e=(d1[i]*w[...,None]).sum(1)/w.sum(1)[:,None]; e[d[:,0]>.012]=0
            for x in E2['frames']:
                t=int(round(x['time'])); g=1. if t==BOTH else np.where(p[:,:1]>0,1.,0.) if t==CLOSE[1] else np.where(p[:,:1]<0,1.,0.) if t==CLOSE[-1] else None
                if g is not None: q=np.array(x['P']); q[:,:3]+=(e*g).astype(q.dtype); x['P']=q
        return E2,k
    H.morph=morph
    def undo(): H.morph=old
    return f,undo

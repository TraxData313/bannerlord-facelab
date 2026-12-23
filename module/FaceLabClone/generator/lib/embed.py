"""478 MediaPipe landmarks -> barycentric points on each mesh, from own renders at many yaws (averaged, visible views only)."""
from fl import *; from scipy.spatial import cKDTree
def closest(P,F,Q,k=24):
    """closest surface point: tri, bary"""
    c=P[F].mean(1); _,J=cKDTree(c).query(Q,k=k); a,b,d=[P[F[J][...,i]] for i in range(3)]; q=Q[:,None]; best=None
    ab,ac,ap=b-a,d-a,q-a; d00=(ab*ab).sum(-1); d01=(ab*ac).sum(-1); d11=(ac*ac).sum(-1); d20=(ap*ab).sum(-1); d21=(ap*ac).sum(-1); D=np.maximum(d00*d11-d01*d01,1e-20)
    v=(d11*d20-d01*d21)/D; w=(d00*d21-d01*d20)/D; u=1-v-w; B=np.stack([u,v,w],-1)
    ins=(B>=0).all(-1); cand=[(np.where(ins[...,None],B,np.nan))]
    for i,j in((0,1),(1,2),(2,0)):
        X=[a,b,d]; e=X[j]-X[i]; t=np.clip(((q-X[i])*e).sum(-1)/np.maximum((e*e).sum(-1),1e-20),0,1); Z=np.zeros_like(B); Z[...,i]=1-t; Z[...,j]=t; cand.append(Z)
    C=np.stack(cand,2); pts=C[...,0:1]*a[:,:,None]+C[...,1:2]*b[:,:,None]+C[...,2:3]*d[:,:,None]; dist=np.linalg.norm(pts-q[:,:,None],axis=-1); dist=np.where(np.isnan(dist),1e9,dist).reshape(len(Q),-1); m=dist.argmin(1); r=np.arange(len(Q)); return J[r,m//4],C.reshape(len(Q),-1,3)[r,m],dist[r,m]
def embed(parts,skin,yaws=(-40,-25,-12,0,12,25,40),pitches=(-12,0,12),centre=None):
    """parts for rendering [(P,F,col)], skin index. returns tri,bary on skin and per-landmark spread (m)"""
    P,F=parts[skin][:2]; off=np.zeros(3) if centre is None else centre; acc=[[] for _ in range(478)]; n0=sum(len(p[1]) for p in parts[:skin])
    for y in yaws:
        for pi in pitches:
            cam=mkcam(y,pi,.8,25); im,id_=render_grey(parts,cam,800,800); allX=T(np.concatenate([p[0] for p in parts])); q,o=[],0
            for p in parts: q.append(np.asarray(p[1])+o); o+=len(p[0])
            xa,za,_=project(allX,cam,800,800); zb0=raster(xa,za,T(np.concatenate(q),torch.long),800,800)[1].cpu().numpy(); L=landmarks(im)
            if L is None: continue
            L=L[0]; X=T(P); xy,z,Y=project(X,cam,800,800); xy=xy.cpu().numpy(); Fi=F; N=(vnorm(X,torch.as_tensor(F,device=dev).long())@(rodr(cam['r'])@R0).T).cpu().numpy()
            for i in range(478):
                u,v=L[i,:2]; a,b=int(v),int(u)
                if not(0<=a<800 and 0<=b<800): continue
                t=id_[a,b]
                if t<0: continue
                t-=n0
                if not(0<=t<len(F)):      # eyeball or lash in front of the lid edge: take the closest visible skin vertex in the image
                    if i>=468: continue
                    d=np.hypot(*(xy-[u,v]).T)+1e3*(N[:,2]>-.1)+1e3*(np.abs(z.cpu().numpy()-zb0[a,b])>.02); j=d.argmin()
                    if d[j]<14: acc[i].append(np.r_[P[j],.5])
                    continue
                f=F[t]; A=np.vstack([xy[f].T,np.ones(3)]); w=np.linalg.solve(A,[u,v,1]); w=np.clip(w,0,1)/z.cpu().numpy()[f]; w/=w.sum(); nz=-(N[f]*w[:,None]).sum(0)[2]
                if nz>.35: acc[i].append(np.r_[w@P[f],nz**2])
    pt=np.zeros((478,3)); sp=np.full(478,9.)
    for i,a in enumerate(acc):
        if len(a)<3: continue
        a=np.array(a); m=np.median(a[:,:3],0); d=np.linalg.norm(a[:,:3]-m,axis=1); k=d<=np.quantile(d,.8); pt[i]=np.average(a[k,:3],axis=0,weights=a[k,3]); sp[i]=np.sqrt((d[k]**2).mean())
    ok=sp<1; t=np.zeros(478,int); B=np.zeros((478,3)); t[ok],B[ok],_=closest(P,F,pt[ok]); return t,B,sp
if __name__=='__main__':
    sex=sys.argv[1]; h=Head(sex); col={'base':[.8,.65,.57],'eye':[.95,.95,.95],'mouth':[.7,.3,.3],'eyelash':[.1,.08,.06]}
    pr=[(h.parts['base']['P'],h.parts['base']['F'],np.array(col['base']))]+[(p['P'],p['F'],np.array(col[k])) for k,p in h.parts.items() if k!='base']
    t,B,sp=embed(pr,0); np.savez(PREP+f'/emb_{sex}.npz',tri=t,bary=B,spread=sp); print(sex,'placed',(sp<1).sum(),'median spread mm',np.median(sp[sp<1])*1000,'90%',np.quantile(sp[sp<1],.9)*1000,'missing',np.where(sp>1)[0][:30])

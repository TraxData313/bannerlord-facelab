"""batched head maths on top of the app's own Model: shapes, cameras, a rasteriser for many views at once, and the masks. The same mask code is used for rendered and for real photos"""
import math; from fit import *; import torch.nn.functional as TF
class Heads:
    def __init__(s,sex):
        m=s.m=Model(sex); m.gentle(); s.sex=sex; s.P=m.P; s.F=m.F; s.n=m.n
        s.mean=m.mean; s.ID=m.ID; s.EX=m.EX; s.B=m.WM@m.B            # (n,40)
        s.front=(m.dl<.012); s.cont=m.cont; s.exn=m.exn; s.nl=len(m.nb)
        # triangles that belong to the face skin (what the segmenter calls face), ear included or not is random in training
        side=m.lb[[234,454]][:,1].mean(); ear=torch.zeros(s.n,dtype=torch.bool,device=dev); ear[torch.as_tensor(m.ear,device=dev)]=True
        s.vface=((m.dl<.03)&(m.P[:,2]>1.55))&~ear; s.vear=ear
        # 7 directions of size, turn and place, taken out before shapes are compared (small-change version)
        w=s.front.float(); s.wf=w/w.sum(); X=s.P+s.mean; C=X-(X*s.wf[:,None]).sum(0); I=torch.eye(3,device=dev); G=[C]+[torch.cross(I[i].expand_as(C),C,dim=1) for i in range(3)]+[I[i].expand_as(C) for i in range(3)]
        G=torch.stack([g.reshape(-1) for g in G],1); W=s.wf.repeat_interleave(3); L=torch.linalg.cholesky(G.T@(G*W[:,None])); s.G=torch.linalg.solve_triangular(L,G.T,upper=False).T; s.W=W
        # last step: size and place that move the rest of the head as little as possible, a closed form instead of Adam's penalty
        f=(m.free[:,0]*(m.dl>.016))[:,None].sqrt(); s.fk=f; s.c0=s.P.new_tensor([0,.10,1.66]); s.one=m.one; s.M1=m.M
    def fine(s,c):
        D=torch.einsum('ij,...jk->...ik',s.B,c); n=D.norm(dim=-1,keepdim=True)+1e-9; return D*(CAP*torch.tanh(n/CAP)/n)
    def shape(s,a,c): return s.P+s.mean+torch.einsum('bk,kic->bic',a,s.ID)+s.fine(c)
    def seat(s,a,c):
        """1 person -> (lg,T): so that hairline, sides and throat move least"""
        d=(s.mean+torch.einsum('k,kic->ic',a,s.ID)); g=s.M1@(s.P+d-s.c0); A=torch.cat([(g*s.fk).reshape(-1,1)]+[(s.one*s.fk*torch.eye(3,device=dev)[i]).reshape(-1,1) for i in range(3)],1); z=torch.linalg.lstsq(A,-((d+s.fine(c))*s.fk).reshape(-1,1)).solution[:,0]; return torch.log1p(z[0].clamp(-.1,.1)),z[1:]
    def away(s,d):
        """difference of 2 shapes (B,n,3) without size, turn and place"""
        v=d.reshape(len(d),-1); return (v-((v*s.W)@s.G)@s.G.T).view_as(d)
    def mm(s,d): return ((s.away(d)**2).sum(-1)*s.wf).sum(-1).sqrt()*1000
    def lms(s,X): return (X[:,s.F[s.m.ntri]]*s.m.nb[...,None]).sum(2)
def rot(r):
    """(B,3) -> (B,3,3)"""
    th=r.norm(dim=1)+1e-12; k=r/th[:,None]; O=torch.zeros_like(th); K=torch.stack([O,-k[:,2],k[:,1],k[:,2],O,-k[:,0],-k[:,1],k[:,0],O],1).view(-1,3,3); return torch.eye(3,device=r.device)+torch.sin(th)[:,None,None]*K+(1-torch.cos(th))[:,None,None]*K@K
def proj(X,R,t,logf):
    """X (B,n,3), R whole turn world->camera (B,3,3) -> pixels as a share of the picture (0..1), depth"""
    Y=(X-X.new_tensor([0,.10,1.66]))@R.transpose(1,2)+t[:,None]; f=logf.exp()[:,None,None]; return Y[...,:2]/Y[...,2:]*f+.5,Y[...,2]
def norms(X,F):
    B,n,_=X.shape; a,b,c=X[:,F[:,0]],X[:,F[:,1]],X[:,F[:,2]]; q=torch.cross(b-a,c-a,dim=2); N=torch.zeros_like(X)
    for k in range(3): N=N.index_add(1,F[:,k],q)
    return TF.normalize(N,dim=2)
@torch.no_grad()
def rasters(xy,z,F,R,budget=30_000_000):
    """xy (B,n,2) in 0..1, z (B,n) -> triangle ids (B,R,R), -1 empty"""
    B,n,_=xy.shape; dv=xy.device; nt=len(F); p=(xy*R)[:,F]; lo=p.amin(2); hi=p.amax(2)      # (B,nt,2)
    x0=(lo[...,0]-.5).ceil().clamp(0,R).long(); x1=(hi[...,0]-.5).floor().clamp(-1,R-1).long(); y0=(lo[...,1]-.5).ceil().clamp(0,R).long(); y1=(hi[...,1]-.5).floor().clamp(-1,R-1).long()
    a,b,c=p[:,:,0],p[:,:,1],p[:,:,2]; A=(b[...,0]-a[...,0])*(c[...,1]-a[...,1])-(b[...,1]-a[...,1])*(c[...,0]-a[...,0]); zz=z[:,F]; w=(x1-x0+1).clamp(0); k=w*(y1-y0+1).clamp(0); k=torch.where((A.abs()>1e-9)&(zz.amin(2)>1e-3),k,0)
    fl=lambda q:q.reshape(B*nt,*q.shape[2:]); x0,y0,w,k,A,a,b,c,zz=map(fl,(x0,y0,w,k,A,a,b,c,zz)); zb=torch.full((B*R*R,),1e9,device=dv); id_=torch.full((B*R*R,),-1,dtype=torch.long,device=dv); keep=k.nonzero()[:,0]; cs=k[keep].cumsum(0); s=0
    while s<len(keep):
        base=cs[s-1] if s else 0; e=max(s+1,int(torch.searchsorted(cs,base+budget,right=True))); t=keep[s:e]; s=e; q=k[t]; T_=t.repeat_interleave(q); off=torch.arange(len(T_),device=dv)-(q.cumsum(0)-q).repeat_interleave(q)
        px=x0[T_]+off%w[T_]; py=y0[T_]+off//w[T_]; X=px+.5; Y=py+.5; aa,bb,cc=a[T_],b[T_],c[T_]; ar=A[T_]
        w0=((cc[:,0]-bb[:,0])*(Y-bb[:,1])-(cc[:,1]-bb[:,1])*(X-bb[:,0]))/ar; w1=((aa[:,0]-cc[:,0])*(Y-cc[:,1])-(aa[:,1]-cc[:,1])*(X-cc[:,0]))/ar; w2=1-w0-w1
        g=((w0>=0)&(w1>=0)&(w2>=0)).nonzero()[:,0]; T_=T_[g]; i=(T_//nt)*R*R+py[g]*R+px[g]; d=1/((torch.stack([w0[g],w1[g],w2[g]],1)/zz[T_]).sum(1)); m=zb.scatter_reduce(0,i,d,'amin'); h=(d<=m[i])&(d<zb[i]); id_[i[h]]=T_[h]%nt; zb=m
    return id_.view(B,R,R)
def paint_maps(xy,z,F,id_,V):
    """V (B,n,c) blended over the visible triangles -> (B,c,R,R), differentiable in xy, z and V"""
    B,R,_=id_.shape; i=(id_>=0).nonzero(); t=F[id_[i[:,0],i[:,1],i[:,2]]]; b=i[:,:1]; q=xy[b,t]*R; zz=z[b,t]; p=i[:,[2,1]].float()+.5; cr=lambda u,v:u[:,0]*v[:,1]-u[:,1]*v[:,0]; a_,b_,c_=q[:,0],q[:,1],q[:,2]
    A=cr(b_-a_,c_-a_); w0=cr(b_-p,c_-p)/A; w1=cr(c_-p,a_-p)/A; w=torch.stack([w0,w1,1-w0-w1],1)/zz; w=w/w.sum(1,keepdim=True); o=torch.zeros(B,R,R,V.shape[2],device=xy.device); o=o.index_put((i[:,0],i[:,1],i[:,2]),(V[b,t]*w[...,None]).sum(1)); return o.permute(0,3,1,2)
_an=torch.arange(48,device=dev)*(2*math.pi/48); _dir=torch.stack([_an.cos(),_an.sin()],1); INNER=[78,95,88,178,87,14,317,402,318,324,308,191,80,81,82,13,312,311,310,415]
def grid(R): y,x=torch.meshgrid((torch.arange(R,device=dev)+.5)/R,(torch.arange(R,device=dev)+.5)/R,indexing='ij'); return torch.stack([x,y],-1)
def hull(L,R,grow):
    """L (B,k,2) in 0..1, grow (B,) -> (B,R,R) inside the convex outline moved outwards by grow"""
    h=(L@_dir.T).amax(1)+grow[:,None]; g=grid(R)@_dir.T; return (g[None]<=h[:,None,None]).all(-1)
def facemask(L,R):
    """the photo pixels that count: inside the points, not the eyes, not the open mouth. same rule as skinmask() in fit.py"""
    e=(L[:,33]-L[:,263]).norm(dim=1); e=torch.maximum(e,.4*(L[:,10]-L[:,152]).norm(dim=1)*.9); return hull(L[:,:468],R,-e*.03)&~hull(L[:,EYES[:16]],R,e*.03)&~hull(L[:,EYES[16:]],R,e*.03)&~hull(L[:,INNER],R,e*.02)
def jawzone(q,R):
    """the face skin picture is only used where Adam uses it: near the outline of the face, below the eyes"""
    e=(q[:,33]-q[:,263]).norm(dim=1); e=torch.maximum(e,.36*(q[:,10]-q[:,152]).norm(dim=1)); up=TF.normalize(q[:,10]-q[:,152],dim=1); eye=(q[:,33]+q[:,263])/2; v=((grid(R)[None]-eye[:,None,None])*up[:,None,None]).sum(-1); return hull(q[:,:468],R,e*.17)&(v<-.12*e[:,None,None])
def photo(ph,R,exn):
    """photos after step 2 of the app -> the same maps as in synth.py: (1,V,6,R,R), points, expression readings"""
    q=torch.stack([T(p['L'][:,:2])/512 for p in ph]); N=torch.stack([T(p['N']) for p in ph]).permute(0,3,1,2); S=torch.stack([T(p['seg']) for p in ph]).permute(0,3,1,2)
    if N.shape[-1]!=R: N=TF.interpolate(N,(R,R),mode='area'); S=TF.interpolate(S,(R,R),mode='area')
    sk=S[:,3]>.8; seg=(S.argmax(1)==3)&jawzone(q,R); use=facemask(q,R)&sk; hair=(S[:,1]>.3)&hull(q[:,:468],R,torch.full((len(q),),.17,device=dev)); f=lambda n:n.replace('_L','Left').replace('_R','Right'); g=lambda b,n:b.get(f(n),b.get(n.replace('_L','').replace('_R',''),0))
    return dict(im=torch.cat([TF.normalize(N,dim=1)*use[:,None],torch.stack([use,seg,hair],1).float()],1)[None],L=q[None],bs=T([[g(p['bs'],n) for n in exn] for p in ph])[None])

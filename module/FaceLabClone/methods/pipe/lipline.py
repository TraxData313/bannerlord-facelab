"""where the mouth of the game's own head really opens. The lip points were found by a detector on a drawing of that head, and it put the line between the lips 2 to 4 mm too high, on the upper lip"""
from fit import *
UPPER=[191,80,81,82,13,312,311,310,415]; LOWER=[95,88,178,87,14,317,402,318,324]
def side(m):
    """per point of the head: way over the skin to the chin minus way to the nose, metres. Above 0 = upper lip, below 0 = lower lip"""
    from scipy.sparse.csgraph import dijkstra
    X=m.Pw.cpu().numpy(); f=m.inv[m.F.cpu().numpy()]; e=np.vstack([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]); e=e[e[:,0]!=e[:,1]]; A=sp.csr_matrix((np.maximum(np.linalg.norm(X[e[:,0]]-X[e[:,1]],axis=1),1e-7),(e[:,0],e[:,1])),(len(X),)*2); A=A.maximum(A.T)
    n=lambda i:int(np.linalg.norm(X-m.lb[i],axis=1).argmin()); d=dijkstra(A,indices=[n(0),n(17)]); return (d[1]-d[0])[m.inv]
def front(m,x):
    """what is seen from the front on the upright line at x, near the mouth: height, triangle and weights, from top to bottom"""
    P=m.P.cpu().numpy(); f=m.F.cpu().numpy(); z0=m.lb[LIPS][:,2]; zs=np.arange(z0.max()+.004,z0.min()-.006,-.0001); T_=P[f]; k=np.where((T_[...,0].min(1)<=x)&(T_[...,0].max(1)>=x)&(T_[...,2].max(1)>zs[-1])&(T_[...,2].min(1)<zs[0])&(T_[...,1].min(1)>m.lb[LIPS][:,1].min()-.012))[0]; a,b,c=T_[k,0],T_[k,1],T_[k,2]
    det=(b[:,0]-a[:,0])*(c[:,2]-a[:,2])-(b[:,2]-a[:,2])*(c[:,0]-a[:,0]); ok=np.abs(det)>1e-12; k,a,b,c,det=k[ok],a[ok],b[ok],c[ok],det[ok]; o=[]
    for z in zs:
        v=((x-a[:,0])*(c[:,2]-a[:,2])-(z-a[:,2])*(c[:,0]-a[:,0]))/det; w=((b[:,0]-a[:,0])*(z-a[:,2])-(b[:,2]-a[:,2])*(x-a[:,0]))/det; i=np.where((v>=0)&(w>=0)&(v+w<=1))[0]
        if len(i): y=a[i,1]*(1-v[i]-w[i])+b[i,1]*v[i]+c[i,1]*w[i]; j=i[y.argmax()]; o.append((z,k[j],(1-v[j]-w[j],v[j],w[j])))
    return o
def opening(m):
    """{lip point: (triangle, weights)} on the lip edges that touch, for the 18 points along the line between the lips"""
    s=side(m); f=m.F.cpu().numpy(); r={}
    for u,l in zip(UPPER,LOWER):
        o=front(m,(m.lb[u][0]+m.lb[l][0])/2); v=np.array([(s[f[t]]*w).sum() for _,t,w in o])
        i=[i for i in range(len(v)-1) if v[i]>0 and v[i+1]<=0]
        if i: i=max(i,key=lambda i:v[i]-v[i+1]); r[u]=o[i][1:]; r[l]=o[i+1][1:]
    return r
def place(m):
    """puts the 18 points on the real opening, in this copy of the head only"""
    if getattr(m,'lips_placed',0): return m
    P=m.P.cpu().numpy(); f=m.F.cpu().numpy(); m.lb=m.lb.copy(); m.ntri=m.ntri.clone(); m.nb=m.nb.clone(); mv={}
    for i,(t,w) in opening(m).items(): new=(P[f[t]]*np.array(w)[:,None]).sum(0); mv[i]=(new-m.lb[i])*1000; m.lb[i]=new; m.ntri[i]=int(t); m.nb[i]=T(np.array(w))
    m.lips_placed=1; m.lips_moved=mv; return m
def raise_(m,X0,ph,c,e,most=.006):
    """moves the opening of the mouth up or down on the head, to where the photos show the line between the lips. Upper and lower lip move together there, so a closed mouth stays closed; the outer edge of the lips, the corners, nose and chin stay. ph, c, e: the photos used, their cameras and expressions"""
    from bake import closed
    f=m.F.cpu().numpy(); num=np.zeros(9); den=np.zeros(9)+1e-9; up=torch.zeros_like(X0); up[:,2]=.001
    for p,c_,e_ in zip(ph,c,e):
        X=shapeof(m,X0,e_); a=project(m.lms(X),c_,512,512)[0].cpu().numpy(); b=project(m.lms(X+up),c_,512,512)[0].cpu().numpy(); g=(b-a)*1000; N=vnorm(X,m.F); nl=((N[m.F[m.ntri]]*m.nb[...,None]).sum(1)@(rodr(c_['r'])@R0).T).cpu().numpy(); see=np.clip((-nl[:,2]-.35)/.4,0,1); L=p['L'][:,:2]; ok=1. if closed(p) else .1
        for k,(u,l) in enumerate(zip(UPPER,LOWER)):
            i=[u,l]; t=((L[i]-a[i]).mean(0)); G=g[i].mean(0); s=np.linalg.norm(G)+1e-9; w=ok*see[u]*s**2; num[k]+=w*(t@G)/s**2; den[k]+=w
    d=num/den; x=np.array([(m.lb[u][0]+m.lb[l][0])/2 for u,l in zip(UPPER,LOWER)]); w=np.exp(-((x[:,None]-x[None])/.007)**2); d=(w*d).sum(1)/w.sum(1); d=np.clip(d,-most,most)
    A=-m.lap.cpu().numpy(); np.fill_diagonal(A,0); A=(A+A.T)/2; Q=np.diag(A.sum(1))-A; rhs=np.zeros(m.m)
    def tie(i,v,s):
        r=np.zeros(m.m); np.add.at(r,m.inv[f[int(m.ntri[i])]],m.nb[i].cpu().numpy()); return s*np.outer(r,r),s*r*v
    for k,(u,l) in enumerate(zip(UPPER,LOWER)):
        for i in(u,l): q,r=tie(i,d[k],30.); Q=Q+q; rhs+=r
    for i in[61,185,40,39,37,0,267,269,270,409,291,146,91,181,84,17,314,405,321,375,78,308]: q,r=tie(i,0.,30.); Q=Q+q
    far=np.linalg.norm(m.Pw.cpu().numpy()-m.lb[[13,14]].mean(0),axis=1)>.045; Q=Q+np.diag(np.where(far,100.,1e-6)); u=np.linalg.solve(Q,rhs); X=X0.clone(); X[:,2]+=T(u[m.inv]); return X,d*1000
def tuck(m,X0):
    """the edge where the lips touch lies behind the front of both lips, as in the game's own head. The network can flatten a lip until this edge, and with it the inside of the mouth, stands in front of it and shows through a shut mouth. Moves this edge back where it has to; the inside of the mouth is sewn to it and follows"""
    from scipy.spatial import cKDTree
    P=m.P.cpu().numpy(); X=X0.detach().cpu().numpy(); c=m.lb[[13,14]].mean(0); w_=np.abs(m.lb[[61,291]][:,0]).mean()*.95; Q=m.h.parts['mouth']['P']; Q=Q[np.linalg.norm((Q-c)[:,[0,2]]/[w_,.006],axis=1)<1.4]
    E=np.where((cKDTree(Q).query(P)[0]<.0007)&(np.abs(P[:,0])<w_)&(np.abs(P[:,2]-c[2])<.007)&(P[:,1]>c[1]-.03))[0]
    lips=np.where((np.abs(P[:,0])<w_*1.1)&(np.abs(P[:,2]-c[2])<.009)&(P[:,1]>c[1]-.03)&~np.isin(np.arange(len(P)),E))[0]; push=np.zeros(len(E))
    for k,i in enumerate(E):
        d=np.linalg.norm((P[lips]-P[i])[:,[0,2]]/[.008,.006],axis=1); f=lips[(d<1)&(P[lips,1]>P[i,1]+.0005)]
        if len(f): old=P[f,1]-P[i,1]; push[k]=max(0.,float((np.minimum(.7*old,.0015)-(X[f,1]-X[i,1])).max()))
    if not len(E): return X0,push
    d=np.abs(P[E][:,None,0]-P[E][None,:,0]); near=np.where(d<.009,push[None],0).max(1); w=np.exp(-(d/.006)**2); push=(w*near).sum(1)/w.sum(1); out=X0.clone(); out[T(E,torch.long),1]-=T(np.minimum(push,.006)); return out,push*1000

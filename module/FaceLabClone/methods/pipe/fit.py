"""Fit one identity over several photos on the Bannerlord head topology.
Photo skin 2 = Photo skin 1 with another step 4 ("gentle fine shaping"): Model.gentle, near_ears and the switches in fit(). Everything else is unchanged."""
from fl import *; import pickle,scipy.sparse as sp,scipy.sparse.linalg as sl
from register import OVAL
# ---- all settings of this method. Frozen 2026-12-23, chosen on the shape alone (sharp edges, folds), never by fit error
LAM=1e-5        # how strongly the 100 identity numbers are held back
DW=.1           # smoothness and size penalty of the fine movement
NW=.25          # weight of the surface normals
EXW,LIPW=.02,3. # expression prior, extra weight of lips and eyelids
MODES=40        # fine movement = this many smooth bends of the inner face (lowest Laplacian eigenvectors)
CAP=.004        # metres: soft limit of the fine movement, CAP*tanh(d/CAP)
FADE=(.012,.034)# metres from eyes, brows, nose, lips, chin: full movement up to the first, none after the second
TIE=.0035       # metres: points closer than this move together (lip to lip, lid to lashes)
EAR=.10         # eye distances: jaw outline closer to the ear than this is not used
# ----
NOSE=[1,2,4,5,6,19,45,48,64,94,97,98,115,122,129,131,168,195,196,197,198,220,275,278,294,326,327,344,351,358,360,419,420,440]; CHIN=[18,32,83,140,148,152,171,175,176,199,200,201,208,262,313,369,377,396,400,421,428,182,406]
BROW=[70,63,105,66,107,55,65,52,53,46,300,293,334,296,336,285,295,282,283,276]; IRIS=list(range(468,478))
LIPS=[61,146,91,181,84,17,314,405,321,375,291,185,40,39,37,0,267,269,270,409,78,95,88,178,87,14,317,402,318,324,308,191,80,81,82,13,312,311,310,415]
EYES=[33,7,163,144,145,153,154,155,133,173,157,158,159,160,161,246,263,249,390,373,374,380,381,382,362,398,384,385,386,387,388,466]
class Model:
    made={}
    def __init__(s,sex):
        if sex in Model.made: s.__dict__.update(Model.made[sex]); return      # the same for everybody of this sex, and 5 places ask for it
        h=s.h=Head(sex); s.sex=sex; b=h.parts['base']; P=b['P']; F=b['F']; n=len(P); pr=np.load(PREP+f'/prior_{sex}.npz'); eb=np.load(PREP+f'/emb_{sex}.npz'); s.pr=pr
        _,inv=np.unique(np.round(P,5),axis=0,return_inverse=True); inv=inv.reshape(-1); m=inv.max()+1; WM=sp.csr_matrix((np.ones(n),(np.arange(n),inv)),(n,m)); cnt=np.asarray(WM.sum(0)).ravel()
        Fw=inv[F]; e=np.vstack([Fw[:,[0,1]],Fw[:,[1,2]],Fw[:,[2,0]]]); e=np.unique(np.sort(e,1),axis=0); e=e[e[:,0]!=e[:,1]]; Pw=(WM.T@P)/cnt[:,None]
        l=np.linalg.norm(Pw[e[:,0]]-Pw[e[:,1]],axis=1); w=1/np.maximum(l,1e-3); A=sp.csr_matrix((np.r_[w,w],(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(m,m)); D=np.asarray(A.sum(1)).ravel(); D[D==0]=1; L=sp.eye(m)-sp.diags(1/D)@A
        lb=(P[F[eb['tri']]]*eb['bary'][...,None]).sum(1); from scipy.spatial import cKDTree
        d=cKDTree(lb[:468][eb['spread'][:468]<1]).query(Pw)[0]; good=(WM.T@pr['good'].astype(float))/cnt>.99
        zero=(d>.045)|(Pw[:,2]<1.52); wt=np.where(good&(d<.016),1.,0.)+np.where(good&(d>=.016)&(d<.045)&~zero,.02,0.); wz=np.where(zero,1.,0.); s.zero=zero
        K=(sp.diags(wt+wz)+.15*(L.T@L)).tocsc()+1e-6*sp.eye(m).tocsc(); lu=sl.splu(K); M=lu.solve(np.diag(wt)); s.M=T(WM@M@ (WM.T.toarray()/cnt[:,None]))
        s.n=n; s.P=T(P); s.F=T(F,torch.long); s.ntri=T(eb['tri'],torch.long); s.nb=T(eb['bary']); s.spread=eb['spread']; s.lap=T(L.toarray()); s.WM=T(WM.toarray()); s.Pw=T(Pw); s.inv=inv; s.m=m
        s.mean=s.M@(T(pr['mean'])-s.P); s.ID=torch.einsum('ij,kjc->kic',s.M,T(pr['ID'])); s.EX=torch.einsum('ij,kjc->kic',s.M,T(pr['EX'])); s.exn=[str(x) for x in pr['EXN']]; s.one=s.M@torch.ones(n,1,device=dev)
        s.EX*=T([0. if('Look' in x or 'Pupil' in x) else 1. for x in s.exn])[:,None,None]
        q=Pw*[-1,1,1]; dm,mi=cKDTree(Pw).query(q); s.mir=T(mi,torch.long); s.mirok=T(dm<.004)[:,None]
        s.dl=T(d[inv]); s.lb=lb; k=np.exp(-np.maximum(d-.012,0)**2/(2*.012**2))*~zero; s.free=T(k)[:,None]
        s.cont=T((d[inv]<.03)&(P[:,2]<1.70))             # skin that can form the cheek / jaw outline
        dq=cKDTree(lb[LIPS+EYES]).query(Pw)[0]; s.soft=T(.15+.85*np.clip(dq/.012,0,1)**2)
        wl=1/(.0018+np.minimum(eb['spread'],.02)); wl[eb['spread']>.012]=0; wl[OVAL]=0; wl[IRIS]=0; wl/=np.median(wl[wl>0]); wl[LIPS]*=LIPW; wl[EYES]*=LIPW; wl=np.clip(wl,0,3*LIPW); s.wl=T(wl)
        s.off={r:s._attach(h.parts[r]['P']) for r in h.parts if r!='base'}; s.off['mouth']=s._teeth(*s.off['mouth']); Model.made[sex]=dict(s.__dict__)
    B=jaw=None
    def gentle(s):
        """from now on the free movement D is not 1 offset per point but MODES smooth bends of the inner face"""
        from scipy.spatial import cKDTree
        def sm(x): x=np.clip(x,0,1); return x*x*(3-2*x)
        Pw=s.Pw.cpu().numpy(); lb=s.lb; d=cKDTree(lb[EYES+LIPS+BROW+NOSE+CHIN]).query(Pw)[0]; w=1-sm((d-FADE[0])/(FADE[1]-FADE[0])); side=lb[[234,454]][:,1].mean()
        w*=(1-sm((Pw[:,2]-lb[BROW][:,2].max()-.004)/.022))*sm((Pw[:,2]-lb[152][2]+.022)/.016)*sm((Pw[:,1]-side-.012)/.025); w[w<.02]=0; s.w=w      # exactly 0 at hairline, throat and ears
        A=-s.lap.cpu().numpy(); np.fill_diagonal(A,0); A=(A+A.T)/2; a,b=cKDTree(Pw).query_pairs(TIE,output_type='ndarray').T; A[a,b]=np.maximum(A[a,b],A[A>0].mean()); A[b,a]=A[a,b]
        k=np.where(w>0)[0]; U=np.linalg.eigh((np.diag(A.sum(1))-A)[np.ix_(k,k)])[1][:,:MODES]; U/=np.sqrt((U**2).mean(0)); B=np.zeros((s.m,MODES)); B[k]=U*w[k,None]; s.B=T(B)
        P=s.P.cpu().numpy(); s.ear=np.where((np.abs(P[:,0])>.062)&(P[:,2]>1.60)&(P[:,2]<1.72)&(P[:,1]<side+.006))[0]; s.cont=s.cont*T(~np.isin(np.arange(s.n),s.ear))
    def fine(s,c):
        if s.B is None: return c
        D=s.B@c; n=D.norm(dim=1,keepdim=True)+1e-9; return D*(CAP*torch.tanh(n/CAP)/n)
    def _attach(s,Q):
        """smooth blend of the skin offsets around each point (mouth, lashes)"""
        d=torch.cdist(T(Q),s.P); v,i=d.topk(10,largest=False); w=1/(v+3e-4)**2; w=w/w.sum(1,keepdim=True); return i,w
    def _teeth(s,i,w):
        """the teeth follow the edge where the lips touch, not the nearest skin: else they hang below the upper lip and show in a shut mouth. Fades out 5 to 12 mm away from that edge"""
        from switches import on
        if not on('mouth_line'): return i,w
        from scipy.spatial import cKDTree
        P=s.P.cpu().numpy(); Q=np.asarray(s.h.parts['mouth']['P']); e=np.where(cKDTree(Q).query(P)[0]<.0007)[0]; sewn=cKDTree(P).query(Q)[0]<.0007
        dx=np.abs(Q[:,None,0]-P[e][None,:,0]); j=np.argsort(dx,axis=1)[:,:10]; g=np.exp(-(np.take_along_axis(dx,j,1)/.004)**2)+1e-9; g/=g.sum(1,keepdims=True)
        t=np.clip((.012-np.abs(Q[:,2]-(P[e[j],2]*g).sum(1)))/.007,0,1); t=t*t*(3-2*t); t[sewn]=0; t=T(t)[:,None]
        return torch.cat([i,T(e[j],torch.long)],1),torch.cat([w*(1-t),T(g)*t],1)
    def ident(s,q):
        c=s.P.new_tensor([0,.10,1.66]); d=s.mean+torch.einsum('k,kic->ic',q['a'],s.ID); g=q['lg'].exp()-1
        return s.P+d+g*(s.M@(s.P+d-c))+s.one*q['T']+(s.WM@s.fine(q['D']) if s.B is not None else (s.WM@q['D'])*s.free)
    def lms(s,X): return (X[s.F[s.ntri]]*s.nb[...,None]).sum(1)
    def eyes(s,X):
        """seat each eyeball so the lid rim keeps the gap it has in the game's own head"""
        from scipy.spatial import cKDTree; from scipy.optimize import least_squares
        E=s.h.parts['eye']['P']; out=np.array(E); X=X.detach().cpu().numpy(); P=s.h.parts['base']['P']; s.eyefit=[]; todo=[]
        for sg in(1,-1):
            k=E[:,0]*sg>0; Q=E[k]; fr=Q[Q[:,1]>np.quantile(Q[:,1],.35)]; A=np.c_[2*fr,np.ones(len(fr))]; u=np.linalg.lstsq(A,(fr**2).sum(1),rcond=None)[0]; c=u[:3]; rho=np.sqrt(u[3]+c@c)
            r=cKDTree(Q).query(P)[0]; ring=(r<.0035)&(P[:,0]*sg>0)&(P[:,1]>c[1]); a,b=P[ring],X[ring]; s0=np.linalg.norm(np.ptp(b,axis=0)[[0,2]])/np.linalg.norm(np.ptp(a,axis=0)[[0,2]]); s0=1+.6*(s0-1); gap=np.linalg.norm(a-c,axis=1)-rho; c0=c+b.mean(0)-a.mean(0)
            todo.append((k,Q,c,rho,a,b,gap,c0,s0))
        sc=float(np.clip(np.mean([t[8] for t in todo]),.97,1.08))          # both eyes one size, never shrunk enough to open a gap
        for k,Q,c,rho,a,b,gap,c0,s0 in todo:
            f=lambda p:np.r_[(np.linalg.norm(b-p,axis=1)-sc*rho-gap)*1000,(p-c0)[[0,2]]*250,(p-c0)[1]*40]
            p=least_squares(f,c0,loss='soft_l1',f_scale=.5).x; out[k]=(Q-c)*sc+p; s.eyefit.append((rho*1000,sc,np.abs(f(p)[:len(b)]).mean(),len(b)))
        return out
    def full(s,X):
        """all parts for a skin shape X"""
        d=X-s.P; o={'base':X}
        for r,(i,w) in s.off.items(): o[r]=T(s.h.parts[r]['P'])+(d[i]*w[...,None]).sum(1)
        o['eye']=T(s.eyes(X)); return o
def paint(m):
    """vertex colours that give the detector lips and brows"""
    c=np.tile([.80,.65,.57],(m.n,1)); P=m.h.parts['base']['P']; from scipy.spatial import cKDTree
    a=cKDTree(m.lb[BROW]).query(P)[0]; c[a<.004]=[.42,.31,.25]; b=cKDTree(m.lb[LIPS]).query(P)[0]; c[b<.003]=[.72,.42,.40]; return c
def movable(m):
    """vertex colours: where the fine movement is allowed"""
    w=m.w[m.inv][:,None]; return np.array([.72,.72,.72])*(1-w)+np.array([.25,.62,.40])*w
def eyecol(m):
    E=m.h.parts['eye']['P']; c=np.tile([.93,.92,.9],(len(E),1))
    for sg in(1,-1): k=np.where(E[:,0]*sg>0)[0]; j=E[k][:,1].argmax(); f=E[k].mean(0); r=np.hypot(E[k][:,0]-f[0],E[k][:,2]-f[2]); c[k[r<.0055]]=[.25,.17,.12]
    return c
def draw(m,X,cam,H=512,Wd=512,plain=False,col0=None):
    o=m.full(X); g=np.array([.72,.72,.72]); col={'base':col0 if col0 is not None else g if plain else paint(m),'eye':np.array([.9,.9,.9]) if plain else eyecol(m),'mouth':np.array([.55,.45,.45]),'eyelash':np.array([.15,.12,.1])}
    order=['base']+[r for r in o if r!='base']; return render_grey([(o[r],m.h.parts[r]['F'],col[r]) for r in order],cam,H,Wd)
def outline(p,haircut=False):
    """photo jaw/cheek outline: face-skin border points below the eyes"""
    import cv2; S=p['seg']; f=((S[...,3])>S[...,[0,1,2,4,5]].max(-1)).astype(np.uint8); n,lab,st,_=cv2.connectedComponentsWithStats(f); f=(lab==1+st[1:,4].argmax()).astype(np.uint8) if n>1 else f
    c=max(cv2.findContours(f,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)[0],key=len)[:,0].astype(float)+.5; L=p['L']; e=np.linalg.norm(L[33]-L[263]); up=(L[10]-L[152])/np.linalg.norm(L[10]-L[152]); eye=(L[33]+L[263])/2
    from scipy.spatial import cKDTree; ov=np.vstack([np.linspace(L[a],L[b],8) for a,b in zip(OVAL,OVAL[1:]+OVAL[:1])]); d=cKDTree(ov).query(c)[0]
    keep=((c-eye)@up<-.12*e)&(d<.17*e)&(c>3).all(1)&(c<509).all(1)
    if haircut:                                        # an edge against hair is where the hair starts, not where the jaw ends
        h=cv2.dilate((S[...,1]>.3).astype(np.uint8),np.ones((3,3)),iterations=max(2,int(e*.03))); q=c.astype(int).clip(0,511); p['edge']=(int(keep.sum()),int((keep&(h[q[:,1],q[:,0]]==0)).sum())); keep&=h[q[:,1],q[:,0]]==0
    return c[keep][::3],e,f
def contour_edges(m,X,cam):
    with torch.no_grad():
        N=vnorm(X,m.F); xy,z,Y=project(X,cam,512,512); v=-torch.nn.functional.normalize(Y,dim=1); s_=((N@(rodr(cam['r'])@R0).T)*v).sum(1); e=torch.cat([m.F[:,[0,1]],m.F[:,[1,2]],m.F[:,[2,0]]]); k=(s_[e[:,0]]*s_[e[:,1]]<0)&m.cont[e].all(1)&(e[:,0]<e[:,1]); e=e[k]; t=s_[e[:,0]]/(s_[e[:,0]]-s_[e[:,1]]); return e,t
def skinmask(p,H=256):
    """pixels where the photo's normals describe bare face skin: no eyes, no open mouth, no hair, not the rim"""
    import cv2; L=p['L'][:,:2]; e=np.linalg.norm(L[33]-L[263]); k=np.zeros((512,512),np.uint8); cv2.fillConvexPoly(k,cv2.convexHull(L[:468].astype(np.int32)),1); k=cv2.erode(k,np.ones((3,3)),iterations=max(1,int(e*.03)))
    for r in(EYES[:16],EYES[16:]): q=np.zeros_like(k); cv2.fillConvexPoly(q,cv2.convexHull(L[r].astype(np.int32)),1); k[cv2.dilate(q,np.ones((3,3)),iterations=int(e*.025)+1)>0]=0
    inn=[78,95,88,178,87,14,317,402,318,324,308,191,80,81,82,13,312,311,310,415]; q=np.zeros_like(k); cv2.fillPoly(q,[cv2.convexHull(L[inn].astype(np.int32))],1); k[cv2.dilate(q,np.ones((3,3)),iterations=int(e*.015)+1)>0]=0
    k=k*(p['seg'][...,3]>.8); return cv2.resize(k.astype(np.float32),(H,H),interpolation=cv2.INTER_AREA)>.99
def near_ears(m,p,C,X,c):
    """photo outline without the points beside the ear. X: head with expression, c: camera"""
    if not len(C): return C
    from scipy.spatial import cKDTree; xy=project(X[m.ear],c,512,512)[0].detach().cpu().numpy(); return C[cKDTree(xy).query(C)[0]>EAR*np.linalg.norm(p['L'][33]-p['L'][263])]
TICK=AFTER=None      # progress for the window: TICK(part,step,steps,error), AFTER(part,cameras,expressions,shape)
def fit(m,photos,use,iters=(500,700),fixed=None,free=True,bias=None,verbose=False,seed=None,normals=True):
    """use: indices of photos that shape the face. Others are not touched. fixed: shape X (n,3) -> only cameras and expressions."""
    ph=[photos[i] for i in use]; g_=m.B is not None; O=[outline(p,g_) for p in ph]; Lt=[T(p['L']) for p in ph]
    if not g_: Cn=[o[0] for o in O]
    else:
        if m.jaw is None: m.jaw=[near_ears(m,p,o[0],shapeof(m,m.ident(seed[0]),b),c) for p,o,c,b in zip(ph,O,*seed[1:])]      # once, with the shape of step 3
        Cn=m.jaw
    Ct=[T(x if len(x) else [[-9999.,-9999.]]) for x in Cn]      # no usable jaw: 1 point so far away that it pulls nothing
    ey=[o[1] for o in O]; bias=bias or [torch.zeros(478,2,device=dev) for _ in ph]
    NT=[None if 'N' not in p or NW==0 or not normals else (T(__import__('cv2').resize(p['N'].astype(np.float32),(256,256),interpolation=3)),torch.as_tensor(skinmask(p),device=dev)) for p in ph]
    def prior(p): return T([0. if('Look' in n or 'Pupil' in n) else (.35 if 'brow' in n.lower() else .75)*max(0,p['bs'].get(n.replace('_L','Left').replace('_R','Right'),p['bs'].get(n.replace('_L','').replace('_R',''),0))-.08) for n in m.exn])
    Pr=[prior(p) for p in ph]
    if seed: q,cams,ex=seed
    else:
        q=dict(a=torch.zeros(100,device=dev),lg=torch.zeros((),device=dev),T=torch.zeros(3,device=dev),D=torch.zeros(m.m,3,device=dev)); cams=[];ex=[]
        for L,e in zip(Lt,ey):
            best=None; X0=m.lms(m.P+m.mean).detach()
            for y in(-40,0,40):
                c=mkcam(y,0,1.3,30); c['logf']=T(np.log(2.2)); f=2.2*512; c['t']=T([0,0,f*.09/e*(1.0)]); c={k:v.clone().requires_grad_() for k,v in c.items()}; op=torch.optim.Adam([{'params':[c['r']],'lr':.03},{'params':[c['t']],'lr':.01}])
                for _ in range(250): op.zero_grad(); xy,_,_=project(X0,c,512,512); l=((xy-L)[m.wl>0]/e).norm(dim=1).mean(); l.backward(); op.step()
                if best is None or l.item()<best[0]: best=(l.item(),{k:v.detach() for k,v in c.items()})
            cams.append(best[1]); b=torch.zeros(len(m.exn),device=dev); ex.append(b)
        ex=[x.clone() for x in Pr]
    q={k:v.detach().clone().requires_grad_() for k,v in q.items()}; cams=[{k:v.detach().clone().requires_grad_() for k,v in c.items()} for c in cams]; ex=[b.detach().clone().requires_grad_() for b in ex]
    for stage,nit in enumerate(iters):
        g=[{'params':[c['r'] for c in cams],'lr':.004},{'params':[c['t'] for c in cams],'lr':.004},{'params':[c['logf'] for c in cams],'lr':.004},{'params':ex,'lr':.01}]
        if fixed is None: g+=[{'params':[q['a']],'lr':.03},{'params':[q['lg'],q['T']],'lr':.0008}]+([{'params':[q['D']],'lr':.00012}] if stage>0 and free else [])
        op=torch.optim.Adam(g); sch=torch.optim.lr_scheduler.LambdaLR(op,lambda i:.5*(1+np.cos(np.pi*i/nit))*.95+.05); E=None
        RI=[None]*len(cams)
        for it in range(nit):
            op.zero_grad(); X0=fixed if fixed is not None else m.ident(q); loss=0; 
            if it%25==0: E=[]
            for j,(c,b,L,C,e) in enumerate(zip(cams,ex,Lt,Ct,ey)):
                X=X0+torch.einsum('k,kic->ic',b.clamp(0,1),m.EX); xy,z,Y=project(m.lms(X),c,512,512)
                with torch.no_grad(): N=vnorm(X,m.F); nl=(N[m.F[m.ntri]]*m.nb[...,None]).sum(1)@(rodr(c['r'])@R0).T; vis=((-nl[:,2]-.12)/.25).clamp(0,1)
                r=((xy-(L+bias[j]))/e); w=m.wl*vis; r=(r**2).sum(1); lm=(w*(torch.sqrt(r+1e-6))/(1+torch.sqrt(r)*8)).sum()/w.sum()
                if it%25==0: E.append(contour_edges(m,X.detach(),c))
                ed,t=E[j]; cv=X[ed[:,0]]*(1-t[:,None])+X[ed[:,1]]*t[:,None]; cx,_,_=project(cv,c,512,512); dm=torch.cdist(C,cx).min(1)[0]/e if len(cx) else None; ct=(dm/(1+dm*12)).mean() if len(cx) else 0.
                dist=c['t'][2]; loss=loss+lm+.6*ct+EXW*((b-Pr[j])**2).sum()+(-b).clamp(0).sum()+(b-1).clamp(0).sum()+.002*((torch.log(dist.clamp(.05)/1.6)/.45)**2)+.002*((c['logf']-np.log(3.))/.8)**2
                if NT[j] is not None:
                    tn,mk=NT[j]; x2,z2,_=project(X,c,256,256)
                    if it%5==0: RI[j]=torch.where(mk,raster(x2.detach(),z2.detach(),m.F,256,256)[0],-1)
                    yx,t,w=bary(x2,z2,m.F,RI[j]); nn=torch.nn.functional.normalize((vnorm(X,m.F)[m.F[t]]*w[...,None]).sum(1)@(rodr(c['r'])@R0).T,dim=1); r2=(nn-torch.nn.functional.normalize(tn[yx[:,0],yx[:,1]],dim=1)).norm(dim=1); loss=loss+NW*(r2**2/(r2+.15)).mean()
            loss=loss/len(cams)
            if fixed is None:
                D=m.fine(q['D']); d=(X0-m.P); loss=loss+LAM*(q['a']**2).sum()+2.0*(m.free[:,0]*d.norm(dim=1)*(m.dl>.016)).mean()+DW*400*(((m.lap@D)**2).sum(1)*m.soft).mean()*100+DW*60*(D**2).sum(1).mean()*10+100*(((D-D[m.mir]*D.new_tensor([-1,1,1]))*m.mirok)**2).sum(1).mean()*10
            loss.backward(); op.step()
            if TICK and it%25==0: TICK(stage,it,nit,loss.item())
        if AFTER:
            with torch.no_grad(): AFTER(stage,cams,ex,m.ident(q) if fixed is None else fixed)
        if verbose: print('  stage',stage,'loss',round(loss.item(),5),'dist',[round(c['t'][2].item(),2) for c in cams],'f/size',[round(c['logf'].exp().item(),2) for c in cams],'|a|',round(q['a'].norm().item(),2),'D max mm',round(q['D'].abs().max().item()*1000,2),flush=True)
    dt=lambda x:{k:v.detach() for k,v in x.items()}; return dt(q),[dt(c) for c in cams],[b.detach() for b in ex]
def quality(p):
    """how much a photo counts, 0.1 to 1, from what can be measured in it: size of the face, light, how sure the points are, expression, how much is covered"""
    import cv2; L=p['L'][:,:2]; e=np.linalg.norm(L[33]-L[263]); k=np.zeros((512,512),np.uint8); cv2.fillConvexPoly(k,cv2.convexHull(L[:468].astype(np.int32)),1); k=k>0; lum=((p['rgb'][k]/255.)**2.2).mean(-1); b=p['bs']
    r=dict(size=min(1.,512/p['scale']/250.),light=float(min(1.,np.median(lum)/.12)*min(1.,.05/max(float((lum>.95).mean()),1e-6))**.5),points=1/(1+(float(np.percentile(p['Lsd'],25)/e*100)/1.)**2),face=1/(1+b.get('jawOpen',0)+.5*(b.get('mouthSmileLeft',0)+b.get('mouthSmileRight',0))),open=float(np.clip((p['seg'][k][:,3].mean()-.3)/.55,0,1)))
    return float(np.clip(np.prod(list(r.values()))**.5,.1,1)),{a:round(float(v),2) for a,v in r.items()}
def shapeof(m,X0,b): return X0+torch.einsum('k,kic->ic',b.clamp(0,1),m.EX)
def debias(m,X0,cams,ex,old=None,k=1.):
    """the detector is not exact on renders: measure its offset on our own render and remove it from the target"""
    out=[]
    for j,(c,b) in enumerate(zip(cams,ex)):
        X=shapeof(m,X0,b); im,_=draw(m,X,c); M=landmarks(im)
        if M is None: out.append(old[j] if old else torch.zeros(478,2,device=dev)); continue
        xy,_,_=project(m.lms(X),c,512,512); d=xy-T(M[0][:,:2]); e=np.linalg.norm(M[0][33,:2]-M[0][263,:2]); n=d.norm(dim=1,keepdim=True); d=d*(.12*e/n.clamp(min=.12*e)); out.append(k*d+(1-k)*(old[j] if old else 0))
    return out

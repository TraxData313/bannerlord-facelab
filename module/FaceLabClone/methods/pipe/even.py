"""1 even skin out of photos in different light. Broad tone: put together from the DIFFERENCES between neighbouring spots inside each photo, so the border between 2 photos can't show; photos that disagree (strand, cast shadow, shine) are outvoted. Fine detail: from the sharpest photo that agrees."""
from fit import *; from switches import on; import cv2; from scipy.spatial import cKDTree; import scipy.sparse as sp, scipy.sparse.linalg as sl
def flipped(ph):
    """pairs of photos that are the same picture turned round: they are 1 witness, not 2"""
    g=[cv2.resize(p['rgb'],(96,96),interpolation=cv2.INTER_AREA).astype(float).mean(-1) for p in ph]; c=lambda a,b:np.corrcoef(a.ravel(),b.ravel())[0,1]; return {(i,j) for i in range(len(g)) for j in range(i+1,len(g)) if max(c(g[i],g[j]),c(g[i],g[j][:,::-1]))>.93}
def ramp_(x,a_,b_): t=np.clip((x-a_)/(b_-a_),0,1); return t*t*(3-2*t)
PERSON=[0.]
def gpu(a): return torch.as_tensor(a,device=dev)      # to the graphics card, with the precision it has
def np_(t): return t.cpu().numpy()
def different_light(m,obs,P):
    """were the photos taken in different light? The colour of plain skin (not how bright it is) as each photo shows it, before any light is taken out. Photos of 1 session agree within 0.07 even on strongly folded faces, photos from different places differ by 0.13 to 0.7. Brightness doesn't tell: deep folds look like disagreement there"""
    q=P.cpu().numpy()[::5]; d=np.minimum.reduce([cKDTree(m.lb[r]).query(q,workers=-1)[0]-a for r,a in((BROW,.010),(EYES,.013),(LIPS,.0085))]); t=[]
    for c_,W_,N,i in obs:
        k=(d>0)&(W_.cpu().numpy()[::5]>.15)
        if k.sum()>300: x=np.median(np.log(c_.cpu().numpy()[::5][k]),0); t.append(x-x.mean())
    return float((np.max(t,0)-np.min(t,0)).max()) if len(t)>1 else 0.
BEARD=[None]; WING=[0.]
def wing(m,obs,Pn,log):
    """0..1: does the person wear eyeliner drawn out past the outer corner of the eye? A very dark line 6 mm outside the corner in EVERY photo that shows the spot, at least 2 looks. Lashes and folds reach that far in 1 photo, not in all: the lightest look is at most 1.7 darker than the skin there, a drawn wing 5"""
    UP=int(np.argmax(np.abs(m.lb[152]-m.lb[168]))); up=1 if m.lb[168][UP]>m.lb[152][UP] else -1; gx,gy=np.meshgrid(np.arange(.0,.0145,.0005),np.arange(-.010,.0125,.0005)); see=[]; near={}
    for c_,W_,N,i in obs:
        x=torch.log(c_).cpu().numpy().mean(1); w=W_.cpu().numpy()
        for cn in(33,263):
            if cn in near: a,u,k=near[cn]
            else: c0=m.lb[cn]; a=(Pn[:,0]-c0[0])*np.sign(c0[0]); u=(Pn[:,UP]-c0[UP])*up; k=np.where((a>-.001)&(a<.016)&(np.abs(u)<.016)&(np.linalg.norm(Pn-c0,axis=1)<.025))[0]; near[cn]=a,u,k
            if len(k)<50: continue
            j=cKDTree(np.c_[a[k],u[k]]).query(np.c_[gx.ravel(),gy.ravel()],k=4)[1]; v=x[k][j].mean(1).reshape(gx.shape); v=np.where(w[k][j].mean(1).reshape(gx.shape)>.02,v,np.nan)
            if np.isfinite(v[8:36]).mean()<.6 or not np.isfinite(v[12:36,12:14]).any(): continue
            see.append(float(np.nanmin(v[12:36,12:14])-np.nanmedian(v[:,14:])))
    r=float(ramp_(-max(see),2.,3.5)) if len(see)>1 else 0.; log('eyeliner wing: darkness 6 mm outside the eye corner',np.round(see,2).tolist(),'-> %.2f'%r); return r
def side_light(c_,W_,g_,dL,i,log):
    """how much of the photo's light has to be taken out of the mouth: the share (0.2 to 1) that leaves the skin right around the lips evenly bright and evenly coloured. A mouth half in shadow needs all of it; where the light was guessed too strong at the edge of the face, little"""
    w=W_.cpu().numpy(); q=np.where((dL>.0055)&(dL<.016)&(w>.06))[0][::3]
    if len(q)<200: return .2*np.eye(3)
    y=torch.log(c_).cpu().numpy()[q]; g=g_[q]; ww=w[q][:,None]; ww=ww/ww.sum(); f=lambda v:v-(v*ww).sum(0); yl,gl=f(y.mean(1,keepdims=True)),f(g.mean(1,keepdims=True)); yc,gc=f(y-y.mean(1,keepdims=True)),f(g-g.mean(1,keepdims=True))
    al=float((ww*yl*gl).sum()/((ww*gl**2).sum()+1e-4)); ac=float((ww*yc*gc).sum()/((ww*gc**2).sum()+1e-4)); log('photo',i+1,'light on the mouth: brightness %.2f, colour %.2f'%(al,ac)); al,ac=np.clip([al,ac],.2,1); M=np.full((3,3),1/3); return al*M+ac*(np.eye(3)-M)
def beard(m,LY,Pn,log):
    """where the person has a beard or moustache (0..1): the skin around the mouth is much darker than the cheeks in EVERY photo that shows it. A cast shadow or a stain is in 1 photo, a beard is in all of them. In plain faces the lightest photo is at most 0.2 darker there, in a short dark beard 0.6 to 1.3"""
    UP=int(np.argmax(np.abs(m.lb[152]-m.lb[168]))); h=Pn[:,UP]; lb=m.lb; nose=lb[2][UP]; eye=lb[EYES][:,UP].min(); lip=lb[LIPS][:,UP]; chin=lb[152][UP]; wd=np.abs(Pn[:,0]); dz=lambda r:cKDTree(lb[r]).query(Pn,workers=-1)[0]; dL,dE=dz(LIPS),dz(EYES)
    cheek=(dE>.013)&(h<eye-.012)&(h>nose)&(wd>.022)&(wd<.052); low=(h<nose+.004)&(dL>.0045); zone={'chin':(dL>.007)&(h<lip.min()-.008)&(h>chin)&(wd<.022),'moustache':(dL>.0055)&(h<nose-.002)&(h>lip.max()-.004)&(wd<np.abs(lb[LIPS][:,0]).max())&(np.linalg.norm(Pn-lb[[98,327,2,94]].mean(0),axis=1)>.010)}
    ds=[]; at={k:[] for k in zone}
    for x,w,r,mi in LY[::2]:
        ck=cheek&(w>.08)
        if ck.sum()<300: continue
        y=x.mean(1)-np.median(x[ck].mean(1)); ds.append((y,w))
        for k,z in zone.items():
            q=z&(w>.08)
            if q.sum()>200: at[k].append(float(np.median(y[q])))
    dark={k:(max(v) if v else 0.) for k,v in at.items()}; who=float(max(ramp_(-dark['chin'],.35,.55),ramp_(-dark['moustache'],.45,.65))); log('beard: lightest photo of the chin %.2f, moustache %.2f against the cheeks -> %.2f'%(dark['chin'],dark['moustache'],who))
    if who<=0 or not ds: return np.zeros(len(Pn))
    top=np.full(len(Pn),-9.); seen=np.zeros(len(Pn)); g=.0015*np.round(Pn/.0015); _,iv=np.unique(np.round(Pn/.0015).astype(int),axis=0,return_inverse=True); iv=iv.ravel(); n=iv.max()+1; C=np.stack([np.bincount(iv,Pn[:,k],n) for k in range(3)],1)/np.bincount(iv,minlength=n)[:,None]
    B=np.zeros(n)-9.; S=np.zeros(n)
    for y,w in ds: v=np.bincount(iv,w,n); a=np.bincount(iv,w*y,n)/(v+1e-9); ok=v/np.bincount(iv,minlength=n)>.06; B=np.where(ok,np.maximum(B,a),B); S=np.maximum(S,ok)
    b=ramp_(-B,.22,.45)*S; lowc=np.bincount(iv,low.astype(float),n)/np.bincount(iv,minlength=n); b=b*lowc; k=S*lowc>.5
    if k.sum()<50: return np.zeros(len(Pn))
    d,j=cKDTree(C).query(C,k=120,workers=-1); w=np.exp(-(d/.006)**2)*(k[j]+1e-6); b=(b[j]*w).sum(1)/w.sum(1); b=ramp_(b,.15,.5)      # closed and soft: hairs with skin between them are 1 beard
    d,j=cKDTree(C).query(Pn,k=6,workers=-1); w=np.exp(-(d/.0015)**2)+1e-9; b=(b[j]*w).sum(1)/w.sum(1); mouth=np.clip((.013-dL)/.004,0,1); return who*np.maximum(b,mouth)      # the mouth inside a beard stays with it
def calm_grain(Pn,LY,k,free,dB,name,log):
    """film grain of 1 photo, measured on plain skin: spots smaller than half a millimetre are smoothed where they are no stronger than the grain; lashes, brow hairs and moles are stronger and stay"""
    x,w,r,_=LY[k]; b=np.where(w>.01)[0]; pl=b[free[b]>.004]
    if len(pl)<2000: return x,w,r,False,0.
    pl=pl[::7]; tr=cKDTree(Pn[pl]); q=pl[::max(1,len(pl)//8000)]; j=tr.query(Pn[q],k=30,workers=-1)[1]; l=x.mean(1); gr=float(np.median(np.abs(l[q]-l[pl[j]].mean(1)))*1.48)
    if gr<.045: return x,w,r,False,gr
    x=x.copy(); j=cKDTree(Pn[b]).query(Pn[b],k=60,workers=-1); h0=np.exp(-(j[0]/.0006)**2).astype(np.float32); sg=gpu(gr*(1+1.2*np.clip((dB[b]-.004)/.004,0,1)))[:,None]; h0,nb=gpu(h0),gpu(j[1])
    for it in range(2):
        y=gpu(x[b].astype(np.float32)); l=y.mean(1); o=[]
        for z in torch.arange(len(b),device=dev).split(400000): h=h0[z]*torch.exp(-((l[nb[z]]-l[z,None])/sg[z])**2); h/=h.sum(1,keepdim=True); o.append((y[nb[z]]*h[...,None]).sum(1))
        x[b]=np_(torch.cat(o))
    log('photo',name,'grain %.3f, smoothed'%gr); return x,w,r,False,gr
def even(m,ph,obs,La,P,sh,col0,cov0,log=print):
    dl_=different_light(m,obs,P); person=float(ramp_(dl_,.08,.13)); PERSON[0]=person; log('light of the photos differs by %.2f -> even skin counts %.2f'%(dl_,person))
    if person<=0: return col0,cov0      # 1 session, 1 light: the standard painting is right
    Pn=P.cpu().numpy(); UP=int(np.argmax(np.abs(m.lb[152]-m.lb[168]))); assert m.lb[168][UP]>m.lb[152][UP]; q=np.unique(np.round(Pn/.0035).astype(int),axis=0,return_index=True)[1]; Q=Pn[q]; n=len(Q); dd,ii=cKDTree(Q).query(Pn,k=6,workers=-1); g=np.exp(-(dd/.0035)**2)+1e-7; gi=g/g.sum(1,keepdims=True)
    dz=lambda r:cKDTree(m.lb[r]).query(Pn,workers=-1)[0]; dB,dE,dL=dz(BROW),dz(EYES),dz(LIPS); dN=np.linalg.norm(Pn-m.lb[[98,327,2,94]].mean(0),axis=1); skin=((dB>.010)&(dE>.013)&(dL>.0085)&(dN>.012)).astype(np.float32); free=np.minimum.reduce([dB-.010,dE-.013,dL-.0085,dN-.012])
    d,tw=cKDTree(Pn).query(Pn*[-1,1,1],workers=-1); tw_ok=(d<.004).astype(np.float32); twins=flipped(ph); lone=np.ones(len(obs)); ids=[o[3] for o in obs]
    for a,b in twins:
        if a in ids and b in ids: lone[ids.index(b)]=.5; lone[ids.index(a)]=.5; log('photos',a+1,'and',b+1,'are the same picture, counted once')
    GR=[]; LY=[]      # (log colour without the photo's light, weight, sharpness, mirrored)
    for (c_,W_,N,i),l,s in zip(obs,La,lone):
        g_=(sh(N)@l).cpu().numpy(); lz=np.clip((.0085-dL)/.003,0,1); g_=g_ if lz.max()<=0 else g_-lz[:,None]*((g_-(g_*lz[:,None]).sum(0)/lz.sum())@(np.eye(3)-side_light(c_,W_,g_,dL,i,log) if on('mouth') else .8*np.eye(3))); x=torch.log(c_).cpu().numpy()-g_; w=W_.cpu().numpy()*s; r=min(1.,1/ph[i]['scale'])**1.5; LY+=[(x,w,r,False),(x[tw],w[tw]*tw_ok*.45,r,True)]
    BEARD[0]=Bd=beard(m,LY,Pn,log) if on('beard') else np.zeros(len(Pn))
    LY=[calm_grain(Pn,LY,k,free,dB,ids[k//2]+1,log) if k%2==0 else None for k in range(len(LY))] if True else LY
    for k in range(0,len(LY),2): x,w,r,_,gr=LY[k]; LY[k]=(x,w,r,False); LY[k+1]=(x[tw],w[tw]*tw_ok*.45,r,True); GR.append(gr)
    A=sp.csr_matrix((g.ravel(),(ii.ravel(),np.repeat(np.arange(len(Pn)),6))),shape=(n,len(Pn))); tot=np.asarray(A.sum(1)).ravel()+1e-9; L=[];WN=[]; ii_,gi_=gpu(ii),gpu(gi); fine=lambda f:(f[ii_]*(gi_[...,None] if f.ndim>1 else gi_)).sum(1); g2=gpu(g); at=ii_.reshape(-1)
    def down(v): v=gpu(v).to(g2.dtype); q=(g2[...,None]*v[:,None]).reshape(-1,v.shape[1]) if v.ndim>1 else (g2*v[:,None]).reshape(-1); return np_(torch.zeros((n,)+q.shape[1:],dtype=q.dtype,device=dev).index_add_(0,at,q))      # A@v
    for x,w,r,mi in LY:
        v=w*skin; s=down(v); WN.append(s/tot); y=down(gpu(x)*gpu(v)[:,None])/(s[:,None]+1e-9)
        k=s/tot>.01; 
        if (~k).any() and k.sum()>20: e,j=cKDTree(Q[k]).query(Q[~k],k=12,workers=-1); h=1/(e+.002)**2; h/=h.sum(1,keepdims=True); y[~k]=(y[k][j]*h[...,None]).sum(1)      # brows, eyes, lips: the tone of the skin around them
        L.append(y)
    L=np.stack(L); WN=np.stack(WN); _,nb=cKDTree(Q).query(Q,k=9,workers=-1); a=np.repeat(np.arange(n),8); b=nb[:,1:].ravel(); G=L[:,a]-L[:,b]; we=np.minimum(WN[:,a],WN[:,b])/(np.minimum(WN[:,a],WN[:,b]).max(0)+.02); D=sp.csr_matrix((np.r_[np.ones(len(a)),-np.ones(len(a))],(np.r_[np.arange(len(a))]*1 if False else np.r_[np.arange(len(a)),np.arange(len(a))],np.r_[a,b])),shape=(len(a),n))
    cw=WN/(WN.sum(0)+1e-6); md=np.stack([np.median(L[k][WN[k]>.1],0) if (WN[k]>.1).sum()>30 else np.zeros(3) for k in range(len(L))]); ref=(L*cw[...,None]).sum(0); cov=np.clip(WN.sum(0)/.1,0,1); u=ref.copy(); big=np.median(ref[cov>.5],0)
    for it in range(25):
        du=u[a]-u[b]; r2=((G-du)**2).sum(-1); rob=we/(1+r2/.02**2)      # a photo that jumps where the others don't loses here
        zero=.10/(1+(du**2).sum(-1)/.05**2)+.02; den=rob.sum(0)+zero; t=(rob[...,None]*G).sum(0)/den[:,None]; Lh=D.T@sp.diags(den)@D+sp.diags(.004*cov+1e-5); rhs=D.T@(den[:,None]*t)+(.004*cov+1e-5)[:,None]*(ref*cov[:,None]+big*(1-cov)[:,None]); un=sl.splu(Lh.tocsc(),permc_spec='MMD_AT_PLUS_A',diag_pivot_thresh=0.,options=dict(SymmetricMode=True)).solve(np.asarray(rhs)); dl=np.abs(un-u).max(); u=un
        if dl<.002: break
    # how far each photo is from the common tone, beyond its slow drift
    e,j=cKDTree(Q).query(Q,k=min(400,n),workers=-1); e_,j_=gpu(e),gpu(j); h=torch.exp(-(e_/.03)**2); W2=[]; 
    for k in range(len(LY)):
        f=L[k]-u; v=h*gpu(WN[k])[j_]+1e-9; s=np_((gpu(f)[j_]*v[...,None]).sum(1)/v.sum(1,keepdim=True)); W2.append(1/(1+(np.linalg.norm(f-s,axis=1)/.16)**4))
    U=np_(fine(gpu(u))); lum=[]; Ds=[]; ws=[]; fr=gpu(np.clip(free/.003+1,0,1))
    for k,(x,w,r,mi) in enumerate(LY): D_=gpu(x)-fine(gpu(L[k])); ag=fine(gpu(W2[k])); ag=1-(1-ag)*fr; Ds.append(np_(D_)); ws.append(np_(gpu(w)*ag)); lum.append(np_(D_.mean(1)))
    lum=np.stack(lum); ws=np.stack(ws); med=[]
    for z in range(0,lum.shape[1],500000): l_,o=gpu(lum[:,z:z+500000]).sort(0); cs=gpu(ws[:,z:z+500000]).gather(0,o).cumsum(0); med.append(np_(l_.gather(0,(cs<cs[-1]*.5).sum(0).clamp(0,len(lum)-1)[None])[0]))
    med=np.concatenate(med)
    # how good each photo is: grain of its plain skin, how far its light is from the common tone, and per feature how much of it the photo sees
    pl=np.where(free>.004)[0][::7]; fn=[]; bad=[]; near=cKDTree(Pn[pl]).query(Pn[pl],k=30,workers=-1)[1]
    for k,(x,w,r,mi) in enumerate(LY[::2]): z=w[pl]>.15; q=Ds[2*k][pl].mean(1); hi=(q-q[near].mean(1))[z]; fn.append(np.median(np.abs(hi))*1.48 if z.sum()>200 else 9.); e2=np.linalg.norm(L[2*k]-u-np.median((L[2*k]-u)[WN[2*k]>.1],0),axis=1) if (WN[2*k]>.1).sum()>30 else np.full(n,9.); bad.append(float(np.sqrt((e2[WN[2*k]>.1]**2).mean())) if (WN[2*k]>.1).sum()>30 else 9.)
    ok=[min(1.,.045/max(f,g_))**2*(1/(1+(b_/.14)**2)) for f,g_,b_ in zip(fn,GR,bad)]; log('photo quality:',[f'{ids[k]+1}: sharp {LY[2*k][2]:.2f} grain {fn[k]:.3f} light off {bad[k]:.2f} -> {ok[k]:.2f}' for k in range(len(ok))])
    # 1 look per feature: both brows from the same photo, both eyes too, lips and nose from 1. A side that photo hardly sees takes its own other side, mirrored
    ZF=[]; nl=len(LY); fk=np.repeat(np.array(ok,np.float32),2)[:,None]*np.ones(len(Pn),np.float32); names=['eyes','brows','lips','nose']
    for nm,dd_,rad in zip(names,(dE,dB,dL,dN),(.015,.012,.012,.014)):
        z=np.clip((rad-dd_)/.005,0,1); own=z>.6
        if nm=='brows': ey=np.where(Pn[:,0]>0,1,-1); up=np.zeros(len(Pn)); Ee=m.lb[EYES]; tops=[np.sort(Ee[Ee[:,0]*q>0][:,UP])[-3:].mean() for q in(1,-1)]; h_=Pn[:,UP]-np.where(ey>0,tops[0],tops[1]); z=np.maximum(z,np.clip((h_-.0025)/.003,0,1)*np.clip((.016-dE)/.004,0,1))      # the skin between lid and brow goes with the brow, or a second brow from the eye photo shows there
        sides=[(Pn[:,0]*q>0)&own for q in(1,-1)]; cv_=np.array([[np.minimum(ws[k][c]/(.12*(.45 if k%2 else 1)),1).mean() for c in sides] for k in range(nl)])
        sc=[]; use=[]
        for k in range(nl//2):
            pick=[2*k if cv_[2*k][q]>=.75*max(cv_[2*k+1][q],1e-6) else 2*k+1 for q in(0,1)]; use.append(pick); sc.append(np.prod([cv_[pick[q]][q]**(1 if nm=='brows' else 2)*(1. if pick[q]%2==0 else .85) for q in(0,1)])*LY[2*k][2]*ok[k])
        b=int(np.argmax(sc)); log(nm,'from photo',ids[b]+1,'mirrored side:',[pk%2==1 for pk in use[b]],'scores',np.round(np.array(sc)/max(max(sc),1e-9),2).tolist())
        for k in range(nl):
            t=np.zeros(len(Pn),np.float32)+.04
            for q,sg in((0,1),(1,-1)): t[(Pn[:,0]*sg>0)]=1. if use[b][q]==k else .30*sc[k//2]/max(sc[b],1e-9)*(1 if k%2==0 else .5)+.02
            fk[k]=fk[k]*(1-z)+t*z
    fz=np.clip(free/.003,0,1); out=np.zeros_like(Pn,dtype=np.float32); den=np.zeros(len(Pn)); seen=np.zeros(len(Pn)); pores=np.median([f for f,l in zip(fn,LY[::2]) if f<9 and l[2]>.9] or [f for f in fn if f<9] or [.03]); full=np.zeros(len(Pn)); direct=(ws[::2]*np.minimum(fk[::2]/np.maximum(fk.max(0),1e-6),1)).max(0); bk=max(ok)      # a poor photo doesn't keep the mirrored good one out
    fz_,med_,dir_,nb_,tot_=gpu(fz),gpu(med),gpu(direct),gpu(nb),gpu(tot); out,den,seen,full=(gpu(x) for x in(out,den,seen,full))
    def soft(v): a=gpu(down(v))/tot_; a=a[nb_].min(1)[0]; return fine(a)+.002*v      # photos hand over softly, never along the outline of a strand
    for k,(x,w,r,mi) in enumerate(LY):
        odd=((gpu(lum[k])-med_).abs()-.10).div(.15).clamp(0,1)*fz_; s=gpu(ws[k])*(1-.97*odd); seen=torch.maximum(seen,s); f=fn[k//2]; fk_=gpu(fk[k]); D_=gpu(Ds[k])*(1-(1-float(np.clip(1.5*pores/f,.3,1)))*fz_)[:,None]; c_=D_.mean(1,keepdim=True); D_=c_+(D_-c_)*min(1.,ok[k//2]/(.6*bk))**1.5; blue=(D_[:,2]-D_[:,0]-.05).clamp(min=0)*.85; D_[:,2]-=blue*.6; D_[:,0]+=blue*.4; D_=D_-((D_.mean(1)-.04).clamp(min=0)*.65*(1-fz_))[:,None]      # no blue shine on lids, no white patches round the brows; noise of a grainy photo; colours of a photo in odd light count less than its light and dark
        if mi: s=s*torch.maximum((1-dir_/.10).clamp(0,1),(fk_>.6)*2.2); lo=D_.mean(1).clamp(min=-.07)-D_.mean(1); D_=D_+(lo*fz_)[:,None]      # moles and scars stay on their own side
        s=soft(s); full=torch.maximum(full,s); s=(s*r*fk_.clamp(min=.02))**4+1e-14*(not mi); out+=(D_*s[:,None]).float(); den+=s
    out,den,seen,full=(np_(x) for x in(out,den,seen,full))
    out=U+out/den[:,None]*(np.clip(seen/.02,0,1)*(1-fz)+np.clip((full-.02)/.08,0,1)*fz)[:,None]; new=out
    # keep the standard painting wherever it is already right: only broad stains, foreign colours and what the photos themselves don't show get replaced
    ramp=lambda x,a_,b_:(lambda t:t*t*(3-2*t))(np.clip((x-a_)/(b_-a_),0,1)); c0=col0.cpu().numpy(); w0=cov0.cpu().numpy(); v=np.clip(w0/.12,0,1)*skin; sv=down(v); low0=down(c0*v[:,None])/(sv[:,None]+1e-9); kn=sv/tot>.15
    def wide(f_,ok_,r_=.012): h=torch.exp(-(e_/r_)**2)*gpu(ok_)[j_]+1e-9; f_=gpu(f_); return np_(((f_[j_]*(h[...,None] if f_.ndim>1 else h)).sum(1))/(h.sum(1,keepdim=True) if f_.ndim>1 else h.sum(1)))
    df=low0-u; df=df-np.median(df[kn],0); df[~kn]=0; wd=np.abs(wide(df,kn.astype(float))).max(1); hp=lambda f_,ok_:f_-wide(f_,ok_); H0=hp(low0*kn[:,None],kn.astype(float)); HL=np.stack([hp(L[k],WN[k]+1e-6) for k in range(len(L))]); wk=WN*(WN>.03)+1e-9; od=np.argsort(HL,0); cw_=np.cumsum(np.take_along_axis(np.repeat(wk[...,None],3,2),od,0),0); pos=(cw_<cw_[-1:]*.5).sum(0).clip(0,len(L)-1); HM=np.take_along_axis(np.take_along_axis(HL,od,0),pos[None],0)[0]
    nr_=H0-HM; ch=np.abs(nr_-nr_.mean(1,keepdims=True)).max(1); gs=np.maximum.reduce([ramp(wd,.05,.15),ramp(ch,.05,.13),ramp(np.abs(nr_.mean(1)),.09,.22)]); gs[~kn]=0; gs=np.maximum(gs,gs[nb].max(1)); gs=wide(gs,np.ones(n),.006); cor=wide(gs[:,None]*(u-low0+np.median((low0-u)[kn],0))*kn[:,None],kn.astype(float),.010)
    u0=np.median((low0-u)[kn],0); new=new+u0; Gs=np_(fine(gpu(gs))); Sc=np_(fine(gpu(cor))); Gf=np.zeros(len(Pn)); zz=np.zeros(len(Pn))+1e-9
    raw=[]; 
    for k in range(0,nl,2): w_=ws[k]; s_=down(w_); raw.append((down(gpu(Ds[k])*gpu(w_)[:,None])/(s_[:,None]+1e-9),s_/tot))
    for nm,dd_,rad in zip(('eyes','brows','lips','nose'),(dE,dB,dL,dN),(.015,.012,.012,.014)):
        z=np.clip((rad-dd_)/.005,0,1); zn=down(z)/tot; num=den_=0.
        for a_ in range(len(raw)):
            for b_ in range(a_): pw=np.minimum(raw[a_][1],raw[b_][1])*zn; num+=(np.abs(raw[a_][0]-raw[b_][0]).max(1)*pw).sum(); den_+=pw.sum()
        # how far the standard painting is from every single photo there: a mix that looks like none of them is broken
        m0=down((c0-u0-U)*w0[:,None])/(down(w0)[:,None]+1e-9); far=[(np.abs(m0-q_).max(1)*w_*zn).sum()/((w_*zn).sum()+1e-9) if (w_*zn).sum()>.35*(np.max([r_[1] for r_ in raw],0)*zn).sum() else 9. for q_,w_ in raw]
        own=z>.6; y=c0.mean(1); cr=[]
        for k in range(0,nl,2):
            q_=own&(LY[k][1]>.06)&(w0>.06)
            if q_.sum()>.4*own.sum(): cr.append(float(np.corrcoef(LY[k][0][q_].mean(1),y[q_])[0,1]))
        gf=float(ramp_(1-max(cr),.06,.11)) if cr else 1.; gf=1. if nm=='lips' and on('mouth') else gf; log('   ',nm,'standard painting is like its nearest photo: %s -> new one counts %.2f'%('%.2f'%max(cr) if cr else 'no photo shows it whole',gf)); Gf+=z*gf; zz+=z
    Gf/=zz; ft=np.clip(zz,0,1); G_=Gs*(1-ft)+Gf*ft; G_=np.maximum(G_,1-ramp(w0,.01,.06)); WING[0]=wing(m,obs,Pn,log) if on('liner') else 0.; keep=(1-Bd)*(1-WING[0]*np.clip((.020-dE)/.006,0,1)); G_=G_*person*keep; base_=c0+Sc*(ft*keep)[:,None]; sn=np.maximum(seen,w0); Gc=np.where(keep<1,G_*sn/(G_*sn+(1-G_)*w0+1e-6),G_); out=base_*(1-Gc[:,None])+new*Gc[:,None]; seen=w0*(1-G_)+np.maximum(seen,w0)*G_; log('changed skin: %.0f%% of what the photos show'%(100*G_[w0>.1].mean()))
    log('even skin: nodes',n,'rounds',it+1,'layers',len(LY)); return T(out.astype(np.float32)),T(seen.astype(np.float32))

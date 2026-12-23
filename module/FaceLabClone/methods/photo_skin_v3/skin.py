"""final skin maps of a person: 2048 colour (lighting removed, gaps from vanilla), bump without the vanilla face. usage: skin.py who tag"""
from bake import *; from PIL import Image
VT={'female':'head_female_a','male':'head_male_a'}
def srgb(x): return np.clip(x,0,1)**(1/2.2)
def bump(sex,S=1024):
    n=np.array(Image.open(f'{PREP}/tex/{VT[sex]}_n.png').convert('RGB').resize((S,S),Image.LANCZOS)).astype(np.float32)[...,:2]/255*2-1; hi=n-cv2.GaussianBlur(n,(0,0),5); amp=cv2.GaussianBlur(np.abs(hi).sum(-1),(0,0),8); lim=np.quantile(amp,.6); hi*=np.minimum(1,lim/np.maximum(amp,1e-4))[...,None]; print('bump strength before',hi.std().round(4)); hi*=min(1,.022/hi.std()); hi=np.clip(hi,-.08,.08); rng=np.random.default_rng(0); q=cv2.GaussianBlur(rng.normal(size=(S,S)).astype(np.float32),(0,0),1.1); q/=q.std(); gx,gy=np.gradient(q)[1],np.gradient(q)[0]; hi+=np.stack([gx,gy],-1)*.018
    out=np.full((S,S,3),255,np.uint8); out[...,:2]=np.clip((hi+1)*127.5,0,255).round(); return out
def calm_lids(m,Pn,out):
    """upper lids: lash strokes of a photo land in pieces above the lid of the mesh, which has its own lashes. Hard dark bits go to the eye shadow colour around them; the shadow itself, the line right at the lid edge and the wing beyond the corner stay"""
    from scipy.spatial import cKDTree
    dB=cKDTree(m.lb[BROW]).query(Pn,workers=-1)[0]
    for ring in(EYES[:16],EYES[16:]):
        R=m.lb[ring]; d=cKDTree(R).query(Pn,workers=-1)[0]; x0,x1=np.sort(R[:,0])[[0,-1]]; o=np.argsort(R[:,0]); up=np.array([R[np.abs(R[:,0]-x)<.004][:,2].max() if (np.abs(R[:,0]-x)<.004).any() else R[:,2].mean() for x in np.linspace(x0,x1,24)]); top=np.interp(Pn[:,0],np.linspace(x0,x1,24),up)
        b=np.where((d<.013)&(dB>.0045)&(Pn[:,0]>x0-.001)&(Pn[:,0]<x1+.001)&(Pn[:,2]>top-.0015))[0]
        if len(b)<200: continue
        l=out[T(b,torch.long)].cpu().numpy(); lu=l.mean(1); q=b[(lu>np.quantile(lu,.35))&(lu<np.quantile(lu,.97))][::3]; dd,ii=cKDTree(Pn[q]).query(Pn[b],k=min(200,len(q)),workers=-1); w=np.exp(-((dd-dd[:,:1])/.003)**2)+1e-9; w/=w.sum(1,keepdims=True); own=(out[T(q[ii],torch.long)].cpu().numpy()*w[...,None]).sum(1); f=lambda x,a,c:np.clip((x-a)/(c-a),0,1)
        k=.92*f(own.mean(1)-lu,.15,.45)*f(.013-d[b],0,.003)*f(dB[b],.0045,.007)*f(np.minimum(Pn[b,0]-x0,x1-Pn[b,0]),-.001,.0015)*(.35+.65*f(Pn[b,2]-top[b],.0012,.0028)); out[T(b,torch.long)]=T(l+(own-l)*k[:,None])
    return out
def lid_edge(m,Pn,out):
    """the lid has a thickness: a narrow band between the lashes and the eyeball. It is moist and pink in life and dark in the game's own skin, never plain light skin"""
    from scipy.spatial import cKDTree
    from collections import Counter
    F=m.F.cpu().numpy(); X=m.P.cpu().numpy(); q=Counter(tuple(sorted(e)) for t in F.tolist() for e in((t[0],t[1]),(t[1],t[2]),(t[2],t[0]))); ed=np.array([e for e,k in q.items() if k==1])
    fn=np.cross(X[F[:,1]]-X[F[:,0]],X[F[:,2]]-X[F[:,0]]); N=np.zeros_like(X)
    for c in range(3): np.add.at(N,F[:,c],fn)
    N/=np.linalg.norm(N,axis=1,keepdims=True)+1e-12; N*=np.sign((N[:,1]*(X[:,1]-X[:,1].mean())).sum()); f=lambda x,a,c:np.clip((x-a)/(c-a),0,1)
    for ring in(EYES[:16],EYES[16:]):
        R=m.lb[ring]; mid=R.mean(0); e=ed[np.linalg.norm(X[ed].mean(1)-mid,axis=1)<.022]
        if len(e)<8: continue
        line=np.concatenate([X[e[:,0]]*(1-t)+X[e[:,1]]*t for t in np.linspace(0,1,8)]); b=np.where(np.linalg.norm(Pn-mid,axis=1)<.024)[0]; d,i=cKDTree(line).query(Pn[b],workers=-1)
        up=np.sign(line[i][:,2]-line[:,2].mean()); dn,j=cKDTree(X).query(Pn[b],k=3,workers=-1); w=1/(dn+1e-5); w/=w.sum(1,keepdims=True); nz=(N[j,2]*w).sum(1)*-up      # the band looks into the opening
        k=f(nz,.25,.6)*(1-f(d,.0025,.0045)); k=np.maximum(k,1-f(d,.0003,.0010)); tone=np.log(np.where(up[:,None]>0,[[.42,.28,.27]],[[.60,.40,.38]])); ii=T(b,torch.long); out[ii]=out[ii]+T(tone*k[:,None])
    return out
def calm_shine(m,Pn,full,wt):
    """plain skin only: what is brighter than the skin around it is a reflection, and strong wide colour blotches are light, not skin. Lips, eyes and brows are left alone"""
    from scipy.spatial import cKDTree
    d=np.minimum.reduce([cKDTree(m.lb[q]).query(Pn,workers=-1)[0]-a for q,a in((BROW,.005),(EYES,.010),(LIPS,.003))]); z=T(np.clip(d/.006,0,1)); g=np.where((wt.cpu().numpy()>.6)&(d>0))[0]
    if len(g)<3000: return full
    W_=wt[:,None]; full=full/W_.clamp(min=1e-3)      # until here the colours carry their weight
    s=g[::max(1,len(g)//12000)]; tr=cKDTree(Pn[s]); c=full[T(s,torch.long)].cpu().numpy(); md=np.median(c,0); lu=c.mean(1)
    q=np.arange(0,len(Pn),6); dd,ii=tr.query(Pn[q],k=400,workers=-1); w=np.exp(-(dd/.012)**2)+1e-9; w/=w.sum(1,keepdims=True); L=(np.sort(lu[ii],1)[:,160]); ch=((c-lu[:,None])[ii]*w[...,None]).sum(1); j,i=cKDTree(Pn[q]).query(Pn,k=6,workers=-1); w6=1/(j+.0008); w6/=w6.sum(1,keepdims=True); L=T((L[i]*w6).sum(1)); ch=T((ch[i]*w6[...,None]).sum(1)); cm=T(md-md.mean())
    w=np.exp(-(dd[:,:90]/.003)**2)+1e-9; w/=w.sum(1,keepdims=True); wide=T(((lu[ii[:,:90]]*w).sum(1)[i]*w6).sum(1))      # the reflection as a whole, not pixel by pixel: that left the darker skin between as brown islands
    lum=full.mean(1); up=torch.minimum((wide-L-.05).clamp(min=0),(lum-L+.15).clamp(min=0)); new=full-(up*.65)[:,None]; sat=(up/.25).clamp(0,1)[:,None]; c0=new-new.mean(1,keepdim=True); c0=c0*(1-.6*sat)+ch*.6*sat; x=ch-cm; c0=c0-.7*(x-x.clamp(-.05,.05));      # a red nose or cheek is hers, only strong blotches go
    return (full+z[:,None]*(new.mean(1,keepdim=True)+c0-full))*W_
def colour(who,tag,use=None,S=2048):
    sex,ph=pickle.load(open(W+f'/photosN_{who}.pkl','rb')); m=Model(sex); r=pickle.load(open(W+f'/fit_{who}{tag}.pkl','rb'))
    for p in ph:                                                     # hair strands and their shadow: stay well clear of anything called hair
        h=(p['seg'][...,1]>.25).astype(np.uint8); e=np.linalg.norm(p['L'][33]-p['L'][263]); p['seg']=p['seg'].copy(); far=cv2.dilate(h,np.ones((3,3)),iterations=int(e*.10))>0
        if on('brow'):
            b=np.zeros_like(h)
            for q in((70,63,105,66,107,55,65,52,53,46),(300,293,334,296,336,285,295,282,283,276)): cv2.fillConvexPoly(b,cv2.convexHull(p['L'][list(q)][:,:2].astype(np.int32)),1)
            far&=~((cv2.dilate(b,np.ones((3,3)),iterations=max(1,int(e*.03)))>0)&(p['seg'][...,3]>.6))
        p['seg'][...,3][far]=0
    tex,C,uvr,base=bake(m,r,ph,S,use=use); yx,t,w=uvr; P=(m.P[m.F[t]]*w[...,None]).sum(1); van=np.array(Image.open(f'{PREP}/tex/{VT[sex]}_d.png').convert('RGB').resize((S,S),Image.LANCZOS)).astype(np.float32)/255; V=T(van**2.2)[yx[:,0],yx[:,1]].clamp(min=1e-3).log(); col=tex[yx[:,0],yx[:,1]]; c=C[yx[:,0],yx[:,1]]
    from scipy.spatial import cKDTree
    Pn=P.cpu().numpy(); sub=np.arange(0,len(Pn),4); d,i=cKDTree(Pn[sub]).query(Pn*[-1,1,1],workers=-1); i=T(sub[i],torch.long); st=lambda x,a,b:((x-a)/(b-a)).clamp(0,1)
    if on('fill'):      # ears: photos see them badly and hair covers them; the game's own ear in the person's tone
        side=m.lb[[234,454]][:,1].mean(); f_=lambda x,a_,b_:np.clip((x-a_)/(b_-a_),0,1); c=c*T(1-f_(np.abs(Pn[:,0]),.064,.069)*(f_(side+.020-Pn[:,1],0,.007) if on('ear') else f_(side+.008-Pn[:,1],0,.006))*f_(Pn[:,2],1.595,1.60)*f_(1.725-Pn[:,2],0,.005))
    a=st(c,.04,.22); mir=st(c[i],.04,.22)*T(d<.004)*(1-a); wt=a+mir; LAST.update(a=a,mir=mir,twin=i); full=a[:,None]*col+mir[:,None]*col[i]
    # low tone of the person carried smoothly into the gaps, fine detail there from the vanilla skin
    if on('shine'): full=calm_shine(m,Pn,full,wt)
    src=wt>.95
    if on('fill'):
        dz=lambda q:cKDTree(m.lb[q]).query(Pn,workers=-1)[0]; dB,dE,dL=dz(BROW),dz(EYES),dz(LIPS); plain=T((dB>.010)&(dE>.013)&(dL>.007))>0; ps=src&plain
        if int(ps.sum())>3000: lu=full.mean(1); md0=lu[ps].median(); src=ps&(lu>md0-.55)&(lu<md0+.6)
    k=torch.nonzero(src)[:,0]; k=k[torch.randperm(len(k),device=dev)[:40000]]; tr=cKDTree(Pn[k.cpu().numpy()]); dd,ii=tr.query(Pn[::8],k=60,workers=-1); ww=1/(dd+.006)**2; ww/=ww.sum(1,keepdims=True); lowk=full[k].cpu().numpy(); sm=(lowk[ii]*ww[...,None]).sum(1); far=np.clip(dd[:,0]/.05,0,1)[:,None]; md=np.median(lowk,0); sm=sm*(1-far)+md*far
    j=cKDTree(Pn[::8]).query(Pn,k=6,workers=-1); w6=1/(j[0]+.0008); w6/=w6.sum(1,keepdims=True); sm=T((sm[j[1]]*w6[...,None]).sum(1)); vb=cv2.GaussianBlur(np.log(np.clip(van**2.2,1e-3,1)),(0,0),S/60); det=(V-T(vb)[yx[:,0],yx[:,1]]).clamp(-.25,.25)
    if on('fill'):      # lids and lips: their own colour from the nearest painted lid or lip, not bare skin
        full1=wt.cpu().numpy()
        for d_,far_,ok in((dE,.013,dB>.004),(dL,.005,np.ones(len(Pn),bool))):
            q=np.where((full1>.95)&(d_<far_)&ok)[0]; near=np.where((d_<far_+.002)&(full1<.999))[0]
            if len(q)<300 or not len(near): continue
            lq=full[T(q,torch.long)].mean(1).cpu().numpy(); q=q[(lq>np.quantile(lq,.25))&(lq<np.quantile(lq,.97))]
            q=q[::3]; dd2,ii2=cKDTree(Pn[q]).query(Pn[near],k=min(240,len(q)),workers=-1); w2=np.exp(-((dd2-dd2[:,:1])/.0035)**2)+1e-9; w2/=w2.sum(1,keepdims=True); own=(full[T(q[ii2],torch.long)]*T(w2)[...,None]).sum(1); z=T(np.clip((far_+.002-d_[near])/(far_*.5),0,1))[:,None]; nr=T(near,torch.long); sm[nr]=sm[nr]*(1-z)+own*z
    out=full+(1-wt)[:,None].clamp(0)*(sm+det)
    if on('lash'): out=calm_lids(m,Pn,out)
    if on('rim'): out=lid_edge(m,Pn,out)
    im=np.zeros((S,S,3),np.float32); im[tuple(yx.cpu().numpy().T)]=torch.exp(out).cpu().numpy(); kn=np.zeros((S,S),np.uint8); kn[tuple(yx.cpu().numpy().T)]=1; im=pad(im,kn); nk=(P[:,2]<1.555)
    if on('neck'):
        from collections import Counter
        fa=m.F.cpu().numpy(); X=m.P.cpu().numpy(); q=Counter(tuple(sorted(e)) for t_ in fa.tolist() for e in((t_[0],t_[1]),(t_[1],t_[2]),(t_[2],t_[0]))); rim=np.array([e for e,k_ in q.items() if k_==1]); rim=rim[X[rim,2].max(1)<X[:,2].min()+.14]; line=np.concatenate([X[rim[:,0]]*(1-f_)+X[rim[:,1]]*f_ for f_ in np.linspace(0,1,12)]); z=T(np.clip(1-(cKDTree(line).query(Pn,workers=-1)[0]-.004)/.03,0,1)); z=(z*z*(3-2*z))[:,None]; e_=torch.exp(out*(1-z)+(V-(V[nk].median(0).values-T(md)))*z); im=np.zeros((S,S,3),np.float32); im[tuple(yx.cpu().numpy().T)]=e_.cpu().numpy(); im=pad(im,kn)
    neck=V[nk].median(0).values.cpu().numpy(); g=np.exp(neck-md); hi=(im*g).reshape(-1,3); im=im*g; im=np.where(im>.8,.8+.2*np.tanh((im-.8)/.2),im)      # person's median tone = vanilla neck tone; the race's skin colour then tints face and body alike
    return m,r,ph,np.clip(im,0,1),np.exp(md)
if __name__=='__main__':
    who,tag=sys.argv[1:3]; m,r,ph,im,md=colour(who,tag); np.savez_compressed(W+f'/skin_{who}{tag}.npz',lin=im.astype(np.float16),tone=md); u8=(srgb(im)*255).astype(np.uint8); Image.fromarray(u8).save(W+f'/skinmap_{who}{tag}.png'); print(who,'photos',r['use'],'median skin tone sRGB',np.round(srgb(md)*255)); Image.fromarray(bump(m.sex)).save(W+f'/bump_{who}.png')
    X0=r['X0'].to(dev); f=[render_tex(m,X0,mkcam(y,0,1.,17),u8,H=600)[0] for y in(0,35,-35,80)]; Image.fromarray(np.vstack([np.hstack(f),np.array(Image.fromarray(np.hstack([u8,cv2.resize(np.array(Image.open(W+f'/bump_{who}.png')),(2048,2048))])).resize((2400,1200)))])).resize((1600,1200)).save(W+f'/skinview_{who}.png')

"""Photo skin on a fitted head: bake into the game head's own UV layout with lighting removed, then render textured."""
from fit import *; import cv2; from PIL import Image; from switches import on
def uvraster(m,S=1024):
    b=m.h.parts['base']; uv=T(b['uv']); FV=T(b['FV'],torch.long); xy=torch.stack([uv[:,0]%1.0001,1-uv[:,1]%1.0001],1)*S; z=torch.ones(len(uv),device=dev); id_,_=raster(xy,z,FV,S,S); yx,t,w=bary(xy,z,FV,id_); return yx,t,w,id_
def samp(img,xy):
    H,Wd=img.shape[:2]; g=torch.stack([(xy[:,0])/Wd*2-1,(xy[:,1])/H*2-1],1)[None,None]; return torch.nn.functional.grid_sample(img.permute(2,0,1)[None],g,mode='bicubic',align_corners=False)[0,:,0].T
def sh(n): x,y,z=n.T; return torch.stack([torch.ones_like(x),x,y,z,x*y,x*z,y*z,x*x-y*y,3*z*z-1],1)
LAST={}      # who painted what, for checking only
def openness(p):
    """how open each eye is in this photo: [person's left, person's right]. Height of the opening against the height of the face, which stay the same when the head turns; the width does not, so an eye seen from the side looked wide open"""
    L=p['L'][:,:2]; c=max(np.linalg.norm(L[168]-L[152]),1e-6)*.27; f=lambda u,d:np.mean([np.linalg.norm(L[x]-L[y]) for x,y in zip(u,d)])/c; return [f((386,385,387),(374,380,373)),f((159,158,160),(145,153,144))]
def dist(A,q,far):
    """distance of every spot to the nearest of these points, looked up only where it can be below far"""
    from scipy.spatial import cKDTree
    A=np.asarray(A); d=np.full(len(q),9.,np.float32); k=np.where(((q>A.min(0)-far)&(q<A.max(0)+far)).all(1))[0]; d[k]=cKDTree(A).query(q[k],workers=-1)[0]; return d
def eyezones(m,P):
    """0..1 per texel around the person's left and right eye with their make-up, not the eyebrow"""
    from scipy.spatial import cKDTree
    q=P.cpu().numpy(); dB=dist(m.lb[BROW],q,.04); out=[]
    for ring in(EYES[16:],EYES[:16]): d=dist(m.lb[ring],q,.03); f=lambda x,a,b:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1)); out.append(T((1-f(d,.016,.026))*f(dB-d,-.004,.004)))
    return out
def one_look(m,ph,obs,P):
    """each eye comes from the photos where it is open; a photo with that eye closed or looking down paints nothing there. Only if no photo shows it open, all may paint"""
    for e,z in enumerate(eyezones(m,P)):
        core=z>.5; sees=[float((o[1]*core).sum()/core.sum())>.12 for o in obs]; op=[openness(ph[o[3]])[e] if s else 0. for o,s in zip(obs,sees)]; best=max(op)
        if best<.17: continue
        for k,(o,a) in enumerate(zip(obs,op)): f=float(np.clip((a/best-.35)/.18,0,1)); obs[k]=(o[0],o[1]*(1-z*(1-f)),*o[2:])
    return obs
def no_lashes(m,obs,P):
    """beside the bridge of the nose, from the inner end of the lids to the middle: seen from the side, the eyelashes stand in front of this skin, and the photo paints them onto it. Skin has 1 brightness, so where a photo is much darker here than another photo that sees the spot well,
    something stands in front of it, and it paints nothing there. Where no other photo sees the spot, the same spot on the other side of the nose is asked, which then fills the gap too. Dark in every photo stays, and so does a wide soft difference: that is light, lashes are small"""
    from scipy.spatial import cKDTree
    q=P.cpu().numpy()
    for cn,low in((133,(55,65,52,53,46)),(362,(285,295,282,283,276))):      # low: the lower edge of the eyebrow, everything stays 2 mm below it
        c=m.lb[cn]; sg=np.sign(c[0]); r=np.linalg.norm(q-c,axis=1); y=m.lb[list(low)]; y=y[np.argsort(y[:,0]*sg)]; under=np.interp(q[:,0]*sg,y[:,0]*sg,y[:,2])-q[:,2]; b=np.where((r<.027)&(q[:,0]*sg>0)&(under>.002))[0]
        if len(b)<200 or len(obs)<2: continue
        i=T(b,torch.long)
        def level(i):      # brightness of these spots in every photo, against the plain skin of the same area
            lu=torch.stack([torch.log(o[0][i]).mean(1) for o in obs]).cpu().numpy(); ok=torch.stack([o[1][i] for o in obs]).cpu().numpy()>.02; x=np.array([l-(np.quantile(l[k],.6) if k.sum()>200 else np.nan) for l,k in zip(lu,ok)]); return np.where(ok&np.isfinite(x),x,-9.)
        z=np.clip((.008-(q[b,0]*sg-c[0]*sg))/.004,0,1)*np.clip((.027-r[b])/.004,0,1)*np.clip((under[b]-.002)/.0015,0,1); g=level(i); far=np.where(np.abs(q-c*[-1,1,1]).max(1)<.03)[0]; e_,n_=cKDTree(q[far]).query(q[b]*[-1,1,1],workers=-1); two=np.where(e_<.002,level(T(far[n_],torch.long)).max(0),-9.); tr=cKDTree(q[b]); d,j=tr.query(q[b],k=150,workers=-1); k_=np.exp(-(d/.0013)**2); s_=np.arange(0,len(b),max(1,len(b)//2500)); wide=cKDTree(q[b][s_]).query_ball_point(q[b][s_],.007); near_=cKDTree(q[b][s_]).query(q[b],workers=-1)[1]
        for k,o in enumerate(obs):
            top=np.delete(g,k,0).max(0); top=np.where(top>-5,top,two); e=np.where((top>-5)&(g[k]>-5),top-g[k],np.nan)
            if np.isfinite(e).sum()<200: continue
            es=e[s_]; md=np.array([np.median(v) if len(v:=es[n][np.isfinite(es[n])])>8 else 0. for n in wide]); e=np.nan_to_num(e-np.clip(md[near_],0,None)); h=np.clip((e-.30)/.15,0,1); h=(h[j]*k_).max(1); h=(h[j]*k_).sum(1)/k_.sum(1)*z*(top>-5); W=o[1].clone(); W[i]=W[i]*T(1-np.clip(h*1.3,0,1)); obs[k]=(o[0],W,*o[2:])
    return obs
def closed(p):
    """is the mouth shut in this photo? the lip points are close together, and there is no dark band between the lips, because the points alone miss a slightly open mouth"""
    L=p['L'][:,:2]; w=np.linalg.norm(L[61]-L[291]); lip=np.zeros(p['rgb'].shape[:2],np.uint8); cv2.fillPoly(lip,[cv2.convexHull(L[LIPS].astype(np.int32))],1); lu=cv2.GaussianBlur((p['rgb']/255.).astype(np.float32)**2.2,(0,0),.7).mean(-1)
    if np.linalg.norm(L[13]-L[14])>=.06*w or not lip.any(): return False
    md=np.median(lu[lip>0]); T_=[]
    for t in np.linspace(.3,.7,15):
        x=L[78,0]*(1-t)+L[308,0]*t; y=np.interp(t,[0,.5,1],[L[78,1],(L[13,1]+L[14,1])/2,L[308,1]]); T_.append((lu[np.arange(int(y-w*.12),int(y+w*.12)+1).clip(0,len(lu)-1),int(np.clip(x,0,lu.shape[1]-1))]<.35*md).sum()/w)
    return bool(np.median(T_)<.04)
def whole(m,ph,obs,P):
    """the lips come whole from the 1 photo that shows them best with the mouth shut, so 2 photos never draw them twice. No such photo: they stay mixed. Where that photo sees nothing, the others still help"""
    q=P.cpu().numpy(); d=dist(m.lb[LIPS],q,.02); t=np.clip((d-.003)/.008,0,1); z=T(1-t*t*(3-2*t)); core=z>.5; n=core.sum()
    sc=[float((o[1]*core).sum()/n)*(float(((o[1]>.06)&core).sum()/n)>=.6)*closed(ph[o[3]]) for o in obs]; b=int(np.argmax(sc))
    if sc[b]<.05: return obs
    has=(obs[b][1]/.12).clamp(0,1); return [o if k==b else (o[0],o[1]*(1-z*has),*o[2:]) for k,o in enumerate(obs)]
def bake(m,r,ph,S=1024,use=None,verbose=True):
    yx,t,w,_=uvraster(m,S); X0=r['X0'].to(dev); obs=[]
    for j,i in enumerate(r['use']):
        if use is not None and i not in use: continue
        p=ph[i]; c={k:v.to(dev) for k,v in r['cams'][j].items()}; X=shapeof(m,X0,r['ex'][j].to(dev)); xy,z,Y=project(X,c,512,512); parts=m.full(X); al=torch.cat([X]+[parts[k] for k in parts if k in('eye','mouth')]); o=[m.F]; n=len(X)
        for k in parts:
            if k in('eye','mouth'): o.append(T(m.h.parts[k]['F'],torch.long)+n); n+=len(parts[k])
        xa,za,_=project(al,c,1024,1024); zb=raster(xa,za,torch.cat(o),1024,1024)[1]
        P=(X[m.F[t]]*w[...,None]).sum(1); q,zq,Yq=project(P,c,512,512); N=torch.nn.functional.normalize((vnorm(X,m.F)[m.F[t]]*w[...,None]).sum(1),dim=1); nc=N@(rodr(c['r'])@R0).T; v=-torch.nn.functional.normalize(Yq,dim=1); cos=(nc*v).sum(1)
        px=(q*2).long().clamp(0,1023); vis=(zq<zb[px[:,1],px[:,0]]+.004)&(cos>.15)&(q>2).all(1)&(q<510).all(1)
        sg=p['seg']; k=((sg[...,3]>.6)).astype(np.uint8); L=p['L']; e=np.linalg.norm(L[33]-L[263]); k=cv2.erode(k,np.ones((3,3)),iterations=max(2,int(e*.035)))
        for rr in(EYES[:16],EYES[16:]): a=np.zeros_like(k); cv2.fillConvexPoly(a,cv2.convexHull(L[rr].astype(np.int32)),1); k[a>0]=0
        inn=[78,95,88,178,87,14,317,402,318,324,308,191,80,81,82,13,312,311,310,415]; a=np.zeros_like(k); cv2.fillPoly(a,[cv2.convexHull(L[inn].astype(np.int32))],1)
        if on('whole') and closed(p): soft=cv2.GaussianBlur(cv2.distanceTransform(k,cv2.DIST_L2,3).clip(0,14)/14,(0,0),2)*k      # the soft edge is as wide as an upper lip; a closed mouth has no opening to stay away from
        else: k[a>0]=0; soft=cv2.GaussianBlur(cv2.distanceTransform(k,cv2.DIST_L2,3).clip(0,14)/14,(0,0),2)*k
        mk=samp(T(soft)[...,None],q)[:,0].clamp(0); im=T((p['rgb']/255.)**2.2); col=samp(im,q).clamp(1e-3)
        W_=vis*mk*cos.clamp(0)**3*min(1.,p['scale']**-1)**.7; obs.append((col,W_,N,i))
    if on('lashes') and len(obs)>1: obs=no_lashes(m,obs,(m.P[m.F[t]]*w[...,None]).sum(1))
    # lighting: log colour = albedo(texel) + SH_photo(normal); solved in turns, SH kept smooth and zero-mean over photos
    A=None; La=[torch.zeros(9,3,device=dev) for _ in obs]
    for it in range(12):
        num=sum(W_[:,None]*(torch.log(c_)-sh(N)@l) for (c_,W_,N,_),l in zip(obs,La)); den=sum(o[1] for o in obs)[:,None]; A=num/den.clamp(min=1e-6)
        base=(A*den.clamp(max=1)).sum(0)/den.clamp(max=1).sum()
        for q_,(c_,W_,N,_) in enumerate(obs):
            tgt=.65*A+.35*base if it<10 else A; B=sh(N); G=B.T@(B*W_[:,None])+torch.diag(T([1e-3]+[W_.sum().item()*.02]*8)); La[q_]=torch.linalg.solve(G,B.T@((torch.log(c_)-tgt)*W_[:,None]))
        g=sum(l[0] for l in La)/len(La)
        for l in La: l[0]-=g
    if on('eyes') and len(obs)>1: obs=one_look(m,ph,obs,(m.P[m.F[t]]*w[...,None]).sum(1))
    if on('whole') and len(obs)>1: obs=whole(m,ph,obs,(m.P[m.F[t]]*w[...,None]).sum(1))
    # detail from the best photo, tone from all: sharpen the weights for the final blend
    W2=torch.stack([o[1] for o in obs]); sh_=W2**4; sh_=sh_/sh_.sum(0).clamp(min=1e-12); col=sum(s[:,None]*(torch.log(o[0])-sh(o[2])@l) for s,o,l in zip(sh_,obs,La)); cov=W2.max(0).values; LAST.update(share=sh_,photo=[o[3] for o in obs],yx=yx)
    if on('even'):
        import even as EV; col,cov=EV.even(m,ph,obs,La,(m.P[m.F[t]]*w[...,None]).sum(1),sh,col,cov)
    tex=torch.zeros(S,S,3,device=dev); C=torch.zeros(S,S,device=dev); tex[yx[:,0],yx[:,1]]=col; C[yx[:,0],yx[:,1]]=cov; return tex,C,(yx,t,w),base
def fill(m,tex,C,uvr,base,S=1024):
    """gaps: the mirrored side of the face first, then a smooth fill"""
    yx,t,w=uvr; P=(m.P[m.F[t]]*w[...,None]).sum(1).cpu().numpy(); from scipy.spatial import cKDTree
    col=tex[yx[:,0],yx[:,1]]; c=C[yx[:,0],yx[:,1]]; d,i=cKDTree(P[::3]).query(P*[-1,1,1],workers=-1); i=T(i*3,torch.long); mc=c[i]*T(d<.004); a=(c/.08).clamp(0,1); b=(mc/.08).clamp(0,1)*(1-a); lo=base.expand_as(col)
    full=(a[:,None]*col+b[:,None]*col[i]); wt=a+b
    # smooth fill on the surface for the rest
    Pk=P[::40]; wk=wt[::40].cpu().numpy(); fk=(full[::40]).cpu().numpy(); k=wk>.6; dd,ii=cKDTree(Pk[k]).query(P,k=24,workers=-1); ww=1/(dd+.004)**3; ww/=ww.sum(1,keepdims=True); sm=T((fk[k][ii]/wk[k][ii][...,None]*ww[...,None]).sum(1)); sm=.6*sm+.4*lo
    out=full+(1-wt)[:,None].clamp(0)*sm; T2=torch.zeros(S,S,3,device=dev)+base; T2[yx[:,0],yx[:,1]]=out; img=torch.exp(T2).clamp(0,1)**(1/2.2); im=(img.cpu().numpy()*255).astype(np.uint8); known=np.zeros((S,S),np.uint8); q=yx.cpu().numpy(); known[q[:,0],q[:,1]]=1
    return cv2.inpaint(im,cv2.dilate(1-known,np.ones((1,1))),3,cv2.INPAINT_TELEA) if False else pad(im,known)
def pad(im,k):
    from scipy.ndimage import distance_transform_edt as E_; i=E_(k==0,return_indices=True)[1]; return im[i[0],i[1]]
def iris(m,f,w,eye):
    """colour of points on the eyeballs, by their distance from the middle of the eye"""
    E=T(m.h.parts['eye']['P']); P=(E[f]*w[...,None]).sum(1); L=E[E[:,0]>0].mean(0); R=E[E[:,0]<0].mean(0); c=torch.where(P[:,:1]>0,L.expand_as(P),R.expand_as(P)); r=torch.hypot(P[:,0]-c[:,0],P[:,2]-c[:,2]); s=lambda a:((r-a)/.0004).clamp(0,1)[:,None]
    return (T([.004,.004,.004])*(1-s(.0023))+T(eye)*s(.0023))*(1-s(.0058))+T([.62,.58,.55])*s(.0058)
def render_tex(m,X,cam,tex,H=512,light=(.2,-.35,-1.),amb=.55,eye=(.20,.12,.07),grey=False):
    """same camera and light, with photo skin or plain grey"""
    o=m.full(X); Xs=[o['base'],o['eye'],o['mouth']]; Fs=[m.F,T(m.h.parts['eye']['F'],torch.long),T(m.h.parts['mouth']['F'],torch.long)]; n0=len(Xs[0]); n1=n0+len(Xs[1]); A=torch.cat(Xs); F=torch.cat([Fs[0],Fs[1]+n0,Fs[2]+n1]); SS=2; xy,z,_=project(A,cam,H*SS,H*SS); id_,_=raster(xy,z,F,H*SS,H*SS); yx,t,w=bary(xy,z,F,id_)
    N=torch.cat([vnorm(x,f) for x,f in zip(Xs,Fs)]); n=torch.nn.functional.normalize((N[F[t]]*w[...,None]).sum(1)@(rodr(cam['r'])@R0).T,dim=1); l=T(light); l=l/l.norm(); s=amb+(1-amb)*1.25*(n*l).sum(1).clamp(0); nb=len(Fs[0]); ne=nb+len(Fs[1]); col=torch.full((len(t),3),.5,device=dev); k=t<nb; uv=T(m.h.parts['base']['uv'])%1.0001; uv=torch.stack([uv[:,0],1-uv[:,1]],1); FV=T(m.h.parts['base']['FV'],torch.long); q=(uv[FV[t[k]]]*w[k][...,None]).sum(1)*tex.shape[0]
    col[k]=.45 if grey else samp(T((tex/255.)**2.2),q).clamp(0,1); ke=(t>=nb)&(t<ne); col[ke]=iris(m,Fs[1][t[ke]-nb],w[ke],eye) if not grey else .6; col[t>=ne]=T([.25,.08,.07]) if not grey else .3
    out=torch.full((H*SS,H*SS,3),.55,device=dev); out[yx[:,0],yx[:,1]]=(col*s[:,None]).clamp(0,1); out=out.view(H,SS,H,SS,3).mean((1,3)); a=torch.zeros(H*SS,H*SS,device=dev); a[yx[:,0],yx[:,1]]=1; a=a.view(H,SS,H,SS).mean((1,3)); return (out**(1/2.2)*255).byte().cpu().numpy(),a.cpu().numpy()
if __name__=='__main__':
    from evalfit import feat,cosv,solve
    who,tag=sys.argv[1:3]; sex,ph=pickle.load(open(W+f'/photosN_{who}.pkl','rb')); m=Model(sex); r=pickle.load(open(W+f'/fit_{who}{tag}.pkl','rb')); X0=r['X0'].to(dev); tex,C,uvr,base=bake(m,r,ph); im=fill(m,tex,C,uvr,base); Image.fromarray(im).save(W+f'/tex_{who}{tag}.png'); print(who,'photo skin covers',round(float((C[uvr[0][:,0],uvr[0][:,1]]>.03).float().mean())*100),'% of the head texture; photos used',r['use']); rows=[]; F=[feat(p['rgb']) for p in ph]
    for i in list(r['hold'])+r['use'][:2]:
        c,e=solve(m,X0,ph,i); X=shapeof(m,X0,e); p=ph[i]; g,a=render_tex(m,X,c,im,grey=True); t_,a=render_tex(m,X,c,im); hair=np.clip(1-p['seg'][...,3],0,1); k=cv2.GaussianBlur((p['seg'].argmax(-1)==3).astype(np.float32),(0,0),1.5)*a; comp=lambda x:(x*k[...,None]+p['rgb']*(1-k[...,None])).astype(np.uint8)
        tt=t_.astype(float); s=(p['rgb'][k>.9].reshape(-1,3).mean(0)/tt[k>.9].mean(0)); tc=np.clip(tt*s,0,255); gc=np.clip(g*(p['rgb'][k>.9].mean()/g[k>.9].mean()),0,255)
        row=[p['rgb'],g,t_,comp(gc),comp(tc)]; rows.append(np.hstack(row)); print('  photo',i,'HELD OUT' if i in r['hold'] else 'used','| face score grey',round(cosv(feat(g),F[i]),2),'textured',round(cosv(feat(t_),F[i]),2),'| with the photo hair: grey',round(cosv(feat(comp(gc)),F[i]),2),'textured',round(cosv(feat(comp(tc)),F[i]),2))
    f=[render_tex(m,X0,mkcam(y,0,1.,17),im,grey=gg)[0] for gg,y in((True,0),(False,0),(False,30),(False,-30),(False,80))]; rows.append(np.hstack(f)); Image.fromarray(np.vstack(rows)).resize((1500,300*len(rows))).save(W+f'/skin_{who}{tag}.png')

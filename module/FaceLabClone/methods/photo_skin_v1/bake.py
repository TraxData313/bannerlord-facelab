"""Photo skin on a fitted head: bake into the game head's own UV layout with lighting removed, then render textured."""
from fit import *; import cv2; from PIL import Image
def uvraster(m,S=1024):
    b=m.h.parts['base']; uv=T(b['uv']); FV=T(b['FV'],torch.long); xy=torch.stack([uv[:,0]%1.0001,1-uv[:,1]%1.0001],1)*S; z=torch.ones(len(uv),device=dev); id_,_=raster(xy,z,FV,S,S); yx,t,w=bary(xy,z,FV,id_); return yx,t,w,id_
def samp(img,xy):
    H,Wd=img.shape[:2]; g=torch.stack([(xy[:,0])/Wd*2-1,(xy[:,1])/H*2-1],1)[None,None]; return torch.nn.functional.grid_sample(img.permute(2,0,1)[None],g,mode='bicubic',align_corners=False)[0,:,0].T
def sh(n): x,y,z=n.T; return torch.stack([torch.ones_like(x),x,y,z,x*y,x*z,y*z,x*x-y*y,3*z*z-1],1)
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
        inn=[78,95,88,178,87,14,317,402,318,324,308,191,80,81,82,13,312,311,310,415]; a=np.zeros_like(k); cv2.fillPoly(a,[cv2.convexHull(L[inn].astype(np.int32))],1); k[a>0]=0
        soft=cv2.GaussianBlur(cv2.distanceTransform(k,cv2.DIST_L2,3).clip(0,14)/14,(0,0),2)*k; mk=samp(T(soft)[...,None],q)[:,0].clamp(0); im=T((p['rgb']/255.)**2.2); col=samp(im,q).clamp(1e-3)
        W_=vis*mk*cos.clamp(0)**3*min(1.,p['scale']**-1)**.7; obs.append((col,W_,N,i))
    # lighting: log colour = albedo(texel) + SH_photo(normal); solved in turns, SH kept smooth and zero-mean over photos
    A=None; La=[torch.zeros(9,3,device=dev) for _ in obs]
    for it in range(12):
        num=sum(W_[:,None]*(torch.log(c_)-sh(N)@l) for (c_,W_,N,_),l in zip(obs,La)); den=sum(o[1] for o in obs)[:,None]; A=num/den.clamp(min=1e-6)
        base=(A*den.clamp(max=1)).sum(0)/den.clamp(max=1).sum()
        for q_,(c_,W_,N,_) in enumerate(obs):
            tgt=.65*A+.35*base if it<10 else A; B=sh(N); G=B.T@(B*W_[:,None])+torch.diag(T([1e-3]+[W_.sum().item()*.02]*8)); La[q_]=torch.linalg.solve(G,B.T@((torch.log(c_)-tgt)*W_[:,None]))
        g=sum(l[0] for l in La)/len(La)
        for l in La: l[0]-=g
    # detail from the best photo, tone from all: sharpen the weights for the final blend
    W2=torch.stack([o[1] for o in obs]); sh_=W2**4; sh_=sh_/sh_.sum(0).clamp(min=1e-12); col=sum(s[:,None]*(torch.log(o[0])-sh(o[2])@l) for s,o,l in zip(sh_,obs,La)); cov=W2.max(0).values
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
    o=m.full(X); im_,_=(draw(m,X,cam,H,H,plain=True)); Xs=[o['base'],o['eye'],o['mouth']]; Fs=[m.F,T(m.h.parts['eye']['F'],torch.long),T(m.h.parts['mouth']['F'],torch.long)]; n0=len(Xs[0]); n1=n0+len(Xs[1]); A=torch.cat(Xs); F=torch.cat([Fs[0],Fs[1]+n0,Fs[2]+n1]); SS=2; xy,z,_=project(A,cam,H*SS,H*SS); id_,_=raster(xy,z,F,H*SS,H*SS); yx,t,w=bary(xy,z,F,id_)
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

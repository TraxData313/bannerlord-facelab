"""final skin maps of a person: 2048 colour (lighting removed, gaps from vanilla), bump without the vanilla face. usage: skin.py who tag"""
from bake import *; from PIL import Image
VT={'female':'head_female_a','male':'head_male_a'}
def srgb(x): return np.clip(x,0,1)**(1/2.2)
def bump(sex,S=1024):
    n=np.array(Image.open(f'{PREP}/tex/{VT[sex]}_n.png').convert('RGB').resize((S,S),Image.LANCZOS)).astype(np.float32)[...,:2]/255*2-1; hi=n-cv2.GaussianBlur(n,(0,0),5); amp=cv2.GaussianBlur(np.abs(hi).sum(-1),(0,0),8); lim=np.quantile(amp,.6); hi*=np.minimum(1,lim/np.maximum(amp,1e-4))[...,None]; print('bump strength before',hi.std().round(4)); hi*=min(1,.022/hi.std()); hi=np.clip(hi,-.08,.08); rng=np.random.default_rng(0); q=cv2.GaussianBlur(rng.normal(size=(S,S)).astype(np.float32),(0,0),1.1); q/=q.std(); gx,gy=np.gradient(q)[1],np.gradient(q)[0]; hi+=np.stack([gx,gy],-1)*.018
    out=np.full((S,S,3),255,np.uint8); out[...,:2]=np.clip((hi+1)*127.5,0,255).round(); return out
def colour(who,tag,use=None,S=2048):
    sex,ph=pickle.load(open(W+f'/photosN_{who}.pkl','rb')); m=Model(sex); r=pickle.load(open(W+f'/fit_{who}{tag}.pkl','rb'))
    for p in ph:                                                     # hair strands and their shadow: stay well clear of anything called hair
        h=(p['seg'][...,1]>.25).astype(np.uint8); e=np.linalg.norm(p['L'][33]-p['L'][263]); p['seg']=p['seg'].copy(); p['seg'][...,3][cv2.dilate(h,np.ones((3,3)),iterations=int(e*.10))>0]=0
    tex,C,uvr,base=bake(m,r,ph,S,use=use); yx,t,w=uvr; P=(m.P[m.F[t]]*w[...,None]).sum(1); van=np.array(Image.open(f'{PREP}/tex/{VT[sex]}_d.png').convert('RGB').resize((S,S),Image.LANCZOS)).astype(np.float32)/255; V=T(van**2.2)[yx[:,0],yx[:,1]].clamp(min=1e-3).log(); col=tex[yx[:,0],yx[:,1]]; c=C[yx[:,0],yx[:,1]]
    from scipy.spatial import cKDTree
    Pn=P.cpu().numpy(); sub=np.arange(0,len(Pn),4); d,i=cKDTree(Pn[sub]).query(Pn*[-1,1,1],workers=-1); i=T(sub[i],torch.long); st=lambda x,a,b:((x-a)/(b-a)).clamp(0,1)
    a=st(c,.04,.22); mir=st(c[i],.04,.22)*T(d<.004)*(1-a); wt=a+mir; full=a[:,None]*col+mir[:,None]*col[i]
    # low tone of the person carried smoothly into the gaps, fine detail there from the vanilla skin
    k=torch.nonzero(wt>.95)[:,0]; k=k[torch.randperm(len(k),device=dev)[:40000]]; tr=cKDTree(Pn[k.cpu().numpy()]); dd,ii=tr.query(Pn[::8],k=60,workers=-1); ww=1/(dd+.006)**2; ww/=ww.sum(1,keepdims=True); lowk=full[k].cpu().numpy(); sm=(lowk[ii]*ww[...,None]).sum(1); far=np.clip(dd[:,0]/.05,0,1)[:,None]; md=np.median(lowk,0); sm=sm*(1-far)+md*far
    j=cKDTree(Pn[::8]).query(Pn,k=6,workers=-1); w6=1/(j[0]+.0008); w6/=w6.sum(1,keepdims=True); sm=T((sm[j[1]]*w6[...,None]).sum(1)); vb=cv2.GaussianBlur(np.log(np.clip(van**2.2,1e-3,1)),(0,0),S/60); det=(V-T(vb)[yx[:,0],yx[:,1]]).clamp(-.25,.25)
    out=full+(1-wt)[:,None].clamp(0)*(sm+det); im=np.zeros((S,S,3),np.float32); im[tuple(yx.cpu().numpy().T)]=torch.exp(out).cpu().numpy(); kn=np.zeros((S,S),np.uint8); kn[tuple(yx.cpu().numpy().T)]=1; im=pad(im,kn); nk=(P[:,2]<1.555); neck=V[nk].median(0).values.cpu().numpy(); g=np.exp(neck-md); hi=(im*g).reshape(-1,3); im=im*g; im=np.where(im>.8,.8+.2*np.tanh((im-.8)/.2),im)      # person's median tone = vanilla neck tone; the race's skin colour then tints face and body alike
    return m,r,ph,np.clip(im,0,1),np.exp(md)
if __name__=='__main__':
    who,tag=sys.argv[1:3]; m,r,ph,im,md=colour(who,tag); np.savez_compressed(W+f'/skin_{who}{tag}.npz',lin=im.astype(np.float16),tone=md); u8=(srgb(im)*255).astype(np.uint8); Image.fromarray(u8).save(W+f'/skinmap_{who}{tag}.png'); print(who,'photos',r['use'],'median skin tone sRGB',np.round(srgb(md)*255)); Image.fromarray(bump(m.sex)).save(W+f'/bump_{who}.png')
    X0=r['X0'].to(dev); f=[render_tex(m,X0,mkcam(y,0,1.,17),u8,H=600)[0] for y in(0,35,-35,80)]; Image.fromarray(np.vstack([np.hstack(f),np.array(Image.fromarray(np.hstack([u8,cv2.resize(np.array(Image.open(W+f'/bump_{who}.png')),(2048,2048))])).resize((2400,1200)))])).resize((1600,1200)).save(W+f'/skinview_{who}.png')

"""photos (as maps and points) -> head. Looks, guesses, renders its guess, compares, corrects: the same network runs a few times"""
from heads import *; import torch.nn as nn
from torch.utils.checkpoint import checkpoint
class Block(nn.Module):
    def __init__(s,d,h=6): super().__init__(); s.h=h; s.n1=nn.LayerNorm(d); s.q=nn.Linear(d,3*d); s.o=nn.Linear(d,d); s.n2=nn.LayerNorm(d); s.f=nn.Sequential(nn.Linear(d,4*d),nn.GELU(),nn.Linear(4*d,d)); s.g=nn.Parameter(torch.full((2,d),.1))
    def forward(s,x,mask=None):
        B,N,d=x.shape; q,k,v=s.q(s.n1(x)).view(B,N,3,s.h,d//s.h).permute(2,0,3,1,4); y=TF.scaled_dot_product_attention(q,k,v,attn_mask=mask); x=x+s.g[0]*s.o(y.transpose(1,2).reshape(B,N,d)); return x+s.g[1]*s.f(s.n2(x))
class Res(nn.Module):
    def __init__(s,c): super().__init__(); s.a=nn.Conv2d(c,c,3,padding=1); s.b=nn.Conv2d(c,c,3,padding=1); s.n=nn.GroupNorm(8,c); s.m=nn.GroupNorm(8,c)
    def forward(s,x): return x+s.b(TF.gelu(s.m(s.a(TF.gelu(s.n(x))))))
class Read(nn.Module):
    """the shape tokens read every spot of every photo directly"""
    def __init__(s,d,h=6): super().__init__(); s.h=h; s.a=nn.LayerNorm(d); s.b=nn.LayerNorm(d); s.q=nn.Linear(d,d); s.k=nn.Linear(d,2*d); s.o=nn.Linear(d,d)
    def forward(s,g,x,m): B,N,d=g.shape; f=lambda z:z.view(B,-1,s.h,d//s.h).transpose(1,2); k,v=s.k(s.b(x)).chunk(2,-1); return g+s.o(TF.scaled_dot_product_attention(f(s.q(s.a(g))),f(k),f(v),attn_mask=m).transpose(1,2).reshape(B,N,d))
NP=468; SF=NP*7
def onface(h,o,im,n,L):
    """what the photos say at the same 468 places of every face, turned into the head's own directions, so photos from different sides can be added up. o: the guess, n: its rendered directions -> (views,468,7): surface error 3, seen, point error 3"""
    X,R=o['XX'],o['Rm']; m=h.m; N=norms(X,h.F); at=lambda Q:(Q[:,h.F[m.ntri[:NP]]]*m.nb[:NP][...,None]).sum(2); P=at(X); N=TF.normalize(at(N),dim=2)@R.transpose(1,2); xy,z=proj(P,R,o['t'],o['lf']); g=lambda q:TF.grid_sample(q,xy[:,:,None]*2-1,mode='bilinear',align_corners=False)[...,0].transpose(1,2)
    S=g(torch.cat([im[:,:4],n],1)); w=S[...,3:4]; ob=S[...,:3]/w.clamp(min=.3); v=((N[...,2:]<-.15)&((S[...,4:7]*N).sum(2,keepdim=True)>.75)&(w>.5)).float(); e=(ob-N)*v; d=L[:,:NP]-xy; d3=torch.cat([d,0*d[...,:1]],2)*(z/o['lf'].exp()[:,None])[...,None]*100; d3=d3.clamp(-3,3)
    return torch.cat([e@R,v,d3@R],2)
NR,NS=4,8
class Net(nn.Module):
    """in: im (B,V,6,R,R), L (B,V,478,2), bs (B,V,57), k (B,V) which photos exist"""
    def __init__(s,d=384,depth=6,iters=4):
        super().__init__(); s.iters=iters; s.d=d; w=d//6; s.stem=nn.Sequential(nn.Conv2d(6+5,w,5,2,2),Res(w),nn.Conv2d(w,2*w,3,2,1),Res(2*w),Res(2*w),nn.Conv2d(2*w,d,3,2,1),Res(d)); s.pos=nn.Parameter(torch.randn(1,256,d)*.02); s.reg=nn.Parameter(torch.randn(1,NR,d)*.02); s.shp=nn.Parameter(torch.randn(1,NS,d)*.02); s.sex=nn.Embedding(2,d); s.it=nn.Embedding(8,d)
        s.pt=nn.Sequential(nn.Linear(478*4+57*2+6+4+1,2*d),nn.GELU(),nn.Linear(2*d,d)); s.now=nn.Sequential(nn.Linear(220,d),nn.GELU(),nn.Linear(d,d)); s.V=nn.ModuleList(Block(d) for _ in range(depth)); s.G=nn.ModuleList(Block(d) for _ in range(depth)); s.C=nn.ModuleList(Read(d) for _ in range(depth)); s.own=nn.ModuleList(nn.Sequential(nn.LayerNorm(d*(NR+1)),nn.Linear(d*(NR+1),d),nn.GELU(),nn.Linear(d,220)) for _ in range(2))
        s.ov=nn.Sequential(nn.LayerNorm(d*(NR+1)),nn.Linear(d*(NR+1),d),nn.GELU(),nn.Linear(d,6+4+57)); s.os=nn.ModuleList(nn.Sequential(nn.LayerNorm(d*NS),nn.Linear(d*NS,2*d),nn.GELU(),nn.Linear(2*d,220)) for _ in range(2)); s.keep=False; s.f1=nn.Sequential(nn.Linear(SF,3*d),nn.GELU(),nn.Linear(3*d,d)); s.f2=nn.Sequential(nn.Linear(SF,3*d),nn.GELU(),nn.Linear(3*d,NS*d)); s.f3=nn.ModuleList(nn.Linear(SF,220) for _ in range(2))
        for o in [s.ov,*s.os]: nn.init.zeros_(o[-1].bias); o[-1].weight.data*=.05
        for o in s.f3: nn.init.zeros_(o.weight); nn.init.zeros_(o.bias)
    def look(s,im,pv,ps,B,V,k):
        x=s.stem(im).flatten(2).transpose(1,2)+s.pos; r=s.reg.expand(B*V,-1,-1)+0; x=torch.cat([r,pv[:,None],x],1); g=ps; m=torch.cat([k.repeat_interleave(NR+1,1),torch.ones(B,NS,dtype=torch.bool,device=k.device)],1)[:,None,None]; mk=k.repeat_interleave(x.shape[1],1)[:,None,None]
        for a,b,cr in zip(s.V,s.G,s.C): x=a(x); g=cr(g,x.reshape(B,V*x.shape[1],-1),mk); z=b(torch.cat([x[:,:NR+1].reshape(B,V*(NR+1),-1),g],1),m); g=z[:,-NS:]; x=torch.cat([z[:,:-NS].reshape(B*V,NR+1,-1),x[:,NR+1:]],1)
        return x[:,:NR+1].flatten(1),g.flatten(1)
    def forward(s,h,im,L,bs,k,iters=None):
        """h: Heads of the right sex -> list of guesses, 1 per round"""
        B,V=k.shape; R=im.shape[-1]; dv=im.device; si=0 if h.sex=='female' else 1; im=im.flatten(0,1); L=L.flatten(0,1); bs=bs.flatten(0,1); a=torch.zeros(B,100,device=dv); c=torch.zeros(B,40,3,device=dv); b=torch.zeros(B*V,57,device=dv); r6=torch.zeros(B*V,6,device=dv); cam=torch.zeros(B*V,4,device=dv); est=torch.zeros(B*V,5,R,R,device=dv); dL=torch.zeros_like(L); out=[]; sf=torch.zeros(B*V,SF,device=dv); fu=torch.zeros(B,SF,device=dv); kk=k.float()
        for i in range(iters or s.iters):
            with torch.autocast('cuda',torch.bfloat16,enabled=dv.type=='cuda'):
                e=s.sex.weight[si]+s.it.weight[i]; pv=s.pt(torch.cat([(L-.5).flatten(1)*4,dL.flatten(1)*20,bs,b,r6,cam,torch.ones(B*V,1,device=dv)*i],1))+e+s.f1(sf); ps=s.shp+(s.now(torch.cat([a,c.flatten(1)*1000],1))+e)[:,None]+s.f2(fu).view(B,NS,-1); f=lambda *q:s.look(*q,B,V,k); v,g=checkpoint(f,torch.cat([im,est],1),pv,ps,use_reentrant=False) if s.keep and s.training else f(torch.cat([im,est],1),pv,ps); w=s.own[si](v); v=s.ov(v); g=s.os[si](g)+s.f3[si](fu)
            v,g,w=v.float(),g.float(),w.float(); own=a.repeat_interleave(V,0)+w[:,:100],c.repeat_interleave(V,0)+w[:,100:].view(B*V,40,3)*.001; a=a+g[:,:100]; c=c+g[:,100:].view(B,40,3)*.001; b=b+v[:,10:]*.3; r6=r6+v[:,:6]; cam=cam+v[:,6:10]*.3; o=s.pose(h,a,c,b,r6,cam,B,V); o['own']=own; out.append(o)
            if i+1<(iters or s.iters):
                with torch.no_grad():
                    X=o['XX']; xy,z=proj(X,o['Rm'],o['t'],o['lf']); id_=rasters(xy,z,h.F,R); N=norms(X,h.F)@o['Rm'].transpose(1,2); M=paint_maps(xy,z,h.F,id_,torch.cat([N,h.vface.float()[None,:,None].expand(B*V,-1,-1)],2)); n=TF.normalize(M[:,:3],dim=1)*(id_>=0)[:,None]; est=torch.cat([(im[:,:3]-n)*im[:,3:4],(M[:,3:4]>.5).float()*jawzone(L,R)[:,None],(id_>=0)[:,None].float()],1); dL=(o['L']-L).clamp(-.2,.2); q=onface(h,o,im,n,L); sf=q.flatten(1); q=q.view(B,V,NP,7); w=q[...,3:4]*kk[:,:,None,None]; wk=kk[:,:,None,None]/kk.sum(1)[:,None,None,None]; fu=torch.cat([(q[...,:3]*w).sum(1)/w.sum(1).clamp(min=1),w.sum(1).clamp(max=3)/3,(q[...,4:]*wk).sum(1)],2).flatten(1)
                a,c,b,r6,cam=(q.detach() for q in(a,c,b,r6,cam))
        return out
    def pose(s,h,a,c,b,r6,cam,B,V):
        """numbers -> shape and cameras. cam: place of the head's middle in the picture, size, distance"""
        x=TF.normalize(r6[:,:3]+r6.new_tensor([1.,0,0]),dim=1); y=r6[:,3:]+r6.new_tensor([0,1.,0]); y=TF.normalize(y-(x*y).sum(1,keepdim=True)*x,dim=1); Q=torch.stack([x,y,torch.cross(x,y,dim=1)],1); Rm=Q@R0.to(a.device); d=(math.log(1.1)+cam[:,3]).clamp(-1.6,2.2).exp(); lf=math.log(3.2)+cam[:,2]+(d/1.1).log(); t=torch.stack([cam[:,0]*d/lf.exp(),cam[:,1]*d/lf.exp(),d],1)
        X=h.shape(a,c); E=torch.einsum('bk,kic->bic',b,h.EX); XX=X.repeat_interleave(V,0)+E; return dict(a=a,c=c,b=b,X=X,E=E,XX=XX,Rm=Rm,t=t,lf=lf,L=proj(h.lms(XX),Rm,t,lf)[0])
def loss(h,o,q,k):
    """o: 1 guess, q: the truth from synth, k: which photos"""
    K=k.flatten().float(); K=K/K.sum(); X=q['X']; d=h.away(o['X']-X)*1000; w=torch.where(h.front,1.,torch.where(h.m.dl<.045,.35,.03)); w=w/w.sum(); sh=((d**2).sum(2)+.01).sqrt()@w+.3*(d**2).sum(2)@w; dv=h.away(h.shape(*o['own'])-X.repeat_interleave(k.shape[1],0))*1000; own=((dv**2).sum(2)@w)@K
    nd=((norms(o['X'],h.F)-norms(X,h.F))**2).sum(2)@(h.wf); b=q['b'].flatten(0,1); E=torch.einsum('bk,kic->bic',b,h.EX); ex=(((o['E']-E)*1000).norm(dim=2)@h.wf)@K; L=q['Lt'].flatten(0,1); e=(L[:,:468].amax(1)-L[:,:468].amin(1)).norm(dim=1); lm=(((o['L']-L).norm(dim=2)/e[:,None])[:,:468].mean(1)*100)@K; ro=((o['Rm']-q['Rm'].flatten(0,1)).flatten(1).norm(dim=1)*40.5)@K; ds=((o['t'][:,2]/q['t'].flatten(0,1)[:,2]).log().abs())@K
    ref=(o['c']**2).sum()/len(X)*1e3
    return sh.mean()+.15*own+20*nd.mean()+.5*ex+.5*lm+.1*ro+.2*ds+.02*ref+.002*(o['a']**2).mean(), dict(mm=h.mm(o['X']-X).mean(),nd=nd.mean(),ex=ex,lm=lm,rot=ro,dist=ds)

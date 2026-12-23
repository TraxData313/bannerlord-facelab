"""One-time match: every skin vertex of a Bannerlord head -> point on the ICT face; stores ICT mean / identity / expression sampled on that head."""
from embed import *; from scipy.interpolate import RBFInterpolator as RBF; from PIL import Image
def sim(A,B,w):
    w=w/w.sum(); a,b=w@A,w@B; U,S,V=np.linalg.svd((A-a).T@((B-b)*w[:,None])); D=np.diag([1,1,np.sign(np.linalg.det(U@V))]); R=U@D@V; s=(S*np.diag(D)).sum()/(w@((A-a)**2).sum(1)); return s,R,b-s*a@R
OVAL=[10,338,297,332,284,251,389,356,454,323,361,288,397,365,379,378,400,377,152,148,176,149,150,136,172,58,132,93,234,127,162,21,54,103,67,109]
if __name__=='__main__':
    sex=sys.argv[1]; h=Head(sex); b=h.parts['base']; P,F=b['P'],b['F']; z=np.load(ICT); ei=np.load(PREP+'/emb_ict.npz'); eb=np.load(PREP+f'/emb_{sex}.npz')
    V=z['V'][:11248].astype(float); FI=ei['F']; li=lambda X:(X[FI[ei['tri']]]*ei['bary'][...,None]).sum(1); lb=(P[F[eb['tri']]]*eb['bary'][...,None]).sum(1)
    ok=(ei['spread']<.006)&(eb['spread']<.006); ok[OVAL]=False; ok[468:]=False; w=1/(.0015+np.maximum(ei['spread'],eb['spread']))**2; print('landmarks used',ok.sum())
    s,R,t=sim(li(V)[ok],lb[ok],w[ok]); X=s*V@R+t; print('scale',s,'rms mm after similarity',np.sqrt((((li(X)-lb)[ok])**2).sum(1).mean())*1000)
    face=(P[:,1]>.02)&(P[:,2]>1.55)&(P[:,2]<1.775)
    def dd(Y,D,sm): Y,i=np.unique(np.round(Y,5),axis=0,return_index=True); return RBF(Y,D[i],smoothing=sm if np.isscalar(sm) else sm[i],kernel='thin_plate_spline',degree=1)
    X=X+dd(li(X)[ok],(lb-li(X))[ok],3e-4)(X)
    nP=vnorm(T(P),T(F,torch.long)).cpu().numpy(); FIt=T(FI,torch.long)
    for it in range(8):
        nX=vnorm(T(X),FIt).cpu().numpy(); tr,B,d=closest(X,FI,P); Q=(X[FI[tr]]*B[...,None]).sum(1); nq=(nX[FI[tr]]*B[...,None]).sum(1); g=face&(d<.012)&((nq*nP).sum(1)>.6)
        A=np.r_[Q[g],li(X)[ok]]; D=np.r_[(P-Q)[g],(lb-li(X))[ok]]; X=X+dd(A,D,np.r_[np.full(g.sum(),2e-4),np.full(ok.sum(),4e-4)]/(it+1))(X)
        if it%3==1 or it==7: print(it,'matched',g.sum(),'of',face.sum(),'dist mm',np.sqrt((d[g]**2).mean())*1000,'lm mm',np.sqrt((((li(X)-lb)[ok])**2).sum(1).mean())*1000)
    nX=vnorm(T(X),FIt).cpu().numpy(); tr,B,d=closest(X,FI,P); nq=(nX[FI[tr]]*B[...,None]).sum(1); g=(d<.006)&((nq*nP).sum(1)>.5)&(P[:,2]>1.53)
    smp=lambda Y:(Y[FI[tr]]*B[...,None]).sum(1); mean=s*smp(V)@R+t; ID=np.stack([s*smp(q[:11248].astype(float))@R for q in z['ID']]); EX=np.stack([s*smp(q[:11248].astype(float))@R for q in z['EX']])
    ev=[s*V_@R+t for V_ in (z['V'][21451:23021].astype(float),z['V'][23021:24591].astype(float))]
    np.savez(PREP+f'/prior_{sex}.npz',mean=mean,ID=ID,EX=EX,EXN=z['EXN'],good=g,dist=d,eyec=[e.mean(0) for e in ev],s=s,R=R,t=t); print('good',g.sum(),'of',len(P),'in face',(g&face).sum(),'/',face.sum())
    # picture: game head, ICT mean raw, ICT mean on the game topology (bad vertices red)
    c=np.where(g[:,None],[.8,.65,.57],[.9,.15,.1]); out=[]
    for y in(0,40,85):
        cam=mkcam(y,0,.7,25); out.append(np.hstack([render_grey([(P,F,np.array([.8,.65,.57]))],cam,480,480)[0],render_grey([(s*V@R+t,FI,np.array([.8,.65,.57]))],cam,480,480)[0],render_grey([(mean,F,c)],cam,480,480)[0]]))
    Image.fromarray(np.vstack(out)).save(PREP+f'/reg_{sex}.png')

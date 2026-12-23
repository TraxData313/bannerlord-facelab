"""Head loading, slider maths, GPU rasteriser, landmark detector."""
from common import *
import json,torch,xml.etree.ElementTree as ET
dev='cuda' if torch.cuda.is_available() else 'cpu'
SKINS=os.path.join(NATIVE_DATA,'skins.xml')
class Head:
    """parts: dict role -> dict(P,F,uv,pi,frames{t:P},E)"""
    def __init__(s,sex):
        s.sex=sex; s.name={'female':'head_female_a','male':'head_male_a'}[sex]; r=load_vanilla(s.name); s.res=r
        s.meta=tw_formats.parse_metamesh_record(r['rec']); s.parts={}; s.lods={}
        nm={bytes(x['guid']):x for x in s.meta['submeshes']}
        for e in r['ents']:
            if e['type']!=sdk_mesh.EDIT_DATA: continue
            sm=nm[e['owner']]; E=sdk_mesh.parse_edit(e['blob']); pi=E['V']['pi'].astype(int); F=pi[E['F'].astype(int)]
            d=dict(name=sm['name'],tags=sm['strings'],P=E['P'][:,:3].astype(float),F=F,FV=E['F'].astype(int),pi=pi,uv=np.asarray(E['V']['uv0'],float),frames={int(round(f['time'])):f['P'][:,:3].astype(float) for f in E['frames']},E=E,guid=e['owner'])
            if '.lod' in sm['name']: s.lods[sm['name']]=d
            else: s.parts[sm['strings'][0].replace('face_','').replace('_mesh','')]=d
        sk=[x for x in ET.parse(SKINS).getroot()[0] if x.get('face_meta_mesh')==s.name and x.get('mesh_maturity_type')=='adult'][0]
        s.keys={k.get('id'):(int(k.get('key_time_point')),float(k.get('key_min')),float(k.get('key_max'))) for k in sk.iter('deform_key') if k.get('key_min') is not None}
    def weights(s,job):
        """engine key weights by time point for a FaceLab working.json"""
        w={}
        for k,v in job['keys'].items():
            if k in s.keys: t,a,b=s.keys[k]; w[t]=a+(b-a)*v
        for nm in('weight','build'):
            t={'weight':60,'build':61}[nm]; a,b=[(a,b) for q,a,b in s.keys.values() if q==t][0]; w[t]=a+(b-a)*job[nm]
        return w
    def shape(s,w,role='base'):
        p=s.parts[role]; return p['P']+sum(x*(p['frames'][t]-p['P']) for t,x in w.items() if t in p['frames'] and t)
def T(a,dt=torch.float32): return torch.as_tensor(np.asarray(a),dtype=dt,device=dev)
def rodr(r):
    th=r.norm()+1e-12; k=r/th; O=torch.zeros((),device=r.device); K=torch.stack([O,-k[2],k[1],k[2],O,-k[0],-k[1],k[0],O]).view(3,3); return torch.eye(3,device=r.device)+torch.sin(th)*K+(1-torch.cos(th))*K@K
# canonical camera: head +y forward, z up -> camera x right, y down, z into the scene
R0=torch.tensor([[-1.,0,0],[0,0,-1],[0,-1,0]],device=dev)
def project(X,cam,H,Wd):
    """cam: dict r(3) t(3) logf -> pixel xy, depth"""
    Y=(X-X.new_tensor([0,.10,1.66]))@(rodr(cam['r'])@R0).T+cam['t']; f=cam['logf'].exp()*max(H,Wd); return torch.stack([Y[...,0]/Y[...,2]*f+Wd/2,Y[...,1]/Y[...,2]*f+H/2],-1),Y[...,2],Y
@torch.no_grad()
def raster(xy,z,F,H,Wd,budget=20_000_000):
    """-> tri id (H,W) (-1 empty), depth. Enumerates only the pixels inside each triangle's box."""
    a,b,c=xy[F[:,0]],xy[F[:,1]],xy[F[:,2]]; lo=torch.minimum(torch.minimum(a,b),c); hi=torch.maximum(torch.maximum(a,b),c)
    x0=(lo[:,0]-.5).ceil().clamp(0,Wd).long(); x1=(hi[:,0]-.5).floor().clamp(-1,Wd-1).long(); y0=(lo[:,1]-.5).ceil().clamp(0,H).long(); y1=(hi[:,1]-.5).floor().clamp(-1,H-1).long()
    A=(b[:,0]-a[:,0])*(c[:,1]-a[:,1])-(b[:,1]-a[:,1])*(c[:,0]-a[:,0]); zz=z[F]; w=(x1-x0+1).clamp(0); n=w*(y1-y0+1).clamp(0); n=torch.where((A.abs()>1e-9)&(zz.min(1).values>1e-3),n,torch.zeros_like(n))
    zb=torch.full((H*Wd,),1e9,device=xy.device); id_=torch.full((H*Wd,),-1,dtype=torch.long,device=xy.device); keep=n.nonzero()[:,0]; cs=n[keep].cumsum(0); s=0
    while s<len(keep):
        base=cs[s-1] if s else 0; e=max(s+1,int(torch.searchsorted(cs,base+budget,right=True))); t=keep[s:e]; s=e; k=n[t]; T_=t.repeat_interleave(k); off=torch.arange(len(T_),device=xy.device)-(k.cumsum(0)-k).repeat_interleave(k)
        px=x0[T_]+off%w[T_]; py=y0[T_]+off//w[T_]; X=px+.5; Y=py+.5; aa,bb,cc=a[T_],b[T_],c[T_]
        w0=((cc[:,0]-bb[:,0])*(Y-bb[:,1])-(cc[:,1]-bb[:,1])*(X-bb[:,0]))/A[T_]; w1=((aa[:,0]-cc[:,0])*(Y-cc[:,1])-(aa[:,1]-cc[:,1])*(X-cc[:,0]))/A[T_]; w2=1-w0-w1
        q=((w0>=0)&(w1>=0)&(w2>=0)).nonzero()[:,0]; T_=T_[q]; p=py[q]*Wd+px[q]; d=1/((torch.stack([w0[q],w1[q],w2[q]],1)/zz[T_]).sum(1))
        m=zb.scatter_reduce(0,p,d,'amin'); hit=(d<=m[p])&(d<zb[p]); id_[p[hit]]=T_[hit]; zb=m
    return id_.view(H,Wd),zb.view(H,Wd)
def bary(xy,z,F,id_):
    """perspective-correct differentiable barycentrics at covered pixels -> (pixel yx, tri, w)"""
    yx=(id_>=0).nonzero(); t=id_[yx[:,0],yx[:,1]]; f=F[t]; a,b,c=xy[f[:,0]],xy[f[:,1]],xy[f[:,2]]; p=yx.flip(1).float()+.5
    cr=lambda u,v:u[:,0]*v[:,1]-u[:,1]*v[:,0]; A=cr(b-a,c-a); w0=cr(b-p,c-p)/A; w1=cr(c-p,a-p)/A; w=torch.stack([w0,w1,1-w0-w1],1)/z[f]; return yx,t,w/w.sum(1,keepdim=True)
def vnorm(X,F):
    a,b,c=X[F[:,0]],X[F[:,1]],X[F[:,2]]; n=torch.cross(b-a,c-a,dim=1); N=torch.zeros_like(X)
    for k in range(3): N=N.index_add(0,F[:,k],n)
    return torch.nn.functional.normalize(N,dim=1)
def render_grey(parts,cam,H,Wd,col=None,light=(0.25,-.45,-1.)):
    """parts: list of (X,F,albedo rgb or per-vertex rgb) -> uint8 image, id mask of part"""
    Xs,Fs,Cs,Ns,n=[],[],[],[],0
    for X,F,c in parts:
        X=T(X) if not torch.is_tensor(X) else X; F=torch.as_tensor(np.asarray(F.cpu() if torch.is_tensor(F) else F),device=dev).long(); c=T(c); c=c.expand(len(X),3) if c.ndim==1 else c
        Xs.append(X); Fs.append(F+n); Cs.append(c); Ns.append(vnorm(X,F)); n+=len(X)
    X=torch.cat(Xs); F=torch.cat(Fs); C=torch.cat(Cs); N=torch.cat(Ns); xy,z,Y=project(X,cam,H,Wd); id_,zb=raster(xy,z,F,H,Wd); yx,t,w=bary(xy,z,F,id_)
    R=rodr(cam['r'])@R0; nn=torch.nn.functional.normalize((N[F[t]]*w[...,None]).sum(1)@R.T,dim=1); l=T(light); l=l/l.norm(); sh=.28+.72*((nn*l).sum(1)).clamp(0)+.15*(-nn[:,2]).clamp(0)
    c=(C[F[t]]*w[...,None]).sum(1)*sh[:,None]; im=torch.full((H,Wd,3),.92,device=dev); im[yx[:,0],yx[:,1]]=c.clamp(0,1); return (im*255).byte().cpu().numpy(),id_.cpu().numpy()
_mp=None
def landmarks(rgb,upto=900):
    """MediaPipe 478 -> (478,2) pixels, blendshapes dict; None if no face"""
    global _mp; import mediapipe as mp,cv2
    if _mp is None:
        o=mp.tasks.vision.FaceLandmarkerOptions(base_options=mp.tasks.BaseOptions(model_asset_buffer=open(os.path.join(NETS,'face_landmarker.task'),'rb').read()),output_face_blendshapes=True,min_face_detection_confidence=.2,min_face_presence_confidence=.2); _mp=mp.tasks.vision.FaceLandmarker.create_from_options(o)
    s=max(1.,upto/max(rgb.shape[:2])); big=cv2.resize(rgb,None,fx=s,fy=s,interpolation=cv2.INTER_CUBIC) if s>1 else rgb
    r=_mp.detect(mp.Image(image_format=mp.ImageFormat.SRGB,data=np.ascontiguousarray(big)))
    if not r.face_landmarks: return None
    return np.array([(p.x*rgb.shape[1],p.y*rgb.shape[0],p.z*rgb.shape[1]) for p in r.face_landmarks[0]]),{b.category_name:b.score for b in r.face_blendshapes[0]}
def mkcam(yaw=0,pitch=0,dist=.8,fov=30,roll=0):
    """yaw>0 : head turned so that its +x side faces the camera"""
    y,p=np.radians(yaw),np.radians(pitch); from scipy.spatial.transform import Rotation as Ro
    r=(Ro.from_euler('x',p)*Ro.from_euler('y',y)).as_rotvec(); return dict(r=T(r+1e-9),t=T([0,0,dist]),logf=T(np.log(.5/np.tan(np.radians(fov/2)))))

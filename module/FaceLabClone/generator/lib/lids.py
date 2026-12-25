"""Clean upper lids on a finished head.tpac, whatever method made it. No rebuild, no graphics card. Own switch FACELAB_LIDS, ON (0 = off). A build uses it when the method.json says "lids": true.
The lashes of a photo get painted on the narrow strip of skin above the lid edge. The strip stretches to several times its height when the eye closes, and the strokes become long grey stripes.
So: where the lid skin stretches on closing, strokes go to the colour of the lid around them, measured on the closed lid. The head has real lashes of its own in front of the strip.
  lids.py add <head.tpac>   |   lids.py remove <head.tpac>   |   lids.py check <head.tpac>
Only the touched 4x4 blocks of the skin picture are written again; the old ones stay in lids_before.npz for the way back."""
import os,sys,json,struct,hashlib
if __name__=='__main__': sys.path.insert(0,os.environ.get('SHINE_LIB') or os.path.dirname(os.path.abspath(__file__)))
from common import *; import shine as S,refine as X
ON=os.environ.get('FACELAB_LIDS','1')!='0'; BACKUP='lids_before.npz'
LO,HI=1.25,1.7          # stretch of the skin when the eye closes: nothing below LO, all from HI
AX,AZ_=.0035,.0005      # how far the colour is taken from on the closed lid, metres: along the lid, and up and down (short, so the dark lash line at the edge stays, without its strokes)
LOOK=os.environ.get('FACELAB_LIDS_LOOK','a')      # a: only a soft dark line stays at the lid edge. b: the painted lashes stay close to the edge, only the part above them is cleaned
EDGE,KEEP=dict(a=((.0003,.0016),.6),b=((.0012,.0028),1.))[LOOK]       # metres above the lid edge on the closed lid: the photo stays up to the first, all of the fix from the second; and how much of it stays
def area(I,ver):
    """for every pixel of the skin picture on an upper lid: how much of the fix it gets, and its place on the closed lid"""
    import sdk_mesh as M,tw_formats; from scipy.sparse import coo_matrix
    r=X.mesh(I); m=tw_formats.parse_metamesh_record(r['rec']); nm={bytes(s['guid']):s for s in m['submeshes']}; sex='female' if r['name'].endswith('_f') else 'male'
    E={nm[e['owner']]['strings'][0]:M.parse_edit(X.blob(e)) for e in r['ents'] if e['type']==M.EDIT_DATA and e['owner'] in nm and '.lod' not in nm[e['owner']]['name'] and nm[e['owner']]['strings']}
    b=E['face_base_mesh']; w=X.weights(X.head(sex),ver); A=X.shown(b,w); B=X.shown(b,{**w,88:1.}); eye=X.shown(E['face_eye_mesh'],w); F=X.tris(b)
    _,i=np.unique(np.round(b['P'][:,:3].astype(float),5),axis=0,return_inverse=True); i=i.reshape(-1); n=i.max()+1
    fr=lambda P:(lambda a,c:(lambda l,y:np.stack([np.stack([l,y],1),np.stack([0*y,np.sqrt(np.maximum((c*c).sum(1)-y*y,1e-16))],1)],1))(np.maximum(np.linalg.norm(a,axis=1),1e-9),(a*c).sum(1)/np.maximum(np.linalg.norm(a,axis=1),1e-9)))(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]])
    c={sg:eye[eye[:,0]*sg>0].mean(0) for sg in(1,-1)}; g=A[F].mean(1); near=np.zeros(len(F),bool)
    for sg in(1,-1): near|=(np.linalg.norm(g-c[sg],axis=1)<.03)
    ok=near&(np.linalg.norm(np.cross(A[F[:,1]]-A[F[:,0]],A[F[:,2]]-A[F[:,0]]),axis=1)>1e-10); s=np.ones(len(F)); s[ok]=np.linalg.svd(fr(B)[ok]@np.linalg.inv(fr(A)[ok]),compute_uv=False)[:,0]; s=np.clip(s,1,3)
    ar=np.linalg.norm(np.cross(A[F[:,1]]-A[F[:,0]],A[F[:,2]]-A[F[:,0]]),axis=1)+1e-12; v=np.zeros(n); z=np.zeros(n); [(np.add.at(v,i[F[:,k]],s*ar),np.add.at(z,i[F[:,k]],ar)) for k in range(3)]; v=(v/np.maximum(z,1e-12))[i]
    down=(A-B)[:,2]                                       # the upper lid comes down, the lower one doesn't
    w_=X.sm((v-LO)/(HI-LO))*X.sm((down-.0010)/.0015); uv=b['V']['uv0'].astype(float); H=[t for t in I if t['type']==S.TX and t['name'].endswith('_skin_d')][0]; t=tpac.parse_tex_record(H['rec']+bytes(16),0); t=t[0] if isinstance(t,tuple) else t; W=t['w']
    k=np.where(near)[0]; f=b['F'].astype(int)[k]; xy=np.c_[(uv[:,0]%1)*W,((1-uv[:,1])%1)*W]; p,j,q=X.fill(xy,f,W,W); a=(w_[F[k[j]]]*q).sum(1); P=(B[F[k[j]]]*q[...,None]).sum(1); o=np.argsort(-a,kind='stable'); p,u=np.unique(p[o],return_index=True); return H,t,p,a[o][u],P[o][u]
def own_colour(d,j,L):
    """the mean of the 500 nearest, near ones count more"""
    import torch; c='cuda' if torch.cuda.is_available() else 'cpu'; d,j,L=(torch.as_tensor(x,device=c) for x in(d,j,L)); w=torch.exp(-.5*(d**2-d[:,:1]**2))+1e-12; return torch.cat([(L[b]*a[...,None]).sum(1)/a.sum(1,keepdim=True) for a,b in zip(w.split(20000),j.split(20000))]).cpu().numpy()
def paint(pic,p,a,P):
    """new picture. pic: float 0..255"""
    from scipy.spatial import cKDTree; W=pic.shape[1]; out=pic.reshape(-1,3).copy(); L=np.log(np.maximum(out,2.)/255)
    for sg in(1,-1):
        k=np.where(P[:,0]*sg>0)[0]; s=k[a[k]>.3]; todo=k[a[k]>.01]
        if len(s)<100: continue
        x=np.linspace(*np.quantile(P[s,0],[.01,.99]),25); lo=np.array([np.quantile(P[s,2][np.abs(P[s,0]-c)<.0012],.02) if (np.abs(P[s,0]-c)<.0012).sum()>9 else np.nan for c in x]); q=np.isfinite(lo); up=P[todo,2]-np.interp(P[todo,0],x[q],lo[q]); keep=1-X.sm((up-EDGE[0])/(EDGE[1]-EDGE[0]))      # lash line at the edge of the lid
        lu=L[p[s]].mean(1); q=np.quantile(lu,[0,.93]); g=s[lu<q[1]]; g=g[np.random.default_rng(0).permutation(len(g))[:9000]]; k_=np.array([1/AX,1/AX,1/AZ_]); tr=cKDTree(P[g]*k_); d,j=tr.query(P[todo]*k_,k=min(500,len(g)),workers=-1); own=own_colour(d,j,L[p[g]]); z=(a[todo]*(1-KEEP*keep))[:,None]; out[p[todo]]=np.exp(L[p[todo]]*(1-z)+own*z)*255
    return out.reshape(pic.shape)
def blocks(t): o=0; R=[]; [R.append((o,max(1,t['w']>>k),max(1,t['h']>>k))) or (o:=o+tpac.mip_bytes(max(1,t['w']>>k),max(1,t['h']>>k),t['format'])) for k in range(t['mips'])]; return R
def rewrite(t,pix,old,new):
    """the same blocks except where the picture changed, on every size of it"""
    import cv2; out=bytearray(pix); D=(new-old).astype(np.float32); idx=[]; assert t['format']=='DXT1'
    for o,w,h in blocks(t):
        d=D if w==t['w'] else cv2.resize(D,(w,h),interpolation=cv2.INTER_AREA); d=np.where(np.abs(d)<.5,0,d); bw,bh=max(1,(w+3)//4),max(1,(h+3)//4); y,x=np.where(np.abs(d).max(2)>0)
        if not len(y): continue
        b=np.unique((y//4)*bw+x//4); n=bw*bh*8; raw=np.frombuffer(pix[o:o+n],np.uint8).reshape(-1,8); cur=np.asarray(tpac.decode_blocks(pix[o:o+n],w,h,'DXT1')).astype(np.float32)[...,:3]; im=np.clip(cur+d,0,255); im=np.pad(im,((0,bh*4-h),(0,bw*4-w),(0,0)),mode='edge'); im=np.dstack([im,np.full(im.shape[:2],255.,np.float32)]).round().astype(np.uint8); by,bx=b//bw,b%bw; tiles=np.concatenate([im[r*4:r*4+4,c*4:c*4+4] for r,c in zip(by,bx)],1); e=np.frombuffer(tpac.encode_mip(tiles,'DXT1'),np.uint8).reshape(-1,8); q=np.frombuffer(out,np.uint8); 
        for v,c in zip(b,e): out[o+v*8:o+v*8+8]=c.tobytes()
        idx.append(o+b*8)
    return bytes(out),np.concatenate(idx) if idx else np.zeros(0,int)
def entry(H): return ([e for e in H['ents'] if e['type']==tpac.TEX_PIXELS] or H['ents'])[0]
def put(f,h,I,H,raw):
    e=entry(H); c=bytes(tpac.lz4_compress(raw)); c=c if len(c)<len(raw) else raw; e.update(raw=len(raw),st=len(c),stored=c,hash=struct.pack('<Q',tpac.xxh64(raw))); S.write(f+'.new',h,I); S.read(f+'.new'); os.replace(f+'.new',f)
def skin(I): return [t for t in I if t['type']==S.TX and t['name'].endswith('_skin_d')][0]
def undo(f,I):
    """the picture as it was before this step, or None"""
    b=os.path.join(os.path.dirname(f),BACKUP); raw=X.blob(entry(skin(I)))
    if not os.path.exists(b): return None
    z=np.load(b)
    if hashlib.sha256(raw).hexdigest()!=str(z['after']): return None
    o=bytearray(raw)
    for v,c in zip(z['at'],z['old']): o[v:v+8]=c.tobytes()
    return bytes(o)
def add(f,ver=None):
    d=os.path.dirname(f); h,I=S.read(f); H=skin(I); raw=undo(f,I) or X.blob(entry(H)); v=os.path.join(d,'version.json'); ver=ver or (json.load(open(v,encoding='utf-8')) if os.path.exists(v) else {}); H,t,p,a,P=area(I,ver)
    old=np.asarray(tpac.decode_blocks(raw[:tpac.mip_bytes(t['w'],t['h'],t['format'])],t['w'],t['h'],t['format'])).astype(np.float32)[...,:3]; new=paint(old,p,a,P); out,at=rewrite(t,raw,old,new)
    z=os.path.join(d,'lids_new.npz'); np.savez_compressed(z,at=at,old=np.array([np.frombuffer(raw[v:v+8],np.uint8) for v in at]).reshape(-1,8),after=hashlib.sha256(out).hexdigest()); put(f,h,I,H,out); os.replace(z,os.path.join(d,BACKUP)); return f'upper lids cleaned, {len(at)} small blocks of the skin picture'
def remove(f):
    h,I=S.read(f); r=undo(f,I)
    if r is None: return 'nothing to take back'
    put(f,h,I,skin(I),r); os.remove(os.path.join(os.path.dirname(f),BACKUP)); return 'lids as before'
def after_build(f):
    """for run_method.py: never stops a build"""
    if not ON: return 'clean lids switched off'
    try: return add(f)
    except Exception as e:
        if os.path.exists(f+'.new'): os.remove(f+'.new')
        return f'lids left as the method made them ({type(e).__name__}: {e})'
if __name__=='__main__':
    do,f=sys.argv[1],os.path.abspath(sys.argv[2]); print(add(f) if do=='add' else remove(f) if do=='remove' else 'cleaned' if undo(f,S.read(f)[1]) is not None else 'not cleaned')

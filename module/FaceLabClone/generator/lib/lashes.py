"""The upper lashes of a woman start at the edge of the lid. On a finished head.tpac, whatever method made it. No rebuild. Own switch FACELAB_LASHES, ON (0 = off). A build uses it when the method.json says "lashes": true.
A fitted lid runs a little differently from the lid of the game's own head, and the lashes came out 1 to 3 mm too high, partly inside the lid. Below them a bare strip of skin showed between lashes and eyeball.
  roots : on the game's own head each root of the lashes belongs to a place on the edge of the lid. It goes to that same place on this head, in every slider frame, so also while blinking. The hairs keep their shape.
  edge  : the strip of lid between lashes and eyeball gets dark, like on the game's own skin. Fades out before the inner corner.
Men have no lashes in the game, nothing changes for them.
  lashes.py add <head.tpac>   |   lashes.py remove <head.tpac>   |   lashes.py check <head.tpac>
What was there before stays in lashes_before.npz for the way back."""
import os,sys,struct,hashlib
if __name__=='__main__': sys.path.insert(0,os.environ.get('SHINE_LIB') or os.path.dirname(os.path.abspath(__file__)))
from common import *; import shine as S,refine as X,lids as D
ON=os.environ.get('FACELAB_LASHES','1')!='0'; BACKUP='lashes_before.npz'
DOWN,OUT=.0009,.00035       # metres: how far from the middle of the lid edge towards the eyeball the roots sit, and how far they stay in front of the skin at least
DARK,HOW,SOFT=(.075,.048,.043),.75,2.2      # colour of the edge (linear light), how much of it, softness in pixels of a 2048 picture
bary=lambda n:np.array([(i,j,n-i-j) for i in range(n+1) for j in range(n+1-i)],float)/n
class Ball:
    """radius of an eyeball by direction, from its own points"""
    def __init__(s,Q):
        from scipy.spatial import cKDTree; f=Q[:,1]>np.quantile(Q[:,1],.35); s.c=np.linalg.lstsq(np.c_[2*Q[f],np.ones(f.sum())],(Q[f]**2).sum(1),rcond=None)[0][:3]; e=Q-s.c; s.r=np.linalg.norm(e,axis=1); s.t=cKDTree(e/s.r[:,None])
    def out(s,Y): v=Y-s.c; n=np.linalg.norm(v,axis=1); d,i=s.t.query(v/n[:,None],k=4); w=1/(d+1e-3); w/=w.sum(1,keepdims=True); return n-(s.r[i]*w).sum(1)
def normals(P,F): n=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); return n/(np.linalg.norm(n,axis=1,keepdims=True)+1e-15)
class Game:
    """the game's own head of a woman: which points are the upper lashes and their roots, and where on the lid the roots sit"""
    def __init__(s):
        from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components; h=X.head('female'); b,l,e=h.parts['base'],h.parts['eyelash'],h.parts['eye']; s.b=b; s.P,s.F,s.L=b['P'],b['F'],l['P']; L=s.L; f=l['F']; s.up=np.zeros(len(L),bool); s.root=np.zeros(len(L),bool)
        c=connected_components(coo_matrix((np.ones(len(f)*2),(np.r_[f[:,0],f[:,1]],np.r_[f[:,1],f[:,2]])),(len(L),len(L))),directed=False)[1]; s.eye={sg:e['P'][e['P'][:,0]*sg>0] for sg in(1,-1)}; s.ball={sg:Ball(q) for sg,q in s.eye.items()}
        for k in(c==j for j in np.unique(c)): s.up[k]=L[k,2].mean()>s.eye[1 if L[k,0].mean()>0 else -1].mean(0)[2]+.002
        for sg,G in s.ball.items(): s.root|=s.up&(L[:,0]*sg>0)&(G.out(L)<.0012)
        s.at=s.anchors(DOWN); s.edge=s.strip()
    def closest(s,p,w=bary(16)):
        k=np.argsort(np.linalg.norm(s.P[s.F].mean(1)-p,axis=1))[:60]; y=(s.P[s.F[k]][:,None]*w[None,:,:,None]).sum(2); e=np.linalg.norm(y-p,axis=2); a,c=np.unravel_index(e.argmin(),e.shape); return k[a],w[c],y[a,c]
    def anchors(s,down):
        """for each root: triangle of the skin, place in it, which way its normal looks, distance from the skin"""
        o=[]
        for v in np.where(s.root)[0]:
            r=s.L[v]; t,w,A=s.closest(r); n=normals(s.P,s.F[t][None])[0]; far=abs((r-A)@n); flip=1 if n[1]>0 or n[2]<0 else -1; d=np.cross([1.,0,0],n*flip); d*=-np.sign(d[1])
            if down: t,w,_=s.closest(A+d*down)
            o.append((v,t,w,flip,far))
        return o
    def strip(s,w=bary(12)):
        """triangles of the edge of the upper lid, from the eyeball outwards, as long as the skin looks down"""
        from scipy.spatial import cKDTree; P,F=s.P,s.F; g=P[F].mean(1); N=normals(P,F); N*=np.sign((N[:,1]*(g[:,1]-P[:,1].mean())).sum()); good=N[:,2]<-.35; on=np.zeros(len(F),bool)
        for sg,G in s.ball.items():      # where the lid touches the ball
            k=np.where((np.linalg.norm(g-s.eye[sg].mean(0),axis=1)<.03)&(g[:,0]*sg>0))[0]; y=(P[F[k]][:,None]*w[None,:,:,None]).sum(2).reshape(-1,3); gap=np.abs(G.out(y)); m=np.abs(s.L[s.up&(s.L[:,0]*sg>0),0]); ok=(y[:,1]>G.c[1]+.004)&(gap<.0006)&(y[:,2]>G.c[2]+.001)
            for x in np.linspace(m.min(),m.max(),14):
                q=np.where(ok&(np.abs(np.abs(y[:,0])-x)<.0008))[0]
                if len(q): on[k[q[np.argmin(gap[q])]//len(w)]]=True
        on[[a[1] for a in s.anchors(0)]]=True; near=cKDTree(s.L[s.root]).query(g)[0]<.0065; _,i=np.unique(np.round(P,5),axis=0,return_inverse=True); f=i.reshape(-1)[F]
        for _ in range(4): v=np.zeros(f.max()+1,int); np.add.at(v,f[on].ravel(),1); on|=((v[f]>0).sum(1)>=2)&good&near
        return on&good
_g=[]
def game():
    if not _g: _g.append(Game())
    return _g[0]
def seat(El,Eb):
    """the lash part with its roots on the lid of this head, in every frame. Between the roots the movement runs evenly along the lid"""
    g=game(); fk=X.tris(Eb); assert fk.shape==g.F.shape and (fk==g.F).all() and len(El['P'])==len(g.L); fb={int(round(x['time'])):x['P'][:,:3].astype(float) for x in Eb['frames']}
    def put(p,skin):
        y=p[:,:3].astype(float); d=np.zeros_like(y); n=normals(skin,g.F)
        for sg in(1,-1):
            a=sorted((q for q in g.at if g.L[q[0],0]*sg>0),key=lambda q:g.L[q[0],0]); xs=[g.L[q[0],0] for q in a]; m=np.array([(skin[g.F[t]]*w[:,None]).sum(0)+n[t]*fl*max(far,OUT)-y[v] for v,t,w,fl,far in a]); k=np.where(g.up&(g.L[:,0]*sg>0))[0]
            for c in range(3): d[k,c]=np.interp(g.L[k,0],xs,np.convolve(np.r_[m[0,c],m[:,c],m[-1,c]],[.2,.6,.2],'valid'))
        q=np.array(p); q[:,:3]=(y+d).astype(q.dtype); return q,np.linalg.norm(d,axis=1).max()
    P,most=put(El['P'],Eb['P'][:,:3].astype(float)); fr=[]
    for x in El['frames']: q,m=put(x['P'],fb[int(round(x['time']))]); fr.append(dict(x,P=q)); most=max(most,m)
    return dict(El,P=P,frames=fr),most
def shade(pic):
    """skin picture with the dark edge. pic: uint8"""
    import cv2; g=game(); W=pic.shape[0]; uv=g.b['uv']; xy=np.c_[(uv[:,0]%1)*W,((1-uv[:,1])%1)*W]; p,j,w=X.fill(xy,g.b['FV'][g.edge],W,W); Y=(g.P[g.F[g.edge][j]]*w[...,None]).sum(1); a=np.zeros(len(p))
    for sg in(1,-1): s=Y[:,0]*sg>0; r=g.L[g.root&(g.L[:,0]*sg>0)]; r=r[np.argsort(np.abs(r[:,0]))]; x=np.abs(Y[s,0]); a[s]=np.clip((x-(abs(r[0,0])-.0008))/.0022,0,1)*np.clip((np.interp(x,np.abs(r[:,0]),r[:,2])+.0011-Y[s,2])/.0007,0,1)
    m=np.zeros(W*W,np.float32); np.maximum.at(m,p,a.astype(np.float32)); m=cv2.GaussianBlur(m.reshape(W,W),(0,0),SOFT*W/2048)[...,None]*HOW; l=np.log((pic/255.)**2.2+1e-4); return (np.exp(l*(1-m)+np.minimum(np.log(np.array(DARK)),l)*m).clip(0,1)**(1/2.2)*255).round().astype(np.uint8)
# ---------- the file
def parts(r):
    import tw_formats; m=tw_formats.parse_metamesh_record(r['rec']); nm={bytes(s['guid']):s for s in m['submeshes']}; E={e['owner']:sdk_mesh.parse_edit(X.blob(e)) for e in r['ents'] if e['type']==sdk_mesh.EDIT_DATA and e['owner'] in nm}; one=lambda t:next((g for g in E if nm[g]['strings']==[t] and '.lod' not in nm[g]['name']),None); return m,nm,E,one('face_base_mesh'),one('face_eyelash_mesh')
def store(e,raw): c=bytes(tpac.lz4_compress(raw)); return dict(e,raw=len(raw),st=min(len(c),len(raw)),stored=c if len(c)<len(raw) else raw,hash=struct.pack('<Q',tpac.xxh64(raw)))
def undo(f,I):
    """mesh and skin picture as they were before this step, or None"""
    b=os.path.join(os.path.dirname(f),BACKUP)
    if not os.path.exists(b): return None
    z=np.load(b); r=X.mesh(I); raw=X.blob(D.entry(D.skin(I)))
    if X.mark(r)!=str(z['mesh']) or hashlib.sha256(raw).hexdigest()!=str(z['after']): return None
    o=bytearray(raw)
    for v,c in zip(z['at'],z['old']): o[v:v+8]=c.tobytes()
    R=dict(r,rec=z['rec'].tobytes()); R['rechash']=struct.pack('<Q',tpac.xxh64(R['rec'])); R['ents']=[store(e,z[f'e{i}'].tobytes()) if f'e{i}' in z else e for i,e in enumerate(r['ents'])]; return R,bytes(o)
def swap(I,R): return [R if x is X.mesh(I) else x for x in I]
def add(f):
    import build_heads as B; d=os.path.dirname(f); h,I=S.read(f); u=undo(f,I)
    if u: I=swap(I,u[0])
    r=X.mesh(I); name=r['name']
    if not name.endswith('_f'): return 'lashes: men have none'
    m,nm,E,b,l=parts(r); E[l],most=seat(E[l],E[b]); old={}; R=dict(r,ents=[])
    for i,e in enumerate(r['ents']):
        if e['owner']==l and e['type'] in(sdk_mesh.EDIT_DATA,sdk_mesh.VERTEX_STREAM): was=X.blob(e); old[f'e{i}']=np.frombuffer(was,np.uint8); e=store(e,sdk_mesh.pack_edit(E[l]) if e['type']==sdk_mesh.EDIT_DATA else sdk_mesh.stream_blob(E[l],sdk_mesh.parse_stream(was)[0]))
        R['ents'].append(e)
    R['rec']=B.rebuild_record(r['rec'],m,name,name,E,{g:g for g in nm}); R['rechash']=struct.pack('<Q',tpac.xxh64(R['rec']))
    if not u and most<.0006: return 'already on the edge of the lid, nothing changed'      # from a shared file, or done before. A second time moves them by up to 0.3 mm, a head without them needs 3 mm
    H=D.skin(I); raw=u[1] if u else X.blob(D.entry(H)); t=tpac.parse_tex_record(H['rec']+bytes(16),0); t=t[0] if isinstance(t,tuple) else t; pic=np.asarray(tpac.decode_blocks(raw[:tpac.mip_bytes(t['w'],t['h'],t['format'])],t['w'],t['h'],t['format'])).astype(np.uint8)[...,:3]; out,at=D.rewrite(t,raw,pic.astype(np.float32),shade(pic).astype(np.float32))
    z=os.path.join(d,'lashes_new.npz'); np.savez_compressed(z,at=at,old=np.array([np.frombuffer(raw[v:v+8],np.uint8) for v in at]).reshape(-1,8),after=hashlib.sha256(out).hexdigest(),mesh=X.mark(R),rec=np.frombuffer(r['rec'],np.uint8),**old); os.replace(z,os.path.join(d,BACKUP)); D.put(f,h,swap(I,R),H,out)      # the way back first
    return f'upper lashes on the edge of the lid, moved by up to {most*1000:.1f} mm, dark edge on {len(at)} small blocks of the skin picture'
def remove(f):
    h,I=S.read(f); u=undo(f,I)
    if not u: return 'nothing to take back'
    I=swap(I,u[0]); D.put(f,h,I,D.skin(I),u[1]); os.remove(os.path.join(os.path.dirname(f),BACKUP)); return 'lashes as before'
def after_build(f):
    """for run_method.py: never stops a build"""
    if not ON: return 'lash correction switched off'
    try: return add(f)
    except Exception as e:
        for x in(f+'.new',os.path.join(os.path.dirname(f),'lashes_new.npz')):
            if os.path.exists(x): os.remove(x)
        return f'lashes left as the method made them ({type(e).__name__}: {e})'
if __name__=='__main__':
    do,f=sys.argv[1],os.path.abspath(sys.argv[2]); print(add(f) if do=='add' else remove(f) if do=='remove' else 'corrected' if undo(f,S.read(f)[1]) else 'not corrected')

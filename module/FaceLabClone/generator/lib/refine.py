"""Two small corrections of a finished head.tpac, whatever method made it. No rebuild, no graphics card. Each has its own switch, both are ON. A build uses them when the method.json says "refine": true.
  forehead : the hair of the game is stiff and fits the game's own skull. A taller forehead pokes through and cuts the hairline. Where the game's hairstyles cover the head,
             it goes back to the game's shape: the more hairstyles cover a place, the closer. Nothing below the brows moves, no brow, ear, eye or mouth.
  eyes     : the painted iris slides on the eyeball until it sits in the lid opening as in the person's front photos (landmarks). No point of ball or lids moves, so blinking and looking aside stay.
  refine.py add <head.tpac> [forehead] [eyes]   |   refine.py remove <head.tpac>   |   refine.py check <head.tpac>
add keeps the old meshes in head_before_refine.tpac and always starts from them, so it can run again with other choices. The shine map and the skin picture are not touched."""
import os,sys,json,glob,struct,hashlib,zlib,base64
HERE=os.path.dirname(os.path.abspath(__file__))
if __name__=='__main__': sys.path.insert(0,os.environ.get('SHINE_LIB') or HERE)
from common import *; import shine as S
ON=[n for n,v in(('forehead','FACELAB_FOREHEAD'),('eyes','FACELAB_EYES')) if os.environ.get(v,'1')!='0']       # the two switches
BACKUP,NOTE='head_before_refine.tpac','refine.json'
BROW=[70,63,105,66,107,55,65,52,53,46,300,293,334,296,336,285,295,282,283,276]
sm=lambda t:np.clip(t,0,1)**2*(3-2*np.clip(t,0,1))
# ---------- the head as the game shows it
_h={}
def head(sex):
    if sex not in _h: import fl; _h[sex]=fl.Head(sex)
    return _h[sex]
def weights(h,ver):
    """the standard face sliders of a resting face. Frames 60, 61 and 62 are looks to the right, left and up, not weight, build and height: up to v5.2 they were mixed in here, so the irises were set on a face that looked up and a little sideways, and at rest they stood too low and 1 of them too close to the nose"""
    w={}
    for k,(t,a,b) in h.keys.items():
        if a!=b and t<60: w[t]=a+(b-a)*min(range(16),key=lambda i:abs(a+(b-a)*i/15))/15
    w.update({59:1.,60:0.,61:0.,62:0.}); return w
def shown(E,w):
    P=E['P'][:,:3].astype(float); return P+sum(w[int(round(f['time']))]*(f['P'][:,:3].astype(float)-P) for f in E['frames'] if int(round(f['time'])) in w and int(round(f['time'])))
def tris(E): return E['V']['pi'].astype(int)[E['F'].astype(int)]
def fill(xy,F,W,H):
    """every pixel inside every triangle: (pixel, triangle, weights)"""
    import torch; x=torch.as_tensor(xy,dtype=torch.float32); a,b,c=x[F[:,0]],x[F[:,1]],x[F[:,2]]; lo=torch.minimum(torch.minimum(a,b),c); hi=torch.maximum(torch.maximum(a,b),c)
    x0=(lo[:,0]-.5).ceil().clamp(0,W).long(); x1=(hi[:,0]-.5).floor().clamp(-1,W-1).long(); y0=(lo[:,1]-.5).ceil().clamp(0,H).long(); y1=(hi[:,1]-.5).floor().clamp(-1,H-1).long()
    A=(b[:,0]-a[:,0])*(c[:,1]-a[:,1])-(b[:,1]-a[:,1])*(c[:,0]-a[:,0]); w=(x1-x0+1).clamp(0); n=w*(y1-y0+1).clamp(0); n[A.abs()<1e-9]=0; t=torch.arange(len(F)).repeat_interleave(n); off=torch.arange(len(t))-(n.cumsum(0)-n).repeat_interleave(n)
    px=x0[t]+off%w[t].clamp(1); py=y0[t]+off//w[t].clamp(1); X=px+.5; Y=py+.5; a,b,c=a[t],b[t],c[t]; w0=((c[:,0]-b[:,0])*(Y-b[:,1])-(c[:,1]-b[:,1])*(X-b[:,0]))/A[t]; w1=((a[:,0]-c[:,0])*(Y-c[:,1])-(a[:,1]-c[:,1])*(X-c[:,0]))/A[t]; w2=1-w0-w1; q=(w0>=0)&(w1>=0)&(w2>=0)
    B=torch.stack([w0[q],w1[q],w2[q]],1).numpy().astype(float); return (py*W+px)[q].numpy(),t[q].numpy(),B/B.sum(1,keepdims=True)
# ---------- forehead
CEN=np.array([0,.04,1.685]); AZ,EL,RES=1.5,(-.35,1.35),70.      # directions seen from the middle of the skull: half width, heights, map points per radian
SHP=(int((EL[1]-EL[0])*RES),int(2*AZ*RES)); LO,HI=.05,.30       # share of the hairstyles: nothing below LO, fully the game's shape from HI
UP=(.002,.030)                                                  # metres above the brows: nothing moves up to the first, free from the second
def polar(X): v=np.asarray(X,float)-CEN; r=np.linalg.norm(v,axis=1); return np.arctan2(v[:,0],v[:,1]),np.arcsin(np.clip(v[:,2]/r,-1,1)),r
def radius(P,F,at):
    """distance of a surface from the middle of the skull in given directions (outermost layer)"""
    k=6; W,H=SHP[1]*k,SHP[0]*k; a,e,r=polar(P); xy=np.c_[(a+AZ)*RES*k,(EL[1]-e)*RES*k]; q=xy[F]; F=F[(np.ptp(q[...,0],axis=1)<RES*k*1.5)&(q[...,0].max(1)>0)&(q[...,0].min(1)<W)&(q[...,1].max(1)>0)&(q[...,1].min(1)<H)]
    p,t,w=fill(xy,F,W,H); G=np.full(W*H,-1.); np.maximum.at(G,p,(r[F[t]]*w).sum(1)); from scipy.ndimage import map_coordinates; G=G.reshape(H,W); G=np.where(G>0,G,np.nan)
    return map_coordinates(G,[(EL[1]-at[1])*RES*k-.5,(at[0]+AZ)*RES*k-.5],order=1,mode='nearest')
def neighbours(P,F):
    from scipy.sparse import coo_matrix; _,i=np.unique(np.round(P,5),axis=0,return_inverse=True); i=i.reshape(-1); n=i.max()+1; f=i[F]; e=np.unique(np.sort(np.vstack([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]),1),axis=0); e=e[e[:,0]!=e[:,1]]
    A=coo_matrix((np.ones(len(e)*2),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(n,n)).tocsr(); return i,A,np.maximum(np.asarray(A.sum(1)).ravel(),1)[:,None]
def forehead(E,sex,ver):
    """movement of every skin point in metres, and the largest one"""
    from scipy.ndimage import map_coordinates; h=head(sex); w=weights(h,ver); X=shown(E,w); F=tris(E); V=[p['E'] for p in h.parts.values() if p['tags']==['face_base_mesh']][0]; v0=shown(V,weights(h,{}))
    M=np.frombuffer(zlib.decompress(base64.b64decode(json.load(open(os.path.join(HERE,'hair_cover.json')))[sex])),np.uint8).reshape(SHP).astype(float)/255; eb=np.load(os.path.join(PREP,f'emb_{sex}.npz')); brow=((X[F[eb['tri']]]*eb['bary'][...,None]).sum(1))[BROW][:,2].max()
    a,e,r=polar(X); c=map_coordinates(M,[(EL[1]-e)*RES-.5,(a+AZ)*RES-.5],order=1,mode='nearest'); c=np.where(np.abs(a)>AZ-.03,0,c); r0=radius(v0,tris(V),(a,e)); r0=np.where(np.isfinite(r0),r0,r); free=sm((X[:,2]-brow-UP[0])/(UP[1]-UP[0]))
    o=-(X-CEN)/r[:,None]*(np.maximum(r-r0,0)*sm((c-LO)/(HI-LO))*free)[:,None]; i,A,D=neighbours(E['P'][:,:3].astype(float),F); x=np.zeros((len(D),3)); x[i]=o; fr=np.zeros(len(D)); fr[i]=free; x=(.5*x+.5*(A@x)/D)*np.minimum(1,fr*4)[:,None]; x[np.linalg.norm(x,axis=1)<2e-5]=0; return x[i]
def spread(P,o,Q):
    """the same movement for the coarser far-away skins"""
    from scipy.spatial import cKDTree; d,i=cKDTree(P).query(Q,k=3); w=1/(d+1e-6)**2; x=(o[i]*w[...,None]).sum(1)/w.sum(1)[:,None]; x[(d[:,0]>.012)|(np.linalg.norm(x,axis=1)<2e-5)]=0; return x
# ---------- eyes
STD,LOW,HIGH=.58,.52,.66        # iris centre in the opening (0 lower lid, 1 upper lid): without a front photo, and the limits
ACROSS=dict(female=.455,male=.470)   # iris centre across the opening of the resting eye (0 inner, 1 outer corner). The game's own heads have .44 and .45, front photos ask for about .46 and .50
SIDE=3.2                        # mm an iris may go sideways
KNEE,SOFT=.21,.22               # beyond KNEE the eye picture runs slower, so its red outer half stays out of sight
N,STEP=300,.00014
def points(files):
    """(name, 478 points) of the person in every photo: the ones this build has found, because it knows who is meant when a photo shows several people. Else read from the photos"""
    w=os.environ.get('FACELAB_WORK'); k=glob.glob(os.path.join(glob.escape(w),'photosN_*.pkl')) if w else []
    if len(k)==1:
        import pickle; return [(p['file'],p['L'][:,:2]/p['scale']) for p in pickle.load(open(k[0],'rb'))[1]]
    import fl; from PIL import Image,ImageOps; o=[]
    for f in files:
        try: r=fl.landmarks(np.array(ImageOps.exif_transpose(Image.open(f)).convert('RGB')),1400)
        except Exception: r=None
        if r is not None: o.append((f,r[0][:,:2]))
    return o
def photo_height(files):
    """(height, how many front photos)"""
    o=[]
    for f,L in points(files):
        a,b=np.linalg.norm(L[1]-L[33]),np.linalg.norm(L[1]-L[263])
        if abs(a-b)/(a+b)>.12: continue            # head turned aside
        up=(L[10]-L[152])/np.linalg.norm(L[10]-L[152])
        for ic,ring,U,D in((468,(469,471),(160,159,158),(144,145,153)),(473,(474,476),(385,386,387),(373,374,380))): u=(L[list(U)].mean(0)-L[ic])@up; l=(L[ic]-L[list(D)].mean(0))@up; o.append((l/(u+l),min(np.linalg.norm(L[ring[0]]-L[ring[1]]),60.),f)) if u+l>4 else None
    return (float(np.clip(np.average([x[0] for x in o],weights=[x[1] for x in o]),LOW,HIGH)),len({x[2] for x in o})) if o else (STD,0)
class View:
    """straight look at both eyes: which point of the ball every pixel shows, and if the lids leave it open"""
    def __init__(s,X,Ee,B,Eb):
        Fb=tris(Eb); Fe=tris(Ee); s.F=Ee['F'].astype(int); s.o=[]
        for sg in(1,-1):
            c=X[X[:,0]*sg>0].mean(0); ox,oz=c[0]-N/2*STEP,c[2]+N/2*STEP
            def lay(P,F):
                xy=np.c_[(P[:,0]-ox)/STEP,(oz-P[:,2])/STEP]; q=xy[F]; k=np.where((q[...,0].max(1)>0)&(q[...,0].min(1)<N)&(q[...,1].max(1)>0)&(q[...,1].min(1)<N)&(P[F][...,1].mean(1)>.05))[0]; a,t,w=fill(xy,F[k],N,N); y=(P[F[k][t],1]*w).sum(1); D=np.full(N*N,-9.); np.maximum.at(D,a,y); m=y>=D[a]-1e-12; return D,a[m],k[t[m]],w[m]
            D,a,t,w=lay(X,Fe); s.o.append((a,t,w,((D>lay(B,Fb)[0])&(D>-8)).reshape(N,N)))
    def see(s,uv):
        for a,t,w,v in s.o: r=np.full(N*N,9.); r[a]=np.linalg.norm((uv[s.F[t]]*w[...,None]).sum(1)-.5,axis=1); yield r.reshape(N,N),v
    def place(s,uv):
        """per eye (x>0 first): iris centre across (0 inner, 1 outer corner) and up (0 lower, 1 upper lid), width and height of the opening in mm"""
        o=[]
        for (r,v),sg in zip(s.see(uv),(1,-1)):
            y,x=np.where(r<.07); cx,cy=x.mean(),y.mean(); xs=np.where(v.sum(0)>8)[0]; t=(cx-xs.min())/np.ptp(xs); z=np.where(v[:,int(cx)-3:int(cx)+4].mean(1)>.5)[0]
            o.append((t if sg>0 else 1-t,(z.max()-cy)/(np.ptp(z)+1),np.ptp(xs)*STEP*1000,(np.ptp(z)+1)*STEP*1000))
        return o
IRIS=.155                       # edge of the iris on the eye picture
class Paint:
    """lays the eye picture flat on the front of both balls, the same size on both. The ball has only a few points inside the iris. Moving the picture along its own bent places pulled the pupil off the middle of the iris,
    in each eye differently. On a straight map every triangle shows the picture undistorted, so pupil and iris stay round and in one middle wherever they go"""
    def __init__(s,X,E,uv0,V):
        s.Y=X[E['V']['pi'].astype(int)]*1000; s.F=E['F'].astype(int); u=uv0-.5; q=np.linalg.norm(u,axis=1); s.k=[s.Y[:,0]*sg>0 for sg in(1,-1)]; J=[np.linalg.lstsq(np.c_[s.Y[k&(q<.2)][:,[0,2]],np.ones((k&(q<.2)).sum())],u[k&(q<.2)],rcond=None)[0] for k in s.k]
        s.mid=[np.linalg.solve(j[:2].T,-j[2]) for j in J]; s.sign=np.sign([J[0][0,0],J[0][1,1]]); s.size=float(np.mean([np.sqrt(abs(np.linalg.det(j[:2]))) for j in J])); n=lambda uv:sum((r<IRIS).sum() for r,_ in V.see(uv)); s.size*=float(np.sqrt(n(s.at(np.zeros((2,2))))/n(uv0)))      # the iris keeps its size
    def at(s,mv):
        """mv: per eye (x>0 first) mm to +x and mm lower"""
        o=np.zeros((len(s.Y),2))
        for k,m,(dx,dn) in zip(s.k,s.mid,mv): o[k]=(s.Y[k][:,[0,2]]-m-[dx,-dn])*s.sign*s.size
        r=np.linalg.norm(o,axis=1); t=np.linalg.norm(o[s.F],axis=2).min(1)<IRIS+.015; iris=np.zeros(len(o),bool); iris[s.F[t].ravel()]=True; return .5+o*(np.where((r>KNEE)&~iris,KNEE+(r-KNEE)*SOFT,np.minimum(r,.34))/np.maximum(r,1e-9))[:,None]
def eyes(Ee,Eb,sex,ver,files,keep=False):
    """new picture places of the eyeball, and what was done in words. Each iris goes to the same place in its own lid opening: the height from the photos, and across as in front photos and on the game's own heads (ACROSS).
    Every ball is seated in its own lids, so 1 iris can sit high and the other low, and the eyes seem to look different ways. That is why each eye has its own way to go
    keep: for finished heads (gaze.py). The height stays as it is, unless it is far off, and None comes back when the irises stand right already"""
    h=head(sex); w=weights(h,ver); X,B=shown(Ee,w),shown(Eb,w); uv0=[p['E'] for p in h.parts.values() if p['tags']==['face_eye_mesh']][0]['V']['uv0'].astype(float); V=View(X,Ee,B,Eb); was=V.place(Ee['V']['uv0'].astype(float)); up=float(np.mean([p[1] for p in was])); ok=keep and LOW-.02<up<HIGH+.02 and abs(was[0][1]-was[1][1])<.05; goal,n=(up,0) if ok else photo_height(files); mv=np.zeros((2,2)); paint=Paint(X,Ee,uv0,V); at=V.place(paint.at(mv))
    side=ACROSS[sex]
    if ok and max(abs(p[0]-side) for p in was)<.012: return None,'across '+' and '.join(f'{p[0]:.0%}' for p in was)
    for _ in range(12):
        for j,(sg,p) in enumerate(zip((1,-1),at)): mv[j]+=.9*np.array([sg*(side-p[0])*p[2],(p[1]-goal)*p[3]])
        mv[:,0]=np.clip(mv[:,0],-SIDE,SIDE); mv[:,1]=np.clip(mv[:,1],-2,8); uv=paint.at(mv); at=V.place(uv)
    red=max(r[v].max() for r,v in V.see(uv)); f=lambda o:' and '.join(f'{p[1]:.0%}' for p in o)
    return uv,f'iris, right and left eye: {mv[0,1]:.1f} and {mv[1,1]:.1f} mm lower, from {f(was)} to {f(at)} of the opening, goal {goal:.0%} from {n} front photo(s), across from {np.mean([p[0] for p in was]):.0%} to {np.mean([p[0] for p in at]):.0%}, {mv[0,0]:+.1f} and {mv[1,0]:+.1f} mm sideways, picture edge {red:.2f}'
# ---------- the file
def blob(e): return bytes(tpac.lz4_decompress(e['stored'],e['raw'])) if e['st']<e['raw'] else e['stored']
def mesh(I): return [r for r in I if HX(r['type'])==MESH and r['name'].endswith(('_head_f','_head_m'))][0]
def mark(r): return hashlib.sha256(r['rec']+b''.join(blob(e) for e in r['ents'])).hexdigest()
def change(r,what,ver,files):
    import build_heads as B,tw_formats; m=tw_formats.parse_metamesh_record(r['rec']); nm={bytes(s['guid']):s for s in m['submeshes']}; name=r['name']; sex='female' if name.endswith('_f') else 'male'
    E={e['owner']:sdk_mesh.parse_edit(blob(e)) for e in r['ents'] if e['type']==sdk_mesh.EDIT_DATA and e['owner'] in nm}; one=lambda t:[g for g in E if nm[g]['strings']==[t] and '.lod' not in nm[g]['name']][0]; b=one('face_base_mesh'); say=[]; new={}
    if 'forehead' in what:
        o=forehead(E[b],sex,ver); P=E[b]['P'][:,:3].astype(float); say.append(f'forehead: {(np.abs(o).max(1)>0).sum()} of {len(o)} points, up to {np.linalg.norm(o,axis=1).max()*1000:.1f} mm')
        for g in E:
            s=nm[g]
            if g==b: x=o
            elif '.lod' in s['name'] and len(E[g]['P'])>40: x=spread(P,o,E[g]['P'][:,:3].astype(float))
            else: continue
            if np.any(x): new[g]=B.morph(E[g],None,x)[0]
    if 'eyes' in what:
        g=one('face_eye_mesh'); uv,t=eyes(E[g],E[b],sex,ver,files); say.append(t)
        if uv is not None: x=dict(E[g]); V=np.array(x['V']); V['uv0']=uv.astype(V['uv0'].dtype); x['V']=V; new[g]=x
    E.update(new); R=dict(r); R['ents']=[]
    for e in r['ents']:
        e=dict(e)
        if e['owner'] in new and e['type'] in(sdk_mesh.EDIT_DATA,sdk_mesh.VERTEX_STREAM):
            raw=sdk_mesh.pack_edit(new[e['owner']]) if e['type']==sdk_mesh.EDIT_DATA else sdk_mesh.stream_blob(new[e['owner']],sdk_mesh.parse_stream(blob(e))[0]); c=bytes(tpac.lz4_compress(raw)); c=c if len(c)<len(raw) else raw; e.update(raw=len(raw),st=len(c),stored=c,hash=struct.pack('<Q',tpac.xxh64(raw)))
        R['ents'].append(e)
    if new: R['rec']=B.rebuild_record(r['rec'],m,name,name,E,{g:g for g in nm}); R['rechash']=struct.pack('<Q',tpac.xxh64(R['rec']))
    return R,'; '.join(say)
def start(f):
    """file parts and the untouched mesh: from the backup if the head now is one that this tool made"""
    d=os.path.dirname(f); h,I=S.read(f); n=os.path.join(d,NOTE); b=os.path.join(d,BACKUP); r=mesh(I)
    if os.path.exists(n) and os.path.exists(b) and json.load(open(n))['mesh']==mark(r): return h,I,r,mesh(S.read(b)[1]),True
    return h,I,r,r,False
def put(f,h,I,old,new): t=f+'.new'; S.write(t,h,[new if r is old else r for r in I]); S.read(t); os.replace(t,f)
def add(f,what,files=None,keep=True):
    assert what and set(what)<={'forehead','eyes'}; d=os.path.dirname(f); h,I,cur,src,ours=start(f); v=os.path.join(d,'version.json'); ver=json.load(open(v,encoding='utf-8')) if os.path.exists(v) else {}
    files=sorted(glob.glob(os.path.join(glob.escape(os.path.dirname(os.path.dirname(d))),'inputs','*'))) if files is None else files; new,say=change(src,what,ver,files)
    if not ours and keep: S.write(os.path.join(d,BACKUP+'.new'),h,[src]); os.replace(os.path.join(d,BACKUP+'.new'),os.path.join(d,BACKUP))
    put(f,h,I,cur,new)
    if keep: json.dump(dict(what=sorted(what),mesh=mark(new),done=say),open(os.path.join(d,NOTE),'w'),indent=1)
    return say
def remove(f):
    h,I,cur,src,ours=start(f)
    if not ours: return 'nothing to take back'
    put(f,h,I,cur,src); os.remove(os.path.join(os.path.dirname(f),NOTE)); return 'meshes as before'
def after_build(f,files,ver=None):
    """for run_method.py: never stops a build"""
    if not ON: return 'forehead and eye corrections switched off'
    try: return add(f,ON,files)
    except Exception as e:
        if os.path.exists(f+'.new'): os.remove(f+'.new')
        return f'no correction, the head is as the method made it ({type(e).__name__}: {e})'
if __name__=='__main__':
    do,f=sys.argv[1],os.path.abspath(sys.argv[2])
    if do=='add': print(add(f,sys.argv[3:] or ['forehead','eyes']))
    elif do=='remove': print(remove(f))
    elif do=='check': print('corrected: '+json.load(open(os.path.join(os.path.dirname(f),NOTE)))['done'] if start(f)[4] else 'not corrected')

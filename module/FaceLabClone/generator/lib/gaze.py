"""The eyes of method v5.3 for a head that was built before it, without a new build and without a graphics card: both irises stand where they do in front photos (refine.ACROSS), not too close to the nose.
Only the picture places of the eyeballs change. No point of the head moves, and how high the irises stand stays, unless they are far off.
  gaze.py add <head.tpac>   |   gaze.py remove <head.tpac>   |   gaze.py check <head.tpac>
add keeps the old eyes in eyes_before.npz. It works before and after the new lashes, and both can be taken back in any order."""
import os,sys,json,glob,hashlib,struct
HERE=os.path.dirname(os.path.abspath(__file__))
if __name__=='__main__': sys.path.insert(0,HERE)
from common import *; import shine as S,refine as X,lashes as L
BACKUP='eyes_before.npz'
def parts(r):
    m,nm,E,b,_=L.parts(r); g=next(g for g in E if nm[g]['strings']==['face_eye_mesh'] and '.lod' not in nm[g]['name']); return E,b,g,[i for i,e in enumerate(r['ents']) if e['owner']==g and e['type'] in(sdk_mesh.EDIT_DATA,sdk_mesh.VERTEX_STREAM)]
def mark(r,k): return hashlib.sha256(b''.join(X.blob(r['ents'][i]) for i in k)).hexdigest()
def undo(f,I):
    """the mesh with the old eyes, or None"""
    b=os.path.join(os.path.dirname(f),BACKUP)
    if not os.path.exists(b): return None
    r=X.mesh(I); k=parts(r)[3]
    with np.load(b) as z: return dict(r,ents=[L.store(e,z[f'e{i}'].tobytes()) if i in k else e for i,e in enumerate(r['ents'])]) if mark(r,k)==str(z['after']) and all(f'e{i}' in z for i in k) else None
def put(f,h,I,R):
    """the head with another mesh. The lashes keep their way back: it knows its head by the whole mesh"""
    t=f+'.new'; S.write(t,h,L.swap(I,R)); S.read(t); b=os.path.join(os.path.dirname(f),L.BACKUP)
    if os.path.exists(b) and L.undo(f,I):
        with np.load(b) as z: d={k:z[k] for k in z.files}
        d['mesh']=X.mark(R); n=b[:-4]+'_new.npz'; np.savez_compressed(n,**d); os.replace(n,b)
    os.replace(t,f)
def add(f):
    d=os.path.dirname(f); h,I=S.read(f)
    if undo(f,I): return 'already straight, nothing changed'
    r=X.mesh(I); E,b,g,k=parts(r); v=os.path.join(d,'version.json'); ver=json.load(open(v,encoding='utf-8')) if os.path.exists(v) else {}
    files=sorted(glob.glob(os.path.join(glob.escape(os.path.dirname(os.path.dirname(d))),'inputs','*'))); uv,say=X.eyes(E[g],E[b],'female' if r['name'].endswith('_f') else 'male',ver,files,keep=True)
    if uv is None: return 'already straight, nothing changed: '+say
    V=np.array(E[g]['V']); V['uv0']=uv.astype(V['uv0'].dtype); e2=dict(E[g],V=V); old={}; R=dict(r,ents=list(r['ents']))
    for i in k: e=r['ents'][i]; was=X.blob(e); old[f'e{i}']=np.frombuffer(was,np.uint8); R['ents'][i]=L.store(e,sdk_mesh.pack_edit(e2) if e['type']==sdk_mesh.EDIT_DATA else sdk_mesh.stream_blob(e2,sdk_mesh.parse_stream(was)[0]))
    n=os.path.join(d,'eyes_new.npz'); np.savez_compressed(n,after=mark(R,k),**old); os.replace(n,os.path.join(d,BACKUP)); put(f,h,I,R); return say      # the way back first
def remove(f):
    h,I=S.read(f); u=undo(f,I)
    if not u: return 'nothing to take back'
    put(f,h,I,u); os.remove(os.path.join(os.path.dirname(f),BACKUP)); return 'eyes as before'
if __name__=='__main__':
    do,f=sys.argv[1],os.path.abspath(sys.argv[2]); print(add(f) if do=='add' else remove(f) if do=='remove' else 'straightened' if undo(f,S.read(f)[1]) else 'not straightened')

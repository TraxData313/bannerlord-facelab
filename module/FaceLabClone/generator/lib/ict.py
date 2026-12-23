"""load ICT-FaceKit (MIT) once -> work/fit/ict.npz in ICT units (cm-like), Bannerlord axes (+x = the person's right, y forward, z up)"""
from fl import *; import glob
from concurrent.futures import ProcessPoolExecutor
D=os.environ.get('FACELAB_ICT_RAW','')
def verts(f): return np.array([l.split()[1:4] for l in open(f) if l.startswith('v ')],np.float32)
if __name__=='__main__':
    J=json.load(open(D+'/vertex_indices.json')); f0=D+'/generic_neutral_mesh.obj'; idf=sorted(glob.glob(D+'/identity*.obj')); ex=[f for f in sorted(glob.glob(D+'/*.obj')) if 'generic_neutral' not in f and f not in idf]
    with ProcessPoolExecutor(10) as p: R=list(p.map(verts,[f0]+idf+ex))
    F=[]; 
    for l in open(f0):
        if l.startswith('f '):
            q=[int(s.split('/')[0])-1 for s in l.split()[1:]]; F+=[(q[0],q[k],q[k+1]) for k in range(1,len(q)-1)]
    V=R[0]; conv=lambda X:np.stack([-X[:,0],X[:,2],X[:,1]],1); print(V.min(0),V.max(0),len(F),len(idf),[os.path.basename(e) for e in ex])
    F=np.array(F)      # proper rotation, winding kept
    n=len(idf); ID=np.stack([conv(r-V) for r in R[1:n+1]]); EX=np.stack([conv(r-V) for r in R[n+1:]]); print('id rms per mode',np.sqrt((ID[:,:9409]**2).sum(-1).mean(1))[:12])
    np.savez(ICT,V=conv(V),F=F,ID=ID,EX=EX,EXN=[os.path.basename(e)[:-4] for e in ex],LM68=J['idx_to_landmark_verts'])

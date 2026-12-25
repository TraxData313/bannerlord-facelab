"""lids stay in front of the eyeball, at rest and through the blink; and the calm eyeball picture. Changes only what is packed, nothing in generator/lib"""
import numpy as np,torch; from scipy.spatial import cKDTree; from switches import on
STEPS=(0.,.2,.4,.6,.8,1.); GAP=.00035; DEEP=.0016; CLOSE={1:86,-1:87}; BOTH=88      # blink frames of the game's heads: x>0 eye, x<0 eye, both
_b=np.array([(i,j,6-i-j) for i in range(7) for j in range(7-i)],float)/6
class Ball:
    """radius of an eyeball by direction, from its own points"""
    def __init__(s,Q,front): u=np.linalg.lstsq(np.c_[2*Q[front],np.ones(front.sum())],(Q[front]**2).sum(1),rcond=None)[0]; s.c=u[:3]; e=Q-s.c; s.r=np.linalg.norm(e,axis=1); s.t=cKDTree(e/s.r[:,None])
    def out(s,X): v=X-s.c; n=np.linalg.norm(v,axis=1); u=v/n[:,None]; d,i=s.t.query(u,k=4); w=1/(d+1e-3); w/=w.sum(1,keepdims=True); return n-(s.r[i]*w).sum(1),u
def fair(Pu,Xu,F,Q,gap,reach=.0045,most=.0015):
    """the edge of the lid keeps the soft run it has on the game's own head: single points that the fit left too high or too low beside their neighbours move onto the line of those neighbours. Fades out 3.5 mm in front of the eyeball"""
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import dijkstra
    h=np.where((cKDTree(Q).query(Pu)[0]<.009)&(gap<.0035))[0]; e=np.vstack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); e=np.unique(np.sort(e,1),axis=0); w=np.linalg.norm(Pu[e[:,0]]-Pu[e[:,1]],axis=1)+1e-7; n=len(Pu); D=dijkstra(coo_matrix((w,(e[:,0],e[:,1])),(n,n)).tocsr(),directed=False,indices=h,limit=reach*2.5); M=Xu-Pu; d=np.zeros((n,3))
    for i,v in enumerate(h):
        j=np.where(np.isfinite(D[i]))[0]
        if len(j)<6: continue
        k=np.sqrt(np.exp(-(D[i,j]/reach)**2)); A=np.c_[np.ones(len(j)),(Pu[j]-Pu[v])/reach]; R=np.diag([0,.3,.3,.3]); c=np.linalg.lstsq(np.r_[A*k[:,None],R],np.r_[M[j]*k[:,None],np.zeros((4,3))],rcond=None)[0]; d[v]=(c[0]-M[v])*np.clip((.0035-gap[v])/.0025,0,1)
    a=np.linalg.norm(d,axis=1)[:,None]; return d*np.minimum(1,most/np.maximum(a,1e-9))
def rest(m,X0,r,ph,most=.35):
    """how far each lid has to come down (part of a full blink) so that the head at rest looks out of its eyes as open as the person does in the photos. The shape from the network and the squint taken out of it leave them wider.
    Per photo: opening on the photo / opening of the resting head seen by the same camera, so a turned head doesn't matter. Only photos that show the eye well and open. Never opens an eye"""
    import fit as F; O={-1:((386,374),(385,380),(387,373),(263,362)),1:((159,145),(158,153),(160,144),(33,133))}; out={}; say=[]
    op=lambda L,e:float(np.mean([np.linalg.norm(L[a]-L[b]) for a,b in e[:3]]))
    wide=lambda L,e:float(np.linalg.norm(L[e[3][0]]-L[e[3][1]]))
    b=m.h.parts['base']; P=b['P'].astype(float); mv={s:torch.as_tensor(b['frames'][CLOSE[s]].astype(float)-P,dtype=X0.dtype,device=X0.device) for s in(1,-1)}; R={1:[],-1:[]}; see=lambda X,c:F.project(m.lms(X),c,512,512)[0].detach().cpu().numpy()
    for j,i in enumerate(r['use']):
        c={k:v.to(X0.device) for k,v in r['cams'][j].items()}; L=ph[i]['L'][:,:2]; A=see(X0,c); both=[wide(L,O[s]) for s in(1,-1)]
        for s,n in((-1,"Left"),(1,"Right")):      # the left eye of the person is at x<0
            if ph[i]['bs'].get('eyeBlink'+n,0)<.3 and wide(L,O[s])>.6*max(both): R[s].append((op(L,O[s])/wide(L,O[s])/(op(A,O[s])/wide(A,O[s])),c))
    al=[x[0] for s in R for x in R[s]]
    if not al: return {1:0.,-1:0.},['no photo shows the eyes well, lids left as they are']
    for s in(1,-1):
        g=float(np.median([x[0] for x in R[s]] or al)); g=.5*g+.5*float(np.median(al)); c=(R[s] or R[-s])[0][1]; a0=op(see(X0,c),O[s]); lo,hi=0.,most      # half its own, half both eyes: a face squints with 1 eye by chance
        if g<1:
            for _ in range(12): t=(lo+hi)/2; lo,hi=(t,hi) if op(see(X0+t*mv[s],c),O[s])/a0>g else (lo,t)
        out[s]=(lo+hi)/2 if g<1 else 0.; say.append(f'{g:.0%} as open, blink {out[s]:.0%}')
    return out,say
def fix(m,X0,B,rounds=60,down=None):
    """down: {1:part,-1:part} of a blink the lids rest lower (see rest)"""
    if not down or not any(down.values()): return fix_(m,X0,B,rounds)
    global HAVE; b=m.h.parts['base']; P=b['P'].astype(float); low=sum(down[s]*(b['frames'][CLOSE[s]].astype(float)-P) for s in(1,-1)); HAVE=down
    try: X,d1,say,mv=fix_(m,X0+torch.as_tensor(low,dtype=X0.dtype,device=X0.device),B,rounds)
    finally: HAVE={}
    return X,d1-low,say,mv      # the closed frame of the game adds a full blink: take off what is there already
HAVE={}
def fix_(m,X0,B,rounds=60):
    """lids of Photo skin 3. Switch corner: only where 1 point of the outer half of a lid clearly sticks out of the line of its neighbours, the even lid line is used around it. Every other eye stays exactly as it is"""
    if not on('corner'): return solve(m,X0,B,rounds,False)
    A,a1,say,mv=solve(m,X0,B,rounds,False); C,c1,say2,_=solve(m,X0,B,rounds,True); b=m.h.parts['base']; inv=np.asarray(m.inv); n=inv.max()+1; first=np.zeros(n,int); first[inv]=np.arange(len(inv)); P=b['P'][first].astype(float); F=np.unique(inv[b['F']],axis=0); F=F[(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2])]; E0=m.h.parts['eye']['P'].astype(float); X=A.detach().cpu().numpy().astype(float)[first]; w=np.zeros(n)
    for i,sg in enumerate((1,-1)):
        Q=E0[E0[:,0]*sg>0]; G=Ball(Q,Q[:,1]>np.quantile(Q[:,1],.35)); g=G.out(P)[0]; d=np.abs(fair(P,X,F,Q,g,most=1.)[:,2])*((P[:,0]-G.c[0])*sg>0)*(np.abs(g)<.001); v=int(d.argmax()); z=np.clip((d[v]-.0009)/.0003,0,1); print('lid point standing out most: eye %d %.2f mm, repair %.0f%%'%(sg,d[v]*1000,z*100))
        if z>0: w+=z*np.clip((.012-np.linalg.norm(P-P[v],axis=1))/.003,0,1)*(P[:,0]*sg>0); say[i]=say2[i]
    if not w.any(): return A,a1,say,mv
    side=np.zeros(n)
    for sg in(1,-1): side[P[:,0]*sg>0]=w[P[:,0]*sg>0].any()
    w,side=w[inv][:,None],side[inv][:,None]; t=torch.as_tensor(w,dtype=A.dtype,device=A.device); E,e1,say3,_=solve(m,A*(1-t)+C*t,B,rounds,False)      # once more: the repaired eye stays in front of the ball through the blink
    for i,sg in enumerate((1,-1)):
        if w[(b['P'][:,0]*sg>0)].any(): say[i]=(say[i][0],say3[i][1])
    t=torch.as_tensor(side,dtype=A.dtype,device=A.device); E=A*(1-t)+E*t; e1=a1*(1-side)+e1*side; return E,e1,say,(float((E-X0).norm(dim=1).max())*1000,float(np.linalg.norm(e1,axis=1).max())*1000)
def solve(m,X0,B,rounds,line):
    """X0 skin, B eyeballs -> (skin at rest, extra for the closed frame), and how deep the ball was in mm (before, after)"""
    b=m.h.parts['base']; P=b['P'].astype(float); inv=np.asarray(m.inv); n=inv.max()+1; first=np.zeros(n,int); first[inv]=np.arange(len(inv)); F=np.unique(inv[b['F']],axis=0); F=F[(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2])]; Pu=P[first]; Xu=X0.detach().cpu().numpy().astype(float)[first]; E0=m.h.parts['eye']['P'].astype(float); d0=np.zeros((n,3)); d1=np.zeros((n,3)); say=[]
    for sg in(1,-1):
        k=E0[:,0]*sg>0; Q=E0[k]; fr=Q[:,1]>np.quantile(Q[:,1],.35); G,O=Ball(Q,fr),Ball(B[k],fr); mv=(b['frames'][CLOSE[sg]][first].astype(float)-Pu)*(1-HAVE.get(sg,0.)); near=(cKDTree(Q).query(Pu)[0]<.007)&(Pu[:,0]*sg>0); T_=F[near[F].any(1)]; S=lambda V:(V[T_][:,None]*_b[None,:,:,None]).sum(2).reshape(-1,3)
        need=[]
        for x in STEPS: g,u=G.out(S(Pu+x*mv)); need.append(np.where((g>.00005)&(u[:,1]>.12),np.minimum(g,GAP),-9.))
        # line: the edge of the lid lies as deep on the ball as on the game's own head, in and out, so it runs in 1 even line and no gap opens in the eye corner
        must=[q.copy() for q in need]
        if line: g,u=G.out(S(Pu)); near_=cKDTree(Q).query(S(Pu))[0]<.006; need[0]=np.where((g>-DEEP)&(u[:,1]>-.05)&near_,np.minimum(g,GAP),-9.); both=(need[0]>-9.)&(g<GAP)
        if line: d0+=fair(Pu,Xu,F,Q,G.out(Pu)[0])
        ti=np.repeat(np.arange(len(T_)),len(_b)); bc=np.tile(_b,(len(T_),1)); deep=lambda:max(float(np.max(np.where(q>-1,-O.out(S(Xu+d0+x*(mv+d1)))[0],-9.))) for x,q in zip(STEPS,must)); a=deep()
        if line: off=np.abs(need[0]-O.out(S(Xu+d0))[0])>.0022; k_=off&both; need[0][k_]=must[0][k_]; both&=~k_      # hidden folds far from the ball stay where they are
        for _ in range(rounds+(25 if line else 0)):
            bad=0
            if line and _==rounds: need=must; both=both&False
            if line and _<rounds: a_=np.linalg.norm(d0,axis=1)[:,None]; d0*=np.minimum(1,.0025/np.maximum(a_,1e-9))
            for x,q in zip(STEPS,need):
                g,u=O.out(S(Xu+d0+x*(mv+d1))); v=q-g; h=np.where((v>1e-6)|(both&(v<-2e-5)) if line and x==0 else v>1e-6)[0]; v=np.clip(v,-.002,.002) if line else v
                if not len(h): continue
                bad+=len(h); A=np.zeros((n,3)); W=np.zeros(n); q2=(bc[h]**2).sum(1)
                for c in range(3): z=bc[h,c]*np.abs(v[h]); np.add.at(A,T_[ti[h],c],(z*v[h]/q2)[:,None]*u[h]); np.add.at(W,T_[ti[h],c],z)
                st=A/np.maximum(W,1e-12)[:,None]*.6; y=(1-x)**2+x**2; d0+=st*(1-x)/y; d1+=st*x/y*(x>0)
            if not bad and not (line and _<rounds): break
            if not bad: need=must; both=both&False
        say.append((round(a*1000,2),round(deep()*1000,2)))
    return X0+torch.as_tensor(d0[inv],dtype=X0.dtype,device=X0.device),d1[inv],say,(np.linalg.norm(d0,axis=1).max()*1000,np.linalg.norm(d1,axis=1).max()*1000)
def calm(E):
    """the game paints the outer half of its eyeball blood red. Iris and pupil keep their place on the picture, beyond them the ball shows only the pale ring. Same material, so the eye colour slider keeps working"""
    E=dict(E); V=np.array(E['V']); u=V['uv0'].astype(float); q=u-.5; r=np.linalg.norm(q,axis=1); V['uv0']=(.5+q*(np.where(r>.185,.185+(r-.185)*.27,r)/np.maximum(r,1e-9))[:,None]).astype(V['uv0'].dtype); E['V']=V; return E
def packing(H,field,m,d1,pale):
    """wraps the packer: closed-lid extra on skin and lashes, calm eyeball. returns (field, undo)"""
    old=H.morph; tag=[None]; P=m.h.parts['base']['P'].astype(float); tr=cKDTree(P)
    def f(o,sn,tags,p): tag[0]=(tags,p); return field(o,sn,tags,p)
    def morph(E,tip,off=None):
        tags,p=tag[0]; E2,k=old(E,tip,off)
        if pale and 'face_eye_mesh' in tags: E2=calm(E2)
        if d1 is not None and 'face_eye_mesh' not in tags:
            d,i=tr.query(p,k=3); w=1/(d+1e-5)**2; e=(d1[i]*w[...,None]).sum(1)/w.sum(1)[:,None]; e[d[:,0]>.012]=0
            for x in E2['frames']:
                t=int(round(x['time'])); g=1. if t==BOTH else np.where(p[:,:1]>0,1.,0.) if t==CLOSE[1] else np.where(p[:,:1]<0,1.,0.) if t==CLOSE[-1] else None
                if g is not None: q=np.array(x['P']); q[:,:3]+=(e*g).astype(q.dtype); x['P']=q
        return E2,k
    H.morph=morph
    def undo(): H.morph=old
    return f,undo

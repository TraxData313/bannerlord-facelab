"""FaceLabPeople: fitted heads as extra races. usage: build_people.py tag"""
from fit import *; import build_heads as B,copy
from scipy.spatial import cKDTree
PEOPLE={}; SEX={}      # filled by the caller
HIDE={'female_eyebrow_2','male_eyebrow_1'}      # index 0 = no eyebrow cards: folded away inside the head
def neutral(m,src):
    """FaceLab job with every face slider at the 1/15 step closest to 'no effect', and the exact engine weights that gives"""
    j=dict(src); j['keys']={}; w={}
    for k,(t,a,b) in m.h.keys.items():
        if a==b or t>=60: continue
        v=min(range(16),key=lambda i:abs(a+(b-a)*i/15))/15; j['keys'][k]=round(v,4); w[t]=a+(b-a)*v
    w.update({59:1.,60:j['weight'],61:j['build'],62:j['height']}); return j,w
BROWS={'female':['female_eyebrow_%d'%i for i in(2,3,4,6,7)],'male':['male_eyebrow_%d'%i for i in range(1,11)]}
def fields(tag='',hide=False):
    F={}; jobs={}; BF={}
    for who,(race,new,src) in PEOPLE.items():
        r=pickle.load(open(W+f'/fit_{who}{tag}.pkl','rb')); sex=SEX[who]; m=Model(sex); full=m.full(r['X0'].to(dev)); j,w=neutral(m,src); jobs[who]=j; o={}
        for role,p in m.h.parts.items():
            body={t:w[t] for t in(60,61,62)}; face={t:v for t,v in w.items() if t<60}; g=np.clip((p['P'][:,2:3]-1.50)/.05,0,1); g=g*g*(3-2*g)      # neck keeps following the body sliders
            o[p['name']]=full[role].cpu().numpy().astype(float)-p['P']-g*(m.h.shape(face,role)-p['P'])-g*(m.h.shape(body,role)-p['P'])
        # record what the game should show, for checks
        np.savez(W+f'/target_{who}.npz',**{role:full[role].cpu().numpy() for role in full}); Q=np.concatenate([p['P'] for p in m.h.parts.values()]); O=np.concatenate([o[p['name']] for p in m.h.parts.values()]); F[m.h.name]=(o,cKDTree(Q),O)
        print(who,'largest slider weight left',round(max(abs(v) for t,v in w.items() if t<59),3),'offset mm: rms',round(np.sqrt((o[m.h.parts['base']['name']]**2).sum(1).mean())*1000,2),'max',round(np.linalg.norm(o[m.h.parts['base']['name']],axis=1).max()*1000,1))
        b=m.h.parts['base']; F_=m.inv[b['F']]; e=np.sort(np.vstack([F_[:,[0,1]],F_[:,[1,2]],F_[:,[2,0]]]),1); u,c=np.unique(e,axis=0,return_counts=True); bd=np.isin(m.inv,np.unique(u[c==1]))&(b['P'][:,2]<1.56)
        t=np.clip(cKDTree(b['P'][bd]).query(b['P'])[0]/.02,0,1); o[b['name']]*=(t*t*(3-2*t))[:,None]      # exactly 0 on the neck border
        # eyebrows: every hair-card point keeps its place on the skin and its height above it
        from embed import closest; S0=b['P']; dS=m.h.shape(w)-S0; XT=full['base'].cpu().numpy().astype(float); Fb=b['F']; n0=vnorm(T(S0),T(Fb,torch.long)).cpu().numpy(); n1=vnorm(T(XT),T(Fb,torch.long)).cpu().numpy()
        for bn in BROWS[sex]:
            v=load_vanilla(bn); mm=tw_formats.parse_metamesh_record(v['rec']); nm={bytes(x['guid']):x['name'] for x in mm['submeshes']}
            for e_ in v['ents']:
                if e_['type']!=sdk_mesh.EDIT_DATA or e_['owner'] not in nm: continue
                E_=sdk_mesh.parse_edit(e_['blob'])
                if hide and bn in HIDE: P0_=E_['P'][:,:3].astype(float); BF[nm[e_['owner']]]=(np.array([0,.03,1.62])+(P0_-P0_.mean(0))*.02)-P0_; continue
                P_=E_['P'][:,:3].astype(float); fr={int(round(f['time'])):f['P'][:,:3].astype(float) for f in E_['frames']}; Q_=P_+sum(x*(fr[t]-P_) for t,x in w.items() if t in fr)
                tr,B_,d_=closest(S0,Fb,Q_); at=lambda A:(A[Fb[tr]]*B_[...,None]).sum(1); nn=at(n0); nn/=np.linalg.norm(nn,axis=1,keepdims=True); g_=((Q_-at(S0))*nn).sum(1); tl=(Q_-at(S0))-g_[:,None]*nn; n2=at(n1); n2/=np.linalg.norm(n2,axis=1,keepdims=True); BF[nm[e_['owner']]]=at(XT-dS)+tl+g_[:,None]*n2-Q_      # the engine adds the slider movement of the skin itself
            if hide and bn in HIDE: print('   ',bn,'hidden'); continue
            print('   ',bn,'key frames',len(fr),'height over skin mm',np.round(np.quantile(g_,[0,.5,1])*1000,2),'moved mm',round(np.linalg.norm(BF[nm[e_['owner']]],axis=1).mean()*1000,1))
        json.dump({str(k):v for k,v in w.items()},open(W+f'/weights_{who}.json','w'))
    def field(old,name,tags,P):
        if name in BF: return BF[name]
        o,t,O=F[old]
        if name in o: return o[name]
        d,i=t.query(P,k=6); w=1/(d+4e-4)**2; return (O[i]*w[...,None]).sum(1)/w.sum(1)[:,None]
    return field,jobs

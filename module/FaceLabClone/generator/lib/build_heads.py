"""Build FaceLabHeadTest/AssetPackages/pack0.tpac: head_male_a / head_female_a copies with a nose 2.5 cm longer."""
from common import *
import json
NOSE=0.025
HEADS={'head_male_a':'facelabtest_head_m','head_female_a':'facelabtest_head_f'}
OUT=None
G=lambda s:uuid.uuid5(uuid.UUID('6f1c1a52-6a1e-4a53-9a77-facef00d0001'),s).bytes_le   # stable new guids
def smooth(t): t=np.clip(t,0,1); return t*t*(3-2*t)
def nose_params(P,F):
    """tip = most forward point on the mid line between mouth and eyes"""
    c=(np.abs(P[:,0])<0.004)&(P[:,2]>1.60)&(P[:,2]<1.68); i=np.where(c)[0][np.argmax(P[c][:,1])]; return P[i].astype(float)
def offset(P,tip):
    """forward displacement: full at the tip, smooth to 0 at the nostril wings, bridge and upper lip"""
    x,y,z=(P[:,:3]-tip).astype(float).T
    r=np.sqrt((x/0.021)**2+(z/np.where(z>0,0.042,0.017))**2)
    w=smooth(1-r)*smooth((y+0.040)/0.022)      # nothing further than 4 cm behind the tip (inside of the head)
    o=np.zeros((len(P),3)); o[:,1]=NOSE*w; return o
def vnormals(P,F,pi):
    """smooth area-weighted normal of every position"""
    t=pi[F]; a,b,c=P[t[:,0]],P[t[:,1]],P[t[:,2]]; fn=np.cross(b-a,c-a); N=np.zeros_like(P)
    for k in range(3): np.add.at(N,t[:,k],fn)
    # split positions at the same place share a normal
    _,inv=np.unique(np.round(P,5),axis=0,return_inverse=True); inv=inv.reshape(-1); S=np.zeros((inv.max()+1,3)); np.add.at(S,inv,N); N=S[inv]
    return N/np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-20)
def rot_apply(a,b,v):
    """rotate rows of v by the shortest rotation taking unit rows a to b"""
    bad=(np.linalg.norm(a,axis=1)<.5)|(np.linalg.norm(b,axis=1)<.5)          # collapsed triangles have no normal: keep the old vector
    c=np.cross(a,b); d=np.sum(a*b,1,keepdims=True); r=v*d+np.cross(c,v)+c*np.sum(c*v,1,keepdims=True)/(1+np.maximum(d,-0.999)); r[bad]=v[bad]; return r
def morph(E,tip,o=None):
    P0=E['P'][:,:3].astype(np.float64); o=offset(P0,tip) if o is None else o; pi=E['V']['pi'].astype(int); F=E['F'].astype(int)
    if not np.any(o): return dict(E),0
    A=vnormals(P0,F,pi); B=vnormals(P0+o,F,pi); hit=(np.linalg.norm(A-B,axis=1)>1e-7)[pi]
    E=dict(E); P=np.array(E['P']); P[:,:3]=(P0+o).astype('<f4'); E['P']=P
    V=np.array(E['V'])
    for k in ('n','t','b','n2'):
        x=V[k][:,:3].astype(float); y=rot_apply(A[pi],B[pi],x); y/=np.maximum(np.linalg.norm(y,axis=1,keepdims=True),1e-20); V[k][hit,:3]=y[hit]
    E['V']=V; fr=[]
    for f in E['frames']:
        p0=f['P'][:,:3].astype(np.float64); fp=np.array(f['P']); fp[:,:3]=(p0+o).astype('<f4'); fn=np.array(f['N'])
        a=vnormals(p0,F,pi); b=vnormals(p0+o,F,pi); h=(np.linalg.norm(a-b,axis=1)>1e-7)[pi]
        x=fn[:,:3].astype(float); L=np.linalg.norm(x,axis=1,keepdims=True); y=rot_apply(a[pi],b[pi],x); y*=L/np.maximum(np.linalg.norm(y,axis=1,keepdims=True),1e-20)
        fn[h,:3]=y[h]; fr.append(dict(time=f['time'],P=fp,N=fn))
    E['frames']=fr; return E,int((np.abs(o).max(1)>1e-6).sum())
def rebuild_record(rec,m,old,new,edits,guid):
    """same record bytes with new names, guids, bounds"""
    out=bytearray(rec); src=bytes(m['source']); i=rec.find(src,8); out[i:i+16]=G(new+'/source')
    pos=0; res=bytearray(); cur=0
    for s in m['submeshes']:
        g=bytes(s['guid']); i=rec.find(g,cur); n=len(s['name'].encode()); assert rec[i+20:i+20+n]==s['name'].encode()
        nn=(new+s['name'][len(old):]).encode(); res+=out[cur:i]+guid[g]+struct.pack('<I',len(nn))+nn; cur=i+20+n
        P=edits[g]['P'][:,:3]; mn,mx=P.min(0).astype('<f4'),P.max(0).astype('<f4'); c=(mn+mx)*np.float32(.5); r=np.sqrt(np.sum((mx-c)**2,dtype=np.float32),dtype=np.float32)
        ob=struct.pack('<4f',*s['bbox_min'])+struct.pack('<4f',*s['bbox_max'])+struct.pack('<4f',*s['centre'])+struct.pack('<f',s['radius'])
        j=rec.find(ob,cur); assert 0<=j-cur<400,(j,cur)
        nb=struct.pack('<4f',*mn,1)+struct.pack('<4f',*mx,1)+struct.pack('<4f',*c,1)+struct.pack('<f',r)
        w0=ob[:48:1]
        res+=out[cur:j]+(ob if np.allclose(mn,s['bbox_min'][:3],atol=1e-7) and np.allclose(mx,s['bbox_max'][:3],atol=1e-7) else nb); cur=j+52
    res+=out[cur:]; struct.pack_into('<Q',res,0,len(res)-8); return bytes(res)
def main(HEADS=HEADS,OUT=OUT,field=None,pkg='package',extra=(),fname='pack0.tpac'):
    """field(old,submesh name,tags,P)->(n,3) offset for that part; None = the nose test"""
    items=[]; rep={}
    for old,new in HEADS.items():
        r=load_vanilla(old); m=tw_formats.parse_metamesh_record(r['rec']); names={bytes(s['guid']):s for s in m['submeshes']}; mg=G(new+'/meta')
        guid={g:G(new+s['name'][len(old):]+'/submesh') for g,s in names.items()}
        base={e['owner']:sdk_mesh.parse_edit(e['blob']) for e in r['ents'] if e['type']==sdk_mesh.EDIT_DATA}
        skin=None if field else [g for g,s in names.items() if s['strings']==['face_base_mesh']][0]; tip=None if field else nose_params(base[skin]['P'][:,:3],None); E2={}; n={}
        for g,E in base.items():
            sn=names[g]['name']
            face=g==skin or '.lod' in sn                         # eyes, mouth, lashes are copied unchanged
            if field: E2[g],n[sn]=morph(E,None,field(old,sn,names[g]['strings'],E['P'][:,:3].astype(float)))
            else: E2[g],n[sn]=morph(E,tip) if face else (E,0)
        ents=[]; dropped=0
        for e in r['ents']:
            o=e['owner']
            if e['type']==sdk_mesh.EDIT_DATA: blob=sdk_mesh.pack_edit(E2[o]); own=guid[o]
            elif e['type']==sdk_mesh.SUBMESH_NAMES:
                b=e['blob']; k,=struct.unpack_from('<I',b,0); q=4; blob=struct.pack('<I',k); own=mg
                for _ in range(k):
                    a,=struct.unpack_from('<I',b,q); s1=b[q+4:q+4+a].decode(); q+=4+a; a,=struct.unpack_from('<I',b,q); s2=b[q+4:q+4+a]; q+=4+a
                    s1=(new+s1[len(old):]).encode(); blob+=struct.pack('<I',len(s1))+s1+struct.pack('<I',len(s2))+s2
                assert q==len(b)
            elif e['type']==sdk_mesh.VERTEX_STREAM:
                if o not in guid: dropped+=1; continue           # stale stream: its owner is not in the record
                own=guid[o]; sn=names[o]['name']
                blob=e['blob'] if n[sn]==0 else sdk_mesh.stream_blob(E2[o],sdk_mesh.parse_stream(e['blob'])[0])
            else: raise ValueError('unexpected entry type')
            c=bytes(tpac.lz4_compress(blob)); c=c if len(c)<len(blob) else blob
            ents.append((blob,c,own,e['type'],e['kind'],e['flag']))
        rec=rebuild_record(r['rec'],m,old,new,E2,guid)
        items.append((mg,new,r['flag'],r['type'],rec,ents)); rep[new]=dict(source=old,nose_tip=None if tip is None else tip.tolist(),moved_positions=n,stale_streams_dropped=dropped)
    items+=list(extra); items.sort(key=lambda t:t[0])
    meta=0x24+sum(40+len(i[1].encode())+len(i[4])+12+69*len(i[5])+4 for i in items); body=b''; data=[]; off=meta
    for mg,new,fl,ty,rec,ents in items:
        nb=new.encode(); body+=ty+mg+struct.pack('<I',fl)+struct.pack('<I',len(nb))+nb+rec+struct.pack('<Q',tpac.xxh64(rec))+struct.pack('<I',len(ents))
        for blob,c,own,et,kd,fg in ents:
            body+=struct.pack('<QQQ',off,len(blob),len(c))+own+et+struct.pack('<Q',tpac.xxh64(blob))+struct.pack('<IB',kd,fg); data.append(c); off+=len(c)
        body+=bytes(4)
    head=b'TPAC'+struct.pack('<I',2)+G(pkg)+struct.pack('<II',len(items),meta-0x24)+bytes(4); assert len(head)+len(body)==meta
    os.makedirs(OUT,exist_ok=True); open(os.path.join(OUT,fname),'wb').write(head+body+b''.join(data)); print(json.dumps(rep,indent=1)); print('size',off)
if __name__=='__main__': main()

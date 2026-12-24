"""The shine of the skin. A skin that only points to the shine map of the game gets none, because the game does not load it for us: the face looks dull and
the neck shows an edge against the chest. So the map (read from the player's own game) goes into the head file, and the skin materials point to it.
Works on a finished head.tpac, whatever method made it: used after a build (ON) and on models that exist already:
  shine.py add <head.tpac> [soft 0..1]  |  shine.py remove <head.tpac>  |  shine.py check <head.tpac>        add keeps the old file as head_without_shine.tpac"""
import os,sys,struct,shutil
if __name__=='__main__': sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from common import *
ON=os.environ.get('FACELAB_SHINE','1')!='0'      # the one switch
SOFT=float(os.environ.get('FACELAB_SHINE_SOFT','0.5'))      # 0 = the map of the game as it is; up to 1 = weaker on the nose, the brows and the beard
TX=bytes.fromhex('cbcb74c91c5ff6499a322b5b6c92c2e8'); MT=bytes.fromhex('9313b01d0269194f83bab37a39830717'); SLOT=4; BACKUP='head_without_shine.tpac'
def read(f):
    b=open(f,'rb').read(); assert b[:4]==b'TPAC'; n,size=struct.unpack_from('<II',b,0x18); q=0x24; I=[]
    for _ in range(n):
        r=parse_table(b,q); q=r['end']; assert not r['nrefs']
        for e in r['ents']: e['stored']=b[e['off']:e['off']+e['st']]
        I.append(r)
    assert q==0x24+size; return b[:0x24],I
def write(f,head,I):
    size=sum(40+len(r['name'].encode())+len(r['rec'])+12+69*len(r['ents'])+4 for r in I); off=0x24+size; body=b''; data=[]
    for r in I:
        nb=r['name'].encode(); body+=r['type']+r['guid']+struct.pack('<Ii',r['flag'],len(nb))+nb+r['rec']+r['rechash']+struct.pack('<I',len(r['ents']))
        for e in r['ents']: body+=struct.pack('<QQQ',off,e['raw'],len(e['stored']))+e['owner']+e['type']+e['hash']+struct.pack('<IB',e['kind'],e['flag']); data.append(e['stored']); off+=len(e['stored'])
        body+=bytes(4)
    assert len(body)==size; open(f,'wb').write(head[:0x18]+struct.pack('<II',len(I),size)+head[0x20:]+body+b''.join(data))
def picture(r):
    """largest mip of a texture as RGB"""
    t=tpac.parse_tex_record(r['rec']+bytes(16),0); t=t[0] if isinstance(t,tuple) else t; e=([e for e in r['ents'] if e['type']==tpac.TEX_PIXELS] or r['ents'])[0]; pix=e.get('blob') or (bytes(tpac.lz4_decompress(e['stored'],e['raw'])) if e['st']<e['raw'] else e['stored']); k=0
    while sum(tpac.mip_bytes(max(1,t['w']>>j),max(1,t['h']>>j),t['format']) for j in range(k,t['mips']))>len(pix): k+=1
    w,h=t['w']>>k,t['h']>>k; return np.asarray(tpac.decode_blocks(pix[:tpac.mip_bytes(w,h,t['format'])],w,h,t['format'])).astype(np.uint8)[...,:3]
def gentle(M,skin,s):
    """red = how strong the shine is, green = how sharp, blue = the small shadows (not touched). Only the inner face: ears, neck and its edge stay as the game has them"""
    from PIL import Image; import cv2
    A=M.astype(np.float32); n=A.shape[0]; y,x=np.mgrid[:n,:n].astype(np.float32)*512/n; blur=lambda a,r:cv2.GaussianBlur(a,(0,0),r*n/512); sm=lambda t:np.clip(t,0,1)**2*(3-2*np.clip(t,0,1))
    face=sm((1-np.hypot((x-265)/215,(y-280)/165))/.25); nose=sm((1-np.hypot((x-265)/48,(y-290)/75))/.6); L=np.asarray(Image.fromarray(skin).convert('L').resize((n,n),Image.LANCZOS)).astype(np.float32)
    ref=cv2.medianBlur(cv2.resize(L,(128,128),interpolation=cv2.INTER_AREA).astype(np.uint8),41); ref=cv2.resize(ref.astype(np.float32),(n,n)); hair=blur(sm((ref-L-14)/40),1.5)*(1-sm((1-np.hypot((x-257)/75,(y-381)/36))/.35))      # darker than the skin around it: brows, stubble, moles. The lips keep their shine
    for c in(0,1):
        a=A[...,c]; m=np.median(a[face>.9]); low=blur(a,9); a=a-s*np.maximum(low-m,0)*face; A[...,c]=a*(1-.7*s*hair*face)*(1-(.5 if c==0 else .25)*s*nose)
    return np.clip(A+.5,0,255).astype(np.uint8),hair*face
def materials(I):
    """[(material, position of the shine slot's picture in its record)]"""
    r=[]
    for m in I:
        if m['type']!=MT: continue
        g=bytes(dict(tpac.parse_mtl(m['rec']+bytes(16),0)[0]['tex'])[SLOT]); assert m['rec'].count(g)==1; r.append((m,g,m['rec'].find(g)))
    return r
def point(m,p,g): m['rec']=m['rec'][:p]+g+m['rec'][p+16:]; m['rechash']=struct.pack('<Q',tpac.xxh64(m['rec']))
def games(m,sex):
    """the shine map the game's own material points to (its far-away skin may use another one)"""
    return bytes(dict(tpac.parse_mtl(native(f'head_{sex}_a'+('.lod' if m['name'].endswith('_lod') else ''),HX(MT))['rec']+bytes(16),0)[0]['tex'])[SLOT])
def strip(I):
    """back to a head without its own shine, bit for bit"""
    own={r['guid']:r for r in I if r['type']==TX}
    sex='female' if any(r['name'].endswith('_head_f') for r in I) else 'male'; drop=set()
    for m,g,p in materials(I):
        if g in own: point(m,p,games(m,sex)); drop.add(g)
    return [r for r in I if r['guid'] not in drop]
def add(f,soft=None,keep=False):
    """returns what was done, in words"""
    import skinpack as K; soft=SOFT if soft is None else soft; head,I=read(f); I=strip(I); ms=materials(I); assert len(ms)==2,'2 skin materials expected'
    for sex in('female','male'):
        if all(games(m,sex)==g for m,g,_ in ms): break
    else: raise ValueError('this skin does not use the shine map of the game')
    n=min((m['name'] for m,_,_ in ms),key=len); assert n.endswith('_skin')
    if soft: M,_=gentle(game_picture(f'head_{sex}_a_s'),picture([r for r in I if r['type']==TX and r['name']==n+'_d'][0]),soft); t=K.texture(n+'_s',M,'bc1','specularmap')
    else: t=K.shine(n[:-5],sex)
    g,(tg,name,fl,ty,rec,ents)=t
    T=dict(type=ty,guid=tg,flag=fl,name=name,rec=rec,rechash=struct.pack('<Q',tpac.xxh64(rec)),nrefs=0,ents=[dict(raw=len(b),st=len(c),stored=c,owner=o,type=et,hash=struct.pack('<Q',tpac.xxh64(b)),kind=kd,flag=fg) for b,c,o,et,kd,fg in ents])
    for m,_,p in ms: point(m,p,g)
    I=sorted(I+[T],key=lambda r:r['guid']); save(f,head,I,keep); return f'shine map of the game ({sex}) added'+(f', {soft:.0%} softer on nose, brows and beard' if soft else '')
def save(f,head,I,keep):
    t=f+'.new'; write(t,head,I); read(t); b=os.path.join(os.path.dirname(f),BACKUP)
    if keep and not os.path.exists(b): write(b+'.new',*(lambda h,J:(h,strip(J)))(*read(f))); os.replace(b+'.new',b)      # a head built with the shine gets a backup really without it
    os.replace(t,f)
def after_build(f):
    """for run_method.py: never stops a build. Returns what to write in the log"""
    if not ON: return 'shine switched off'
    try: return add(f)
    except Exception as e:
        if os.path.exists(f+'.new'): os.remove(f+'.new')
        return f'no shine added, the head is as the method made it ({type(e).__name__}: {e})'
def check(f): _,I=read(f); own={r['guid'] for r in I if r['type']==TX}; return all(g in own for _,g,_ in materials(I))
if __name__=='__main__':
    do,f=sys.argv[1],os.path.abspath(sys.argv[2])
    if do=='add': print(add(f,float(sys.argv[3]) if len(sys.argv)>3 else None,keep=True))
    elif do=='remove': head,I=read(f); save(f,head,strip(I),False); print('shine removed')
    elif do=='check': print('has its own shine' if check(f) else 'no shine of its own')

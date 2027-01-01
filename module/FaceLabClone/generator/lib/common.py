import os,sys,struct,uuid,hashlib
if os.environ.get('FACELAB_WATCH'): import faulthandler; faulthandler.dump_traceback_later(int(os.environ['FACELAB_WATCH']))      # prepare.py: still running then? The log gets the line where it stands
# every path comes from the FaceLab window: downloads folder, game folder, work folder of this build
GAME=os.environ['FACELAB_GAME']; DOWN=os.environ['FACELAB_DOWNLOADS']; PREP=os.path.join(DOWN,'from_your_game'); NETS=os.path.join(DOWN,'networks'); ICT=os.path.join(DOWN,'face_shapes','ict.npz')
W=os.environ.get('FACELAB_WORK') or PREP; NATIVE_DATA=os.path.join(GAME,'Modules','Native','ModuleData'); NATIVE_PACK=os.path.join(GAME,'Modules','Native','AssetPackages'); INDEX=os.path.join(PREP,'index.json')
os.environ['BANNERLORD_DIR']=GAME; os.environ['BANNERLORD_SDK_HOME']=os.path.join(W,'sdk')
sys.dont_write_bytecode=True
sys.path.insert(0,os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),'sdk'))
import numpy as np, sdk_mesh, tpac, tw_formats
HX=lambda t:bytes(t).hex()
def parse_table(b,q=0,base=0):
    """one resource of a tpac table at q -> dict (raw pieces kept)"""
    ty,g,fl=b[q:q+16],b[q+16:q+32],struct.unpack_from('<I',b,q+32)[0]; n=struct.unpack_from('<i',b,q+36)[0]; name=b[q+40:q+40+n].decode(); R=q+40+n
    L=struct.unpack_from('<Q',b,R)[0]; E=R+8+L; rh=b[E:E+8]; ne=struct.unpack_from('<I',b,E+8)[0]; o=E+12; ents=[]
    for _ in range(ne):
        off,raw,st=struct.unpack_from('<QQQ',b,o); ents.append(dict(off=off,raw=raw,st=st,owner=b[o+24:o+40],type=b[o+40:o+56],hash=b[o+56:o+64],kind=struct.unpack_from('<I',b,o+64)[0],flag=b[o+68])); o+=69
    nr=struct.unpack_from('<I',b,o)[0]; refs=b[o+4:o+4+48*nr]
    return dict(type=ty,guid=g,flag=fl,name=name,rec=b[R:E],rechash=rh,ents=ents,refs=refs,nrefs=nr,end=o+4+48*nr)
_I=None
def index(name,ty):
    """where a resource sits in the game's own core_game.tpac (index.json is written by prepare.py)"""
    global _I
    if _I is None: import json; _I={(x['name'],x['type']):x for x in json.load(open(INDEX))}
    return _I[name,ty]
MESH='978b8fa07c19ea4bb95b53846cae834e'
def native(name,ty=MESH):
    """a resource of the player's own game, read straight from its package"""
    x=index(name,ty)
    with open(os.path.join(NATIVE_PACK,'core_game.tpac'),'rb') as f: f.seek(x['start']); return parse_table(f.read(x['end']-x['start']))
def load_vanilla(name,ty=MESH):
    r=native(name,ty)
    with open(os.path.join(NATIVE_PACK,'core_game.tpac'),'rb') as f:
        for e in r['ents']: f.seek(e['off']); s=e['stored']=f.read(e['st']); e['blob']=bytes(tpac.lz4_decompress(s,e['raw'])) if e['st']<e['raw'] else s
    return r
def game_picture(name,again=False):
    """a texture of the player's own game as an RGB array, kept as PNG in the prepared folder. It is made there when it is missing, so older installations get new ones by themselves"""
    from PIL import Image; p=os.path.join(PREP,'tex',name+'.png')
    if again or not os.path.exists(p):
        r=load_vanilla(name,'cbcb74c91c5ff6499a322b5b6c92c2e8'); t=tpac.parse_tex_record(r['rec']+bytes(16),0); t=t[0] if isinstance(t,tuple) else t; pix=r['ents'][0]['blob']; k=0
        while sum(tpac.mip_bytes(max(1,t['w']>>j),max(1,t['h']>>j),t['format']) for j in range(k,t['mips']))>len(pix): k+=1
        w,h=t['w']>>k,t['h']>>k; os.makedirs(os.path.dirname(p),exist_ok=True); q=p+f'.{os.getpid()}.png'; Image.fromarray(np.asarray(tpac.decode_blocks(pix[:tpac.mip_bytes(w,h,t['format'])],w,h,t['format'])).astype(np.uint8)).convert('RGB').save(q); os.replace(q,p)
    return np.array(Image.open(p).convert('RGB'))

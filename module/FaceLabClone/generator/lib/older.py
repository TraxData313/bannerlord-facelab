"""Older skins for a finished head: the lines of an old face are laid on its own skin, and the brows get grey. The hair is left alone, because the game greys it by itself with age, and it also bends the shape of the face.
All heads of 1 sex share 1 skin layout, and the faces of both sexes sit at the same place in it. lines.png was made only from invented faces: red = the lines (128 = nothing), green = the brows, blue = the lines between the brows.
  older.py <head.tpac> <female|male> <age of the skin 0..100> <new age> <out.tpac>        the head itself is only read"""
import os,sys,struct
if __name__=='__main__': sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from common import *; import shine as S
REACH=.75
def level(age): return float(np.interp(age,[25,45,65],[0,.45,1]))      # how much of the lines a face of this age has
def lines(n):
    from PIL import Image; m=np.asarray(Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'lines.png')).convert('RGB').resize((n,n),Image.BICUBIC)).astype(np.float32); return (m[...,0]-128)/127*REACH,m[...,1]/255,m[...,2]/255
def paint(skin,sex,k):
    """skin: RGB 0..255. k: 0 = as it is, 1 = about 65"""
    import cv2; o=skin.astype(np.float32)/255; n=o.shape[0]; d,brow,frown=lines(n); d=d*(1 if sex=='male' else .85*(1-.75*frown)); L=lambda a:np.log(np.clip(a@np.array([.3,.59,.11],np.float32),.02,1)); y=L(o); r=30*n/1024
    dark=np.clip((cv2.GaussianBlur(y,(0,0),r)-y)/.35,0,1)*brow*np.clip((k-.3)/.7,0,1)*.9
    o=o*np.exp(k*d)[...,None]*(1-(np.clip(-d,0,1)*k*.25)[...,None]*np.array([0,.35,.45],np.float32)); m=o.mean(2,keepdims=True); face=np.clip(np.abs(d)*8,0,1)[...,None]; o=o+(m-o)*.1*k*face
    grey=np.clip(m+.3*dark[...,None],0,1)*np.array([1.09,1.,.90],np.float32); return (np.clip(o*(1-dark[...,None])+grey*dark[...,None],0,1)*255+.5).astype(np.uint8)
def make(f,sex,had,want,out):
    import skinpack as K; k=level(want)-level(had); assert k>0,'the skin is that old already'
    head,I=S.read(f); r=[x for x in I if x['type']==S.TX and x['name'].endswith('_skin_d')]; assert len(r)==1,'1 skin expected'; r=r[0]
    t=tpac.parse_tex_record(r['rec']+bytes(16),0); t=t[0] if isinstance(t,tuple) else t; fmt={'DXT1':'bc1','BC1':'bc1','DXT5':'bc3','BC3':'bc3','BC7':'bc7'}[t['format']]
    _,(_,_,_,_,rec,ents)=K.texture(r['name'],paint(S.picture(r),sex,k),fmt,'diffusemap'); old=r['ents']; assert len(ents)==len(old)==1 and len(ents[0][0])==old[0]['raw'],'another kind of picture than expected'
    b,c=ents[0][:2]; n=dict(r,ents=[dict(old[0],raw=len(b),st=len(c),stored=c,hash=struct.pack('<Q',tpac.xxh64(b)))]); n['ents'][0].pop('blob',None); S.write(out+'.new',head,[n if x is r else x for x in I]); S.read(out+'.new'); os.replace(out+'.new',out); return k
if __name__=='__main__': k=make(sys.argv[1],sys.argv[2],float(sys.argv[3]),float(sys.argv[4]),sys.argv[5]); print(f'older skin made, strength {k:.2f}')

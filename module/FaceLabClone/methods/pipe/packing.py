"""head, skin and brows -> 1 package for the game, with the lids and eyeballs of photo skin 3"""
import os,json,pickle,tempfile,numpy as np,xml.etree.ElementTree as ET
import fit as F,build_people as B,build_heads as H,build_module as M,skinpack as K,eyelids
from switches import on
def pack(work,out,who,tag,sex,race,n,u8,bump):
    """returns (skin shape as packed, eyeballs, what was done to the lids)"""
    r=dict(pickle.load(open(work+f'/fit_{who}{tag}.pkl','rb'))); m=F.Model(sex); X0=r['X0'].to(F.dev); ball=np.asarray(m.eyes(X0)); say=None; d1=None
    down=None
    if on('rest'): down,w=eyelids.rest(m,X0,r,pickle.load(open(work+f'/photosN_{who}.pkl','rb'))[1]); print('lids at rest, left and right:',', '.join(w))
    if on('lids'): X0,d1,say,_=eyelids.fix(m,X0,ball,down=down)
    D=json.load(open(os.path.join(os.path.dirname(B.__file__),'default_face.json')))[sex]; r['X0']=X0.cpu(); pickle.dump(r,open(work+f'/fit_{who}{tag}p.pkl','wb')); seat=F.Model.eyes; F.Model.eyes=lambda s,X:ball
    try:
        # in the head, frames 60 to 62 are the gaze (right, left, up), not the body sliders: nothing to take out
        VH=f'head_{sex}_a'; B.PEOPLE.clear(); B.PEOPLE[who]=(race,n,{k:0. if on('gaze') else float(D[k]) for k in('weight','build','height')}); B.SEX[who]=sex; f,_=B.fields(tag+'p',True)
    finally: F.Model.eyes=seat
    own={VH:n+('_head_f' if sex=='female' else '_head_m')}; own.update({b:n+'_brow_'+b.split('_')[-1] for b in B.BROWS[sex]}); d=K.texture(n+'_skin_d',u8,'bc1','albedo'); b=K.texture(n+'_skin_n',bump,'bc5','normalmap'); sl={0:d[0],1:d[0],2:b[0],3:b[0]}; f,undo=eyelids.packing(H,f,m,d1,on('pale'))
    try: H.main(own,out,f,'model_'+n,[d[1],b[1],K.material(n+'_skin',VH,sl),K.material(n+'_skin_lod',VH+'.lod',sl)],'head.tpac')
    finally: undo()
    with tempfile.TemporaryDirectory(dir=work) as t:
        M.write(t,'x','x',{race:own},skins={race:[(n+'_skin',n+'_skin_lod')]}); ET.ElementTree(ET.parse(t+'/ModuleData/skins.xml').getroot()[0]).write(out+'/race.xml',encoding='utf-8',xml_declaration=True); ET.ElementTree(ET.parse(t+'/ModuleData/monsters.xml').getroot()).write(out+'/monsters.xml',encoding='utf-8',xml_declaration=True)
    return X0,ball,say,D

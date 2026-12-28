"""Looks at the photos of 1 person before a build and says in plain words what may go wrong: check_photos.py <person folder> <result.json>
Runs on the processor alone, never on the graphics card. It only warns, the player decides. Result: {usable, warnings:[{kind, files, text}], photos:[measured values, and say: what to tell about this photo]}. A warning without files is about all photos together.

Where the limits come from: 24 people with 89 photos, built with Photo skin 4 and judged by eye by 1 person (2026-12-24). The 5 weakest came
from dark, coloured, small or few photos. Of the 11 sets of clean studio pictures 10 get no warning, and 1 hears that it has only 2 photos. That is little, so read the
limits as a first guess: they were set on the same photos they are judged by.
Only 1 of the 24 has dark skin. Darkness is therefore never judged by the skin alone, but by the whites of the eyes, which are about equally light for everybody."""
import os,sys,json
os.environ['CUDA_VISIBLE_DEVICES']=os.environ['HIP_VISIBLE_DEVICES']='-1'; os.environ['FACELAB_NO_CARD']='1'; os.environ.setdefault('FACELAB_WORK',os.path.dirname(os.path.abspath(sys.argv[2])) if len(sys.argv)>2 else '.')
sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'lib')); sys.dont_write_bytecode=True
UNUSABLE=55      # pixels: a build skips faces below this
SMALL=200        # pixels: weak results came from 88 to 180, good ones from 280 up
DARK_EYES,DARK_SKIN=48,50      # lightness 0 to 100. Eye whites in good photos 47 to 70, in the dark ones 21 to 46; in good photos of dark skin 52 to 56
BLACK=20         # skin this dark is a dark photo for everybody (darkest skin in a good photo: 28)
COLOUR=22        # how far the eye whites are from grey. Good photos up to 18, orange light 25 to 41
PURPLE=7         # eye whites red and not yellow: pink or purple light, 9 to 13
ORANGE=38        # colourfulness of the skin itself, for faces whose eyes can't be measured. Good photos up to 34
SHADOW=30        # lightness between the 2 sides of a face. Good photos up to 14, hard side light 35 to 52
FRONT,SIDE=.25,.3      # how far the nose is off the middle: below = from the front, above = turned
EYES=(([33,7,163,144,145,153,154,155,133,173,157,158,159,160,161,246],(468,469)),([263,249,390,373,374,380,381,382,362,398,384,385,386,387,388,466],(473,474)))
def measure(p):
    """light and pose of 1 face from photos.load()"""
    import numpy as np,cv2; L=p['L'][:,:2]; lab=cv2.cvtColor(p['rgb'].astype(np.float32)/255,cv2.COLOR_RGB2LAB); hull=np.zeros((512,512),np.uint8); cv2.fillConvexPoly(hull,cv2.convexHull(L[:468].astype(np.int32)),1); skin=(p['seg'][...,3]>.8)&(hull>0)
    turn=float((L[1,0]-(L[234,0]+L[454,0])/2)/max(1,abs(L[454,0]-L[234,0]))); o=dict(width=round(512/p['scale']/1.65),turn=round(turn,2)); x=np.arange(512)[None,:]; white=[]
    if skin.sum()>500: s=np.median(lab[skin],0); o.update(skin=round(float(s[0]),1),skin_colour=round(float(np.hypot(s[1],s[2])),1))
    l,r=skin&(x<L[1,0]),skin&(x>=L[1,0])
    if abs(turn)<.7 and min(l.sum(),r.sum())>2000: o['shadow']=round(float(abs(np.median(lab[...,0][l])-np.median(lab[...,0][r]))),1)
    if abs(turn)<.7:      # from the side the "eye" is mostly skin
        for ring,(c,e) in EYES:
            q=L[ring]; wide=np.ptp(q[:,0]); m=np.zeros((512,512),np.uint8); cv2.fillPoly(m,[q.astype(np.int32)],1); m=cv2.erode(m,np.ones((3,3),np.uint8)); cv2.circle(m,tuple(int(v) for v in L[c]),int(np.linalg.norm(L[e]-L[c])*1.15),0,-1); v=lab[m>0]
            if len(v)>=60 and np.ptp(q[:,1])>.2*wide: white.append(np.median(v[v[:,0]>=np.percentile(v[:,0],60)],0))      # a closed eye shows no white
        if white: a=np.mean(white,0); o.update(eyes=round(float(max(w[0] for w in white)),1),eyes_red=round(float(a[1]),1),eyes_yellow=round(float(a[2]),1))
    return o
def judge(o):
    """what is wrong with 1 measured photo"""
    r=[]
    if o['width']<UNUSABLE: return ['tiny']
    if o['width']<SMALL: r.append('small')
    if o.get('skin',99)<BLACK or ('eyes' in o and o['eyes']<DARK_EYES and o.get('skin',99)<DARK_SKIN): r.append('dark')
    if o.get('shadow',0)>SHADOW: r.append('shadow')
    if 'eyes' in o and ((o['eyes_red']**2+o['eyes_yellow']**2)**.5>COLOUR or (o['eyes_red']>=PURPLE and o['eyes_yellow']<=0)) or o.get('skin_colour',0)>ORANGE: r.append('colour')
    return r
WORDS=[('unreadable','{n} can\'t be opened as a picture.'),('noface','No face found in {n}. It will be skipped.'),('turned','Turned too far to the side: {n}. It will be skipped. Turned a little less, it can work.'),('unclear','Several people in {n}, and not clear which one you mean. It will be skipped.'),('tiny','The face in {n} is too small. It will be skipped.'),
    ('dark','Too dark: {n}. The shadows get painted onto the skin.'),('colour','Strongly coloured light: {n}. The skin takes on that colour.'),('shadow','Half of the face in shadow: {n}. It can leave dark blotches.'),('small','Small face: {n}. The skin gets soft and blurry. At least '+str(SMALL)+' pixels wide is better.')]
ALONE=dict(unreadable='this photo can\'t be opened, so it will be skipped.',noface='no face found in this photo, so it will be skipped.',turned='the face is turned too far to the side, so it will be skipped. Turned a little less, it can work.',unclear='several people are in this photo, and it is not clear which one you mean, so it will be skipped.',tiny='the face in this photo is too small, so it will be skipped.',
    dark='this photo is too dark and may not work well. The shadows can get painted onto the skin.',colour='the light in this photo is strongly coloured. The skin can take on that colour.',shadow='half of the face is in shadow. That can leave dark blotches on the skin.',small='the face in this photo is small{w}. The skin can get soft and blurry, at least '+str(SMALL)+' pixels wide is better.')
def say(kinds,o):
    """the same for 1 photo, shown right at it"""
    t=[ALONE[k].format(w=f' ({o["width"]} pixels wide)' if o else '') for k,_ in WORDS if k in kinds]; return ' '.join(x if i==0 else x[0].upper()+x[1:] for i,x in enumerate(t))
def names(fs,total):
    if total>1 and len(fs)==total: return 'all photos' if total>2 else 'both photos'
    cut=[f if len(f)<=30 else f[:18]+'...'+f[-9:] for f in fs]; return ', '.join(cut[:2])+(f' and {len(cut)-2} more' if len(cut)>2 else '')
def verdict(found,total):
    """found: {file: (kinds, measured or None)} -> usable photos, warnings"""
    ok=[o for k,o in found.values() if o and 'tiny' not in k]; W=[]
    for kind,t in WORDS:
        fs=[f for f,(k,_) in found.items() if kind in k]
        if fs: W.append(dict(kind=kind,files=fs,text=t.format(n=names(fs,total))))
    if not ok: W.append(dict(kind='none',files=[],text='No photo is left that can be used.'))
    elif len(ok)<3: W.append(dict(kind='few',files=[],text=f'Only {len(ok)} usable photo'+('s' if len(ok)>1 else '')+'. 3 clean ones already work well: from the front, turned halfway, and from the side.'))
    if ok and not any(abs(o['turn'])>SIDE for o in ok): W.append(dict(kind='sides',files=[],text='No photo from the side, so the nose, the chin and the cheeks are partly guessed.'))
    if ok and not any(abs(o['turn'])<FRONT for o in ok): W.append(dict(kind='front',files=[],text='No photo straight from the front.'))
    return len(ok),W
def look(person,work):
    from PIL import Image,ImageOps; import photos as P,faces; d=os.path.join(person,'inputs'); fs=[]; found={}; os.makedirs(work,exist_ok=True); names_=[f for f in sorted(os.listdir(d)) if f.lower() not in('desktop.ini','thumbs.db') and os.path.isfile(os.path.join(d,f))]
    for f in names_:
        try: ImageOps.exif_transpose(Image.open(os.path.join(d,f))).convert('RGB').save(os.path.join(work,f+'.png')); fs.append(f+'.png')
        except Exception: found[f]=(['unreadable'],None)
    P.PH['check']=(os.path.basename(os.path.dirname(os.path.abspath(person))),work+'/',fs); P.UNCLEAR.clear(); P.TURNED.clear()
    try: ph=P.load('check')[1] if fs else []
    except faces.Tie: return dict(usable=0,photos=[],warnings=[dict(kind='people',files=[],text='Several people are in these photos, and 2 of them equally often. Crop the photos to the person you want.')])
    for p in ph: o=measure(p); found[p['file'][:-4]]=(judge(o),o)
    for f in fs:
        if f[:-4] not in found: found[f[:-4]]=(['unclear' if f in P.UNCLEAR else 'turned' if f in P.TURNED else 'noface'],None)
    n,W=verdict({f:found[f] for f in names_},len(names_)); return dict(usable=n,warnings=W,photos=[dict(file=f,problems=k,say=say(k,o),**(o or {})) for f,(k,o) in found.items()])
if __name__=='__main__':
    sys.stdout.reconfigure(encoding='utf-8',errors='replace'); out=os.path.abspath(sys.argv[2]); r=look(os.path.abspath(sys.argv[1]),os.path.join(os.path.dirname(out),'photos'))
    with open(out+'.new','w',encoding='utf-8') as f: json.dump(r,f,ensure_ascii=False,indent=1)
    os.replace(out+'.new',out)

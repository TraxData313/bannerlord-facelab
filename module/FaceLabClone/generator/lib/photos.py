from fl import *; import mediapipe as mp,cv2; from PIL import Image
UNCLEAR=[]; TURNED=[]; PH={}      # who -> (sex, folder, files)
_s=None
def seg(rgb):
    """confidence maps: background hair body-skin face-skin clothes other"""
    global _s
    if _s is None: _s=mp.tasks.vision.ImageSegmenter.create_from_options(mp.tasks.vision.ImageSegmenterOptions(base_options=mp.tasks.BaseOptions(model_asset_buffer=open(NETS+'/selfie_multiclass.tflite','rb').read()),output_confidence_masks=True))
    r=_s.segment(mp.Image(image_format=mp.ImageFormat.SRGB,data=np.ascontiguousarray(rgb))); return np.stack([np.squeeze(m.numpy_view()) for m in r.confidence_masks],-1)
def load(who):
    """face crops, 512 px, face ~60% of the side; averaged landmarks over small shifts and mirror-free rescales"""
    sex,d,fs=PH[who]; out=[]; import faces as Fa; I={f:np.array(Image.open(d+f).convert('RGB')) for f in fs}; O=Fa.who(I)
    for f in fs:
        im=I[f]; o=O[f]
        if len(o['faces'])>1:
            print(f,'faces',len(o['faces']),o['why'])
            if o['pick'] is None: print('several people, not clear who:',f); UNCLEAR.append(f); continue
        L=Fa.read(im,o); im=Fa.hide(im,Fa.others(o,im),o['faces'][o['pick']][0]) if len(o['faces'])>1 else im
        if L is None: print('no face in',f); continue
        c=(L[0][:,:2].min(0)+L[0][:,:2].max(0))/2; s=np.ptp(L[0][:,:2],axis=0).max()*1.65; M=np.array([[512/s,0,256-c[0]*512/s],[0,512/s,256-c[1]*512/s]]); q=cv2.warpAffine(im,M,(512,512),flags=cv2.INTER_CUBIC if s<512 else cv2.INTER_AREA,borderMode=cv2.BORDER_REPLICATE)
        Ls=[]; bs=[]
        for dx,k in((0,1),(9,1),(-9,1.06),(5,.94),(-4,.9),(0,1.12),(7,.86)):
            A=np.array([[k,0,256*(1-k)+dx],[0,k,256*(1-k)-dx/2]]); l=landmarks(cv2.warpAffine(q,A,(512,512),borderMode=cv2.BORDER_REPLICATE))
            if l is not None: Ls.append((l[0][:,:2]-A[:,2])/k); bs.append(l[1])
        if not Ls: print('turned too far to the side:',f); TURNED.append(f); continue      # a full side view: there is a face, but the 478 points can't be placed on it
        Ls=np.array(Ls); S=seg(q); out.append(dict(file=f,rgb=q,L=np.median(Ls,0),Lsd=np.linalg.norm(Ls.std(0),axis=1),bs={k:float(np.mean([b[k] for b in bs])) for k in bs[0]},seg=S,scale=512/s,src=im.shape)); eye=np.linalg.norm(np.median(Ls,0)[33]-np.median(Ls,0)[263])
        print(who,f,'crop',round(s),'px  landmark jitter % of eye dist',round(float(np.median(out[-1]['Lsd'])/eye*100),2),{k:round(v,2) for k,v in out[-1]['bs'].items() if v>.25})
    return sex,out

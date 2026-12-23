"""whose face is it? finds every face in every photo of a person, groups them with the recogniser and takes the one who is in the most photos. who() -> per photo the chosen box and the boxes of everybody else"""
from fl import *; import cv2; from PIL import Image
_n=None
SAME,APART,CLEAR=.30,.08,.70      # likeness of the same person; how much better than the next face in a photo; detector's certainty
def find(rgb):
    """[(x0,y0,x1,y1), certainty, recogniser vector] of every face, largest first"""
    global _n
    if _n is None: rd=NETS+'/'; _n=(cv2.FaceDetectorYN.create(rd+'face_detection_yunet_2023mar.onnx','',(512,512),.4),cv2.FaceRecognizerSF.create(rd+'face_recognition_sface_2021dec.onnx',''))
    b=cv2.cvtColor(rgb,cv2.COLOR_RGB2BGR); s=min(1.,1600/max(b.shape[:2])); s=max(s,640/max(b.shape[:2])) if max(b.shape[:2])<640 else s; b=cv2.resize(b,None,fx=s,fy=s); pad=int(max(b.shape[:2])*.12); b=cv2.copyMakeBorder(b,pad,pad,pad,pad,cv2.BORDER_REPLICATE); D=[]
    for k in(1.,.4):      # very large faces are only seen when the picture is made smaller
        q=cv2.resize(b,None,fx=k,fy=k); _n[0].setInputSize((q.shape[1],q.shape[0])); r=_n[0].detect(q)[1]
        for x in([] if r is None else r):
            x=x.copy(); x[:14]/=k; o=[_iou(x[:4],y[:4]) for y in D]
            if not o or max(o)<.3: D.append(x)
            elif x[-1]>D[int(np.argmax(o))][-1]: D[int(np.argmax(o))]=x
    R=[]
    for x in D:
        f=_n[1].feature(_n[1].alignCrop(b,x)).ravel(); X=(x[:4]-[pad,pad,0,0])/s; R.append(((X[0],X[1],X[0]+X[2],X[1]+X[3]),float(x[-1]),f/np.linalg.norm(f)))
    R.sort(key=lambda r:-(r[0][2]-r[0][0])*(r[0][3]-r[0][1])); big=(R[0][0][2]-R[0][0][0]) if R else 0; return [r for i,r in enumerate(R) if i==0 or (r[1]>=CLEAR and r[0][2]-r[0][0]>=max(24,.2*big))]
def _iou(a,b): w=min(a[0]+a[2],b[0]+b[2])-max(a[0],b[0]); h=min(a[1]+a[3],b[1]+b[3])-max(a[1],b[1]); return max(w,0)*max(h,0)/min(a[2]*a[3],b[2]*b[3])      # share of the smaller box: half a face inside a face is the same face
class Tie(Exception): pass
def who(ims):
    """ims {file: rgb} -> {file: dict(faces, pick, why)}; pick is an index, or None when the person isn't clear there"""
    F={f:find(im) for f,im in ims.items()}; many=[f for f in F if len(F[f])>1]
    if not many: return {f:dict(faces=F[f],pick=0 if F[f] else None,why='only face') for f in F}
    A=[(f,i) for f in F for i in range(len(F[f]))]; V=np.array([F[f][i][2] for f,i in A]); S=V@V.T; sup=[]
    for a,(f,i) in enumerate(A): sup.append(sum(max([S[a,b] for b,(g,j) in enumerate(A) if g==h],default=-1)>=SAME for h in F if h!=f))      # in how many other photos is this face
    best=int(np.argmax(sup)); mem=[a for a in range(len(A)) if S[best,a]>=SAME]; c=V[mem].mean(0); c/=np.linalg.norm(c)
    rest=[a for a in range(len(A)) if V[a]@c<SAME and A[a][0] in many]
    if len(F)>1 and any(sup[a]>=sup[best] for a in rest) or len(F)==1: raise Tie('2 people are in equally many of the photos')
    O={}
    for f in F:
        s=[float(x[2]@c) for x in F[f]]; o=np.argsort(s)[::-1]
        if not s: O[f]=dict(faces=[],pick=None,why='no face'); continue
        ok=len(s)==1 or (s[o[0]]>=SAME and s[o[0]]-s[o[1]]>=APART); O[f]=dict(faces=F[f],pick=int(o[0]) if ok else None,why=('only face' if len(s)==1 else 'best match' if ok else 'not clear who it is')+' '+' '.join('%.2f'%x for x in s))
    return O
def others(o,im):
    """boxes of the other people in a photo (not an ear or a shadow on the person: those touch the chosen face)"""
    a=o['faces'][o['pick']][0]; B=lambda b:(b[0],b[1],b[2]-b[0],b[3]-b[1]); return [x[0] for i,x in enumerate(o['faces']) if i!=o['pick'] and _iou(B(a),B(x[0]))<.02]
def read(im,o):
    """landmarks of the chosen person. only when several faces are in the photo and the first look landed on another one: look again at the chosen one alone"""
    L=landmarks(im)
    if len(o['faces'])<2: return L
    b=np.array(o['faces'][o['pick']][0]); c=(b[:2]+b[2:])/2; ok=lambda L:L is not None and (np.abs((L[0][:,:2].min(0)+L[0][:,:2].max(0))/2-c)<(b[2:]-b[:2])*.5).all()
    if ok(L): return L
    s=int(max(b[2:]-b[:2])*.9); x0,y0=np.maximum((c-s).astype(int),0); q=hide(im,others(o,im),b)[y0:int(c[1])+s,x0:int(c[0])+s].copy(); L=landmarks(q)
    if L is None: return None
    L[0][:,:2]+=[x0,y0]; return L if ok(L) else None
def hide(im,bs,mine=None):
    """everybody else becomes plain background, so no later step can read their skin or hair"""
    if not bs: return im
    k=np.zeros(im.shape[:2],np.float32)
    for b in bs: w,h=b[2]-b[0],b[3]-b[1]; cv2.ellipse(k,(int((b[0]+b[2])/2),int((b[1]+b[3])/2)),(int(w*.75),int(h*.8)),0,0,360,1.,-1)
    if mine is not None:      # the chosen person's own head is never touched
        w,h=mine[2]-mine[0],mine[3]-mine[1]; z=np.zeros_like(k); cv2.rectangle(z,(int(mine[0]-.35*w),int(mine[1]-.45*h)),(int(mine[2]+.35*w),int(mine[3]+.35*h)),1.,-1); k*=1-z
    k=cv2.GaussianBlur(k,(0,0),3)[...,None]; return (im*(1-k)+np.median(im.reshape(-1,3),0)*k).astype(np.uint8)

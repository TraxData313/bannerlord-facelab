"""the hairstyle and beard of the game closest to the person's photos, by 1 rule for everybody. How much hair shows above the brows, beside the face and below the mouth
(in face areas) is measured the same way on the photos and on the game's own styles (looks.json, made once from game renders of the bare game head)."""
from fit import *; import cv2
R=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'looks.json')))
def hair(p):
    h=p['seg'][...,1]>.5; L=p['L']; k=np.zeros((512,512),np.uint8); cv2.fillConvexPoly(k,cv2.convexHull(L[:468,:2].astype(np.int32)),1); k=k>0; yy=np.mgrid[:512,:512][0]; b=L[[105,334],1].mean(); o=L[13,1]; h=h&~k
    return np.array([(h&(yy<b)).sum(),(h&(yy>=b)&(yy<o)).sum(),(h&(yy>=o)).sum()])/k.sum()
def beard(who,sex,tag):
    """how much darker the chin and jaw are than the cheeks, in the finished skin without light"""
    from bake import uvraster; from PIL import Image; m=Model(sex); u=(np.array(Image.open(W+f'/skinmap_{who}{tag}.png').convert('RGB'))/255.)**2.2; yx,t,w,_=uvraster(m,2048); l=np.log(u.mean(-1)+1e-3)[yx[:,0].cpu().numpy(),yx[:,1].cpu().numpy()]; Q=(m.P[m.F[t]]*w[...,None]).sum(1).cpu().numpy(); f=lambda i:np.median(l[np.linalg.norm(Q-m.lb[i],axis=1)<.008])
    return float(np.mean([f(i) for i in(50,280,117,346)])-np.mean([f(i) for i in(199,200,136,365,164)]))
def choose(who,sex,tag='_x'):
    ph=pickle.load(open(W+f'/photosN_{who}.pkl','rb'))[1]; v=np.average([hair(p) for p in ph],0,weights=[quality(p)[0] for p in ph]); S=R['hair'][sex]; s=min(S,key=lambda k:np.abs(np.array(S[k])-v).sum()); d=beard(who,sex,tag) if sex=='male' else 0.; b=R['beard']['style'] if d>R['beard']['darker'] else 0
    return int(s),int(b),f'hair {np.round(v,2).tolist()} -> style {s}; chin darker by {d:.2f} -> beard {b}'

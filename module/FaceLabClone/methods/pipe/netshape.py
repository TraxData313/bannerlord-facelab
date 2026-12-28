"""Steps 3 and 4 done by a network in place of Adam. It gives back what fit.fit gives: shape numbers, cameras, expressions. The network file is made by tools/pack_network.py"""
import os,torch; import torch.nn.functional as TF; from heads import *; from net import Net; from scipy.spatial.transform import Rotation
FILE='networks/shape_small.pt'      # the big one sets its own, see photo_skin_v4_net_big
_kept={}
def where(downloads):
    """ours comes with the mod, in this folder. Others lie in the downloads"""
    f=os.path.join(os.path.dirname(os.path.abspath(__file__)),os.path.basename(FILE)); return f if os.path.exists(f) else os.path.join(downloads,FILE)
def load(downloads):
    if FILE in _kept: return _kept.pop(FILE)
    z=torch.load(where(downloads),map_location=dev,weights_only=True); A=z['A']; n=Net(A['d'],A['depth'],A['iters']).to(dev); n.load_state_dict(z['net']); n.eval(); n.R=A['R']; n.info=z.get('info',''); return n
def guess(net,h,ph):
    """photos after step 2 -> shape numbers, a camera and an expression for each photo, and the shape after every look"""
    o=photo(ph,net.R,h.exn); V=len(ph)
    with torch.no_grad(): G=net(h,o['im'],o['L'],o['bs'],torch.ones(1,V,dtype=torch.bool,device=dev))
    r=G[-1]; a,c=r['a'][0].float(),r['c'][0].float(); lg,t=h.seat(a,c); Q=(r['Rm']@R0.T).cpu().numpy()
    cams=[dict(r=T(Rotation.from_matrix(Q[i]).as_rotvec()+1e-9),t=r['t'][i].float(),logf=r['lf'][i].float()) for i in range(V)]
    return dict(a=a,lg=lg,T=t,D=c),cams,[b.float() for b in r['b'][:V]],[g['X'][0].float() for g in G]
def lay(m,ph,q,c,e,steps=80):
    """the shape stays, only camera and expression of each photo are laid on its points. Without this the eyes of the photo land about 5% of the eye distance too high on the skin"""
    import fit as F; X=m.ident(q).detach(); B,m.B=m.B,None      # fit() would look for a jaw outline if the fine movement were on
    try: _,c,e=F.fit(m,ph,list(range(len(ph))),iters=(steps,),fixed=X,seed=(q,c,e))
    finally: m.B=B
    return c,e
def warm(hurry):
    """everything a build needs, loaded before anybody asked for one (run_method.py --wait). hurry(): the build was asked for, the rest is loaded on the way"""
    import time,numpy as np
    def look():
        import photos,faces; from fl import landmarks; z=np.full((640,640,3),127,np.uint8); faces.find(z); landmarks(z); photos.seg(z[:512,:512])
    def normals():
        import normals as N
        if torch.cuda.mem_get_info()[0]>6e9: N.sapiens(np.full((512,512,3),127,np.uint8))      # a card with little free memory gets it only when it is needed
    def net(): _kept[FILE]=load(os.environ['FACELAB_DOWNLOADS'])
    def heads(): import fit; [fit.Model(x) for x in('female','male')]
    def maths():
        a=torch.randn(384,384,device=dev); a@a; a.half()@a.half(); a.bfloat16()@a.bfloat16(); torch.linalg.solve(a[:9,:9],a[:9,:3]); x=torch.zeros(9,device=dev,requires_grad=True); o=torch.optim.Adam([x]); (x**2).sum().backward(); o.step(); torch.cuda.synchronize()
    def rest(): import skin,packing,tones,looks,iriscolour,lids,shine,refine,lashes
    if not torch.cuda.is_available(): return
    for f in(look,normals,net,heads,maths,rest):
        if hurry(): return
        t=time.time(); f(); print(f'  {f.__name__} {time.time()-t:.1f} s',flush=True)
    torch.cuda.empty_cache(); print(f'  holds {(torch.cuda.mem_get_info()[1]-torch.cuda.mem_get_info()[0])/1e9:.1f} GB of the card in use now, {torch.cuda.memory_reserved()/1e9:.1f} GB of it ours',flush=True)

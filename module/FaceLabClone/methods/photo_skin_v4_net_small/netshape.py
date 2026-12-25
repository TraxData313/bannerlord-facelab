"""Steps 3 and 4 done by a network in place of Adam. It gives back what fit.fit gives: shape numbers, cameras, expressions. The network file is made by tools/pack_network.py"""
import os,torch; import torch.nn.functional as TF; from heads import *; from net import Net; from scipy.spatial.transform import Rotation
FILE='networks/shape_small.pt'      # the big one sets its own, see photo_skin_v4_net_big
def load(downloads):
    z=torch.load(os.path.join(downloads,FILE),map_location=dev,weights_only=True); A=z['A']; n=Net(A['d'],A['depth'],A['iters']).to(dev); n.load_state_dict(z['net']); n.eval(); n.R=A['R']; n.info=z.get('info',''); return n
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

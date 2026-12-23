"""dense surface normals of the photos (Meta Sapiens 1B, CC BY-NC 4.0); sign convention and accuracy checked on renders with known geometry"""
from fl import *; from PIL import Image; import cv2
_m=None
def sapiens(rgb):
    """512x512 crop -> (512,512,3) unit normals, raw model axes"""
    global _m
    if _m is None: _m=torch.jit.load(NETS+'/sapiens_normal_1b.pt2',map_location=dev).eval()
    # keep the aspect: 1024x768 canvas, crop scaled to 768 and centred
    c=np.stack([np.pad(cv2.resize(rgb,(768,768),interpolation=cv2.INTER_CUBIC)[...,k],((128,128),(0,0)),mode='edge') for k in range(3)],-1).astype(np.float32)
    x=(T(c)-T([123.5,116.5,103.5]))/T([58.5,57.0,57.5]); 
    with torch.no_grad(),torch.autocast('cuda',torch.float16): y=_m(x.permute(2,0,1)[None])
    y=y[0] if isinstance(y,(list,tuple)) else y; y=torch.nn.functional.interpolate(y.float(),(1024,768),mode='bilinear',align_corners=False)[0,:,128:896]; y=torch.nn.functional.interpolate(y[None],(512,512),mode='area')[0].permute(1,2,0); return torch.nn.functional.normalize(y,dim=-1).cpu().numpy()

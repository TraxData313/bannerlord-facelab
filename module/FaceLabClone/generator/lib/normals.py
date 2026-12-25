"""dense surface normals of the photos (Meta Sapiens 1B, CC BY-NC 4.0); sign convention and accuracy checked on renders with known geometry"""
from fl import *; from PIL import Image; import cv2
_m=None; _t=None
def early():
    """starts loading the network beside the first step, and the parts of torch that the first optimizer asks for"""
    global _t; import threading
    def go():
        try: _load()
        except Exception: pass      # sapiens() tries again and says what is wrong
        try: import torch._dynamo
        except Exception: pass
    _t=threading.Thread(target=go,daemon=True); _t.start()
def _load():
    global _m
    try: torch._C._jit_set_texpr_fuser_enabled(False)      # it spends 3 s on building faster code for 3 photos; the result is the same without
    except Exception: pass
    if _m is None:
        _m=torch.jit.load(NETS+'/sapiens_normal_1b.pt2',map_location=dev).eval()
        for m in _m.modules():      # these are turned into half precision for the sum anyway, so the answer is the same and they take half the graphics memory
            if getattr(m,'original_name','') in('Linear','Conv2d','ConvTranspose2d'):
                for p in m.parameters(recurse=False): p.data=p.data.half()
        torch.cuda.empty_cache()
def sapiens(rgb):
    """512x512 crop -> (512,512,3) unit normals, raw model axes"""
    global _t
    if _t: _t.join(); _t=None
    _load()
    # keep the aspect: 1024x768 canvas, crop scaled to 768 and centred
    c=np.stack([np.pad(cv2.resize(rgb,(768,768),interpolation=cv2.INTER_CUBIC)[...,k],((128,128),(0,0)),mode='edge') for k in range(3)],-1).astype(np.float32)
    x=(T(c)-T([123.5,116.5,103.5]))/T([58.5,57.0,57.5]); 
    with torch.no_grad(),torch.autocast('cuda',torch.float16): y=_m(x.permute(2,0,1)[None])
    y=y[0] if isinstance(y,(list,tuple)) else y; y=torch.nn.functional.interpolate(y.float(),(1024,768),mode='bilinear',align_corners=False)[0,:,128:896]; y=torch.nn.functional.interpolate(y[None],(512,512),mode='area')[0].permute(1,2,0); return torch.nn.functional.normalize(y,dim=-1).cpu().numpy()

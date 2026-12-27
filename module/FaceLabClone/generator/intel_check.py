"""Can PyTorch use this Intel Arc card? intel_check.py arc. Prints "CARD 0" when it can: PyTorch puts the cards first and leaves the graphics of the processor out when there is one.
Does a little of everything a build does, because a wrong driver often shows only then."""
import os,sys,platform; os.environ.setdefault('PYTORCH_ENABLE_XPU_FALLBACK','1')
import torch,mediapipe,cv2,scipy,PIL
n=torch.xpu.device_count(); print('Windows',platform.version(),'| torch',torch.__version__,'| cards',n,flush=True)
for i in range(n): p=torch.xpu.get_device_properties(i); print(f'card {i}: {p.name}, driver {p.driver_version}, {p.total_memory/1e9:.1f} GB, double precision {bool(p.has_fp64)}',flush=True)
if not n: sys.exit('PyTorch does not see an Intel Arc card')
d=torch.device('xpu',0)
with torch.no_grad(),torch.autocast('xpu',torch.float16): a=torch.nn.Conv2d(3,8,3).to(d).half()(torch.ones(1,3,64,64,device=d)); a=torch.nn.functional.scaled_dot_product_attention(*(a.flatten(2),)*3)
with torch.autocast('xpu',torch.bfloat16): torch.nn.Linear(64,64).to(d)(torch.ones(4,64,device=d))
x=torch.zeros(9,device=d,requires_grad=True); o=torch.optim.Adam([x]); ((x-1)**2).sum().backward(); o.step(); e=torch.eye(9,device=d)*2; b=torch.ones(9,3,device=d); s=[torch.linalg.solve(e,b),torch.linalg.lstsq(e,b).solution,torch.linalg.solve_triangular(torch.linalg.cholesky(e@e),b,upper=False)]; torch.xpu.synchronize()
# picking and setting by a list and by a mask: on graphics that Intel's PyTorch isn't made for, this is what breaks first (seen on a Core Ultra 9 275HX)
q=torch.arange(4096.,device=d).view(64,64); i=torch.tensor([3,1,60],device=d); m=q>4000; z=torch.zeros(64,64,device=d); z[i]=q[i]; z[m]=q[m]; z=z.index_put((i,i),q[i,i]); r=torch.full((64,),99.,device=d).scatter_reduce(0,i,q[0,i],'amin'); want=q.cpu(); k=torch.zeros(64,64); k[[3,1,60]]=want[[3,1,60]]; k[want>4000]=want[want>4000]
if not torch.equal(z.cpu(),k) or float(r.sum())!=61*99+64: sys.exit('The card picks the wrong numbers')
if not (torch.isfinite(a).all() and all(abs(float(q.mean())-.5)<1e-4 for q in s) and float(x.mean())>0): sys.exit('The card gives wrong results')
print('CARD 0',flush=True)

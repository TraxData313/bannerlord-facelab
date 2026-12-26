"""Can PyTorch use this AMD card? amd_check.py <chip>, for example gfx1201. Prints "CARD <number>" when it can: with 2 AMD chips in 1 computer the number says which one is meant.
Does a little of everything a build does, because a wrong driver often shows only then."""
import sys,platform
import torch,mediapipe,cv2,scipy,PIL
chip=sys.argv[1]; n=torch.cuda.device_count(); print('Windows',platform.version(),'| torch',torch.__version__,'| HIP',torch.version.hip,'| cards',n,flush=True); mine=None
for i in range(n):
    p=torch.cuda.get_device_properties(i); arch=getattr(p,'gcnArchName','').split(':')[0]; print(f'card {i}: {p.name}, {arch}, {p.total_memory/1e9:.1f} GB',flush=True)
    if mine is None and arch==chip: mine=i
if mine is None: sys.exit('PyTorch does not see the card '+chip)
torch.cuda.set_device(mine); d=torch.device('cuda',mine)
with torch.no_grad(),torch.autocast('cuda',torch.float16): a=torch.nn.Conv2d(3,8,3).to(d).half()(torch.ones(1,3,64,64,device=d)); a=torch.nn.functional.scaled_dot_product_attention(*(a.flatten(2),)*3)
with torch.autocast('cuda',torch.bfloat16): torch.nn.Linear(64,64).to(d)(torch.ones(4,64,device=d))
x=torch.zeros(9,device=d,requires_grad=True); o=torch.optim.Adam([x]); ((x-1)**2).sum().backward(); o.step(); s=torch.linalg.solve(torch.eye(9,device=d)*2,torch.ones(9,3,device=d)); torch.cuda.synchronize()
if not (torch.isfinite(a).all() and abs(float(s.mean())-.5)<1e-4 and float(x.mean())>0): sys.exit('The card '+chip+' gives wrong results')
print('CARD',mine,flush=True)

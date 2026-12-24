"""Makes the network file of Photo skin 4 fast from a training run: pack_network.py <last.pt> <fast_shape.pt> <a few words about it>. Keeps only the averaged weights, in half precision, and prints size and checksum for method.json"""
import sys,os,hashlib,torch
z=torch.load(sys.argv[1],map_location='cpu',weights_only=True); A={k:z['A'][k] for k in('d','depth','iters','R')}
torch.save(dict(net={k:v.half() if v.is_floating_point() else v for k,v in z['ema'].items()},A=A,info=' '.join(sys.argv[3:]) or f"{z['n']} steps"),sys.argv[2]); b=open(sys.argv[2],'rb').read(); print(A,z['n'],'steps'); print('size',len(b),'sha256',hashlib.sha256(b).hexdigest())

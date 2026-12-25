"""nearest neighbours on the graphics card, for few points looked up from very many places"""
import torch
def blocks(Q,P,k,f,room=60_000_000):
    """for every block of Q: the k nearest points of P, nearest first. f(first, last, distances, indices) -> a tensor or a tuple of tensors, 1 row per place. Everything is put together again"""
    P=P.float(); Q=Q.float(); m=P.mean(0); P=P-m; Q=Q-m; k=min(k,len(P)); n=max(1,room//len(P)); out=[]; pp=(P*P).sum(1)
    for a in range(0,len(Q),n):
        q=Q[a:a+n]; d=((q*q).sum(1,keepdim=True)+pp-2*q@P.T); i=d.topk(k,1,largest=False)[1]; d=(q[:,None]-P[i]).norm(dim=2); r=f(a,a+len(q),d,i); out.append(r if isinstance(r,tuple) else (r,))
    r=tuple(torch.cat(x) for x in zip(*out)); return r if len(r)>1 else r[0]

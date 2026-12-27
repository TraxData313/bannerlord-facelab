"""The graphics card that builds. torch calls NVIDIA and AMD cards "cuda" and Intel cards "xpu"; everything else asks here.
Cards of the first Arc series (A) can't count in double precision. For them put() and double take single precision."""
import os; os.environ.setdefault('PYTORCH_ENABLE_XPU_FALLBACK','1')      # the few things Intel's PyTorch can't do on the card are done on the processor
import torch
kind='cpu' if os.environ.get('FACELAB_NO_CARD') else 'cuda' if torch.cuda.is_available() else 'xpu' if torch.xpu.is_available() else 'cpu'
its=torch.xpu if kind=='xpu' else torch.cuda      # both have the same functions: empty_cache, synchronize, memory_reserved ...
double=torch.float32 if kind=='xpu' and not torch.xpu.get_device_properties(0).has_fp64 else torch.float64
def put(a,to=kind):
    """an array on the card, with the precision it has"""
    a=torch.as_tensor(a); return a.to(to,double) if a.dtype==torch.float64 else a.to(to)
def memory():
    """(free, all) in bytes. Not every Intel driver tells what is free: then it is all that this program hasn't taken"""
    try: return its.mem_get_info()
    except RuntimeError:
        if kind!='xpu': raise
        a=torch.xpu.get_device_properties(0).total_memory; return a-torch.xpu.memory_reserved(),a

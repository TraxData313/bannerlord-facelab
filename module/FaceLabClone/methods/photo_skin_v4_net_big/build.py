"""Photo skin 4, big network: the method in photo_skin_v4_net_small with another network file. Nothing else is different."""
import os,sys,importlib.util
S=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),'photo_skin_v4_net_small'); sys.path.insert(0,S)
def build(job):
    import netshape; netshape.FILE='networks/shape_big.pt'; p=importlib.util.spec_from_file_location('build_small',os.path.join(S,'build.py')); m=importlib.util.module_from_spec(p); p.loader.exec_module(m); m.build(job)

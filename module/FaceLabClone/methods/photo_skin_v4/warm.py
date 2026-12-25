"""everything a build needs, loaded before anybody asked for one (run_method.py --wait)"""
def warm(hurry):
    import os,sys,time,torch,numpy as np
    def look():
        import photos,faces; from fl import landmarks; z=np.full((640,640,3),127,np.uint8); faces.find(z); landmarks(z); photos.seg(z[:512,:512])
    def normals():
        import normals as N
        if torch.cuda.mem_get_info()[0]>6e9: N.sapiens(np.full((512,512,3),127,np.uint8))      # a card with little free memory gets it only when it is needed
    def heads(): import fit; [fit.Model(x) for x in('female','male')]
    def rest(): import skin,packing,tones,looks,iriscolour,lids,shine,refine
    if not torch.cuda.is_available(): return
    for f in(look,normals,heads,rest):
        if hurry(): return
        t=time.time(); f(); print(f'  {f.__name__} {time.time()-t:.1f} s',flush=True)
    torch.cuda.empty_cache()

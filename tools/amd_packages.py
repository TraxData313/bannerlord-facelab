"""Writes generator/amd.json, the exact files of PyTorch for AMD cards: amd_packages.py [torch version] [rocm version]
All of them come from AMD's own server. It publishes no checksums, so every file is read once here and its sha256 written down. A player's computer then refuses anything else.
A card needs the shared files plus the ones of its own chip. About 4 GB go through the line, nothing is kept afterwards."""
import sys,os,re,json,hashlib,tempfile,zipfile,urllib.request,urllib.parse
from concurrent.futures import ThreadPoolExecutor
TORCH,ROCM=(sys.argv[1:]+['2.15.0','10.2.0'][len(sys.argv)-1:])[:2]; HOME='https://stable.repo.amd.com/rocm/whl-next/'
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','module','FaceLabClone','generator','amd.json')
SHARED=['torch','rocm','rocm-sdk-core','rocm-sdk-libraries','rocm-bootstrap']
# best first: with 2 AMD chips in 1 computer the upper one is used. Very small graphics parts of processors (gfx1036 and others) are left out on purpose
CHIPS=[('gfx1201','gfx12-0','RX 9070',True),('gfx1200','gfx12-0','RX 9060, RX 9050',True),('gfx1100','gfx110x','RX 7900',True),('gfx1101','gfx110x','RX 7800, RX 7700',True),('gfx1102','gfx110x','RX 7600',True),
    ('gfx1030','','RX 6800, RX 6900, RX 6950',False),('gfx1031','','RX 6700, RX 6750',False),('gfx1032','','RX 6600, RX 6650',False),
    ('gfx1151','gfx115x','Ryzen AI Max',True),('gfx1150','gfx115x','Radeon 880M, 890M',True),('gfx1152','gfx115x','Radeon 840M, 860M',True),('gfx1153','gfx115x','Radeon 820M, 840M',True),('gfx1103','gfx110x','Radeon 740M, 760M, 780M',True)]
def find(p):
    t=urllib.request.urlopen(HOME+p+'/').read().decode(); v=f'{TORCH}+rocm{ROCM}' if 'torch' in p else ROCM if p!='rocm-bootstrap' else ''
    f=[urllib.parse.unquote(x) for x in re.findall(r'href="([^"#]+\.(?:whl|tar\.gz))"',t)]; f=[x for x in f if re.search(r'-(cp312-cp312-win_amd64|py3-none-win_amd64|py3-none-any)\.whl$|^rocm-[\d.]+\.tar\.gz$',x) and (not v or f'-{v}-' in x or f'-{v}.tar' in x)]
    if not f: raise SystemExit(f'{p} {v} is not there')
    n=f[-1]; u=HOME+p+'/'+urllib.parse.quote(n); h=hashlib.sha256(); s=0
    with urllib.request.urlopen(u) as r,tempfile.TemporaryFile() as t:
        u=r.geturl()
        while b:=r.read(1<<20): h.update(b); s+=len(b); t.write(b)
        z=[(x.file_size,len(x.filename)) for x in zipfile.ZipFile(t).infolist()] if n.endswith('.whl') else [(0,0)]
    if (m:=max(x[1] for x in z))>150: print('long path in',p,m)      # Windows takes 260 with the folder of the player
    print(p,s,flush=True); return p,dict(name=p,version=n.replace('.tar.gz','').split('-')[1],url=u,size=s,sha256=h.hexdigest()),sum(x[0] for x in z)
own=lambda c,f:[f'amd-torch-device-{c}',*([f'amd-torch-device-{f}'] if f else []),f'rocm-sdk-device-{c}']
if __name__=='__main__':
    COMMON=600000000      # Python and the libraries that are the same for everybody
    need=list(dict.fromkeys(SHARED+[x for c,f,_,_ in CHIPS for x in own(c,f)])); F,D={},{}
    for p,f,d in ThreadPoolExecutor(8).map(find,need): F[p]=f; D[p]=d
    json.dump(dict(shared=[F[x] for x in SHARED],chips=[dict(chip=c,cards=n,official=o,disk=COMMON+sum(D[x] for x in SHARED+own(c,f)),files=[F[x] for x in own(c,f)]) for c,f,n,o in CHIPS]),open(OUT,'w',encoding='utf-8',newline='\n'),indent=1); print('written')

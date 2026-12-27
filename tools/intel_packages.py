"""Writes generator/intel.json, the exact files of PyTorch for Intel Arc cards: intel_packages.py [torch version]
PyTorch's own server lists them all with their sha256, the parts of Intel lie on pypi.org. Every file is read once here, to check it and to learn its size on the disk and its longest name. About 1.5 GB go through the line, nothing is kept afterwards."""
import sys,os,re,json,hashlib,tempfile,zipfile,urllib.request,urllib.parse
from concurrent.futures import ThreadPoolExecutor
TORCH=(sys.argv[1:]+['2.15.0'])[0]; HOME='https://download.pytorch.org/whl/xpu/'
GEN=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','module','FaceLabClone','generator')
SKIP={'triton-xpu'}      # only for torch.compile, which FaceLab doesn't use
norm=lambda n:re.sub(r'[-_.]+','-',n).lower()
def needs(meta):
    """{name: version or ''} of what a file asks for on Windows with Python 3.12"""
    r={}
    for l in re.findall(r'^Requires-Dist: (.+)$',meta,re.M):
        n,_,when=l.partition(';')
        if 'extra' in when or 'Linux' in when: continue
        m=re.match(r'([\w.-]+)[^=<>~!]*(?:==([\w.]+))?',n.strip()); r[norm(m[1])]=m[2] or ''
    return r
def find(p,v):
    t=urllib.request.urlopen(HOME+p+'/').read().decode(); f=[(u,h) for u,h in re.findall(r'href="([^"#]+\.whl)#sha256=([0-9a-f]{64})"',t) if re.search(r'-(cp312-cp312|py3-none|py2\.py3-none)-(win_amd64|any)\.whl$',u) and f'-{v}-' in urllib.parse.unquote(u)]
    if not f: raise SystemExit(f'{p} {v} is not there')
    u,sha=f[-1]; u=urllib.parse.urljoin(HOME+p+'/',u).replace('//download-r2.pytorch.org/','//download.pytorch.org/'); h=hashlib.sha256(); s=0
    with urllib.request.urlopen(u) as r,tempfile.TemporaryFile() as t:
        while b:=r.read(1<<20): h.update(b); s+=len(b); t.write(b)
        z=zipfile.ZipFile(t); i=z.infolist(); meta=z.read(next(x.filename for x in i if x.filename.endswith('.dist-info/METADATA'))).decode()
    if h.hexdigest()!=sha: raise SystemExit(f'{p}: the checksum is wrong')
    # where a file ends up, seen from python\env: "x.data/data/Library/..." goes to the top, everything else to Lib\site-packages
    def place(n): m=re.match(r'[^/]+\.data/(data|scripts|headers|purelib|platlib)/(.+)',n); return len('Lib/site-packages/'+n) if not m else len(m[2]) if m[1]=='data' else len('Lib/site-packages/'+m[2])
    print(p,v,s,max(place(x.filename) for x in i),flush=True); return dict(name=p,version=v,url=u,size=s,sha256=sha),sum(x.file_size for x in i),max(place(x.filename) for x in i),needs(meta)
if __name__=='__main__':
    COMMON=600000000      # Python and the libraries that are the same for everybody
    have={norm(x) for x in re.findall(r'^([\w.-]+)==',open(GEN+'/requirements.txt',encoding='utf-8').read(),re.M)}
    done={'torch':find('torch',TORCH+'+xpu')}; ask={k:v for k,v in done['torch'][3].items() if k not in have|SKIP}
    while ask:
        if any(not v for v in ask.values()): raise SystemExit(f'no exact version for {ask}')
        for k,r in zip(ask,ThreadPoolExecutor(6).map(lambda x:find(*x),ask.items())): done[k]=r
        ask={k:v for r in list(done.values()) for k,v in r[3].items() if k not in have|SKIP|set(done)}
    deep=259-len('\\python\\env\\')-max(r[2] for r in done.values()); print('the path of the downloads folder may have',deep,'letters')
    json.dump(dict(deepest=deep,shared=[r[0] for r in done.values()],chips=[dict(chip='arc',cards='Intel Arc',official=True,disk=COMMON+sum(r[1] for r in done.values()),files=[])]),open(GEN+'/intel.json','w',encoding='utf-8',newline='\n'),indent=1); print('written, to download:',sum(r[0]['size'] for r in done.values()))

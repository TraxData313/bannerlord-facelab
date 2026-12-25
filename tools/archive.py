"""Keeps a copy of every file FaceLab downloads, and writes generator/spare.json: archive.py <folder> [parts]
Files already in the folder are not loaded again. All are checked: the libraries against requirements.txt, the networks against components.json.
"parts" also cuts files over 1.9 GB into pieces, because a file on a GitHub release may have 2 GB at most."""
import sys,os,re,json,hashlib,zipfile,urllib.request
D=sys.argv[1]; ROOT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','module','FaceLabClone','generator'); PART=1900*1000*1000; os.makedirs(D,exist_ok=True)
HOMES=['https://github.com/TraxData313/bannerlord-facelab/releases/download/files-1']
PYTHON='https://releases.astral.sh/github/python-build-standalone/releases/download/20261124/cpython-3.12.16%2B20261124-x86_64-pc-windows-msvc-install_only_stripped.tar.gz'
ask=lambda u: urllib.request.urlopen(urllib.request.Request(u,headers={'User-Agent':'FaceLab'}),timeout=120)
def sha(p):
    h=hashlib.sha256()
    with open(p,'rb') as f:
        for b in iter(lambda: f.read(1<<22),b''): h.update(b)
    return h.hexdigest()
def get(url,name,want=None):
    p=os.path.join(D,name)
    if not os.path.exists(p):
        print('get',name,flush=True)
        with ask(url) as r,open(p+'.new','wb') as o:
            for b in iter(lambda: r.read(1<<22),b''): o.write(b)
        os.replace(p+'.new',p)
    s=sha(p)
    if want is not None and s not in want: raise SystemExit(name+' is not the expected file: '+s)
    return dict(name=name,size=os.path.getsize(p),sha256=s)
out=[]; C={c['id']:c for c in json.load(open(os.path.join(ROOT,'components.json'),encoding='utf-8'))}
t=open(os.path.join(ROOT,'requirements.txt'),encoding='utf-8').read()
for m in re.finditer(r'(?m)^([a-z0-9\-]+)==(\S+) \\\n((?:    --hash=\S+(?: \\)?\n?)+)',t):
    n,v,h=m[1],m[2],set(re.findall(r'sha256:(\w+)',m[3]))
    if n=='torch':
        s=ask('https://download.pytorch.org/whl/cu128/torch/').read().decode(); u=re.search(r'href="([^"#]*torch-'+re.escape(v).replace(r'\+','(?:%2B|\\+)')+r'-cp312-cp312-win_amd64\.whl)#',s)[1]; f=(u,urllib.request.unquote(u.split('/')[-1]))
    else:
        U=[u for u in json.load(ask(f'https://pypi.org/pypi/{n}/{v}/json'))['urls'] if u['digests']['sha256'] in h and re.search(r'-(?:py3|py2\.py3|cp312|cp\d+-abi3)-[^-]*-?(?:any|win_amd64)\.whl$|-(?:cp312-cp312|cp\d+-abi3|py3-none|py2\.py3-none)-(?:any|win_amd64)\.whl$',u['filename'])]
        U.sort(key=lambda u: 'win_amd64' not in u['filename']); f=(U[0]['url'],U[0]['filename'])
    out.append(dict(get(f[0],f[1],h),group='python',url=f[0]))
out.append(dict(get(PYTHON,urllib.request.unquote(PYTHON.split('/')[-1])),group='python',url=PYTHON))
out.append(get(C['python']['url'],'uv-x86_64-pc-windows-msvc.zip',[C['python']['sha256']]))
for c in C.values():
    if c.get('kind','file')=='file': out.append(get(c['url'],c['path'].split('/')[-1],[c['sha256']]))
n='ICT-FaceKit-FaceXModel.zip'      # only the part we read, with its licence
if not os.path.exists(os.path.join(D,n)):
    get(C['face_shapes']['url'],'ict_whole.zip')
    with zipfile.ZipFile(os.path.join(D,'ict_whole.zip')) as a,zipfile.ZipFile(os.path.join(D,n+'.new'),'w',zipfile.ZIP_DEFLATED) as b:
        for i in a.infolist():
            if not i.is_dir() and ('/FaceXModel/' in i.filename or 'LICENSE' in i.filename.upper()): b.writestr(zipfile.ZipInfo(i.filename,(2026,12,25,0,0,0)),a.read(i),zipfile.ZIP_DEFLATED)
    os.replace(os.path.join(D,n+'.new'),os.path.join(D,n)); os.remove(os.path.join(D,'ict_whole.zip'))
out.append(get(None,n))
for o in out:
    if o['size']>PART: o['parts']=[f"{o['name']}.{i+1}" for i in range(-(-o['size']//PART))]
    if o['size']>PART and 'parts' in sys.argv[2:]:
        with open(os.path.join(D,o['name']),'rb') as f:
            for p in o['parts']:
                left=PART
                with open(os.path.join(D,p),'wb') as g:
                    while left and (b:=f.read(min(1<<22,left))): g.write(b); left-=len(b)
json.dump(dict(homes=HOMES,files=out),open(os.path.join(ROOT,'spare.json'),'w',encoding='utf-8',newline='\n'),indent=1); print(len(out),'files',round(sum(o['size'] for o in out)/1e9,2),'GB')

"""Clean lids for finished models: lids_all.py add|remove <faces folder> [module's AssetPackages folder or -] [only this model name ...]
Every version keeps its old blocks in lids_before.npz. The shine is made again from the cleaned skin. With the AssetPackages folder the game's copy is renewed too, and nothing is done while the game runs."""
import sys,os,glob,json,shutil,time,subprocess; sys.path.insert(0,os.environ.get('SHINE_LIB') or os.path.dirname(os.path.abspath(__file__))); sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import lids as L,shine as S
do,root=sys.argv[1:3]; packs=sys.argv[3] if len(sys.argv)>3 and sys.argv[3]!='-' else None; only=set(sys.argv[4:]); assert do in('add','remove')
if packs and 'bannerlord' in subprocess.run(['tasklist','/fo','csv','/nh'],capture_output=True,text=True,errors='replace').stdout.lower(): sys.exit('Bannerlord is running: close it first')
bad=0; t0=time.time(); F=[f for f in sorted(glob.glob(glob.escape(root)+'/*/*/versions/*/head.tpac')) if not only or f.replace('\\','/').split('/')[-4] in only]
for f in F:
    w=os.path.dirname(f); n=os.path.relpath(w,root)
    try:
        say=L.add(f) if do=='add' else L.remove(f)
        if S.check(f): S.add(f)
        if packs:
            g=os.path.join(packs,json.load(open(w+'/version.json',encoding='utf-8'))['race']+'.tpac')
            if os.path.exists(g): shutil.copy2(f,g+'.new'); os.replace(g+'.new',g); say+=', copy in the module renewed'
        print('OK ',n,'|',say,flush=True)
    except Exception as e: bad+=1; print('BAD',n,'|',type(e).__name__,e,flush=True)
print(f'{len(F)} models, {bad} bad, {time.time()-t0:.0f} s'); sys.exit(bad>0)

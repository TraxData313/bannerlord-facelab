"""Gives finished models the shine without a rebuild: repack_all.py add|remove <faces folder> [soft 0..1] [module's AssetPackages folder]
Every version keeps its old head as head_without_shine.tpac. With the AssetPackages folder the game's copy is renewed too, so 1 start of the game is enough. With it, nothing is done while the game runs."""
import sys,os,glob,json,shutil,time,subprocess; sys.path.insert(0,os.environ.get('SHINE_LIB') or os.path.dirname(os.path.abspath(__file__))); import shine as S
do,root=sys.argv[1:3]; soft=float(sys.argv[3]) if len(sys.argv)>3 else None; packs=sys.argv[4] if len(sys.argv)>4 else None; assert do in('add','remove')
if packs and 'bannerlord' in subprocess.run(['tasklist','/fo','csv','/nh'],capture_output=True,text=True,errors='replace').stdout.lower(): sys.exit('Bannerlord is running: close it first')
bad=0; t0=time.time(); F=sorted(glob.glob(glob.escape(root)+'/*/*/versions/*/head.tpac'))
for f in F:
    w=os.path.dirname(f); n=os.path.relpath(w,root)
    try:
        if do=='add': say=S.add(f,soft,keep=True); assert S.check(f)
        else: h,I=S.read(f); S.save(f,h,S.strip(I),False); say='shine removed'
        if packs:
            g=os.path.join(packs,json.load(open(w+'/version.json',encoding='utf-8'))['race']+'.tpac')
            if os.path.exists(g): shutil.copy2(f,g+'.new'); os.replace(g+'.new',g); say+=', copy in the module renewed'
        print('OK ',n,'|',say)
    except Exception as e: bad+=1; print('BAD',n,'|',type(e).__name__,e)
print(f'{len(F)} models, {bad} bad, {time.time()-t0:.0f} s'); sys.exit(bad>0)

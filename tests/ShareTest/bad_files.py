"""Makes broken and hostile .facelab files out of a good one and checks that every one is refused and leaves nothing behind.
bad_files.py <ShareTest.exe> <good.facelab> <empty folder>"""
import sys,os,json,zipfile,subprocess,shutil,copy
exe,good,out=[os.path.abspath(x) for x in sys.argv[1:4]]; os.makedirs(out,exist_ok=True); Z=zipfile.ZipFile(good); P={n:Z.read(n) for n in Z.namelist()}; M=json.loads(P['model.json'])
def save(name,parts,order=None):
    f=os.path.join(out,name+'.facelab')
    with zipfile.ZipFile(f,'w',zipfile.ZIP_DEFLATED) as z:
        for n,b in (parts.items() if isinstance(parts,dict) else parts): z.writestr(n,b)
    return f
def meta(name,fn): m=copy.deepcopy(M); fn(m); return save(name,{**P,'model.json':json.dumps(m)})
def S(k,v): return lambda m:m.__setitem__(k,v)
big=b'\0'*(300<<20); jpg=P.get('picture.jpg',b'')
bad=[save('climbs out',{**P,'../../evil.txt':b'x'}),save('climbs out in photos',{**P,'photos/..\\..\\evil.jpg':jpg}),save('drive path',{**P,'C:/evil.jpg':jpg}),save('program',{**P,'run.dll':b'MZ'}),save('program as photo',{**P,'photos/001.jpg':b'MZ'+b'\0'*99}),save('exe in photos',{**P,'photos/001.exe':b'MZ'}),
 save('stream as photo',{**P,'photos/001.jpg:x.jpg':jpg}),save('zip bomb skin',{**P,'skin.bin':big}),save('zip bomb text',{**P,'model.json':b' '*(300<<20)}),save('no shape',{k:v for k,v in P.items() if k!='shape.bin'}),save('short shape',{**P,'shape.bin':P['shape.bin'][:999]}),save('wild shape',{**P,'shape.bin':os.urandom(len(P['shape.bin']))}),save('short skin',{**P,'skin.bin':P['skin.bin'][:-8]}),save('wild map',{**P,'game.bin':b'\xff'*len(P['game.bin'])}),
 save('nothing',{}),save('deep text',{**P,'model.json':b'{"a":'*90000+b'1'+b'}'*90000}),save('no text',{**P,'model.json':b'hello'}),save('list as text',{**P,'model.json':b'[1]'}),
 meta('newer',S('format',2)),meta('format is text',S('format','1')),meta('no sex',S('sex','x')),meta('race climbs',S('race','facelab_../../x')),meta('race of the game',S('race','human')),meta('race with xml',S('race','facelab_a"><x')),meta('huge skin',S('skin',2**30)),meta('key',lambda m:m['look'].__setitem__('key','<x>')),meta('age text',lambda m:m['look'].__setitem__('age','NaN')),
 meta('other game',lambda m:m['game_heads'].__setitem__('head_female_a','0'*16)),meta('foreign mesh',lambda m:m['game_heads'].__setitem__('horse','0'*16)),meta('no heads',S('game_heads',{})),meta('part too long',lambda m:m['parts'][0].__setitem__(4,2**31-1)),meta('part negative',lambda m:m['parts'][0].__setitem__(4,-3)),meta('part is text',lambda m:m['parts'][0].__setitem__(4,'x')),meta('part gone',lambda m:m['parts'].pop(0)),meta('part twice',lambda m:m['parts'].append(m['parts'][0])),meta('huge number',lambda m:m['parts'][0].__setitem__(3,10**30))]
f=os.path.join(out,'half.facelab'); open(f,'wb').write(open(good,'rb').read()[:200000]); bad.append(f); f=os.path.join(out,'not a zip.facelab'); open(f,'wb').write(b'hello'*99); bad.append(f)
ok=[meta('odd name',S('name','a/../b:*?')),meta('windows name',S('name','CON')),meta('long name',S('name','x'*400)),meta('name with braces',S('name','{=!}<b>Bob')),meta('by xml',S('by','<b>&"')),meta('unknown extra',S('more',[1,2,3]))]
home=os.path.join(out,'home'); fails=0
def run(f):
    shutil.rmtree(home,ignore_errors=True); os.makedirs(home); r=subprocess.run([exe,'import',f,'Both'],capture_output=True,text=True,env={**os.environ,'FACELAB_HOME':home}); left=[os.path.relpath(os.path.join(d,x),home) for d,_,F in os.walk(home) for x in F]; return r,left
for want,l in((2,bad),(0,ok)):
    for f in l:
        r,left=run(f); good_=r.returncode==want and (not left if want else len(left)>4) and 'Unhandled' not in r.stderr; fails+=not good_
        print('fine ' if good_ else 'FAIL ',os.path.basename(f)[:-8].ljust(22),r.returncode,([x for x in r.stdout.splitlines() if 'REFUSED' in x or '|' in x] or [r.stdout+r.stderr])[0][:230],'' if good_ else left[:3])
shutil.rmtree(home,ignore_errors=True); print(len(bad)+len(ok),'files,',fails,'failed'); sys.exit(fails>0)

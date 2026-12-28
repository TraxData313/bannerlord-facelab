"""Runs 1 method for 1 person: run_method.py <method folder> <person folder> <version name> <race key>
All the way through, FACELAB_STATUS (a json file) says what is happening: {state: working|done|error, step, steps, stages (with pictures, values and seconds), progress, notes, error, folder}. The result is only moved into
versions\\<version> when everything worked, so a stopped or failed build leaves nothing half done."""
import sys,os,json,time,shutil,traceback,importlib.util
G=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,G+'/lib'); sys.dont_write_bytecode=True; sys.stdout.reconfigure(encoding='utf-8',errors='replace'); sys.stderr.reconfigure(encoding='utf-8',errors='replace')
class Tell(Exception): """an error in words for the player"""
class Job:
    """what a method gets. see METHODS.md"""
    Tell=Tell
    def __init__(s,person,version,key):
        s.person=person; s.inputs=os.path.join(person,'inputs'); s.sex=os.path.basename(os.path.dirname(person)); s.name=os.path.basename(person); s.version=version; s.key=key; s.race='facelab_'+key
        s.work=os.environ['FACELAB_WORK']; s.out=os.path.join(s.work,'result'); s.pics=os.path.join(s.out,'stages'); os.makedirs(s.pics); s.game=os.environ['FACELAB_GAME']; s.downloads=os.environ['FACELAB_DOWNLOADS']
        s.t0=s.t1=time.time(); s.tl=0; s.stages=[]; s.st=dict(step=0,steps=1,state='working',error='',progress='',notes=[],folder=s.out,stages=s.stages,started=s.t0,stage_started=s.t0); s._w()
    def _w(s):
        p=os.environ['FACELAB_STATUS']; s.st['seconds']=round(time.time()-s.t0,1)
        with open(p+'.new','w',encoding='utf-8') as f: json.dump(s.st,f,ensure_ascii=False)
        for _ in range(50):      # the window may be reading it right now
            try: os.replace(p+'.new',p); return
            except PermissionError: time.sleep(.02)
    def _close(s):
        if s.stages and s.stages[-1]['seconds'] is None: s.stages[-1]['seconds']=round(time.time()-s.t1,1)
    def stage(s,step,steps,title,what,tech,how=''):
        """a new step begins. title: a few words; what: 1 or 2 sentences for a player; tech: networks, sizes, settings, kept in stages.json; how: the names somebody can look up on the internet, shown in brackets beside the title"""
        s._close(); s.t1=time.time(); s.stages.append(dict(title=title,what=what,tech=tech,how=how,values=[],pictures=[],seconds=None)); s.st.update(step=step,steps=steps,stage_started=s.t1,progress=''); s._w(); print(f'== {step}/{steps} {title} ({s.st["seconds"]} s)',flush=True)
    def show(s,caption,image,how=''):
        """a picture of what this step made (uint8 RGB array). The window can show it at once, also while the next step runs. how: the name of the technique, when it is another one than that of the whole step"""
        import numpy as np; from PIL import Image; k=s.stages[-1]; f=f'{len(s.stages):02d}_{len(k["pictures"])+1:02d}.png'; im=Image.fromarray(np.asarray(image)); im.save(os.path.join(s.pics,f),compress_level=1); k['pictures'].append(dict(file='stages/'+f,caption=caption,**({'how':how} if how else {}))); s._w()
    def value(s,text): s.stages[-1]['values'].append(text); s._w(); print('  ',text,flush=True)      # a measured result of this step
    def progress(s,text):
        s.st['progress']=text
        if time.time()-s.tl>.4: s.tl=time.time(); s._w()
    def note(s,text): s.st['notes'].append(text); s._w(); print('note:',text,flush=True)      # something the player should know about the photos
    def end(s,state,error=''): s._close(); s.st.update(state=state,error=error,progress=''); s._w()
def main(mdir,person,version,key):
    j=Job(os.path.abspath(person),version,key)
    try:
        if j.sex not in('female','male'): raise Tell('The person must be in the "female" or the "male" folder.')
        if not os.path.isdir(j.inputs) or not os.listdir(j.inputs): raise Tell('Add at least 1 photo first.')
        sys.path.insert(0,mdir); sp=importlib.util.spec_from_file_location('build',os.path.join(mdir,'build.py')); m=importlib.util.module_from_spec(sp); sp.loader.exec_module(m); m.build(j)
        miss=[f for f in('head.tpac','race.xml','monsters.xml','version.json') if not os.path.exists(os.path.join(j.out,f))]
        if miss: raise Tell('The method did not make '+', '.join(miss)+'.')
        if json.load(open(mdir+'/method.json',encoding='utf-8')).get('lids'):      # no lash stripes on closed lids: for methods it was tested with. Before the shine, which looks at the skin picture
            import lids
            j.value(lids.after_build(j.out+'/head.tpac'))
        import shine
        j.value(shine.after_build(j.out+'/head.tpac'))
        if json.load(open(mdir+'/method.json',encoding='utf-8')).get('refine'):      # forehead under the hair, iris in the middle of the eye: for methods it was tested with
            import refine
            j.value(refine.after_build(j.out+'/head.tpac',[os.path.join(j.inputs,f) for f in sorted(os.listdir(j.inputs))]))
        if json.load(open(mdir+'/method.json',encoding='utf-8')).get('lashes'):      # a woman's upper lashes start at the edge of the lid: for methods it was tested with. Last, on the finished lids and skin
            import lashes
            j.value(lashes.after_build(j.out+'/head.tpac'))
        v=os.path.join(j.person,'versions',version)
        if os.path.exists(v): raise Tell(f'"{version}" exists already.')
        os.makedirs(os.path.dirname(v),exist_ok=True)
        d=json.load(open(j.out+'/version.json',encoding='utf-8')); d.update(race=j.race,method=(I:=json.load(open(mdir+'/method.json',encoding='utf-8')))['name'],method_version=str(I.get('version','')),method_id=os.path.basename(mdir),notes=j.st['notes'],seconds=round(time.time()-j.t0),built=time.strftime('%Y-%m-%d %H:%M')); json.dump(d,open(j.out+'/version.json','w',encoding='utf-8'),indent=1,ensure_ascii=False)
        j._close(); json.dump(j.stages,open(j.out+'/stages.json','w',encoding='utf-8'),indent=1,ensure_ascii=False)
        j.st['folder']=v; shutil.copytree(j.out,v+'.part',dirs_exist_ok=True)
        for i in range(40):      # a virus scanner may still be looking at the new files
            try: os.replace(v+'.part',v); break
            except PermissionError:
                if i==39: raise
                time.sleep(.25)
        j.end('done'); return 0
    except Tell as e: print('TELL',e,flush=True); j.end('error',str(e)); return 1
    except Exception as e:
        traceback.print_exc(); x=f'{type(e).__name__}: {e}'.splitlines()[0]
        j.end('error','The graphics card ran out of memory. Close other programs that use it, or lower the texture quality of the game, and try again.' if any(k in str(e).lower().replace('_',' ') for k in('out of memory','out of device memory')) else f'Something went wrong in step "{j.stages[-1]["title"] if j.stages else "start"}". The details are in the log file ({x[:120]}).'); return 1
def wait(mdir):
    """run_method.py --wait <method folder> : loads everything first, then does 1 build and ends. The line "ready" says that all is loaded. The build is asked for with a file request.json in FACELAB_WORK: {"person":...,"version":...,"key":...}, written under another name and then renamed; it may come before "ready".
    FACELAB_WORK and FACELAB_STATUS belong to that 1 build, as always. Every build has its own process, so nothing of one person can reach the next. With FACELAB_PARENT (a process id) the helper ends by itself when that program is gone and no build was asked for.
    Not the standard input: a thread that waits on it stops Windows from loading libraries"""
    f=os.path.join(os.environ['FACELAB_WORK'],'request.json'); asked=lambda:os.path.exists(f); sys.path.insert(0,mdir); t=time.time(); pid=int(os.environ.get('FACELAB_PARENT') or 0); gone=lambda:False
    if pid:
        import ctypes; k=ctypes.WinDLL('kernel32'); k.OpenProcess.restype=ctypes.c_void_p; h=k.OpenProcess(0x100000,False,pid); gone=lambda:not h or k.WaitForSingleObject(ctypes.c_void_p(h),0)==0      # 0x100000: may only wait for it
    try: import warm; warm.warm(lambda:asked() or gone())
    except Exception: traceback.print_exc()      # then the build loads what is missing by itself
    print(f'ready ({time.time()-t:.1f} s)',flush=True)
    while not asked():
        if gone(): return 0
        time.sleep(.05)
    q=json.load(open(f,encoding='utf-8')); os.remove(f); return main(mdir,q['person'],q['version'],q['key'])
if __name__=='__main__': sys.exit(wait(sys.argv[2]) if sys.argv[1]=='--wait' else main(*sys.argv[1:]))

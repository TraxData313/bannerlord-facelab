"""Gets everything ready that is made from the player's own game: nothing of the game is shipped or downloaded.
usage: prepare.py <folder with ICT-FaceKit's FaceXModel, or -> ; prints "SAY <text>" lines for the window."""
import os,sys,json,struct,subprocess
G=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,G+'/lib'); sys.dont_write_bytecode=True
def say(t): print('SAY',t,flush=True)
def run(f,*a,**env):
    r=subprocess.run([sys.executable,'-B',f'{G}/lib/{f}.py',*a],env={**os.environ,**env},creationflags=0x08000000)
    if r.returncode: raise SystemExit(f'{f} failed')
if __name__=='__main__':
    from common import *; from PIL import Image; os.makedirs(PREP+'/tex',exist_ok=True); os.makedirs(os.path.dirname(ICT),exist_ok=True); os.environ['FACELAB_WORK']=PREP
    if not os.path.exists(ICT): say('Reading the library of face shapes'); run('ict',FACELAB_ICT_RAW=sys.argv[1])
    say("Reading the heads of your game"); P=os.path.join(NATIVE_PACK,'core_game.tpac')
    with open(P,'rb') as f:
        h=f.read(0x24); n,size=struct.unpack_from('<II',h,0x18); b=h+f.read(size)
    q=0x24; I=[]
    for _ in range(n): r=parse_table(b,q); I.append(dict(name=r['name'],type=HX(r['type']),start=q,end=r['end'])); q=r['end']
    json.dump(I,open(INDEX,'w')); TX='cbcb74c91c5ff6499a322b5b6c92c2e8'
    for s in('head_female_a','head_male_a'):
        for k in'dn':
            r=load_vanilla(f'{s}_{k}',TX); t=tpac.parse_tex_record(r['rec']+bytes(16),0); t=t[0] if isinstance(t,tuple) else t; pix=r['ents'][0]['blob']; k0=0
            while sum(tpac.mip_bytes(max(1,t['w']>>j),max(1,t['h']>>j),t['format']) for j in range(k0,t['mips']))>len(pix): k0+=1
            w,hh=t['w']>>k0,t['h']>>k0; Image.fromarray(np.asarray(tpac.decode_blocks(pix[:tpac.mip_bytes(w,hh,t['format'])],w,hh,t['format'])).astype(np.uint8)).convert('RGB').save(f'{PREP}/tex/{s}_{k}.png')
    say('Matching the face shapes to the heads'); run('embict')
    import fl,hashlib
    for s in('female','male'):      # where the 478 face points sit on the head, measured on pictures from the game. Only if the game's head ever changes, they are measured again on our own pictures
        h=fl.Head(s).parts['base']; j=json.load(open(f'{G}/lib/points_{s}.json'))
        if hashlib.md5(np.round(h['P'],5).tobytes()+h['F'].tobytes()).hexdigest()==j['head']: np.savez(f'{PREP}/emb_{s}.npz',tri=np.array(j['tri']),bary=np.array(j['bary']),spread=np.array(j['spread']))
        else: print('the head of the game is new:',s); run('embed',s)
        run('register',s)
    for f in('ict.png','reg_female.png','reg_male.png'): os.remove(os.path.join(PREP,f))
    say('Ready')

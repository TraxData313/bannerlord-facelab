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
    json.dump(I,open(INDEX,'w'))
    for s in('head_female_a','head_male_a'):
        for k in'dns': game_picture(f'{s}_{k}',True)
    say('Matching the face shapes to the heads'); run('embict')
    import fl,hashlib
    for s in('female','male'):      # where the 478 face points sit on the head, measured on pictures from the game. Only if the game's head ever changes, they are measured again on our own pictures
        h=fl.Head(s).parts['base']; j=json.load(open(f'{G}/lib/points_{s}.json'))
        if hashlib.md5(np.round(h['P'],5).tobytes()+h['F'].tobytes()).hexdigest()==j['head']: np.savez(f'{PREP}/emb_{s}.npz',tri=np.array(j['tri']),bary=np.array(j['bary']),spread=np.array(j['spread']))
        else: print('the head of the game is new:',s); run('embed',s)
        run('register',s)
    for f in('ict.png','reg_female.png','reg_male.png'): os.remove(os.path.join(PREP,f))
    say('Ready')

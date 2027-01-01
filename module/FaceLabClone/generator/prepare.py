"""Gets everything ready that is made from the player's own game: nothing of the game is shipped or downloaded.
usage: prepare.py <folder with ICT-FaceKit's FaceXModel, or -> ; prints "SAY <text>" lines for the window."""
import os,sys,json,struct,subprocess
G=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,G+'/lib'); sys.dont_write_bytecode=True
def say(t): print('SAY',t,flush=True)
LIMIT=int(os.environ.get('FACELAB_LIMIT') or 600)      # seconds. Normal is under 1 minute, but the first time some cards need minutes to get ready
def run(f,*a,**env):
    """1 small program. If it fails or stands still, the log gets the reason (common.py writes where it stands), and it and all after it run on the processor: about 30 seconds more"""
    for card in(True,False) if not os.environ.get('FACELAB_NO_CARD') else(False,):
        if not card: os.environ['FACELAB_NO_CARD']='1'
        try: r=subprocess.run([sys.executable,'-B',f'{G}/lib/{f}.py',*a],env={**os.environ,**env,'FACELAB_WATCH':str(LIMIT)},stdout=sys.stdout.fileno(),stderr=sys.stderr.fileno(),creationflags=0x08000000,timeout=LIMIT+10).returncode
        except subprocess.TimeoutExpired: r=f'no answer for {LIMIT} seconds'
        if not r: return
        print(f'{f} failed {"with the graphics card" if card else "on the processor"}: {r}',flush=True)
        if card: say('The graphics card did not answer. Trying again without it')
    raise SystemExit(f'{f} failed, also without the graphics card: {r}')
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

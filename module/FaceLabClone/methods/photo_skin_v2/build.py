"""Photo skin 2: photos -> points and surface normals -> fitted head (gentle fine shaping) -> skin baked from the photos -> packed for the game. The settings are at the top of fit.py."""
import os,json,pickle,tempfile,xml.etree.ElementTree as ET
SMALL,GOOD=55,120      # width of the face in pixels
WHO,TAG,N='person','_c3',8
def build(job):
    from PIL import Image,ImageOps; import torch,time
    if not torch.cuda.is_available(): raise job.Tell('This method needs an NVIDIA graphics card.')
    job.stage(1,N,'Finding the face','The face is cut out of every photo and 478 points are placed on the eyes, brows, nose, lips and jaw.','OpenCV YuNet finds all faces, SFace vectors pick the person who is in most photos. 512x512 crop, face = 60% of the side. MediaPipe Face Landmarker, median of 7 shifted and rescaled looks. MediaPipe selfie segmenter for skin, hair and clothes.')
    import photos as P,faces,cv2,numpy as np; fs=[]; os.makedirs(job.work+'/photos')
    for i,f in enumerate(sorted(os.listdir(job.inputs))):
        if f.lower() in('desktop.ini','thumbs.db') or os.path.isdir(os.path.join(job.inputs,f)): continue
        try: ImageOps.exif_transpose(Image.open(os.path.join(job.inputs,f))).convert('RGB').save(job.work+f'/photos/{f}.png'); fs.append(f+'.png')      # phone photos are often stored on their side
        except Exception: job.note(f'{f}: could not be opened as a picture, skipped')
    if not fs: raise job.Tell('None of the files could be opened as a picture. Use JPG or PNG photos.')
    P.PH[WHO]=(job.sex,job.work+'/photos/',fs)
    try: sex,ph=P.load(WHO)
    except faces.Tie: raise job.Tell('Several people are in these photos, and 2 of them equally often. Crop the photos to the person you want.')
    px={p['file']:round(512/p['scale']/1.65) for p in ph}
    for f in fs:
        n=f[:-4]
        if f in P.UNCLEAR: job.note(f'{n}: several people, not clear which one, skipped')
        elif f not in px: job.note(f'{n}: no face found, skipped')
        elif px[f]<SMALL: job.note(f'{n}: the face is only {px[f]} pixels wide, too small, skipped')
        elif px[f]<GOOD: job.note(f'{n}: the face is small ({px[f]} pixels), details will be soft')
    had=len(ph); ph=[p for p in ph if px[p['file']]>=SMALL]
    if not ph: raise job.Tell(f'The faces in the photos are too small. Use photos where the face is at least {GOOD} pixels wide.' if had else 'No face was found in any of the photos. Use clear photos where both eyes can be seen.')
    if len(ph)<3: job.note(f'Only {len(ph)} usable photo'+('s' if len(ph)>1 else '')+'. 4 to 6 from different angles give a much better likeness.')
    big=lambda a:cv2.resize(a,(900,900),interpolation=cv2.INTER_CUBIC)
    for i,p in enumerate(ph,1):
        a=big(p['rgb']); job.show(f'Photo {i}, cut out',a); a=a.copy()
        for x,y in p['L'][:,:2]*900/512: cv2.circle(a,(int(x),int(y)),3,(0,230,90),-1)
        job.show(f'Photo {i}, the 478 points',a); job.value(f"photo {i}: face {px[p['file']]} px wide, points jitter {np.median(p['Lsd'])/np.linalg.norm(p['L'][33]-p['L'][263])*100:.2f}% of the eye distance")
    job.stage(2,N,'Reading the surface','A neural network looks at every photo and says which way each bit of skin is facing. That tells the shape of cheeks, nose and brow. The colours are directions.','Meta Sapiens 1B surface normals (TorchScript, half precision), input 1024x768, output 512x512 unit normals per photo, about 5.6 GB of graphics memory.')
    import normals as Nm
    for i,p in enumerate(ph,1): t=time.time(); R=Nm.sapiens(p['rgb']); p['N']=R*[1,-1,-1]; job.show(f'Photo {i}, directions of the skin',big(((R+1)*127.5).astype(np.uint8))); job.value(f'photo {i}: {time.time()-t:.1f} s'+(' with loading the network' if i==1 else ''))
    Nm._m=None; torch.cuda.empty_cache(); pickle.dump((sex,ph),open(job.work+f'/photosN_{WHO}.pkl','wb'))
    import fit as F
    job.stage(3,N,'First shape of the head',"The head of the game is bent like clay, using a library of 100 kinds of faces, until its points and surface match all photos at once.",f'ICT-FaceKit shape space (100 identity, 53 expression directions) moved onto the game mesh. Adam, 500 steps: points + jaw outline + normals (weight 0.25) + prior ({F.LAM}). A camera, a focal length and an expression are solved for each photo.')
    m=F.Model(sex); use=list(range(len(ph))); z=[torch.zeros(478,2,device=F.dev) for _ in use]; dev=F.dev
    job.show("The game's own head, before anything",F.draw(m,m.P.clone(),F.mkcam(0,0,1.,17),900,900,plain=True)[0]); done=[0]
    def tick(part,i,n,err): job.progress(f'step {done[0]+i} of 1550, error {err:.4f}')
    def shots(cams,ex,X0,word):
        for j,(c,b) in enumerate(zip(cams,ex)): job.show(f'{word}, seen as in photo {j+1}',F.draw(m,F.shapeof(m,X0,b),{k:v.detach() for k,v in c.items()},900,900,plain=True)[0])
    F.TICK=tick; q,c,e=F.fit(m,ph,use,iters=(500,),verbose=True); X3=m.ident(q).detach(); shots(c,e,X3,'Shape from the library')
    job.stage(4,N,'Gentle fine shaping','Now the middle of the face may bend a little more, softly and by a few millimetres, so what the library does not know can appear. Ears, hairline and throat are left alone. Then the smile or frown of the photos is taken out again.',f'Adam, 700 + 350 steps. Instead of a free offset per vertex: {F.MODES} low-frequency Laplacian modes of the inner face, capped softly at {F.CAP*1000:.0f} mm, faded out from {F.FADE[0]*1000:.0f} to {F.FADE[1]*1000:.0f} mm around eyes, brows, nose, lips and chin, exactly 0 at ears, hairline and throat. Identity, size and place of the head keep adjusting. Jaw outline without points next to hair or ears. Smoothness (Laplacian, weight {F.DW}), left-right symmetry, normals and points as before. Expression set to 0 at the end.')
    m.gentle(); job.show('Green: where the face may bend',F.draw(m,X3,F.mkcam(0,0,1.,17),900,900,col0=F.movable(m))[0]); done[0]=500; q['D']=torch.zeros(F.MODES,3,device=dev)
    q,c,e=F.fit(m,ph,use,iters=(1,700),seed=(q,c,e),verbose=True); done[0]=1200; q,c,e=F.fit(m,ph,use,iters=(1,350),bias=z,seed=(q,c,e),verbose=True); X0=m.ident(q).detach(); F.TICK=None
    for j,x in enumerate(m.jaw): job.value(f'photo {j+1}: '+(f'{len(x)} points of the jaw outline used' if len(x) else 'no clear jaw outline, not used'))
    shots(c,e,X0,'With the expression'); job.show('Expression removed',F.draw(m,X0,F.mkcam(0,0,1.,17),900,900,plain=True)[0]); job.show('Expression removed, turned',F.draw(m,X0,F.mkcam(35,0,1.,17),900,900,plain=True)[0])
    for j in use:
        xy=F.project(m.lms(F.shapeof(m,X0,e[j])),c[j],512,512)[0].cpu().numpy(); L=ph[j]['L'][:,:2]; k=[i for i in range(468) if i not in F.OVAL]; job.value(f'photo {j+1}: points off by {np.median(np.linalg.norm(xy-L,axis=1)[k])/np.linalg.norm(L[33]-L[263])*100:.1f}% of the eye distance')
    job.value(f'the skin moved {float((X0-m.P).norm(dim=1).mean())*1000:.1f} mm on average, {float((X0-m.P).norm(dim=1).max())*1000:.0f} mm at most; this step moved it {float((X0-X3).norm(dim=1).mean())*1000:.1f} mm on average, {float((X0-X3).norm(dim=1).max())*1000:.0f} mm at most')
    pickle.dump(dict(q={k:v.cpu() for k,v in q.items()},X0=X0.cpu(),cams=[{k:v.cpu() for k,v in x.items()} for x in c],ex=[x.cpu() for x in e],use=use,hold=[]),open(job.work+f'/fit_{WHO}{TAG}.pkl','wb'))
    job.stage(5,N,'Painting the skin','The photos are projected onto the head. Light and shadow are taken out, gaps come from the other side of the face, and places no photo shows come from the skin of the game.','2048x2048 texture in the layout of the game head. Per-photo lighting = 9 spherical harmonics, solved in 12 turns. Best photo per pixel (weight^4), hair and eyes masked with the segmenter. Bumps: the game normal map without its low frequencies, plus fine noise.')
    import skin as S; _,r,_,im,md=S.colour(WHO,TAG); np.savez(job.work+f'/skin_{WHO}{TAG}.npz',tone=md); u8=(S.srgb(im)*255).astype(np.uint8); Image.fromarray(u8).save(job.work+f'/skinmap_{WHO}{TAG}.png'); bump=S.bump(sex)
    job.show('The skin, flat',cv2.resize(u8,(1024,1024),interpolation=cv2.INTER_AREA)); job.show('The bumps, flat',bump); job.value('average skin colour '+', '.join(str(int(x)) for x in S.srgb(md)*255))
    job.stage(6,N,'Choosing the look','Hair, beard, eye and skin colour are picked from what the game offers. You can change them later.','Colours are measured against the white of the eyes in the same photo. Hair: amount above, beside and below the face compared with every hairstyle of the game. Beard: how much darker the chin is than the cheeks.')
    import tones,looks; tc=tones.choose(WHO,sex,TAG); lk=looks.choose(WHO,sex,TAG); job.value(tc[3]); job.value(lk[2]); eye={2:(.10,.17,.27),40:(.13,.14,.06)}.get(tc[1],(.12,.07,.04))
    job.stage(7,N,'Packing for the game','Head, skin and eyebrows become 1 file the game can load.','Bannerlord .tpac: the head mesh with all its slider frames, level-of-detail meshes, eyebrow cards, BC1 skin, BC5 bumps, 2 materials, and a race entry for skins.xml.')
    import build_people as B,build_heads as H,build_module as M,skinpack as K; n='facelab'+job.key; VH=f'head_{sex}_a'; D=json.load(open(os.path.join(os.path.dirname(B.__file__),'default_face.json')))[sex]
    B.PEOPLE[WHO]=(job.race,n,{k:float(D[k]) for k in('weight','build','height')}); B.SEX[WHO]=sex; f,_=B.fields(TAG,True); own={VH:n+('_head_f' if sex=='female' else '_head_m')}; own.update({b:n+'_brow_'+b.split('_')[-1] for b in B.BROWS[sex]})
    d=K.texture(n+'_skin_d',u8,'bc1','albedo'); b=K.texture(n+'_skin_n',bump,'bc5','normalmap'); sl={0:d[0],1:d[0],2:b[0],3:b[0]}; H.main(own,job.out,f,'model_'+n,[d[1],b[1],K.material(n+'_skin',VH,sl),K.material(n+'_skin_lod',VH+'.lod',sl)],'head.tpac')
    with tempfile.TemporaryDirectory(dir=job.work) as t:
        M.write(t,'x','x',{job.race:own},skins={job.race:[(n+'_skin',n+'_skin_lod')]}); ET.ElementTree(ET.parse(t+'/ModuleData/skins.xml').getroot()[0]).write(job.out+'/race.xml',encoding='utf-8',xml_declaration=True); ET.ElementTree(ET.parse(t+'/ModuleData/monsters.xml').getroot()).write(job.out+'/monsters.xml',encoding='utf-8',xml_declaration=True)
    json.dump(dict(age=D['age'],weight=D['weight'],build=D['build'],voice=D['voice'],key=tones.key(D['key'],*tc[:3],*lk[:2]),photos=len(ph)),open(job.out+'/version.json','w')); job.value(f"head.tpac {os.path.getsize(job.out+'/head.tpac')/1e6:.1f} MB")
    job.stage(8,N,'The finished head','This is the head without hair. Restart the game to see it in 3D with hair, or to give it to a character.','Our own simple renderer, 1 light. The light and skin of the game look a little different.')
    for n,y in (('From the front',0),('Turned a little',30),('Turned the other way',-30),('From the side',80)): job.show(n,S.render_tex(m,X0,F.mkcam(y,0,1.,17),u8,H=900,eye=eye)[0])
    for j in use: job.show(f'Beside photo {j+1}',np.hstack([big(ph[j]['rgb']),S.render_tex(m,F.shapeof(m,X0,e[j]),c[j],u8,H=900,eye=eye)[0]]))

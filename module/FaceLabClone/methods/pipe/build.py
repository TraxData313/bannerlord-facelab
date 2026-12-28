"""The method for new models, v5 and later: photos to 1 head. The shape of the head comes from a network (netshape.py), the skin is painted from the photos. What changed in which version: docs/METHOD_CHANGELOG.md"""
import os,json,pickle,tempfile,xml.etree.ElementTree as ET
SMALL,GOOD=55,120      # width of the face in pixels
WHO,TAG,N='person','_c3',8
def build(job):
    from PIL import Image,ImageOps; import time,card
    if card.kind=='cpu': raise job.Tell('FaceLab can not use your graphics card. Building needs an NVIDIA card, an AMD card from the RX 6000 series on, or an Intel Arc card, with a current driver.')
    import netshape
    if not os.path.exists(netshape.where(job.downloads)): raise job.Tell('The network file '+os.path.basename(netshape.FILE)+' is missing. It comes with FaceLab, so please install the mod again.')
    import normals as Nm; Nm.early()
    job.stage(1,N,'Finding the face','The face is cut out of every photo and 478 points are placed on the eyes, brows, nose, lips and jaw.','OpenCV YuNet finds all faces, SFace vectors pick the person who is in most photos. 512x512 crop, face = 60% of the side. MediaPipe Face Landmarker, median of 7 shifted and rescaled looks. MediaPipe selfie segmenter for skin, hair and clothes.','YuNet, SFace, MediaPipe Face Landmarker')
    import photos as P,faces,cv2,numpy as np; fs=[]; os.makedirs(job.work+'/photos')
    for i,f in enumerate(sorted(os.listdir(job.inputs))):
        if f.lower() in('desktop.ini','thumbs.db') or os.path.isdir(os.path.join(job.inputs,f)): continue
        try: ImageOps.exif_transpose(Image.open(os.path.join(job.inputs,f))).convert('RGB').save(job.work+f'/photos/{f}.png',compress_level=1); fs.append(f+'.png')      # phone photos are often stored on their side
        except Exception: job.note(f'{f}: could not be opened as a picture, skipped')
    if not fs: raise job.Tell('None of the files could be opened as a picture. Use JPG or PNG photos.')
    P.PH[WHO]=(job.sex,job.work+'/photos/',fs)
    try: sex,ph=P.load(WHO)
    except faces.Tie: raise job.Tell('Several people are in these photos, and 2 of them equally often. Crop the photos to the person you want.')
    px={p['file']:round(512/p['scale']/1.65) for p in ph}
    for f in fs:
        n=f[:-4]
        if f in P.UNCLEAR: job.note(f'{n}: several people, not clear which one, skipped')
        elif f in P.TURNED: job.note(f'{n}: the face is turned too far to the side, skipped. Turned a little less, it can work')
        elif f not in px: job.note(f'{n}: no face found, skipped')
        elif px[f]<SMALL: job.note(f'{n}: the face is only {px[f]} pixels wide, too small, skipped')
        elif px[f]<GOOD: job.note(f'{n}: the face is small ({px[f]} pixels), details will be soft')
    had=len(ph); ph=[p for p in ph if px[p['file']]>=SMALL]
    if not ph: raise job.Tell(f'The faces in the photos are too small. Use photos where the face is at least {GOOD} pixels wide.' if had else 'The face is turned too far to the side in every photo. Add at least 1 photo where both eyes can be seen.' if P.TURNED else 'No face was found in any of the photos. Use clear photos where both eyes can be seen.')
    if len(ph)<3: job.note(f'Only {len(ph)} usable photo'+('s' if len(ph)>1 else '')+'. 5 to 8 from different angles give a much better likeness.')
    big=lambda a:cv2.resize(a,(900,900),interpolation=cv2.INTER_CUBIC)
    for i,p in enumerate(ph,1):
        a=big(p['rgb']); job.show(f'Photo {i}, cut out',a,'YuNet face detection, SFace face recognition'); a=a.copy()
        for x,y in p['L'][:,:2]*900/512: cv2.circle(a,(int(x),int(y)),3,(0,230,90),-1)
        job.show(f'Photo {i}, the 478 points',a,'MediaPipe Face Landmarker'); job.value(f"photo {i}: face {px[p['file']]} px wide, points jitter {np.median(p['Lsd'])/np.linalg.norm(p['L'][33]-p['L'][263])*100:.2f}% of the eye distance")
    job.stage(2,N,'Reading the surface','A neural network looks at every photo and says which way each bit of skin is facing. That tells the shape of cheeks, nose and brow. The colours are directions.','Meta Sapiens 1B surface normals (TorchScript, half precision), input 1024x768, output 512x512 unit normals per photo, about 5.6 GB of graphics memory.','Meta Sapiens, surface normal estimation')
    import normals as Nm
    for i,p in enumerate(ph,1): t=time.time(); R=Nm.sapiens(p['rgb']); p['N']=R*[1,-1,-1]; job.show(f'Photo {i}, directions of the skin',big(((R+1)*127.5).astype(np.uint8))); job.value(f'photo {i}: {time.time()-t:.1f} s'+(' with loading the network' if i==1 else ''))
    Nm._m=None; card.its.empty_cache(); pickle.dump((sex,ph),open(job.work+f'/photosN_{WHO}.pkl','wb'))
    import fit as F,netshape
    job.stage(3,N,'Shaping the head','A network that has practised on hundreds of thousands of random heads looks at all photos at once and says which head this is. It draws its guess, compares it with the photos, and corrects itself.','Our own network, trained only on random heads made from ICT-FaceKit shapes on the game mesh, no real people. Input per photo: surface normals and masks 128x128, 478 points, expression readings. Output: 100 identity numbers, 40 smooth bends, a camera and an expression for each photo.','our own ResNet and Transformer network, 3D morphable model regression')
    t=time.time(); net=netshape.load(job.downloads); h=netshape.Heads(sex); m=h.m; job.value(f'network: {net.info or "no description"}, loaded in {time.time()-t:.1f} s'); use=list(range(len(ph))); dev=F.dev
    t=time.time(); q,c,e,G=netshape.guess(net,h,ph); X0=m.ident(q).detach(); job.value(f'the network needed {time.time()-t:.1f} s'); del net; card.its.empty_cache()
    job.show("The game's own head, before anything",F.draw(m,m.P.clone(),F.mkcam(0,0,1.,17),900,900,plain=True)[0],'the head mesh of Bannerlord')
    for i,x in enumerate(G,1): job.show(f'Look {i} of {len(G)}',F.draw(m,x,F.mkcam(0,0,1.,17),900,900,plain=True)[0])
    job.value('each look changed the shape by '+', '.join(f'{float((b-a).norm(dim=1).mean())*1000:.1f} mm' for a,b in zip(G,G[1:])))
    job.stage(4,N,'Laying the head on the photos','The shape stays as it is. For every photo the camera and the expression are matched exactly, so eyes, nose and mouth of the photo land in the right place on the head.','Adam, 80 steps, only camera, focal length and expression of each photo.','Adam optimizer, camera pose estimation')
    from switches import on
    if on('mouth_line'):      # a copy of the head: the network itself needs its lip points where it learned them
        import copy,lipline; m=lipline.place(copy.copy(m)); c,e=netshape.lay(m,ph,q,c,e); X0,up=lipline.raise_(m,X0,ph,c,e); X0,back=lipline.tuck(m,X0); job.value(f'the opening of the mouth moved up by {np.median(up):.1f} mm to the line between the lips, its edge back by up to {back.max() if len(back) else 0:.1f} mm')
    else: c,e=netshape.lay(m,ph,q,c,e)
    for j in use: job.show(f'Seen as in photo {j+1}',F.draw(m,F.shapeof(m,X0,e[j]),{k:v.detach() for k,v in c[j].items()},900,900,plain=True)[0])
    job.show('The head at rest',F.draw(m,X0,F.mkcam(0,0,1.,17),900,900,plain=True)[0]); job.show('The head at rest, turned',F.draw(m,X0,F.mkcam(35,0,1.,17),900,900,plain=True)[0])
    for j in use:
        xy=F.project(m.lms(F.shapeof(m,X0,e[j])),c[j],512,512)[0].cpu().numpy(); L=ph[j]['L'][:,:2]; k=[i for i in range(468) if i not in F.OVAL]; job.value(f'photo {j+1}: points off by {np.median(np.linalg.norm(xy-L,axis=1)[k])/np.linalg.norm(L[33]-L[263])*100:.1f}% of the eye distance')
    job.value(f'the skin moved {float((X0-m.P).norm(dim=1).mean())*1000:.1f} mm on average, {float((X0-m.P).norm(dim=1).max())*1000:.0f} mm at most')
    pickle.dump(dict(q={k:v.cpu() for k,v in q.items()},X0=X0.cpu(),cams=[{k:v.cpu() for k,v in x.items()} for x in c],ex=[x.cpu() for x in e],use=use,hold=[]),open(job.work+f'/fit_{WHO}{TAG}.pkl','wb'))
    job.stage(5,N,'Painting the skin','The photos are projected onto the head. Light and shadow are taken out, gaps come from the other side of the face, and places no photo shows come from the skin of the game.','2048x2048 texture in the layout of the game head. Per-photo lighting = 9 spherical harmonics, solved in 12 turns. Best photo per pixel (weight^4), hair and eyes masked with the segmenter. Bumps: the game normal map without its low frequencies, plus fine noise.','projective texture mapping, spherical harmonics lighting')
    import skin as S; _,r,_,im,md=S.colour(WHO,TAG); np.savez(job.work+f'/skin_{WHO}{TAG}.npz',tone=md); u8=(S.srgb(im)*255).astype(np.uint8); Image.fromarray(u8).save(job.work+f'/skinmap_{WHO}{TAG}.png'); bump=S.bump(sex)
    job.show('The skin, flat',cv2.resize(u8,(1024,1024),interpolation=cv2.INTER_AREA)); job.show('The bumps, flat',bump,'normal map'); job.value('average skin colour '+', '.join(str(int(x)) for x in S.srgb(md)*255))
    job.stage(6,N,'Choosing the look','Hair, beard, eye and skin colour are picked from what the game offers. You can change them later.','Colours are measured against the white of the eyes in the same photo. Hair: amount above, beside and below the face compared with every hairstyle of the game. Beard: how much darker the chin is than the cheeks.','colours measured against the white of the eyes, hair with the MediaPipe selfie segmenter')
    import tones,looks,iriscolour; from switches import on; tc=list(tones.choose(WHO,sex,TAG))
    if on('iris'): tc[1],w=iriscolour.choose(ph); job.value('eye colour, from the larger and clearer irises: '+w)
    lk=looks.choose(WHO,sex,TAG); job.value(tc[3]); job.value(lk[2]); eye={2:(.10,.17,.27),40:(.13,.14,.06)}.get(tc[1],(.12,.07,.04))
    job.stage(7,N,'Packing for the game','Head, skin and eyebrows become 1 file the game can load.','Bannerlord .tpac: the head mesh with all its slider frames, level-of-detail meshes, eyebrow cards, BC1 skin, BC5 bumps, 2 materials, and a race entry for skins.xml.','Bannerlord .tpac file, morph targets, BC1 and BC5 textures')
    import packing; Xp,ball,lid,D=packing.pack(job.work,job.out,WHO,TAG,sex,job.race,'facelab'+job.key,u8,bump)
    if lid: job.value('eyeball through the lid, deepest place in mm, before and after (minus = behind the lid): '+', '.join(f'{a} and {b}' for a,b in lid))
    json.dump(dict(age=D['age'],weight=D['weight'],build=D['build'],voice=D['voice'],key=tones.key(D['key'],*tc[:3],*lk[:2]),photos=len(ph)),open(job.out+'/version.json','w')); job.value(f"head.tpac {os.path.getsize(job.out+'/head.tpac')/1e6:.1f} MB")
    job.stage(8,N,'The finished head','This is the head without hair. Restart the game to see it in 3D with hair, or to give it to a character.','Our own simple renderer, 1 light. The light and skin of the game look a little different.','Lambert shading')
    for n,y in (('From the front',0),('Turned a little',30),('Turned the other way',-30),('From the side',80)): job.show(n,S.render_tex(m,X0,F.mkcam(y,0,1.,17),u8,H=900,eye=eye)[0])
    for j in use: job.show(f'Beside photo {j+1}',np.hstack([big(ph[j]['rgb']),S.render_tex(m,F.shapeof(m,X0,e[j]),c[j],u8,H=900,eye=eye)[0]]))

# How FaceLab works

You give FaceLab a few photos of 1 person. It works out the shape of the head, paints the skin from the photos, and packs both into a head that Bannerlord can load. All of it runs on your own computer, in about 1 minute.

![From the photos to the character](making_of.jpg)

*Neya, a made-up person. You see the same kind of pictures for your own models under **Making of**.*

## The 8 steps of method v5

The last column has names you can search for on the internet. If you know something better for a step, please tell us or try it: every method is an open plug-in.

| step | what happens | made with |
|---|---|---|
| 1 Finding the face | The face is cut out of every photo, and 478 points are placed on eyes, brows, nose, lips and jaw. | YuNet, SFace, MediaPipe Face Landmarker, MediaPipe selfie segmenter |
| 2 Reading the surface | A network says which way each bit of skin is facing. That tells the shape of cheeks, nose and brow. | Meta Sapiens 1B, surface normal estimation |
| 3 Shaping the head | Our own network looks at all photos at once and says which head this is. It draws its guess, compares it with the photos, and corrects itself. | ResNet and Transformer, 3D morphable model regression, ICT-FaceKit |
| 4 Laying the head on the photos | The shape stays as it is. The camera and the expression of every photo are matched, so eyes, nose and mouth land in the right place. | Adam optimizer, camera pose estimation |
| 5 Painting the skin | The photos are projected onto the head. Light and shadow are taken out, and gaps are filled. | projective texture mapping, spherical harmonics lighting, normal maps |
| 6 Choosing the look | Hair, beard, eye and skin colour are picked from what the game offers. You can change them later. | colours measured against the white of the eyes, MediaPipe selfie segmenter |
| 7 Packing for the game | Head, skin and brows become 1 file. | Bannerlord `.tpac`, morph targets, BC1 and BC5 textures |
| 8 The finished head | A picture of the head without hair. After 1 restart you see it in the game, with hair and clothes. | Lambert shading |

Our network in step 3 was trained only on random heads, never on photos of real people. It comes with the mod, 54 MB.

## Where things are

**Open Characters Folder** shows your characters, in `female` and `male`. Each has 1 folder with its photos in `inputs` and the finished model in `versions`.

- **Back up:** copy the folder somewhere else.
- **Bring back:** put the folder into `female` or `male` again. It shows up by itself. The game needs 1 restart for it.
- If something is wrong with a folder, FaceLab says what, and the game starts anyway.

**Open Downloaded Models** shows what FaceLab has downloaded, about 10 GB. [Every file, and what to do when one is gone](DOWNLOADS.md). `What is in here.txt` explains every part. You can delete all of it while the game is closed. Finished characters keep working, and the download button comes back when you want to build new ones.

Your photos never leave your computer. FaceLab only goes online to get its parts.

## Good to know

- Meta Sapiens (step 2) is licensed for non-commercial use only (CC BY-NC 4.0). So use FaceLab and its heads for free things only.
- A new model needs 1 restart, because the game reads the shape of a head only while it starts. 1 restart is enough for a whole queue.
- Better photos help more than anything else: [which ones work best](HOW_TO_USE.md#which-photos-work-best).

## If you want to make it better

- [For developers and AIs](DEVELOPERS.md): the whole project in depth
- [Adding a method](../module/FaceLabClone/METHODS.md): copy v5, change 1 step, and compare. Your methods go into `Documents\Mount and Blade II Bannerlord\FaceLab\methods`.
- [What changed in each version of v5](../module/FaceLabClone/methods/pipe/VERSIONS.md)
- [Older methods, and what we learned](HISTORY.md): what we tried, what didn't help, and where the likeness gets lost.
- The code of v5 is in `module/FaceLabClone/methods/pipe/build.py`, step by step. The network sizes and settings are written there too.

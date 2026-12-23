# How "Photo skin 2" works

The newest method, preselected in the app. Each step below is what you see live on the Outputs page, with its pictures and seconds. The numbers are the settings in `module/FaceLabClone/methods/photo_skin_v2`.

![The 8 steps](steps.jpg)

| step | in plain words | for engineers |
|---|---|---|
| 1 Finding the face | The face is cut out of every photo, and 478 points are placed on eyes, brows, nose, lips and jaw. | OpenCV YuNet finds all faces, SFace vectors pick the person who is in most photos. 512x512 crop. MediaPipe Face Landmarker, median of 7 shifted and rescaled looks. Selfie segmenter for skin, hair and clothes. |
| 2 Reading the surface | A network says which way each bit of skin is facing. That tells the shape of cheeks, nose and brow. | Meta Sapiens 1B normals (TorchScript, half precision), input 1024x768, about 5.6 GB of graphics memory. |
| 3 First shape of the head | The game's head is bent like clay, using a library of 100 kinds of faces, until it fits all photos at once. | ICT-FaceKit space (100 identity, 53 expression directions) moved onto the game mesh. Adam, 500 steps: points, jaw outline, normals, prior. A camera, a focal length and an expression are solved per photo. |
| 4 Fine shaping | The middle of the face may bend a little more, softly, so what the library doesn't know can appear. Ears, hairline and throat are left alone. The smile of the photos is taken out again. | Adam, 700 + 350 steps on 40 low-frequency Laplacian modes of the inner face, softly capped at 4 mm. Jaw outline points beside hair or ears are dropped. Expression set to 0 at the end. |
| 5 Painting the skin | The photos are projected onto the head. Light and shadow are taken out, gaps are filled. | 2048x2048 texture. Light per photo = 9 spherical harmonics, 12 turns. Best photo per pixel (weight^4), hair and eyes masked. Bumps: the game's normal map without its low frequencies, plus fine noise. |
| 6 Choosing the look | Hair, beard, eye and skin colour are picked from what the game offers. | Colours measured against the white of the eyes in the same photo. Hair amount above, beside and below the face, compared with every hairstyle of the game. |
| 7 Packing for the game | Head, skin and brows become 1 file. | `.tpac` with all slider frames, level-of-detail meshes, brow cards, BC1 skin, BC5 bumps, 2 materials, and a race entry. |
| 8 The finished head | A picture of the head without hair. | Our own simple renderer, 1 light. The game looks a little different. |

## What changed since "Photo skin 1"

Only step 4. In Photo skin 1 every point of the head could move by itself, with weak smoothing. It followed hair beside the cheek as if it were the jaw, and left bumps at the ears, rough lips and folded triangles.

Why we changed it: heads made without step 4, with the old one and with the new one were shown side by side in the game, without names. The new one was picked for both faces the player knew well. For 2 others there was no clear winner. That is only 4 heads, all women, and leaving step 4 out was nearly as good.

The old step had the lower fit error almost everywhere. That error is measured on the photos the head was fitted to, so please don't choose a method by it.

## Where the likeness is lost

We compared every step with the photos, by eye, for 7 people. All 7 lost their likeness at the same place: between step 2 and step 4, when the surface reading becomes a 3D head. The skin of step 5 brings much of it back. The 2 worst faces had hair painted into the skin.

So these are the best places to start:

1. **Steps 3 and 4.** A better way from normals and points to a head on the game's mesh.
2. **Step 5, hair.** A better mask for hair over the forehead and the brows.
3. **Step 5, light.** Taking the light out of the photos better.

## What we tried that did not help

- **Chasing a face-recognition score.** The score rose and the faces stayed ugly. It reacts mostly to the skin, barely to the shape.
- **Painted, clean skin instead of photos.** Fewer glitches, but stern faces that look less like the person.
- **Cleaned-up 2D pictures as the goal.** The picture model made people softer, or somebody else.

Judge by eye, from about 1.8 m with a narrow lens. A wide lens from 0.6 m makes every head look bad.

# Photo skin 3: notes

The same head shape as Photo skin 2 (same `fit.py`, same settings). Only the eyes, the skin and the packing differ. Every change is 1 switch in `switches.py`, all of them off gives Photo skin 2. Nothing is read from the environment.

## The 1 thing to know

In the head mesh, key frames 60, 61 and 62 are LOOKING right, left and up. Our packing took them for the body sliders weight, build and height and subtracted them. So every earlier head had its upper lids pushed down (up to 5 mm on women, 2.7 mm on men) and its eyeballs bent. `packing.py` now passes 0 for them. The same mistake is still in `lib/build_people.py` for Photo skin 1 and 2.

## The other changes

- `pale`: the eyeball picture of the game is blood red outside. The eyeball now uses only its pale part.
- `lids`: lid edges stay about 0.2 mm in front of the eyeball.
- `eyes`: a photo with that eye closed doesn't paint over an open one. How open an eye is gets measured by its height against the height of the face. Height against width made eyes in side photos look wide open, so they won over the front photo.
- `lash`: hard dark bits of a photo's lash line above the lid take the eye shadow colour around them.
- `whole`: the lips come from 1 photo with a closed mouth. If there's none, they stay mixed as before.
- `fill`: parts no photo shows take their colour from plain skin, not from hair, brows or make-up. Ears keep the game's own drawing.
- `shine`: painted reflections and strong colour blotches are weaker. Natural colour differences stay.
- `iris`: a dark iris counts as brown, also when it mirrors a blue light.
- `neck`: the last 3 cm of skin fade into the game's own neck colour.
- `ear`: photo ears are never painted, and a strip in front of the ear is plain skin too. Photo skin 2 painted a second ear in front of the real one.
- `rim`: the inner edge of the lids is dark pink like in the game's own skin. Without it a pale strip showed along the lower lid.
- `brow`: the safety margin around hair doesn't eat the ends of the eyebrows.

## Tried and dropped

- Whole eyes and whole brows from 1 photo: broke the brows of 2 women and darkened the eye corners of 1.
- Cutting the dark line between the lips out of the photo: ragged patches.

## Checked

- In the game, with the version before `rim`, `brow` and `ear`: no red eye corners, eyeballs stay behind the lids, also in the idle movement. `rim` and `brow` were filmed as a test version. A full blink wasn't caught on film.
- `ear` and everything together: only in our own renderer, both sides, front and close eyes, on 3 women and 1 man from cleaned photos.
- CLEAN COPY, 24 December: 1 woman and 2 men built start to end from a clean copy of the app's generator with this folder. No second ear on either side, for all 3. That build showed 1 new fault on the woman, a dark smudge at the inner corner of 1 eye. It's fixed (see `eyes`), and she and 1 man were built again after it. 3 other women look the same with and without that fix.

- IN THE APP, 24 December: 1 man built inside the game in 167 s and filmed beside his Photo skin 2 model. No second ear on either side. 1 new fault, see below.

## Known weak spots

- 1 photo with hard side light: white shine patches stay, and the eye colour can be wrong (1 man came out green).
- Half hidden brows stay half. A photo with other colours leaves patches. Strong shadows stay.
- OPEN, the edge on the chest: our head comes out browner than the body in the game, although the colours in the picture match at the edge. `neck` doesn't remove it, but isn't worse either.
- OPEN, the nostrils: the real opening gets skin colour, the photo's dark nostril lands beside it.
- OPEN, the whites of the eyes look a bit flat.
- OPEN, a slanted edge from hairline to outer brow where 2 photos meet (2 women).
- OPEN: on men a slightly grainy strip of stubble in front of the ear, where the painted ear used to be.
- OPEN, seen very close in the game on 1 man: a square white notch with a small black gap at the outer corner of 1 eye. Photo skin 2 does not have it.
- The upper lashes come out a little softer than in Photo skin 2.

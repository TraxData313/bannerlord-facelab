# Photo skin 2: notes

Same as Photo skin 1, except step 4. Everything that differs is in `fit.py` (`Model.gentle`, `Model.fine`, `near_ears`, the switches in `fit`) and in steps 3 and 4 of `build.py`. All settings are at the top of `fit.py`; nothing is read from the environment.

**What was wrong in Photo skin 1:** in step 4 every point of the head may move by itself with weak smoothing. Hair beside the cheek is read as the jaw outline and pulls the skin in front of the ears into bumps. In 1 test person: 34 edges near the ears got at least 25 degrees sharper; without the outline 1.

**What step 4 does now:** 40 low Laplacian modes of the inner face, soft limit 4 mm, exactly 0 at ears, hairline and throat, jaw outline without points next to hair or ears. Identity, size and place of the head keep adjusting, so the whole head can still shift by more than 4 mm.

**How the settings were chosen:** on the shape alone, on 2 women outside the test. Not by fit error: Photo skin 1 nearly always has the lower error and the more broken shape. Men were not used for choosing.

## To compare with

A woman from 2 photos, faces 163 and 201 pixels wide:
- jaw outline points used: 57 and 48
- points off by about 1.9% and 1.3% of the eye distance
- the skin moved about 5.3 mm on average, 23 mm at most; step 4 alone 2.2 mm on average, 11 mm at most
- step 4 adds no sharp edges at the ears

2 runs are never identical (graphics card rounding). Same photos, same settings, distance between the 2 heads: 0.3 to 0.6 mm on average, 1 to 3 mm at the worst point. This packaged method against the test version: 0.2 to 0.8 mm on average, at most 3.8 mm. Photo skin 1 against this one: about 2 mm on average, 7 to 15 mm at most.

## Checked

From a clean copy of the generator: 1, 2 and 3 photos, 2 women and 1 man and 1 generated portrait, about 105 to 185 s. The fit alone also with no usable jaw outline in 1 or in all photos. Not checked: the new method inside the game's own window, other graphics cards.

Does not help with a pout or smile that stays in the face, blotches, or hair painted into the skin.

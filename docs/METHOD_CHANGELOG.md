# The face method: what changed in which version

Only what changes a finished head. Everything else the player notices is in the [changelog of the mod](../CHANGELOG.md).

Every model keeps the exact version it was built with: the name in the lists, and `method` and `method_version` in its `version.json`. A new version never changes finished models.

**A new version:**

- +0.1 when faces look different, +0.0.1 for small things hardly anybody sees on a face.
- Put the number into `name` and `version` in `method.json`, and add it here, newest on top: date, what, why, where. To see a change, run `git show <commit>`.

Paths start in `module/FaceLabClone`.

## v5.3, 2026-12-30

| what | why | where |
|---|---|---|
| Both irises stand where they do in front photos and on the game's own heads, the same in both eyes | people looked cross-eyed. The eye step measured a face that was not at rest: key frames 60, 61 and 62 are looks to the right, left and up, and it mixed them in as weight, build and height. On a resting face the right iris then stood about 1 mm closer to the nose than the left one in women, and both stood too low, at 44 to 53% of the opening instead of 52 to 66% | `generator/lib/refine.py` (`weights`, `ACROSS`), switch `FACELAB_EYES` |

Heads built before v5.3 can get this without a new build, with the button "Straighten the eyes" (`src/Touches.cs`, `generator/lib/gaze.py`). `eyes: true` in `version.json` says so.

## v5.2, 2026-12-28

| what | why | where |
|---|---|---|
| The upper lashes of women start at the edge of the lid, also while blinking | they came out 1 to 3 mm too high, partly inside the lid, and a bare strip of skin showed below them | `generator/lib/lashes.py` (`seat`), switch `FACELAB_LASHES` |
| The edge of the upper lid is dark | it had the colour of the skin around it. The game's own skin is nearly black there | `generator/lib/lashes.py` (`shade`), switch `FACELAB_LASHES` |

Women built before v5.2 can get this without a new build, with the button "New lashes" (`src/Touches.cs`). `lashes: true` in `version.json` says so.

## v5.1, 2026-12-26

| what | why | where |
|---|---|---|
| The mouth opens where the photos show the line between the lips | the lip points on the game's head sat about 3 mm too high, so the line was painted on the upper lip and the lower lip split | `methods/pipe/lipline.py` (`place`, `raise_`), `build.py`, switch `mouth_line` |
| The inside of the mouth stays behind shut lips | the network flattens the upper lip of men, and a dark slit showed | `methods/pipe/lipline.py` (`tuck`), switch `mouth_line` |
| The teeth follow the edge of the lips | they followed the nearest skin and hung about 1 mm too low, so they showed in a shut mouth | `methods/pipe/fit.py` (`_teeth`), switch `mouth_line` |

## v5, 2026-12-25

The only method for new models since then. The former "Small network" with better eyes and skin.

| what | why | where |
|---|---|---|
| The lids rest as open as in the photos | faces stared | `9f24af0`, `methods/pipe/eyelids.py`, switch `rest` |
| Both irises sit at the same place in their eye | the 2 eyes looked in different directions | `9f24af0`, `generator/lib/refine.py` |
| Pupil and iris share 1 middle | the black pupil stayed behind when the iris moved | `9ca5481`, `generator/lib/refine.py` |
| No dark speck beside the bridge of the nose | eyelashes of side photos were painted onto the skin behind them | `480821a`, `methods/pipe/bake.py`, switch `lashes` |

## Small network and Big network, 2026-12-25

| what | why | where |
|---|---|---|
| A network says the shape of the head, instead of 500 steps of fitting. The skin is painted as in Photo skin 4 | much faster, and the shapes looked as good or better | first trial `bec9802`, both sizes `747154e`, `net.py`, `netshape.py`, `heads.py` |

Small network was picked by eye and became v5. Its code is in the history of `methods/pipe`, before `480821a` in `methods/photo_skin_v4_net_small`. Big network is in `methods/photo_skin_v4_net_big`.

## Photo skin 4, 2026-12-24

| what | why | where |
|---|---|---|
| 1 even skin tone across all photos | hair strands, shadows and shine of single photos stayed on the skin | `642cae3`, `even.py` |
| Clean nostrils, a softer eye corner, no edge on the mirrored cheek | dark spots and seams | `642cae3`, switches `nostril`, `corner`, `seam` |
| Dark beards and drawn eyeliner stay, no dark mouth corners | the even skin tone took them for stains, and side light left dark corners | `8ea4a66`, switches `beard`, `liner`, `mouth` |
| The skin shines like the skin of everybody else in the game | an edge showed at the neck. For every method | `b4f5363`, softer on nose, forehead and brows `c3cc28d`, `generator/lib/shine.py` |
| The forehead goes back under the hair | a tall forehead poked through | `2c178d5`, `generator/lib/refine.py` |
| The iris sits in the lid opening as in the photos | eyes looked a little up | `2c178d5`, `generator/lib/refine.py` |
| No painted lashes on the upper lid | grey stripes on closed eyes | `7732bfb`, `generator/lib/lids.py` |

## Photo skin 3, 2026-12-24

| what | why | where |
|---|---|---|
| 3 key frames of the head are looks to the right, left and up, not body sliders | upper lids were pushed down by up to 5 mm | `d59c37d`, switch `gaze` |
| No blood red eye corners, open eyes win over closed ones, a dark iris is brown | wrong eyes | `d59c37d`, switches `pale`, `eyes`, `iris` |
| No second ear, gaps filled from plain skin, less painted shine | parts of photos in the wrong place | `d59c37d`, switches `ear`, `fill`, `shine` |

## Photo skin 2, 2026-12-23

| what | why | where |
|---|---|---|
| Fine shaping bends the inner face softly, instead of moving every point by itself | bumps at the ears, rough lips and jaw | `772a3a7`, `methods/photo_skin_v2/fit.py` |

## Photo skin 1, 2026-12-23

The first method: `927e7bc`, `methods/photo_skin_v1`.

All switches of the skin and the packing are explained in `methods/pipe/switches.py`. More about the older methods, and how they were compared: [Older methods, and what we learned](HISTORY.md).

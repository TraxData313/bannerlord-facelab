# Photo skin 4: notes

The same head shape as Photo skin 3 (same `fit.py`). It adds 5 switches (`NEW` in `switches.py`); without them it gives Photo skin 3 again. Made for real photos taken in different light, where Photo skin 3 leaves patches and stains. `"trial": true` in `method.json` keeps Photo skin 3 preselected.

| switch | what it does | acts on |
|---|---|---|
| `even` | votes per spot across the photos after matching their light; eyes, brows and lips come whole from 1 photo; film grain is calmed | only people whose photos disagree in colour |
| `seam` | the mirrored cheek takes the tone of the skin beside it; the scalp tone is shared by both sides | only where the mirrored copy is clearly off |
| `nostril` | 1 dark hole per side on the opening the head really has; dark bits of the photos beside it become skin | everybody |
| `corner` | where 1 point in the outer half of a lid stands out of the line of its neighbours, the even lid line is used within 12 mm of it | an eye with a point standing out 0.9 mm or more, full at 1.2 mm. 2 of 20 eyes in our test, both men |
| `flecks` | dark crumbs of lashes around the eyes are lifted to the skin beside them, greenish colour at the mouth corners takes the cheek's hue. Needs `even` | the same people as `even` |

## Limits

- `even` starts at a colour difference of 0.08 between the photos and is full at 0.13. The 10 people measured: 0.70, 0.55, 0.13, 0.07, 0.05, 0.05 and 4 times 0.03. So the limits come from only 10 people, and somebody new between 0.08 and 0.13 gets a half-strength mix nobody has looked at.
- `seam` limits come from the same 10 people.

## Why the nostrils take the person's own skin colour

The first try copied the game's own nostril colours, and the game's male skin is red and streaky there. Now only the place comes from the game. The colour is the person's own skin in deep shade, with a soft edge.

## Tried and dropped

- `corner` on every eye: it bent the upper lids of 1 woman, with a kink over the iris.
- Switching `lids` or `gaze` off to repair the eye corner: the old faults come back.
- Darker nostrils with a harder edge: too dark in the game's light.

## Checked in the game, 24 December

3 women and 2 men beside Photo skin 3, same pose and camera, from the front, halfway, both sides, close, and through a full blink. Nobody was worse. The 2 people with photos in different light were clearly better, the 3 with matching photos nearly the same.

1 of the women was also built start to end inside the app: 7 photos, 363 s, the same result as the test version.

## Known weak spots

- Rough stray hairs above the brows and a few shiny specks on 1 cheek (1 woman, photos in very different light).
- A strand's shadow on the forehead stays when the photos agree in colour, because `even` leaves them alone.
- Hair strokes in front of the ear stay, as in Photo skin 3.
- Small soft photos give soft features.

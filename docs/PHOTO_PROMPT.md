# The prompt for cleaning photos

An optional try, not the normal way: FaceLab works from 5 to 8 real, sharp photos. An AI picture tool such as ChatGPT can turn a few photos of 1 person into 3 clean ones, from the front, halfway and from the side. The photos leave the computer then, and the tool can change the person, so compare the result with the real photos.

Newest version first. A change to the prompt gets a new version here, and every try gets a line in its table.

**No version is reliable.** Only version 0 has given a good result, on Woman 1. Some people come out as somebody else in every tool Toni tried, so since 2026-12-23 the guide in the app starts from real photos. It shows version 3 as an example, at the end.

## Version 3, 2026-12-23: step by step, from 1 good photo

Why: with version 2 the tool guessed what small photos didn't show, and it became somebody else. Here it first edits 1 real photo, and only goes on when that is still the same person.

1. Add only the biggest, sharpest photo from the front:

```text
Edit this photo, don't create a new person. Keep this person's face exactly as it is. Only make the light soft and even, and the background plain grey. If it's too small to do that without guessing, tell me instead.
```

2. Still the same person? Then add the other photos:

```text
Good, that's the same person. Now the same person in the same light, turned halfway to the left. Use my other photos for the side of the face.
```

3. And the last one:

```text
Now the same person in the same light again, as a full side profile facing right. Use my other photos for the side of the face.
```

| Date | Tried on | Tool | Result |
|---|---|---|---|
| | nobody yet | | |

## Version 2, 2026-12-23: 1 picture turned each way

Why: when both turned pictures face the same way, the other cheek is filled with a mirrored copy in different light, and an edge shows on the face.

```text
I'm turning the person in these photos into a 3D character for a game. A program will measure the shape of the face from your pictures and paint their skin straight onto the 3D head. So any shadow, shine or strand of hair on the face would end up painted on the character, and if the pictures don't show exactly the same face, the head comes out wrong.

Please make 3 separate square pictures of this same person: straight from the front, turned halfway to the left, and a full side profile facing right. I need to see both sides of the face, with exactly the same light and skin tone in all three.

It matters most that it's really them: the same face shape, eyes, nose, lips, brows, age and skin tone, without beautifying. Keep natural skin texture, freckles and moles, each on its correct side. Leave out temporary things like bruises, scratches, scars, dirt and heavy make-up. Hair tied back so the forehead and ears are visible, calm face, mouth closed, eyes open, soft even light, plain grey background.

If the photos don't show something clearly, make your best guess and tell me what you guessed.
```

| Date | Tried on | Tool | Result |
|---|---|---|---|
| 2026-12-23 | Man 1 | ChatGPT | Verdict noted. The screenshots were too small, and the tool said it guessed the nose, ears, hairline and moles |

## Version 1, 2026-12-23: general, explains what the pictures are for

```text
I'm turning the person in these photos into a 3D character for a game. A program will measure the shape of the face from your pictures and paint their skin straight onto the 3D head. So any shadow, shine or strand of hair on the face would end up painted on the character, and if the pictures don't show exactly the same face, the head comes out wrong.

Please make 3 separate square pictures of this same person: straight from the front, turned halfway, and a full side profile.

It matters most that it's really them: the same face shape, eyes, nose, lips, brows, age and skin tone, without beautifying. Keep natural skin texture, freckles and moles, each on its correct side. Leave out temporary things like bruises, scratches, scars, dirt and heavy make-up. Hair tied back so the forehead and ears are visible, calm face, mouth closed, eyes open, soft even light, plain grey background.

If the photos don't show something clearly, make your best guess and tell me what you guessed.
```

| Date | Tried on | Tool | Result |
|---|---|---|---|
| | nobody yet | | |

## Version 0, 2026-12-23: Toni's own, for 1 character

```text
Can you make me nicely exposed pics, clean face of Woman 1 like that for me to render 3D in bannerlord, they need to be clear, the faces angles need to be seen, the light ok, remove marks like bruises and scratches, make the hair back not hiding the features and make her in good light
```

| Date | Tried on | Tool | Result |
|---|---|---|---|
| 2026-12-23 | Woman 1, 3 film pictures | ChatGPT | 3 pictures of 1254 x 1254: front, three-quarter, profile. Bruises and scratches gone. The tool itself warned that the shape of the face may differ a little. Used for the model "Woman 1 Clean". Verdict noted |

## Tries where the prompt is not known

| Date | Tried on | Tool | Result |
|---|---|---|---|
| 2026-12-23 | Woman 2 | ChatGPT | Model "Woman 2 Clean". Verdict noted. Also seen: the eyes still come out a bit sometimes, something strange around the nose and mouth, the eye a bit red from the side. The cleaned pictures put a mole on different sides, so the model has 2 |
| 2026-12-23 | Man 2 | ChatGPT | Model "Man 2 Clean". Toni's verdict: not given yet |
| 2026-12-23 | Woman 3 | Not known. Toni tried several AI tools | Model "Woman 3 Clean", from 3 cleaned pictures. Verdict noted. The model from her 7 real photos: (note removed) (brown and purple patches from hair and shadow). Verdict noted |

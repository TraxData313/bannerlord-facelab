# Known problems

Good places to start if you want to make it better:

- **Bad photos give bad heads.** Dark, small, blurry or few photos are the most common reason for a face that looks like somebody else.
- **The mouth** can come out a little sad, with the corners pulled down.
- **Stains in the skin.** Photos in different light vote on the skin colour, so most stains drop out. Strong light from 1 side, or the same shadow in every photo, can still leave some.
- **Hair in the skin.** Hair that lies over the forehead or the brows in every photo gets painted in.
- **Soft beards, stubble and thin eyeliner** can get washed out. Only dark beards and strong eyeliner are recognised.
- **Very close up:** tiny dark spots at the outer eye corner when somebody looks aside.
- **Hair, beard, eye and skin colour are guesses.** Red hair can come out brown. Change them in Customize final appearance.

And in the app:

- New models, imported ones too, show after 1 restart of the game. We tried to show them at once: the game takes the new skin, but keeps the shape it read at the start.
- You can rename a model at any time. FaceLab and your campaigns know a model by an id, not by its name.
- A build stops when the game closes, and starts again from step 1.
- People in a campaign keep their own age when they get a face. If you choose the age of the model instead, or move the age slider while you customize them, they count as that age while they wear it, also for things like having children or dying of old age. The face itself doesn't get younger or older: an old king's face on a man of 20 still looks old.
- Older skins ("Let this model grow old") show in campaigns. The final appearance always shows the skin from the photos, also when you move the age slider. All models get the same wrinkles, so it is a look, not a forecast. A shared file or a backup doesn't hold them, but the button makes them again.
- Only tested on 1 computer, with the Steam version of the game and the interface in English.
- Windows **Smart App Control** may block the downloaded Python, because it isn't signed. Not tested.
- The eyebrow styles of the game are switched off for these heads, because they have their own brows.

## Help to make it better

The likeness is the open problem, and most of it is lost in 1 place: turning the surface reading into a 3D head. [Older methods, and what we learned](HISTORY.md) says what we measured and what we tried. [CONTRIBUTING.md](../CONTRIBUTING.md) says how to build and test.

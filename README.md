# FaceLab for Bannerlord

Turn photos of a person into a head in Mount & Blade II: Bannerlord, without leaving the game.

You add a few photos, press one button, and watch them turn into a head with its own shape and its own skin. Then you customize the final appearance, hair and body included, and hand the whole character to any lord, lady or companion in your campaign, or to yourself.

![From the photos to the character](docs/making_of.jpg)

*A made-up person, 3 pictures, about 1 minute.*

**This is a first version.** The faces resemble the person, they are not perfect copies, and some come out with glitches. It is open so that others can make it better: every step shows what it does, how long it takes and what comes out, and the whole process is a plug-in that you can copy, change and compare.

## In short

1. You need Bannerlord 1.5.7 on Windows, an NVIDIA graphics card with about 6 GB of its memory free, and about 10 GB of disk space.
2. Unpack the zip into the game's `Modules` folder and tick **FaceLab - faces from photos** in the launcher.
3. Open **FaceLab** in the main menu and press **Download**. This is needed once.
4. Press **New model**, add 5 to 8 sharp photos of 1 person, and press **Clone her** or **Clone him**.
5. Restart the game once. Then pick hair and body with **Customize final appearance**, and in a campaign press **FaceLab** on anybody's page in the encyclopedia.

Models that others shared need no special graphics card and no downloads.

![The FaceLab screen in the main menu](docs/screen.jpg)

![The finished head in the editor](docs/editor.jpg)

## Read more

| | |
|---|---|
| [How to use it](docs/HOW_TO_USE.md) | install, photos, campaign, back up, share, update, remove, when something goes wrong |
| [How it works](docs/HOW_IT_WORKS.md) | the 8 steps in simple words, with the names of the techniques |
| [For developers and AIs](docs/DEVELOPERS.md) | the whole project in depth: files, data, rules, traps, how to test |
| [Adding a method](module/FaceLabClone/METHODS.md) | bring your own way from photos to a head |
| [Older methods, and what we learned](docs/HISTORY.md) | what we tried, what helped, what didn't |
| [The .facelab file](docs/SHARING.md), [the photo prompt](docs/PHOTO_PROMPT.md) | what is inside a shared model, and an optional way to clean photos |
| [Changelog](CHANGELOG.md), [helping](CONTRIBUTING.md) | |

## Known problems

Good places to start if you want to make it better:

- **Bad photos give bad heads.** Dark, small, blurry or few photos are the most common reason for a face that looks like somebody else.
- **The mouth** can come out a little sad, with the corners pulled down.
- **Stains in the skin.** Photos in different light vote on the skin colour, so most stains drop out. Strong light from 1 side, or the same shadow in every photo, can still leave some.
- **Hair in the skin.** Hair that lies over the forehead or the brows in every photo gets painted in.
- **Soft beards, stubble and thin eyeliner** can get washed out. Only dark beards and strong eyeliner are recognised.
- **Very close up:** a ragged edge at the temples with very short hair, and tiny dark spots at the outer eye corner when somebody looks aside.
- **Hair, beard, eye and skin colour are guesses.** Red hair can come out brown. Change them in Customize final appearance.

And in the app:

- New models, imported ones too, show after 1 restart of the game. We tried to show them at once: the game takes the new skin, but keeps the shape it read at the start.
- You can rename a model at any time. FaceLab and your campaigns know a model by an id, not by its name.
- A build stops when the game closes, and starts again from step 1.
- A model brings its own age. In a campaign that person counts as that age while they wear it, also for things like having children or dying of old age.
- Only tested on 1 computer, with the Steam version of the game and the interface in English.
- Windows **Smart App Control** may block the downloaded Python, because it isn't signed. Not tested.
- The eyebrow styles of the game are switched off for these heads, because they have their own brows.

## Help to make it better

The likeness is the open problem, and most of it is lost in 1 place: turning the surface reading into a 3D head. [Older methods, and what we learned](docs/HISTORY.md) says what we measured and what we tried. [CONTRIBUTING.md](CONTRIBUTING.md) says how to build and test.

## Whose face

Use your own photos, people who agreed, or invented people. Don't use it to mock or mislead.

## Licence

Our code is free and open, public domain ([Unlicense](LICENSE)). Our own network file, `methods/pipe/shape_small.pt`, is for non-commercial use only, because Meta Sapiens helped to train it. The parts of others keep their own licences, see [THIRD_PARTY.md](THIRD_PARTY.md). One of them matters: **Meta Sapiens, which all methods here download to read the photos, is for non-commercial use only.** So use FaceLab and the heads it makes for free things only. No files of the game are in this repository or in the zip. FaceLab reads what it needs from your own copy of the game.

Made by two of us: the code and technical work by Claude, an AI; the idea, feedback and playtesting by [Trax](https://github.com/TraxData313), Bible believer and engineer in AI/ML/Python/Applied Maths.

Not made or endorsed by TaleWorlds Entertainment.

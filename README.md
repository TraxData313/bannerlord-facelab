# FaceLab for Bannerlord

Turn photos of a person into a head in Mount & Blade II: Bannerlord, without leaving the game.

You add a few photos, press one button, and watch them turn into a head with its own shape and its own skin. Then you customize the final appearance, hair and body included, and hand the whole character to any lord, lady or companion in your campaign, or to yourself.

![From the photos to the character](docs/making_of.jpg)

*A made-up person, 3 pictures, about 1 minute.*

**This is a first version.** The faces resemble the person, they are not perfect copies, and some come out with glitches. It is open so that others can make it better: every step shows what it does, how long it takes and what comes out, and the whole process is a plug-in that you can copy, change and compare. See [How it works](docs/HOW_IT_WORKS.md) and [Adding a method](module/FaceLabClone/METHODS.md).

## What you need

- Bannerlord 1.5.7 on Windows. Other versions are not tested.
- An NVIDIA graphics card for building faces, with about 6 GB of its memory free. Tested on 1 card with 16 GB. Finished faces need no special card.
- About 10 GB of disk space, for the programs and networks that FaceLab downloads. All of that comes from their makers, and the addresses and checksums are in [components.json](module/FaceLabClone/generator/components.json).

Only importing models that others shared? Then you need just the game: no special graphics card and no downloads.

## Install

1. Get `FaceLab-v0.1.0.zip` from the Releases page. Right-click it, open **Properties** and tick **Unblock** if it is there. Otherwise Windows may stop the game from loading the mod.
2. Unpack it into `Mount & Blade II Bannerlord\Modules\`, so that there is a folder `Modules\FaceLabClone`.
3. Tick **FaceLab - faces from photos** in the launcher and start the game.
4. In the main menu open **FaceLab**. The first time, there is a **Download** button at the top that gets everything. This is needed once and took about 6 minutes on our line.

**Update:** close the game and unpack the new zip over the old folder. Keep `Modules\FaceLabClone\AssetPackages`, the heads for the game are in there. If it is gone, FaceLab makes it again from your models, and the game needs 1 more restart.

**Remove:** delete `Modules\FaceLabClone`. Everybody in your campaigns has their own look again. Your models and the downloads stay, delete their folders too if you want them gone ([where they are](#where-things-are)). We have not tested yet how a campaign loads after the mod was removed, so keep a copy of the save.

## Make a character

The line at the bottom always says what comes next.

1. The first time, press **Download**.
2. Press **New model**, give it a name, add photos of 1 person and press **Clone her** or **Clone him**. It takes about 1 minute, more photos take longer. The bar says what is happening, and **Making of** shows the pictures as they are made. **Outputs** has the finished character.
   Not happy? **Try again as a new model** copies the photos, so you can change them and build another one beside it.
3. **Customize final appearance** opens the character screen of the game for hair, beard, body, height, age, voice and face. The clothes button switches to simple clothes that show the neck and the shape of the body. **Save** keeps all of it in the model, and **Back to** your model closes the screen.
   You can press it on many models: they wait in a queue, and every row on the left shows its place. The game reads new models only while it starts, so they need 1 restart, and 1 is enough for the whole queue: press **Restart the game now**, and FaceLab opens again on it.
4. **In a campaign**, open anybody in the encyclopedia and press **FaceLab** to give them the model. **Customize final appearance** is there too. **Back to the own look** undoes it.

### Which photos work best

FaceLab looks at your photos as soon as you add them. When 1 is dark, small, one-sided or strangely coloured, the warning is written on that photo under Inputs. It never stops you from cloning. The limits come from only 24 people, 1 of them with dark skin, so take them as a hint: `module/FaceLabClone/generator/check_photos.py`.

- 5 to 8 real, sharp photos of 1 person: from the front, turned halfway to both sides, and from both sides. There is no upper limit, and fewer work too, but then more is guessed.
- Different places and different light. Photos from 1 moment all share the same shadow. Hard shadows and shine can get painted into the skin.
- Hair off the forehead and the brows. If some falls over the face, choose photos where it falls differently.
- A calm face, mouth closed, eyes open. Sharp, but not a close selfie.
- No glasses, hats, hands, heavy make-up or filters, and nobody else in the picture.

Optional: an AI picture tool such as ChatGPT can make clean pictures from your photos. It worked well for some people and turned others into somebody else, so build from the real photos first. The photos leave your computer then. **Photo guide** in FaceLab has example prompts ([their versions and results](docs/PHOTO_PROMPT.md)). Its examples and prompts are files: `module/FaceLabClone/guide/guide.json`.

1 bad photo can hurt more than 1 extra photo helps. Light and hair come from our own tests, the angles are common advice for photo-to-3D tools, and the rest is not measured.

![The finished head in the editor](docs/editor.jpg)

![The FaceLab screen in the main menu](docs/screen.jpg)

## Share a model

- **Share this model** puts a finished model into 1 file of about 1 MB. Your photos only go in if you tick them.
- **Import a model** adds such a file. It needs no graphics card and none of the downloads.
- **Back up all** puts all your models with their photos into 1 file. Import a model reads that one too, also on another computer.

The file holds nothing of the game, and nothing in it is ever run: [what is inside](docs/SHARING.md). Share only the face of somebody who agrees, and only for free.

## Where things are

| | |
|---|---|
| Your models with their photos | `Documents\Mount and Blade II Bannerlord\FaceLab` |
| Downloads | `C:\ProgramData\Mount and Blade II Bannerlord\FaceLab`, or a folder you choose |
| Finished heads for the game | `Modules\FaceLabClone\AssetPackages` |

**Open Characters Folder** and **Open Downloaded Models** in FaceLab open the first 2. A character folder that you copied away can be put back by hand: it shows up by itself, and needs 1 restart. `What is in here.txt` in the downloads says what each part is.

- Photos and models stay on your computer. The mod only goes online to download its parts.
- Your saves keep everybody's own look and birthday, together with a note of who wears which model.

## Known problems

Good places to start if you want to make it better:

- **The network file isn't in the downloads yet.** Without `networks/shape_small.pt` FaceLab can't build a model, and says so. It has to come with the downloads before the first release.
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

Our code is free and open, public domain ([Unlicense](LICENSE)). The parts of others keep their own licences, see [THIRD_PARTY.md](THIRD_PARTY.md). One of them matters: **Meta Sapiens, which all methods here download to read the photos, is for non-commercial use only.** So use FaceLab and the heads it makes for free things only. No files of the game are in this repository or in the zip. FaceLab reads what it needs from your own copy of the game.

Made by two of us: the code and technical work by Claude, an AI; the idea, feedback and playtesting by [Trax](https://github.com/TraxData313), Bible believer and engineer in AI/ML/Python/Applied Maths.

Not made or endorsed by TaleWorlds Entertainment.

# How to use FaceLab

From the zip to your own character in a campaign. You don't need to know anything about AI for it.

[Install](#install) · [Make a character](#make-a-character) · [Photos](#which-photos-work-best) · [Back up and share](#back-up-and-share) · [Where things are](#where-things-are) · [When something goes wrong](#when-something-goes-wrong)

## What you need

- Bannerlord 1.5.7 or 1.5.8 on Windows. Other versions are not tested.
- A graphics card for building faces, with about 6 GB of its memory free. 8 GB or more recommended. Finished faces need no special card.
  - **NVIDIA:** GTX 16 or any RTX. Tested on 1 card with 16 GB.
  - **AMD, still new:** RX 7000, RX 9000 or a newer Ryzen with graphics, on Windows 11, with AMD's newest driver. Players tested it on an RX 9070 XT and an RX 9060 XT. RX 6000 is not officially supported by AMD, but may work. FaceLab sees by itself which card you have. With both, it uses the NVIDIA card.
  - **Intel Arc, new:** Arc B cards on Windows 11, with Intel's newest driver. A player tested it on 1 card, an Arc B580, and it took 97 seconds. Arc A cards and the Arc graphics inside processors may work, but nobody has tried them yet.
- About 12 GB of free disk space, for the programs and networks that FaceLab downloads. All of that comes from their makers, and the addresses and checksums are in [components.json](../module/FaceLabClone/generator/components.json).

Only importing models that others shared? Then you need just the game: no special graphics card and no downloads.

## Install

1. Get `FaceLab-v0.3.2.zip` from the [latest release](https://github.com/TraxData313/bannerlord-facelab/releases/latest) or from [Nexus Mods](https://www.nexusmods.com/mountandblade2bannerlord/mods/15961). Right-click it, open **Properties** and tick **Unblock** if it is there. Otherwise Windows may stop the game from loading the mod.
2. Unpack it into `Mount & Blade II Bannerlord\Modules\`, so that there is a folder `Modules\FaceLabClone`.
3. Tick **FaceLab - faces from photos** in the launcher and start the game.
4. In the main menu open **FaceLab**. The first time, there is a **Download** button at the top that gets everything. This is needed once and took about 6 minutes on our line.

**Update:** close the game and unpack the new zip over the old folder. Keep `Modules\FaceLabClone\AssetPackages`, the heads for the game are in there. If it is gone, FaceLab makes it again from your models, and the game needs 1 more restart.

**Remove:** see [Remove FaceLab](#remove-facelab).

## Make a character

The line at the bottom always says what comes next.

FaceLab comes with example models. Look at their **Inputs**, **Making of** and **Outputs** to see how a model is made. You can do that before any download. To wear one in a campaign, restart the game once. An example that you delete doesn't come back.

1. The first time, press **Download**.
2. Press **New model**, give it a name and, if you like, the age the person looks, add photos of 1 person and press **Clone her** or **Clone him**. It takes about 1 minute, more photos take longer. The bar says what is happening, and **Making of** shows the pictures as they are made. **Outputs** has the finished character.
   Not happy? Press **New model** again with other photos and build another one beside it.
3. **Customize final appearance** opens the character screen of the game for hair, beard, body, height, age, voice and face. The clothes button switches to simple clothes that show the neck and the shape of the body. **Save** keeps all of it in the model, and **Back to** your model closes the screen.
   You can press it on many models: they wait in a queue, and every row on the left shows its place. The game reads new models only while it starts, so they need 1 restart, and 1 is enough for the whole queue: press **Restart the game now**, and FaceLab opens again on it.
4. **In a campaign**, open anybody in the encyclopedia and press **FaceLab** to give them the model. **Customize final appearance** is there too. **Back to the own look** undoes it.
   People keep their own age when they get a face. If the model has an age, the button above **Give this model** makes them that old instead.
   **Let this model grow old** on the model's page adds older skins with wrinkles. People in a campaign who wear this face get them at 36 and 55. Give the model an age first, and restart the game once afterwards.

### Which photos work best

FaceLab looks at your photos as soon as you add them. When 1 is dark, small, one-sided or strangely coloured, the warning is written on that photo under Inputs. It never stops you from cloning. The limits come from only 24 people, 1 of them with dark skin, so take them as a hint: `module/FaceLabClone/generator/check_photos.py`.

- 5 to 8 real, sharp photos of 1 person: from the front, turned halfway to both sides, and from both sides. There is no upper limit, and fewer work too, but then more is guessed.
- Different places and different light. Photos from 1 moment all share the same shadow. Hard shadows and shine can get painted into the skin.
- Hair off the forehead and the brows. If some falls over the face, choose photos where it falls differently.
- A calm face, mouth closed, eyes open. Sharp, but not a close selfie.
- No glasses, hats, hands, heavy make-up or filters, and nobody else in the picture.

Optional: an AI picture tool such as ChatGPT can make clean pictures from your photos. It worked well for some people and turned others into somebody else, so build from the real photos first. The photos leave your computer then. **Photo guide** in FaceLab has example prompts ([their versions and results](PHOTO_PROMPT.md)). Its examples and prompts are files: `module/FaceLabClone/guide/guide.json`.

1 bad photo can hurt more than 1 extra photo helps. Light and hair come from our own tests, the angles are common advice for photo-to-3D tools, and the rest is not measured.

![The finished head in the editor](editor.jpg)

![The FaceLab screen in the main menu](screen.jpg)

## Back up and share

- **By hand:** press **Open Characters Folder** and copy the folder of a character somewhere else. To bring it back, put it into `female` or `male` again. It shows up by itself, with its photos, and needs 1 restart.
- **Share this model** puts a finished model into 1 file of about 1 MB. Your photos only go in if you tick them.
- **Import a model** adds such a file. It needs no graphics card and none of the downloads.
- **Back up all** puts all your models with their photos into 1 file. Import a model reads that one too, also on another computer.

The file holds nothing of the game, and nothing in it is ever run: [what is inside](SHARING.md). Share only the face of somebody who agrees, and only for free.

## Where things are

| | |
|---|---|
| Your models with their photos | `Documents\Mount and Blade II Bannerlord\FaceLab` |
| Downloads | `C:\ProgramData\Mount and Blade II Bannerlord\FaceLab`, or a folder you choose |
| Finished heads for the game | `Modules\FaceLabClone\AssetPackages` |
| Small preview pictures | `%TEMP%\FaceLab` |

**Open Characters Folder** and **Open Downloaded Models** in FaceLab open the first 2. A character folder that you copied away can be put back by hand: it shows up by itself, and needs 1 restart. `What is in here.txt` in the downloads says what each part is.

- Photos and models stay on your computer. The mod only goes online to download its parts.
- Your saves keep everybody's own look and birthday, together with a note of who wears which model.

## Remove FaceLab

Nothing is installed in Windows, so removing FaceLab means deleting files.

1. In your campaigns, press **Back to the own look** for everybody who wears a model, and save. This is only to be on the safe side: a save always keeps everybody's own look.
2. In the main menu open **FaceLab** and press **Remove everything**. It deletes the downloads and the small preview pictures, and asks separately if your models should go too. They go to the Recycle Bin. Then close the game, and only the next step is left.
3. Delete the mod: `Modules\FaceLabClone`. If a mod manager removes it, look if the folder is still there. The heads that FaceLab made in it are not part of the download, so they can stay behind.

**By hand,** if the mod is already gone, delete these folders with the game closed:

- The downloads, about 11 GB: `C:\ProgramData\Mount and Blade II Bannerlord\FaceLab`, or the folder you chose. `ProgramData` is hidden in Windows, so paste the path into the address bar of the Explorer.
- The small preview pictures, some of them show your photos: `%TEMP%\FaceLab`.
- Only if you don't want your models any more: `Documents\Mount and Blade II Bannerlord\FaceLab`. **This also deletes the copies of your photos in there**, and it can't be downloaded again. **Back up all** in FaceLab puts everything into 1 file first.

**Delete only a part:** without the downloads, finished models keep working, and FaceLab shows its **Download** button again. Without the models, everybody who wore one has their own look again.

A campaign goes on without the mod. We tested it with 1 new campaign: 2 people wore a model, FaceLab was removed, and the save still loaded, ran and saved again. Both had their own faces and ages back. When you load such a save, the game can warn that a mod is missing. Keep a copy of the save, to be on the safe side.

## When something goes wrong

| what you see | what helps |
|---|---|
| The game doesn't show FaceLab in the main menu | Is the mod ticked in the launcher? If it is, right-click the zip, tick **Unblock** in its properties, and unpack it again |
| The download stops | Press **Download** again. Finished parts are kept |
| The download keeps failing | [Put the files in by hand](DOWNLOADS.md#put-the-files-in-by-hand) |
| "No graphics card that can build was found" | Building needs an NVIDIA card, an AMD card from the RX 6000 series on, or an Intel Arc card. Models that others shared work without it |
| "AMD's PyTorch is installed, but it can't use your card" | Install AMD's newest driver, restart the computer and press the download button again. What is downloaded already is kept. If Smart App Control of Windows is on, it blocks parts of AMD's PyTorch. Think twice before you turn it off: it protects the whole computer, and older versions of Windows can't turn it on again |
| "Intel's PyTorch is installed, but it can't use your card" | The same with an Intel Arc card and Intel's newest driver |
| "The folder is too deep" | Only with AMD and Intel cards: their files have long names, so the path of the downloads folder can have 64 letters at most, or 99 with Intel. Press **Use the standard folder**, or choose a short one like `D:\FaceLab` |
| The graphics card ran out of memory | Close other programs that use it, or lower the texture quality of the game, and press **Clone** again |
| A new model looks like nobody, or isn't there | It needs 1 restart of the game |
| It looks like somebody else | Mostly the photos: [which ones work best](#which-photos-work-best). Press **New model** and try others |
| "Can't be read" beside a model | The line at the bottom says what is wrong with its folder |
| Something else | **Open Downloaded Models**, folder `logs`: add the newest file when you report it. Look into it first, it can hold folder names of your computer |

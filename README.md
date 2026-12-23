# FaceLab for Bannerlord

Turn photos of a person into a head in Mount & Blade II: Bannerlord, without leaving the game.

You add a few photos, press one button, and watch 8 steps turn them into a head with its own shape and its own skin. Then you give that face to any lord, lady or companion in your campaign, or to yourself.

![The 8 steps, from the photos to the finished head](docs/steps.jpg)

*A made-up person, 9 pictures, 5 minutes. Steps 6 and 7 pick the hair and pack the head, and have no picture.*

**This is a first version.** The faces resemble the person, they are not perfect copies, and some come out with glitches. It is open so that others can make it better: every step shows what it does, how long it takes and what comes out, and the whole process is a plug-in that you can copy, change and compare. See [How it works](docs/HOW_IT_WORKS.md) and [Adding a method](module/FaceLabClone/METHODS.md).

## What you need

- Bannerlord 1.5.7 on Windows. Other versions are not tested.
- An NVIDIA graphics card for building faces, with about 6 GB of its memory free. Tested on 1 card with 16 GB. Finished faces need no special card.
- About 10 GB of disk space, for the programs and networks that FaceLab downloads.

## Install

1. Get the zip from the Releases page and unpack it into `Mount & Blade II Bannerlord\Modules\`.
2. Tick **FaceLab - faces from photos** in the launcher and start the game.
3. In the main menu open **FaceLab**, then **Downloads and storage**, and press **Download everything**. This is needed once.

## Make a face

1. Press **New face**, give it a name and add 4 to 6 photos of 1 person, from different angles, with the hair out of the face.
2. Press **Build the face**. It takes 2 to 5 minutes, more photos take longer. Under **Outputs** every step appears as soon as it is done.
3. Not happy? Try other photos and build again. Every try is kept as its own version.
4. Press **Restart the game now**. The game reads new heads only while it starts.
5. **See in 3D and edit** opens the head with hair, body and the face sliders of the game.
6. In a campaign, open anybody in the encyclopedia and press **FaceLab** to give them the face. **Back to the own face** undoes it.

![The finished head in the editor](docs/editor.jpg)

![The FaceLab screen in the main menu](docs/screen.jpg)

## Where things are

| | |
|---|---|
| Your people, photos and versions | `Documents\Mount and Blade II Bannerlord\FaceLab` |
| Downloads | `C:\ProgramData\Mount and Blade II Bannerlord\FaceLab`, or a folder you choose |
| Finished heads for the game | `Modules\FaceLabClone\AssetPackages` |

The **Downloads and storage** page shows all of them with path and size, and can open or remove them.

- Photos and faces stay on your computer. The mod only goes online to download its parts.
- Your saves keep everybody's own look, together with a note of who wears which face.

## Known problems

- A new head needs 1 restart of the game.
- Hair over the forehead or the brows can get painted into the skin, as a scar or a dark smear.
- Hair, beard, eye and skin colour are guesses. Change them in the editor.
- Windows **Smart App Control** may block the downloaded Python, because it isn't signed. Not tested.
- The eyebrow styles of the game are switched off for these heads, because they have their own brows.

## Help to make it better

The likeness is the open problem, and most of it is lost in 1 place: turning the surface reading into a 3D head. [How it works](docs/HOW_IT_WORKS.md) says what we measured and what we tried. [CONTRIBUTING.md](CONTRIBUTING.md) says how to build and test.

## Whose face

Use your own photos, people who agreed, or invented people. Don't use it to mock or mislead.

## Licence

Our code is free and open, public domain ([Unlicense](LICENSE)). The parts of others keep their own licences, see [THIRD_PARTY.md](THIRD_PARTY.md). One of them matters: **Meta Sapiens, which the first method downloads, is for non-commercial use only.** No files of the game are in this repository or in the zip. FaceLab reads what it needs from your own copy of the game.

Made by two of us: the code and technical work by Claude, an AI; the idea, feedback and playtesting by [Trax](https://github.com/TraxData313), Bible believer and engineer in AI/ML/Python/Applied Maths.

Not made or endorsed by TaleWorlds Entertainment.

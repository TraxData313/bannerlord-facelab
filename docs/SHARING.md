# The .facelab file

1 model, or a backup of many, in 1 file. A model without photos is about 1 MB. To use it, nobody needs a graphics card, Python or the downloads: the head is built again from the player's own game, in about 2 seconds.

## What is inside

A zip with a fixed list of parts. Anything else in it, and the file is refused.

| Part | What it holds |
|---|---|
| `model.json` | format, version of FaceLab, name, sex, race id, method, who made it, the look (age, weight, build, voice, key), the saved final appearance, a check number of every game mesh used, the list of the shape parts |
| `shape.bin` | how far each point of the head and the brows is moved, in steps of 0.001 mm, and points that move further in a slider frame |
| `skin.bin` | the skin picture (DXT1, biggest size only), with the game's own fine detail taken out |
| `game.bin` | 512 x 512 numbers from 0 to 15: how much of the game's own detail to put back, and where |
| `picture.jpg` | a small picture of the finished model |
| `cover` in `model.json` | only in a backup: the name of the photo that stands for the model in the lists. A shared model never has it |
| `note` in `model.json` | what the player wrote about the model: always in a backup, in a shared model only when it was ticked |
| `id` in `model.json` | only in a backup: tells apart 2 models with the same head |
| `photos/`, `steps/` + `steps.json` | only if the player ticked them |

A backup has `backup.json`, and the same parts in the folders `0001/`, `0002/` and so on. It keeps the photos exactly as they are. Share makes new pictures from the photos, without place, date and camera.

**Nothing of the game is in the file.** Bumps, shine, smaller sizes of the skin, materials, `race.xml` and `monsters.xml` are made on the player's computer. `game_heads` in `model.json` says which heads of the game the shape belongs to. If a game update changed them, the import stops and says so.

## Safety

Import runs nothing out of a file. Every part has a size limit, checked while unpacking and not by what the file says. Names can't point outside FaceLab's folder, pictures must really be pictures, numbers must make sense. A model is built completely in a folder of its own, and only then put into the list.

## The race id

A campaign remembers a face by its race id, so an import keeps the id. It only gets a new one when another, different head already uses it.

## Tests

`tests/ShareTest` does all of this without starting the game. `bad_files.py` there makes 38 broken and hostile files and checks that each is refused.

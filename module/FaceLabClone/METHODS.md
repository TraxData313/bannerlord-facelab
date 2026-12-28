# Adding a method

A method turns photos of 1 person into 1 head for the game. FaceLab comes with 1, called v5, in the folder `pipe`. Older ones are still in the folder, but not offered. If you know a better way for any step, copy it, change that step, and compare.

## Start

1. Open `Documents\Mount and Blade II Bannerlord\FaceLab\methods`.
2. Copy the folder `Modules\FaceLabClone\methods\pipe` into it and give the copy a new name.
3. Change `"name"` in its `method.json`. Open **FaceLab** again: with more than 1 method there, arrows appear to pick one, and yours has "(yours)" behind it. In your copy, take `"preselect"` out, or it competes with the original.

Every build keeps its method, notes, seconds and step pictures, so models made with different methods can be compared side by side.

## The files

`method.json`

| key | meaning |
|---|---|
| `name`, `version`, `author`, `description` | shown to the player |
| `short` | optional: 1 sentence beside the method picker, for example what is different from the other methods |
| `photos`, `makes`, `time` | short texts for the player |
| `needs` | ids of downloads from `generator\components.json` that must be there |
| `lids` | `true`: afterwards the painted lashes are taken off the closed upper lids (`lib\lids.py`) |
| `refine` | `true`: afterwards the forehead is fitted under the hairstyles of the game, and the iris is put in the middle of the eye (`lib\refine.py`) |
| `lashes` | `true`: last of all, the upper lashes of a woman are set on the edge of the lid, and the edge gets dark (`lib\lashes.py`) |
| `trial` | `true`: players can pick it, but it is not the preselected one |
| `preselect` | `true`: this method is picked for the player. Without one, it is the newest that is no trial |
| `hidden` | `true`: not offered for new models. Models made with it keep working and keep its name. Take the line out to bring it back |
| `only_with` | a file in the downloads folder, for example `networks/my_network.pt`. The method is only listed when it is there. For networks that have no download yet |
| `must_have` | like `only_with`, but the method stays listed and the app says which file is missing |
| `downloads` | more files your method needs: a list of `{"id", "title", "what", "licence", "path", "size", "sha256", "url"}`. `path` must start with `networks/`, `url` with `https://`. The Download button gets them when your method is picked |

`build.py` has 1 function, `build(job)`. It runs in its own Python 3.12 with PyTorch (CUDA 12.8, or ROCm on AMD cards, where `cuda` is the right word too, or oneAPI on Intel Arc cards, which are called `xpu`: `import card` and use `card.kind` for the right word), NumPy, SciPy, OpenCV, Pillow and MediaPipe. The exact list is `generator\requirements.txt`.

## What `job` gives you

| | |
|---|---|
| `job.inputs` | folder with the photos |
| `job.sex` | `female` or `male` |
| `job.name`, `job.version` | the person and the version being built |
| `job.race` | the name of this head inside the game, for example `facelab_r231932` |
| `job.key` | the same without `facelab_` |
| `job.work` | an empty folder for your own files, deleted afterwards |
| `job.out` | the folder for the result |
| `job.game`, `job.downloads` | the game folder and the downloads folder |

And what you call, so that people can watch:

| | |
|---|---|
| `job.stage(step, steps, title, what, tech, how)` | a step begins. `what`: 1 or 2 sentences for a player. `tech`: networks, sizes and settings, kept in `stages.json`. `how`: the name of the technique in a few words, so that people can search for it. It stands in brackets below the progress bar and under the pictures |
| `job.show(caption, image, how)` | a picture of what the step made (uint8 RGB array). It appears at once, also while the next step runs. `how` is optional, for a picture made in another way than its step says |
| `job.value(text)` | something measured, for example an error |
| `job.progress(text)` | a line that changes while a long step runs |
| `job.note(text)` | something the player should know, for example that a photo was too blurry |
| `raise job.Tell(text)` | stop, with a message in plain words |

## The result, in `job.out`

| file | what |
|---|---|
| `head.tpac` | the head mesh, materials and textures |
| `race.xml` | the `<race>` entry for `skins.xml`, id = `job.race` |
| `monsters.xml` | the `<Monster>` entries of that race |
| `version.json` | `age`, `weight`, `build`, `voice`, `key` (the 128 digits of the game's face code) and `photos` |

The easiest way is to keep steps 5 to 8 of v5 and hand them your own head shape (5 parts of the game's head mesh, same vertex order) and your own skin picture.

## Helpers in `generator\lib`

`photos` and `faces` find the person in the photos. `normals` reads the surface. `common` and `sdk` read the player's own game files. `fl` is a small differentiable renderer with cameras and landmarks. `ict` and `embict` are the library of face shapes. `skinpack`, `build_people` and `build_module` pack for the game. `looks` and `tones` pick hair and colours.

## Starting faster: `warm.py`, optional

While FaceLab is open, it keeps 1 process ready for the chosen method, so that a build doesn't have to load its networks first. If your folder has a `warm.py` with `def warm(hurry):`, load there what every build needs, whoever the person is.
Call `hurry()` between the parts: when it is true, a build is already waiting, so return at once and let the build load the rest. The process does 1 build and ends. Without a `warm.py` nothing changes.

## Without the game

```
set FACELAB_GAME=C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord
set FACELAB_DOWNLOADS=C:\ProgramData\Mount and Blade II Bannerlord\FaceLab
set FACELAB_WORK=C:\temp\facelab_work
set FACELAB_STATUS=C:\temp\status.json
"%FACELAB_DOWNLOADS%\python\env\Scripts\python" generator\run_method.py <your method folder> <a person's folder> "test 1" test1
```

`FACELAB_WORK` must be an empty folder. The result lands in `versions\test 1` of that person.

## Rules

- Never ship meshes or textures of the game, or finished heads, which contain them. Read them from the player's own game, as `common.native` does.
- Say the licence of every network you use. All 4 of ours use Meta Sapiens, which is for non-commercial use only.
- Photos and faces stay on the player's computer. A method must not send them anywhere.
- A method is a program with full access to the computer. Only use methods from people you trust.

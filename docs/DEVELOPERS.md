# For developers and AIs

Everything you need to pick this project up. Short facts, no story. For the idea in simple words read [How it works](HOW_IT_WORKS.md) first.

## The project in 10 lines

- A mod for Mount & Blade II: Bannerlord 1.5.7 or 1.5.8 (Windows). Module folder `FaceLabClone`, shown as "FaceLab - faces from photos".
- 2 halves. **The mod** (C#, .NET Framework 4.7.2, `src`) has the screens, the downloads, the queue, sharing and the campaign. **The generator** (Python 3.12, `module/FaceLabClone/generator` and `methods`) turns photos into a head.
- They only meet through files: C# starts `run_method.py`, which writes a status file while it works and a finished folder at the end.
- A **model** is a person's folder with photos and 1 finished head. A **method** is a folder with a `build.py` that makes the head. There is 1 for new models: `methods/pipe`, called **v5**.
- Each finished head is an extra **race** for the game: its own head mesh, skin and materials in 1 `.tpac` file.
- The game reads races and head shapes only while it starts, so a new head needs 1 restart.
- Nothing of the game is in this repository. Everything of the game is read from the player's own copy.

## From a click to a head

1. `Home.cs` (the screen) puts a model into the queue of `Jobs.cs`.
2. `Jobs.cs` starts the downloaded Python with `generator/run_method.py <method> <person> <version> <race key>`. While FaceLab is open, 1 process waits with the networks already loaded (`--wait`, `warm.py`), so the next build starts at once.
3. `methods/pipe/build.py` does its 8 steps. `job.stage` and `job.show` write the status and the step pictures. `Jobs.cs` reads the status a few times a second.
4. `run_method.py` adds the finishing touches: clean lids (`lids.py`), skin shine (`shine.py`), forehead and iris (`refine.py`), lashes (`lashes.py`). Only then the result moves to `versions\version 1`, so a stopped build leaves nothing half done.
5. `Installer` in `Faces.cs` copies `head.tpac` to `AssetPackages\<race>.tpac` and writes `skins.xml`, `monsters.xml` and `facelab_models.xml`.
6. After the restart the game knows the race. `Snap.cs` takes 2 pictures of the character as soon as the player leaves the mouse alone.
7. In a campaign `Wear.cs` gives the race and the look to a hero.

## Files

### The mod, `src`

| file | what |
|---|---|
| `SubModule.cs` | entry point: main menu button, what runs at the start |
| `Home.cs`, `HomeShare.cs` | the FaceLab screen. `HomeVM` is everything the screen shows, `HomeShare.cs` the part for Share, Import and Back up |
| `Jobs.cs` | downloads (`Setup`), methods (`Method`), builds and the queue (`Builder`), background programs (`Proc`) |
| `Faces.cs` | people and heads on disk, and `Installer`, which gives heads to the game and says what is wrong with broken folders |
| `Hair.cs` | on the way into the game, the shape of a head moves from the resting mesh into the slider `eyebump`, so the game's hair and beards follow it. The `head.tpac` of the player never changes. Copies 1 and 2 for far away follow the sliders, 3 to 5 don't and keep the shape |
| `Beards.cs` | 17 short beards of the game, 1 to 2 mm closer to the skin. Made on the player's computer from their own `core_game.tpac` into `AssetPackages/facelab_beards.tpac`, again after every update of the game (its date says which one it was made from). The lists of our heads name the copies, in the same places, but only when the game has read the pack at its start. So they show from the second start on. A mod that replaces the beards of the game doesn't change these copies |
| `Models.cs` | a finished model with its final appearance |
| `FaceScreen.cs` | Customize final appearance: the game's own face screen with our panel |
| `Snap.cs`, `FaceLabCharacterWidget.cs` | pictures in the game, and the live 3D view |
| `Wear.cs`, `WearScreen.cs` | the campaign: who wears which model, and the button in the encyclopedia |
| `ShareFile.cs`, `Sharing.cs` | the `.facelab` file |
| `Tpac.cs`, `HeadMesh.cs`, `Pixels.cs`, `Pictures.cs` | the game's file format, meshes and pictures, in C# |
| `Card.cs` | which graphics card builds, NVIDIA first, and so which PyTorch is installed |
| `PhotoCheck.cs` | the warnings on photos |
| `Paths.cs` | every folder that is used |
| `Neighbours.cs` | FaceLab next to other mods: our lists go last. Heads keep the bodies of the game itself, on purpose: they are faces of real people, and body mods can be nude |
| `Test.cs`, `CampaignTest.cs` | the self-test, only when `FACELAB_TEST` is set |

The screens in `GUI/Prefabs` are written by `tools/make_ui.py`. Change them there, never by hand. `@Name` in it is a property of the view model.

### The generator, `module/FaceLabClone/generator`

| file | what |
|---|---|
| `components.json` | what is downloaded: addresses, sizes, checksums, licences |
| `spare.json` | the second way to every file, written by `tools/archive.py`. `Spare.cs` uses it, `tools/spare_server.py` tests it |
| `requirements.txt` | the exact Python packages |
| `amd.json`, `amd_check.py` | PyTorch for AMD cards, by chip, written by `tools/amd_packages.py`, and the test after its install |
| `intel.json`, `intel_check.py` | the same for Intel Arc cards, written by `tools/intel_packages.py` |
| `lib/card.py` | the card for the methods: torch says `cuda` for NVIDIA and AMD and `xpu` for Intel, so ask here instead of `torch.cuda` |
| `prepare.py` | measures the heads of the player's own game once, into `from_your_game` |
| `run_method.py` | runs 1 method for 1 person |
| `check_photos.py` | the photo warnings |
| `lib/photos.py`, `faces.py`, `fl.py` | crops, whose face it is, 478 points, cameras, a small renderer |
| `lib/normals.py` | Meta Sapiens |
| `lib/ict.py`, `register.py`, `embed.py`, `embict.py` | the library of face shapes, moved onto the game's head |
| `lib/looks.py`, `tones.py` | hair, beard and colours |
| `lib/skinpack.py`, `build_people.py`, `build_module.py` | the `.tpac` and the race entries |
| `sdk` | reads and writes `.tpac` (from bannerlord-editor-free-sdk, MIT) |

### Method v5, `module/FaceLabClone/methods/pipe`

| file | what |
|---|---|
| `build.py` | the 8 steps, in order. Start reading here |
| `net.py`, `netshape.py`, `heads.py`, `shape_small.pt` | the network for the shape. `net.py` and `heads.py` must stay the ones it was trained with |
| `fit.py` | the head model, and matching camera and expression of each photo |
| `bake.py`, `even.py`, `skin.py` | photos to 1 skin picture |
| `lipline.py` | puts the opening of the mouth between the lips |
| `eyelids.py`, `packing.py`, `iriscolour.py` | lids, eyes, packing |
| `generator/lib/older.py`, `lines.png` | older skins for a finished head (`src/Older.cs`, `src/OlderMake.cs`). The lines were made only from invented faces |
| `switches.py` | 1 switch for every change of the skin and packing |
| `NOTES.md` | what is open. What changed in which version: [METHOD_CHANGELOG.md](METHOD_CHANGELOG.md) |

The other folders in `methods` are older ones, hidden. They stay as they are, so that old models can be compared.

## The network of step 3

- **In:** for each photo 128 x 128 maps (surface directions, masks), 478 points and expression readings.
- **Out:** 100 numbers for the shape (ICT-FaceKit identity), 40 smooth bends of the inner face, and a camera and an expression per photo.
- **How:** a ResNet stem and a Transformer (width 288, depth 4). It guesses, draws its guess, compares it with the photos and corrects itself, 4 times.
- **Trained** on random heads only, never on photos of real people. Half of the last training used painted heads read by Meta Sapiens, so that it knows the mistakes Sapiens makes. Therefore the file is for non-commercial use only.
- The training code is not in this repository yet.

## Data on disk

```
Documents\Mount and Blade II Bannerlord\FaceLab
  settings.json                      folder of the downloads, small settings
  methods\                           the player's own methods
  faces\<female|male>\<name>\
    model.json                       id of the model. The name of the folder may change, the id stays
    picture.txt                      which photo stands for the model
    inputs\                          the photos
    versions\version 1\
      head.tpac                      the head for the game
      race.xml, monsters.xml         its entries for the game's lists
      version.json                   race, method, look, notes
      stages.json, stages\           the pictures of Making of
      in_game_front.png, in_game_half.png
      look.xml                       the final appearance, once saved
C:\ProgramData\Mount and Blade II Bannerlord\FaceLab
  python, networks, face_shapes      downloaded
  from_your_game                     made from the player's own game
  gpu_cache, work, logs              can be deleted at any time
Modules\FaceLabClone
  AssetPackages\<race>.tpac          copies of the heads, made again when missing
  ModuleData\skins.xml, monsters.xml, facelab_models.xml     written at every start
```

A campaign remembers a face by its **race id** (`race` in `version.json`). Never change it for a finished head.

## Traps

- **Restart.** The game hands the shape of every race to the graphics card while it starts. A head written over a known race later shows its new skin on the old shape. Registering the mesh again, flushing the face cache, checking changed files, clearing old resources, and bending the face on the processor (`useGPUMorph: false`) did not help. Not tried: a second copy of the head mesh that no race names, put on every person by the mod. Always compare the shape in the game with the picture "The finished head", not only the skin.
- **A race whose pack wasn't there at the start crashes the game.** `Installer` only lists heads that were.
- **Key frames 60, 61 and 62 of the head mesh are looks to the right, left and up.** They are not body sliders.
- **The race of a hero isn't saved by the game.** `Wear.cs` gives it again after loading. While the game saves, everybody has their own look.
- **Pictures given to the game from memory** need their own `Name`, or all of them show the first one. Red and blue are swapped.
- **WPF makes the process DPI aware** with its first picture, which shrinks the game with Windows scaling. `KeepScreenSize` in `SubModule.cs` stops that.
- **NVIDIA's cache:** each build uses `gpu_cache`. The shared one of the driver is often full, and then every build loses about 13 seconds.
- **2 AMD chips in 1 computer** are common, because many Ryzen processors have graphics too. PyTorch only has the code for the chip in `card.txt`, and `HIP_VISIBLE_DEVICES` hides the other one. To try an install for another card: `FACELAB_CARD` = `nvidia`, `none`, `arc` or a chip like `gfx1201`.
- **AMD's file names are up to 164 letters long**, and Windows takes 259 with the folder. `Card.TooDeep` has the limit for the downloads folder, `Longest`. `tools/amd_packages.py` prints the longest names, so look at them when AMD's version changes.
- **Intel Arc:** only names with "Arc" in them count, because older Intel graphics can't build. PyTorch leaves the graphics of the processor out by itself when there is an Arc card. The first Arc cards (A) have no double precision, `card.put` takes care of it. What Intel's PyTorch can't do on the card runs on the processor (`PYTORCH_ENABLE_XPU_FALLBACK`).
- **2 builds of the same photos are never exactly the same.** Part of the skin is random.
- **Fit errors and face recognition scores mislead.** Better numbers gave worse faces several times. Judge by eye, in the game.

More in [CONTRIBUTING.md](../CONTRIBUTING.md) and in the history of what was tried: [HISTORY.md](HISTORY.md).

## Build and test

```
powershell -ExecutionPolicy Bypass -File tools\deploy.ps1       # build and copy into the game (game closed)
powershell -ExecutionPolicy Bypass -File tools\package.ps1      # the zip for players, in dist: all release zips stay there, no copies elsewhere (not in git)
python tools\make_ui.py                                         # after a change of the screens
dotnet build tests\ShareTest -c Release                         # sharing without the game
```

A method alone, without the game: see "Without the game" in [METHODS.md](../module/FaceLabClone/METHODS.md).

**In the game, by script:** make a folder with a `steps.txt` and an empty folder for the models, then:

```
powershell -ExecutionPolicy Bypass -File tools\game_test.ps1 -Run C:\test\run1 -FaceLabHome C:\test\home -Silence 200
```

The game starts muted, does the steps, takes pictures into the run folder and quits. `studio.log` there says what happened. An example:

```
menu open
h.new female Test person
h.add C:\test\photos
wait 10
h.do Build
h.finish
shot finished
quit
```

`h.do X` presses the button whose method is `ExecuteX`. `h.page 0`, `1`, `2` opens Inputs, Making of, Outputs. All steps are in `src/Test.cs`. An empty `-FaceLabHome ''` uses the player's real models, so be careful with it. Campaign steps only touch saves named `facelab_test...`.

**With another models folder, the lists and packs in the installed module are made for that folder.** The player's come back at the next normal start, but run tests on a copy of the module when somebody plays on that computer.

## Rules

- Nothing of the game, no finished heads and no photos of real people in the repository. The example person, Neya, doesn't exist.
- Never change or delete a player's models, photos or saves. Deleting goes to the Recycle Bin.
- A change that can alter a finished head gets a new method version: `method.json` and [METHOD_CHANGELOG.md](METHOD_CHANGELOG.md).
- Something the player notices gets a line in `CHANGELOG.md`.
- Texts for players: short, plain words, digits for numbers. Technical names go in brackets or into these pages.
- Characters are always clothed.

## More pages

- [Adding a method](../module/FaceLabClone/METHODS.md): bring your own way from photos to a head
- [Older methods, and what we learned](HISTORY.md)
- [The .facelab file](SHARING.md) and [the photo prompt](PHOTO_PROMPT.md)
- [Known problems](KNOWN_PROBLEMS.md), [helping](../CONTRIBUTING.md), [parts of others](../THIRD_PARTY.md)

## Example models

Every `.facelab` file in `module/FaceLabClone/examples` is added once, at the first start after it came (`src/Examples.cs`), through the same import as a shared model, so no head of the game is in the zip. `settings.json` remembers the file names under `examples`. To make one: put the finished model into a folder of copies, set `FACELAB_HOME` to it and `FACELAB_BY` to `FaceLab`, and run `ShareTest share "<name>" <file> photos steps`. Put its 2 game pictures beside the file as `<file>_front.jpg` and `<file>_half.jpg`, so Outputs shows them before the first restart. About 5 MB each. Only use photos of nobody real.

# Helping

Ideas, failed photos and better methods are all welcome. Please don't post photos of private people in issues.

## The 2 halves

- **The generator** (Python, `module/FaceLabClone/generator` and `methods`): photos in, a head out. If you know machine learning, this is your half, and you need no C#. Start with [Adding a method](module/FaceLabClone/METHODS.md): copy a folder, change a step, and compare in the game.
- **The mod** (C#, `src`): the screens, the downloads, the campaign button.

| | |
|---|---|
| `module/FaceLabClone` | what goes into the game's `Modules` folder |
| `module/FaceLabClone/methods/photo_skin_v1`, `photo_skin_v2`, `photo_skin_v3`, `photo_skin_v4`, `photo_skin_v4_net_big` | older methods, no longer offered. Please leave them as they are, so results stay comparable, and add a new folder |
| `src` | the C# part |
| `tools/make_ui.py` | writes the screens (`GUI/Prefabs`, `GUI/Brushes`): change them here |
| `tools/deploy.ps1` | copies the mod into the game, and never touches finished heads |
| `tools/package.ps1` | builds and makes the zip for players, and refuses to pack game files or other networks than our own |
| `tools/game_test.ps1` | runs the game with a list of test steps, muted, with its own faces folder |
| `tests/ShareTest` | sharing and importing without starting the game, `bad_files.py` makes broken and hostile files for it |

## Build

You need the .NET SDK and the game.

```
powershell -ExecutionPolicy Bypass -File tools\package.ps1
powershell -ExecutionPolicy Bypass -File tools\deploy.ps1
```

If the game isn't found, set `BANNERLORD_GAME_DIR` to its folder.

## Things that cost us time

- **2 of 69 test starts crashed while the game set up its sound**, before any code of FaceLab runs. Cause unknown. `tools/quiet.ps1` muted the game in that second and now waits, but 60 more starts with the early mute, without FaceLab, went fine.
- **Mesh packs are read before any mod code runs.** So a new head needs a restart, and listing a head whose pack wasn't there at the start crashes the game. `Faces.cs` (Installer) takes care of it.
- **The race number of a hero isn't saved.** `Wear.cs` gives the faces again after loading. While the game saves, everybody has their own look.
- **Don't measure a folder while uv installs into it.** An open folder can't be renamed on Windows, and the install fails with "Access is denied".
- **The game swaps red and blue** in pictures made from memory. `Pictures.cs` decodes them itself.

## Pull requests

Small ones, 1 change each. For a method: say what is better, on which kind of photos, and show the step pictures before and after, of a person who agreed or who doesn't exist. Add a line to `CHANGELOG.md` when players notice the change.

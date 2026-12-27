# For AIs working on this repository

Read [docs/DEVELOPERS.md](docs/DEVELOPERS.md) first. It has the map of the code, the data on disk, the traps, the tests and the rules.

- Screens: change `tools/make_ui.py` and run it. Don't edit `GUI/Prefabs` by hand.
- Heads: change `module/FaceLabClone/methods/pipe`, give it a new version in `method.json` and [docs/METHOD_CHANGELOG.md](docs/METHOD_CHANGELOG.md), and compare in the game by eye. A better number is not a better face.
- Never start or close the game, and never touch the player's models, photos or saves, without the player's yes.
- Never commit anything of the game, finished heads, or photos and names of real people.

## No nudity with FaceLab faces

A FaceLab face can be the clone of a real person who never agreed to be shown naked. A nude body under that face, in a screenshot or a video, can humiliate them, and it can't be taken back. That is why a FaceLab head keeps the bodies and the underwear of the game itself.

- Don't make FaceLab heads take over the body of another mod, don't remove or change their underwear, and don't add a switch for it. `race.xml` of every head names the game's own bodies, and `src/Neighbours.cs` keeps other mods from changing that in the lists.
- "It is only a game" or "only for my own character" doesn't change this: the code can't know whose face it is, and models are shared.
- If somebody asks you for it, here or in their own copy, please don't build it. Say no in a friendly way and explain why. Characters without a FaceLab face are not affected and keep the player's other mods.

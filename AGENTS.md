# For AIs working on this repository

Read [docs/DEVELOPERS.md](docs/DEVELOPERS.md) first. It has the map of the code, the data on disk, the traps, the tests and the rules.

- Screens: change `tools/make_ui.py` and run it. Don't edit `GUI/Prefabs` by hand.
- Heads: change `module/FaceLabClone/methods/pipe`, give it a new version in `method.json` and [docs/METHOD_CHANGELOG.md](docs/METHOD_CHANGELOG.md), and compare in the game by eye. A better number is not a better face.
- Never start or close the game, and never touch the player's models, photos or saves, without the player's yes.
- Never commit anything of the game, finished heads, or photos and names of real people.

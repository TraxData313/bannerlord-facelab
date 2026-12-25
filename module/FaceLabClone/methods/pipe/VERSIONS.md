# The method: what changed in which version

Every model keeps the exact version it was built with: the name in the lists, and `method` and `method_version` in its `version.json`. A new version never changes finished models.

Any change that can alter a finished head gets a new number: put it into `name` and `version` in `method.json`, and add it here, newest on top.

## v5 (2026-12-25)

The first version that is the only method for new models. It is what was called "Small network" before, plus:

- Eyes: both look the same way, the pupil sits in the middle of the iris, and the lids rest as open as in the photos.
- Skin: no dark speck beside the bridge of the nose any more. It was the eyelashes of side photos, painted onto the skin behind them (switch `lashes` in `switches.py`).

Before it, numbered backwards: Photo skin 1 to 4, and "Small network" and "Big network", which had the shape network but not the fixes above. Their code is still in this folder's neighbours, with `"hidden": true` in `method.json`. The code of "Small network" is this folder in the git history. Models made with them keep those names.

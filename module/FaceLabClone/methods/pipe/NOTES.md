# Method v5: notes

The method for new models. What changed in which version is in `docs/METHOD_CHANGELOG.md` of the repository.

The shape of the head (steps 3 and 4) comes from a network. Skin, look and packing began as the files of Photo skin 4.

The network file is `shape_small.pt` in this folder, so it comes with the mod and with every copy of the method.

"Big network" (`photo_skin_v4_net_big`) is this same code with a bigger network file. Judged in the game, it looked no better, so it is `hidden`.

| file | what |
|---|---|
| `netshape.py` | loads the network, asks it, lays the finished head on the photos |
| `net.py` | the network: looks, guesses, draws its guess, compares, corrects, 4 times |
| `lipline.py` | puts the opening of the 3D mouth on the line between the lips |
| `heads.py` | shapes, cameras and drawing for many heads at once |

`net.py` and `heads.py` must be the ones the network was trained with. `tools/pack_network.py` makes the network file from a training run.

## Still open

- The mouth (v5.1): some faces can keep a hair-thin line between the lips, or a speck at a mouth corner. A little of the teeth can show at rest, when the game's half smile lifts 1 corner.
- The eyes were judged on few people: the lids rest as open as in the photos (switch `rest`), and each iris sits at the same place in its own eye.
- The network is for non-commercial use only: readings of Meta Sapiens were part of its training.

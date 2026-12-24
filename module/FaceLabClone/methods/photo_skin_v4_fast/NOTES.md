# Photo skin 4 fast: notes

A trial. The shape of the head (steps 3 and 4) comes from a network. Skin, look and packing are the files of Photo skin 4, unchanged.

It only shows up in the app when `networks/fast_shape.pt` lies in the downloads folder (`only_with` in `method.json`). The network isn't published yet, so players don't see this method.

| file | what |
|---|---|
| `netshape.py` | loads the network, asks it, lays the finished head on the photos |
| `net.py` | the network: looks, guesses, draws its guess, compares, corrects, 4 times |
| `heads.py` | shapes, cameras and drawing for many heads at once |

`net.py` and `heads.py` must be the ones the network was trained with. `tools/pack_network.py` makes the network file from a training run.

## Before it can go to players

- somebody has to judge it in the game, beside Photo skin 4
- the network file needs an address and a checksum: then `downloads` in `method.json` replaces `only_with`
- its licence: it is trained on readings of Meta Sapiens, which is for non-commercial use only

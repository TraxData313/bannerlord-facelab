# Photo skin 4 with a network: notes

"Small network" and "Big network": the same code with 2 network files. `photo_skin_v4_net_big` only holds the name of its file.

Small network is preselected since 2026-12-25: judged in the game on 24 models, the bigger network looked no better. So Big network is `hidden` in its `method.json`: not offered any more, but models made with it keep working. Without the network file, Photo skin 4 is preselected.

The shape of the head (steps 3 and 4) comes from a network. Skin, look and packing are the files of Photo skin 4, unchanged.

It only shows up in the app when `networks/shape_small.pt` lies in the downloads folder (`only_with` in `method.json`). The network isn't published yet, so players don't see this method.

| file | what |
|---|---|
| `netshape.py` | loads the network, asks it, lays the finished head on the photos |
| `net.py` | the network: looks, guesses, draws its guess, compares, corrects, 4 times |
| `heads.py` | shapes, cameras and drawing for many heads at once |

`net.py` and `heads.py` must be the ones the network was trained with. `tools/pack_network.py` makes the network file from a training run.

## Before it can go to players

- the eyes: the lids now rest as open as in the photos (switch `rest`), and each iris sits at the same place in its own eye. So far tried on few people
- the network file needs an address and a checksum: then `downloads` in `method.json` replaces `only_with`
- its licence: it is trained on readings of Meta Sapiens, which is for non-commercial use only

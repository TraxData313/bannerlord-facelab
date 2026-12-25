# Method v5: notes

The method for new models. What changed in which version is in `VERSIONS.md`.

The shape of the head (steps 3 and 4) comes from a network. Skin, look and packing began as the files of Photo skin 4.

The network file `networks/shape_small.pt` must lie in the downloads folder (`must_have` in `method.json`). It isn't published yet. Without it the app says which file is missing and where it belongs, and nothing can be built.

"Big network" (`photo_skin_v4_net_big`) is this same code with a bigger network file. Judged in the game, it looked no better, so it is `hidden`.

| file | what |
|---|---|
| `netshape.py` | loads the network, asks it, lays the finished head on the photos |
| `net.py` | the network: looks, guesses, draws its guess, compares, corrects, 4 times |
| `heads.py` | shapes, cameras and drawing for many heads at once |

`net.py` and `heads.py` must be the ones the network was trained with. `tools/pack_network.py` makes the network file from a training run.

## Before it can go to players

- the eyes: the lids now rest as open as in the photos (switch `rest`), and each iris sits at the same place in its own eye. So far tried on few people
- **the network file has to come with the app or its downloads.** There is no other method to fall back on. It needs an address and a checksum, then `downloads` in `method.json` replaces `must_have`
- its licence: it is trained on readings of Meta Sapiens, which is for non-commercial use only

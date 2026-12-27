# What others made

## In this repository

| what | where | licence |
|---|---|---|
| Parts of [bannerlord-editor-free-sdk](https://github.com/theartur2000/bannerlord-editor-free-sdk), which reads and writes the game's `.tpac` files | `module/FaceLabClone/generator/sdk` | MIT, see `LICENSE` in that folder |
| `shape_small.pt`, our own network for the shape of a head. Trained on random heads made from ICT-FaceKit shapes. Some of them were painted and read by Meta Sapiens, so that it learns the mistakes Sapiens makes. No photos of real people | `module/FaceLabClone/methods/pipe` | non-commercial use only, like Meta Sapiens (CC BY-NC 4.0) |

## Downloaded by the player, from their makers

None of it is in this repository or in the zip. Licences checked at their pages on 2026-12-24. The exact addresses and checksums are in `module/FaceLabClone/generator/components.json`.

| what | what for | licence |
|---|---|---|
| [Meta Sapiens 1B, surface normals](https://huggingface.co/facebook/sapiens-normal-1b-torchscript) | reads the shape of the skin | **CC BY-NC 4.0, non-commercial use only** |
| [ICT-FaceKit](https://github.com/ICT-VGL/ICT-FaceKit) | 100 kinds of faces, 53 expressions | MIT, text in `generator/licenses` |
| [MediaPipe](https://github.com/google-ai-edge/mediapipe) Face Landmarker and selfie segmenter | face points, hair and skin | Apache 2.0 |
| [YuNet](https://github.com/opencv/opencv_zoo) | finds faces | MIT |
| [SFace](https://github.com/opencv/opencv_zoo) | same person in several photos | Apache 2.0 |
| Python, PyTorch, NumPy, SciPy, OpenCV, Pillow and their parts, installed with [uv](https://github.com/astral-sh/uv). Exact versions: `generator/requirements.txt` | runs the methods | each its own, mostly PSF, BSD, MIT and Apache 2.0; PyTorch for NVIDIA cards brings NVIDIA's CUDA libraries under NVIDIA's terms; PyTorch for AMD cards brings [ROCm](https://github.com/ROCm/ROCm), mostly MIT, exact versions in `generator/amd.json`; PyTorch for Intel Arc cards brings parts of Intel oneAPI under Intel's terms, exact versions in `generator/intel.json` |

## Used while building the mod

The mod uses Newtonsoft.Json (MIT) and the libraries of the game, from the player's own game folder. They are not in the zip.

## The game

Meshes, textures and names of Mount & Blade II: Bannerlord belong to TaleWorlds Entertainment. A finished head is built on the game's own head mesh, on the player's computer. **Don't publish finished heads** (`head.tpac` and the files in `AssetPackages`): they contain parts of the game. To give a model to somebody, use **Share this model**: its file holds nothing of the game, see [docs/SHARING.md](docs/SHARING.md).

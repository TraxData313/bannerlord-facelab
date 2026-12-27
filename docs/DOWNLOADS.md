# What FaceLab downloads

7.8 GB with an NVIDIA card, 6.3 to 6.8 GB with an AMD card, 6.3 GB with an Intel Arc card, once. Every file has a fixed version and is checked against its fingerprint (sha256), so a changed or broken file is never used.

| part | from | licence |
|---|---|---|
| Python 3.12 and uv | Astral (GitHub) | PSF, MIT or Apache 2.0 |
| PyTorch 2.11 for NVIDIA cards | pytorch.org | BSD, with NVIDIA's own terms for the parts of CUDA in it |
| or PyTorch 2.15 for AMD cards, with ROCm 10.2 | repo.amd.com | PyTorch: BSD and others; ROCm: mostly MIT, each part its own |
| or PyTorch 2.15 for Intel Arc cards, with parts of Intel oneAPI 2026.1 | pytorch.org, pypi.org | PyTorch: BSD and others; oneAPI: Intel's own terms |
| MediaPipe, OpenCV, SciPy and other Python libraries | PyPI | open licences: Apache 2.0, BSD, MIT, MPL 2.0, PSF |
| Meta Sapiens 1B, surface normals | Hugging Face | CC BY-NC 4.0, only for non-commercial use |
| MediaPipe Face Landmarker and selfie segmenter | Google | Apache 2.0 |
| YuNet and SFace | OpenCV Zoo (GitHub) | MIT, Apache 2.0 |
| ICT-FaceKit face shapes | GitHub | MIT |

## When a file is gone

FaceLab asks the maker first. If that fails, it tries our own copy on the [release page](https://github.com/TraxData313/bannerlord-facelab/releases/tag/files-1) by itself. Only PyTorch has no copy there, because the NVIDIA parts in it have their own rules for sharing. If it is ever gone, somebody who has the file can give it to you, see below.

AMD's files have no copy either. Their addresses and checksums are in [amd.json](../module/FaceLabClone/generator/amd.json). The same goes for Intel's, in [intel.json](../module/FaceLabClone/generator/intel.json).

## Put the files in by hand

This is for NVIDIA cards. With an AMD or Intel card only the networks can be put in this way, not the Python files.

1. In FaceLab press **Open Downloaded Models**, and make a folder there with the name `by hand`.
2. Put the files from the list below into it. Get them from the [release page](https://github.com/TraxData313/bannerlord-facelab/releases/tag/files-1), from their makers, or from a friend. A big file that comes in pieces (`.1`, `.2`, `.3`) can stay in pieces.
3. Press **Download** again. FaceLab takes what is in the folder and loads only the rest. The Python files are only used from there when all of them are there.
4. When it is done, you can delete the folder.

| file | size |
|---|---|
| `absl_py-2.5.1-py3-none-any.whl` | 0.1 MB |
| `certifi-2026.11.20-py3-none-any.whl` | 0.1 MB |
| `cffi-2.1.1-cp312-cp312-win_amd64.whl` | 0.2 MB |
| `contourpy-1.4.0-cp312-cp312-win_amd64.whl` | 0.2 MB |
| `cycler-0.12.1-py3-none-any.whl` | 8 KB |
| `filelock-4.7.0-py3-none-any.whl` | 0.3 MB |
| `flatbuffers-25.12.19-py2.py3-none-any.whl` | 27 KB |
| `fonttools-4.69.1-cp312-cp312-win_amd64.whl` | 3.0 MB |
| `fsspec-2026.9.0-py3-none-any.whl` | 0.2 MB |
| `jinja2-3.1.6-py3-none-any.whl` | 0.1 MB |
| `kiwisolver-1.5.1-cp312-cp312-win_amd64.whl` | 71 KB |
| `markupsafe-3.0.4-cp312-cp312-win_amd64.whl` | 14 KB |
| `matplotlib-3.11.2-cp312-cp312-win_amd64.whl` | 9.3 MB |
| `mediapipe-1.2.2-py3-none-win_amd64.whl` | 25.3 MB |
| `mpmath-1.3.0-py3-none-any.whl` | 0.5 MB |
| `networkx-3.7-py3-none-any.whl` | 2.1 MB |
| `numpy-2.5.3-cp312-cp312-win_amd64.whl` | 12.6 MB |
| `opencv_contrib_python-5.0.0.93-cp37-abi3-win_amd64.whl` | 53.8 MB |
| `packaging-26.4-py3-none-any.whl` | 0.1 MB |
| `pillow-12.3.0-cp312-cp312-win_amd64.whl` | 7.2 MB |
| `pycparser-3.12-py3-none-any.whl` | 63 KB |
| `pyparsing-3.3.4-py3-none-any.whl` | 0.1 MB |
| `python_dateutil-4.0.0-py3-none-any.whl` | 93 KB |
| `scipy-1.18.1-cp312-cp312-win_amd64.whl` | 36.7 MB |
| `setuptools-81.0.0-py3-none-any.whl` | 1.1 MB |
| `sounddevice-0.5.6-py3-none-win_amd64.whl` | 1.0 MB |
| `sympy-1.14.0-py3-none-any.whl` | 6.3 MB |
| `torch-2.11.0+cu128-cp312-cp312-win_amd64.whl` | 2.8 GB |
| `typing_extensions-4.16.0-py3-none-any.whl` | 46 KB |
| `tzdata-2026.6-py2.py3-none-any.whl` | 0.3 MB |
| `cpython-3.12.16+20261124-x86_64-pc-windows-msvc-install_only_stripped.tar.gz` | 22.4 MB |
| `uv-x86_64-pc-windows-msvc.zip` | 15.6 MB |
| `face_landmarker.task` | 3.8 MB |
| `selfie_multiclass.tflite` | 16.4 MB |
| `face_detection_yunet_2023mar.onnx` | 0.2 MB |
| `face_recognition_sface_2021dec.onnx` | 38.7 MB |
| `sapiens_normal_1b.pt2` | 4.7 GB |
| `ICT-FaceKit-FaceXModel.zip` | 121.4 MB |

For developers: `python tools/archive.py <folder>` makes a full copy of all these files and writes the list `generator/spare.json`. Run it after every change of `requirements.txt` or `components.json`, and upload the new files as a new release (`files-2`, set in `HOMES`). Never change `files-1`, older versions of FaceLab need it. `python tools/amd_packages.py <torch version> <rocm version>` writes `amd.json`, and `python tools/intel_packages.py <torch version>` writes `intel.json`.

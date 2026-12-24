# Notices and licenses

These packages are **community modifications** of Runes of Magic. They are not made, endorsed or supported by
Runewaker or Gameforge. Runes of Magic and its assets belong to Runewaker / Gameforge.

- **Not included:** the game's art, models, sounds, textures (`*.fdb`, except the patched `data.fdb`) and the original source code.
  You need your own copy of the game / server release (the "Release by Mupu" server pack) as the base.
- **Our code** (Runes Of Mods app, patch notes, new source files) is MIT-licensed: https://github.com/msrwilo/runes-of-mods
- **`Client.exe`, `Zone.exe`, `data.fdb`** are builds/derivatives of Runewaker's code and data. They are shared for private-server /
  preservation use only, with no warranty. If a rights holder asks for removal, they will be removed.
- **Thanks to **Drikkel**, *Runes of Magic Dev* (https://github.com/Drikkel/RunesOfMagicDev).** `Client.exe` and `Zone.exe` include parts of
  the source they shared for everyone to use, change and build on: weather particles, lightning, footprints, water, wind and 3D grass,
  faster loading and walking between zones. Any mistake in the merge is ours.
- **Thanks to Mupu** for the 2020 release both projects build on.
- **AMD FidelityFX** (FSR 1 and FSR API headers) is compiled into `Client.exe` with that work. Copyright (c) Advanced Micro Devices, Inc.,
  MIT license: see `LICENSES/AMD-FIDELITYFX-LICENSE.txt`.
- **`nvngx_dlss.dll`** (NVIDIA DLSS / DLAA) is redistributed under the NVIDIA DLSS SDK license: see `LICENSES/NVIDIA-DLSS-SDK-LICENSE.txt`.
  DLSS is a trademark of NVIDIA Corporation. It only works on GeForce RTX cards.
- **`d3d9.dll`** is a build of **DXVK** (https://github.com/doitsujin/dxvk, zlib license), which translates Direct3D 9 to Vulkan.
- No passwords, IPs of real servers or personal paths are included. `RAServerController.xml` carries a `{GAME_FOLDER}` placeholder that the installer fills in with your own game folder.

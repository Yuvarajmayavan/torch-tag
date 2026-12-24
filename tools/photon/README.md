# Friends online

SEVEN DOORS over the internet uses Photon Realtime (https://www.photonengine.com). Photon's kit is not ours to give away, so it is not part of
this project: `kit.enc` holds the few files the build needs, encrypted, and only the build of this repository can open it (with the secret
`PHOTON_APP_ID`). Without it the game is built all the same, just without the page FRIENDS ONLINE.

To build your own online version: get the Realtime kit for Unity and your own App ID from Photon, put `PhotonRealtime` and `PhotonClient.dll`
into `unity/Assets/Photon`, write `SdCloudKey.cs` as `open.sh` does, and add `-define:WARDOOR_PHOTON` to `unity/Assets/csc.rsp`.

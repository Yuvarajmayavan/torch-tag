# Third-party parts in WARDOOR

- `Assets/Resources/people.bytes`: SSD MobileNet V2 (TF2 Object Detection API, COCO 2017), quantised, from
  https://github.com/google-coral/test_data (`tf2_ssd_mobilenet_v2_coco17_ptq.tflite`), Apache License 2.0.
- `Assets/Resources/outline.bytes`: BlazePose landmark model (full) with body outline, from MediaPipe
  (https://github.com/google-ai-edge/mediapipe), Google, Apache License 2.0.
- `Assets/Plugins/Android/libs/arm64-v8a/libtensorflowlite_jni.so`: LiteRT (TensorFlow Lite) 1.0.1, from Google Maven
  `com.google.ai.edge.litert:litert:1.0.1`, Apache License 2.0.

- `Assets/Resources/face_find.bytes`, `face_points.bytes`: MediaPipe face detector (short range) and face landmark model
  from `face_landmarker.task`, Google, Apache License 2.0. The face mesh in `Fighters/faces.bytes` is MediaPipe's canonical
  face model, same licence.
- `Assets/Resources/Fighters/*`: bodies, clothes, face shapes and motions from the Microsoft Rocketbox avatar library
  (https://github.com/microsoft/Microsoft-Rocketbox), MIT License, Copyright (c) 2020 Microsoft Corporation. Converted and
  given new outfits, colours and name tapes by tools/fighters. All faces are computer-made people.
- `Assets/Resources/Voice/*`: spoken by Kokoro-82M (https://huggingface.co/hexgrad/Kokoro-82M), Apache License 2.0, through
  kokoro-onnx (MIT). Made by tools/voice. No real person's voice was copied.
- `Assets/Resources/Stage/*`, `Door/*` and `rw_modes.jpg`: built and rendered by tools/stage in Blender. Props, surfaces and skies
  from Poly Haven (https://polyhaven.com), CC0. The door, the murungai tree, the old house, the auto and the guns on the wall
  are the game's own; the photo of the girl is a painting (tools/stage/cards.py), not a real child.
- `Assets/Resources/Cards/*`: Tamil words set in Noto Serif Tamil (https://notofonts.github.io), SIL Open Font License 1.1.
- `Assets/Resources/Music/boss.ogg`, `film_*.ogg`: written for the game (tools/sound/score.py). Melody instruments are played with
  the FluidR3 GM sound bank by Frank Wen, MIT License; the Tamil drums and all story sounds in `Audio/` are made from scratch.
- `Assets/Resources/Street/*` (SEVEN DOORS): the street, its houses, doors, vehicles, signs and light are the game's own, built by
  tools/street. Surfaces, small props and the evening sky ("belfast_sunset_puresky", changed) from Poly Haven
  (https://polyhaven.com), CC0. Signs are set in Noto Sans Tamil and the game's own fonts (SIL Open Font License 1.1). The NammaVelai
  boards show the logo of the maker's own project (nammavelai.in), set in Baloo Thambi 2 (SIL Open Font License 1.1).
- `Assets/Resources/Harbour/*` (SEVEN DOORS, second map): boats, buildings, containers, signs, sea and light are the game's own, built by
  tools/street/harbour.py. Surfaces, small props and the morning sky ("kloppenheim_06_puresky", changed) from Poly Haven
  (https://polyhaven.com), CC0. The sound of the sea is made from scratch (tools/sound/harbour.py).
- `Assets/Resources/Fighters/sd_steps.bytes` (SEVEN DOORS, steps in every direction): recordings from the 100STYLE dataset by Ian Mason,
  Sebastian Starke and Taku Komura (https://zenodo.org/records/8127870), CC BY 4.0, cut, mirrored and moved onto our fighters; and from the
  CMU Graphics Lab Motion Capture Database (http://mocap.cs.cmu.edu, free for every use; "The data used in this project was obtained from
  mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217."), BVH files by Bruce Hahne. Made by tools/motion/steps.py.
- `Assets/Resources/Fighters/sd_moves.bytes` (SEVEN DOORS): motions from the Universal Animation Library by Quaternius
  (https://quaternius.com), CC0, moved onto our own fighters by tools/fighters/ual.py.

- `Assets/StreamingAssets/opening.mp4` (the opening): built and rendered for the game by tools/opening in Blender. The wood and the wall
  are surfaces from Poly Haven (https://polyhaven.com), CC0; the man in the light is the game's own fighter SEVEN (Microsoft Rocketbox,
  MIT); the Tamil seven is set in Noto Sans Tamil (SIL Open Font License 1.1). The music is written for these seconds
  (tools/opening/music.py): FluidR3 GM sound bank by Frank Wen, MIT License, and drums made from scratch.

- Friends online in SEVEN DOORS uses Photon Realtime by Exit Games (https://www.photonengine.com), free of charge up to 20 players at once,
  only for development and tests. The kit is not part of this project (tools/photon/README.md).
- `SdQr.cs` (the square for sending the game) follows the QR Code standard ISO/IEC 18004; written for the game.

Licence text: https://www.apache.org/licenses/LICENSE-2.0 and https://opensource.org/license/mit

In SEVEN DOORS the rule "Shh!" uses the microphone, only while that rule runs and only if the player allows it: the app works out one
number, how loud it is, and forgets the sound at once. The sound is never recorded or sent; in a match with friends only that
number goes to the phone that leads the match.

In a match with friends the phones tell each other the player's name, his fighter, a random number that belongs to this phone (so a lost
phone gets its seat back), and what his fighter does in the street. Nearby this goes from phone to phone; online it goes through Photon's
servers in India. Faces, voices, contacts or places are not sent.

The camera pictures are only looked at on the phone; they are never saved or sent. A face photo a player puts on their
fighter stays in the app's private folder; it is sent only to phones in the same room game, over the local Wi-Fi.

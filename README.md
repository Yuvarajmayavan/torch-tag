# Torch Tag AR

Real-world AR combat game in the browser.

- **Survival / Training (solo):** robots and drones attack in waves around you, drawn over the camera. Turn your phone to aim. Works on Android and iPhone.
- **Battle Royale (2–8) and Team Battle (up to 4v4):** each phone's back flash blinks a unique code. Put an enemy's flash in the aim box, it locks to that exact player, and fire. Needs Chrome on Android.

Weapons: AR-7 rifle, Breacher shotgun, Longshot sniper, grenades, medkits.

Controls: hold anywhere on the right half of the screen to fire (slide to turn in solo), tap the left half to aim; left-handed mode swaps the halves. Floating FIRE / AIM buttons are an option in Settings.

Hosting: static files only (GitHub Pages). Multiplayer rooms use the free PeerJS relay.

## Credits
- 3D robots, drones and guns: Sci-Fi Essentials Kit and Ultimate Gun Pack by Quaternius (CC0)
- Music and most sound effects: original (assets/music/_src, assets/sfx/_src). Shield and robot-metal hits: Kenney (CC0).
- Body tracking: MediaPipe Pose Landmarker lite and full (Google, Apache 2.0), runs on the phone

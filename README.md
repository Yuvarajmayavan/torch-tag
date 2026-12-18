# Torch Tag AR

Real-world AR combat game in the browser.

- **Survival / Training (solo):** robots and drones attack in waves around you, drawn over the camera. Turn your phone to aim. Works on Android and iPhone.
- **Room tracking (solo, Android with ARCore):** the game runs as a WebXR AR session, so robots, bullet holes and the floor stay fixed in your real room even when you walk. Phones without ARCore use the gyro (turning works; walking drags the world along). Switch in Settings → Solo world tracking.
- **Battle Royale (2–8) and Team Battle (up to 4v4):** each phone's back flash blinks a unique code. Put an enemy's flash in the aim box, it locks to that exact player, and fire. Needs Chrome on Android.

Weapons: AR-7 rifle, Breacher shotgun, Longshot sniper, VIPER-9 pistol (sidearm, key 4), grenades, medkits. First-person gloved hands work every gun: trigger pull, magazine swaps, shotgun shells one by one, sniper bolt, pistol slide lock. On the home screen, drag the gun to spin it all the way round (pinch or double-tap to zoom); swipe the stats strip to change weapon.

Controls: hold anywhere on the right half of the screen to fire (slide to turn in solo), tap the left half to aim; left-handed mode swaps the halves. Floating FIRE / AIM buttons are an option in Settings.

Hosting: static files only (GitHub Pages). Multiplayer rooms use the free PeerJS relay.

## Credits
- 3D robots, drones and guns: Sci-Fi Essentials Kit and Ultimate Gun Pack by Quaternius (CC0). Hands, sleeves, magazines and the VIPER-9 pistol: original procedural models (js/gun3d.js).
- Music and most sound effects: original (assets/music/_src, assets/sfx/_src; pistol shots, reload and slide rack from guns.py / foley.py). Shield and robot-metal hits: Kenney (CC0).
- Body tracking: MediaPipe Pose Landmarker lite and full (Google, Apache 2.0), runs on the phone

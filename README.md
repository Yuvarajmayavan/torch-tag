# Torch Tag native (Unity + ARCore)

Android app version of Torch Tag. Solo AR robot waves first.

- Unity 2022.3.60f1, AR Foundation 5.1 + ARCore, built-in render pipeline.
- Scene, settings, XR loader and gun calibration are made by `unity/Assets/Scripts/Editor/Builder.cs`, so the project builds on GitHub with no hand setup.
- `.github/workflows/unity-android.yml` builds the APK with GameCI and publishes it as a release.
- Needs repository secrets UNITY_LICENSE, UNITY_EMAIL, UNITY_PASSWORD.

Models: Quaternius (CC0). Font: Chakra Petch (OFL). Sounds and music: the web game's own files.

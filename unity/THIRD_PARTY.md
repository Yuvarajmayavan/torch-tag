# Third-party parts in Room Wars

- `Assets/Resources/people.bytes`: SSD MobileNet V2 (TF2 Object Detection API, COCO 2017), quantised, from
  https://github.com/google-coral/test_data (`tf2_ssd_mobilenet_v2_coco17_ptq.tflite`), Apache License 2.0.
- `Assets/Resources/outline.bytes`: BlazePose landmark model (full) with body outline, from MediaPipe
  (https://github.com/google-ai-edge/mediapipe), Google, Apache License 2.0.
- `Assets/Plugins/Android/libs/arm64-v8a/libtensorflowlite_jni.so`: LiteRT (TensorFlow Lite) 1.0.1, from Google Maven
  `com.google.ai.edge.litert:litert:1.0.1`, Apache License 2.0.

Licence text: https://www.apache.org/licenses/LICENSE-2.0

The camera pictures are only looked at on the phone; they are never saved or sent.

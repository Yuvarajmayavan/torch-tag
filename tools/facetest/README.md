Runs the phone's own face finder code (FaceScan.cs: FaceFinder) on a computer, on pictures you give it.

- `lite.c` stands in for LiteRT's Android library and passes the work to `srv.py` (Python, `pip install ai-edge-litert`).
- `Shim.cs` has just enough of UnityEngine; `Test.cs` prints what the game would say about each picture and writes the 478 points
  (`.pts`) and the straightened face (`.cut`).
- `run.sh DOTNET_DIR WORK_DIR` compiles and runs it. Pictures in WORK_DIR are `name.rgb`: width and height as int32, then RGB bytes.

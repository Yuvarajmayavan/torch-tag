# when what happens in the opening of WARDOOR, in seconds: the picture (scene.py, look.py) and the music (music.py) use the same list
FPS=60; W,H=1920,864
KNOCK=[.45,1.00,1.55]                         # left ring, right ring, both
RUMBLE=2.05; BURST=3.10; BEAT=60/140
HIT=[BURST+2*BEAT+i*BEAT/2 for i in range(7)] # W A R D O O R
SHOT=[HIT[6]+BEAT/2+i*BEAT/8 for i in range(4)]
CHORD=BURST+6*BEAT; FLY=6.62; WHITE=7.40; END=7.50
N=int(round(END*FPS))

# The camera picture shader (unity/Assets/Resources/RWCamera.shader) on a real OpenGL ES 3 driver, with an external texture like the
# phone's camera gives: does it compile, is an unturned picture the same as with ARCore's own shader, and is a turned picture what
# the camera would have seen from there? Needs: pip install PyOpenGL numpy; apt install glslang-tools libgles2 libegl-mesa0
import os, re, subprocess, sys, ctypes, math
os.environ['PYOPENGL_PLATFORM'] = 'egl'; os.environ.setdefault('EGL_PLATFORM', 'surfaceless'); os.environ.setdefault('LIBGL_ALWAYS_SOFTWARE', '1')
import numpy as np
from OpenGL.GLES3 import *
E = ctypes.CDLL('libEGL.so.1'); V = ctypes.c_void_p
for n in ('eglGetProcAddress', 'eglCreateContext'): getattr(E, n).restype = V
def egl(name, res, *args): f = ctypes.CFUNCTYPE(res, *args)(E.eglGetProcAddress(name.encode())); return f
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = os.path.join(HERE, '../../unity/Assets/Resources/RWCamera.shader')
# what Unity puts around a GLSL program for a phone
HEAD = '''#version 300 es
%s
#define SHADER_API_GLES3 1
#define UNITY_COLORSPACE_GAMMA 1
precision highp float; precision highp int;
%s
uniform vec4 _ProjectionParams;
'''
def programs(text, key):
    body = text[text.index('GLSLPROGRAM') + 11:text.index('ENDGLSL')]; body = re.sub(r'#pragma.*|#include.*', '', body); ext = re.search(r'extension GL_OES_EGL_image_external_essl3 : \w+', body).group(0); body = body.replace('#' + ext, '')
    k = '#define ARCORE_ENVIRONMENT_DEPTH_ENABLED 1' if key else ''; vs = HEAD % ('', k) + '#define VERTEX 1\n#define varying out\nin vec4 _glesVertex; in vec4 _glesMultiTexCoord0; uniform mat4 glstate_matrix_mvp;\n#define gl_Vertex _glesVertex\n#define gl_MultiTexCoord0 _glesMultiTexCoord0\n#define gl_ModelViewProjectionMatrix glstate_matrix_mvp\n' + body
    fs = HEAD % ('#' + ext, k) + '#define FRAGMENT 1\n#define varying in\nlayout(location = 0) out vec4 rw_out;\n#define gl_FragColor rw_out\n' + body; return vs, fs
def compile_all(path):
    out = {}
    for key in (0, 1):
        # a folder: what Unity itself makes of it for the phone (branch studio-check writes it), and the phone gets it like this
        if os.path.isdir(path): vs, fs = [re.sub(r'(#extension.*\n)', r'\1#define %s 1\n' % n.upper(), open(os.path.join(path, 'camera_%s%d.txt' % (n, key))).read(), count=1) for n in ('Vertex', 'Fragment')]
        else: vs, fs = programs(open(path, encoding='utf-8-sig').read(), key)
        for kind, s in (('vert', vs), ('frag', fs)):
            f = '/tmp/rwcam_%d.%s' % (key, kind); open(f, 'w').write(s); r = subprocess.run(['glslangValidator', f], capture_output=True, text=True); assert r.returncode == 0, r.stdout
        p = glCreateProgram()
        for kind, s in ((GL_VERTEX_SHADER, vs), (GL_FRAGMENT_SHADER, fs)):
            sh = glCreateShader(kind); glShaderSource(sh, s); glCompileShader(sh); assert glGetShaderiv(sh, GL_COMPILE_STATUS), glGetShaderInfoLog(sh); glAttachShader(p, sh)
        glBindAttribLocation(p, 0, '_glesVertex'); glBindAttribLocation(p, 1, '_glesMultiTexCoord0'); glLinkProgram(p); assert glGetProgramiv(p, GL_LINK_STATUS), glGetProgramInfoLog(p); out[key] = p
    return out
# a phone-like OpenGL ES 3 without a screen
dpy = egl('eglGetPlatformDisplayEXT', V, ctypes.c_uint, V, V)(0x31DD, None, None); assert E.eglInitialize(V(dpy), None, None); E.eglBindAPI(0x30A0)
cfg = V(); num = ctypes.c_int(); E.eglChooseConfig(V(dpy), (ctypes.c_int * 5)(0x3040, 0x40, 0x3033, 0x0001, 0x3038), ctypes.byref(cfg), 1, ctypes.byref(num)); ctx = E.eglCreateContext(V(dpy), cfg, None, (ctypes.c_int * 3)(0x3098, 3, 0x3038)); assert ctx; assert E.eglMakeCurrent(V(dpy), None, None, V(ctx))
print('driver:', glGetString(GL_RENDERER).decode(), '|', glGetString(GL_VERSION).decode())
# a room to look at: what the camera sees in a direction (Unity: x right, y up, z ahead)
def room(d):
    yaw = np.degrees(np.arctan2(d[..., 0], d[..., 2])); pit = np.degrees(np.arctan2(d[..., 1], np.hypot(d[..., 0], d[..., 2]))); w = lambda x, p: .5 + .5 * np.sin(x * 2 * np.pi / p)
    return np.stack([w(yaw, 9) * .8 + .1, w(pit, 7) * .8 + .1, w(yaw + pit, 23) * .8 + .1], -1)
def rot(yaw, pitch, roll):
    y, p, r = np.radians([yaw, pitch, roll]); Y = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]]); P = np.array([[1, 0, 0], [0, math.cos(p), -math.sin(p)], [0, math.sin(p), math.cos(p)]]); R = np.array([[math.cos(r), -math.sin(r), 0], [math.sin(r), math.cos(r), 0], [0, 0, 1]]); return Y @ P @ R
W, H = 1196, 540; asp = W / H; P00 = 1 / math.tan(math.radians(65 / 2)); P11 = P00 * asp; P02, P12 = .012, -.02          # a real lens is never quite in the middle
def rays(w, h, z=1.0):          # directions of a screen's dots (row 0 = bottom), drawn z times closer
    x = (np.arange(w) + .5) / w * 2 - 1; y = (np.arange(h) + .5) / h * 2 - 1; x, y = np.meshgrid(x, y); return np.stack([(x / z + P02) / P00, (y / z + P12) / P11, np.ones_like(x)], -1)
# the camera's own picture is 16:9: the screen shows its whole width and the middle of its height
TW, TH = 1280, 720; keep = (TW / asp) / TH; D = np.eye(4); D[:2, :] = [[1, 0, 0, 0], [0, keep, (1 - keep) / 2, 0]]
def camera(R):                  # row 0 = top of the picture, as the camera gives it
    u = (np.arange(TW) + .5) / TW; v = (np.arange(TH) + .5) / TH; s = u * 2 - 1; t = 1 - ((v - (1 - keep) / 2) / keep) * 2; x, y = np.meshgrid(s, t); d = np.stack([(x + P02) / P00, (y + P12) / P11, np.ones_like(x)], -1); return room(d @ R.T)
def turn(M, z):                 # as in SteadyView.cs
    B = np.array([[2 / (z * P00), 0, (P02 - 1 / z) / P00], [0, 2 / (z * P11), (P12 - 1 / z) / P11], [0, 0, 1]]); A = np.array([[.5 * P00, 0, .5 * (1 - P02)], [0, .5 * P11, .5 * (1 - P12)], [0, 0, 1]]); return A @ M @ B
def external(img):
    tx = glGenTextures(1); glBindTexture(GL_TEXTURE_2D, tx); glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA8, TW, TH, 0, GL_RGBA, GL_UNSIGNED_BYTE, np.concatenate([np.round(img * 255).astype(np.uint8), np.full((TH, TW, 1), 255, np.uint8)], -1).tobytes()); glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_LINEAR); glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_LINEAR)
    im = egl('eglCreateImageKHR', V, V, V, ctypes.c_uint, V, V)(dpy, ctx, 0x30B1, int(tx), None); assert im
    ex = glGenTextures(1); glBindTexture(0x8D65, ex); egl('glEGLImageTargetTexture2DOES', None, ctypes.c_uint, V)(0x8D65, im); glTexParameteri(0x8D65, GL_TEXTURE_MIN_FILTER, GL_LINEAR); glTexParameteri(0x8D65, GL_TEXTURE_MAG_FILTER, GL_LINEAR); glTexParameteri(0x8D65, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE); glTexParameteri(0x8D65, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE); return ex
fb = glGenFramebuffers(1); glBindFramebuffer(GL_FRAMEBUFFER, fb); rb = glGenRenderbuffers(1); glBindRenderbuffer(GL_RENDERBUFFER, rb); glRenderbufferStorage(GL_RENDERBUFFER, GL_RGBA8, W, H); glFramebufferRenderbuffer(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, GL_RENDERBUFFER, rb); glViewport(0, 0, W, H)
quad = np.array([[-1, -1, 0, 0], [1, -1, 1, 0], [-1, 1, 0, 1], [1, 1, 1, 1]], np.float32); vb = glGenBuffers(1); glBindBuffer(GL_ARRAY_BUFFER, vb); glBufferData(GL_ARRAY_BUFFER, quad.nbytes, quad, GL_STATIC_DRAW); glEnableVertexAttribArray(0); glVertexAttribPointer(0, 2, GL_FLOAT, False, 16, ctypes.c_void_p(0)); glEnableVertexAttribArray(1); glVertexAttribPointer(1, 2, GL_FLOAT, False, 16, ctypes.c_void_p(8))
def draw(p, tex, T):
    glUseProgram(p); m = np.eye(4, dtype=np.float32); [glUniformMatrix4fv(glGetUniformLocation(p, x), 1, False, m) for x in ('glstate_matrix_mvp', 'unity_MatrixVP', 'unity_ObjectToWorld') if glGetUniformLocation(p, x) >= 0]; glUniformMatrix4fv(glGetUniformLocation(p, '_UnityDisplayTransform'), 1, True, D.astype(np.float32)); t = np.eye(4, dtype=np.float32); t[:3, :3] = T; loc = glGetUniformLocation(p, '_RWTurn')
    if loc >= 0: glUniformMatrix4fv(loc, 1, True, t)
    glUniform4f(glGetUniformLocation(p, '_ProjectionParams'), 1, .05, 60, 1 / 60); glActiveTexture(GL_TEXTURE0); glBindTexture(0x8D65, tex); glUniform1i(glGetUniformLocation(p, '_MainTex'), 0); glDrawArrays(GL_TRIANGLE_STRIP, 0, 4); assert glGetError() == 0; return np.frombuffer(glReadPixels(0, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE), np.uint8).reshape(H, W, 4)[..., :3].astype(np.float32) / 255
# python3 test.py [ARCoreBackground.shader] [folder with Unity's phone version]
mine = compile_all(sys.argv[2] if len(sys.argv) > 2 else SRC); ref = compile_all(sys.argv[1]) if len(sys.argv) > 1 else None; print('compiles, with and without depth'); bad = 0
R0 = rot(20, -8, 4); tex = external(camera(R0)); same = draw(mine[0], tex, np.eye(3)); d0 = np.abs(same - room(rays(W, H) @ R0.T)).mean() * 255
if ref: d1 = np.abs(same - draw(ref[0], tex, np.eye(3))).max() * 255; print('unturned: the same as ARCore\'s own shader (largest difference %.1f of 255)' % d1); bad += d1 > 1.01
print('unturned: against what the camera sees %.2f of 255' % d0); bad += d0 > 1.5
for z, (y, p, r) in ((1.04, (0, 0, 0)), (1.04, (1.2, 0, 0)), (1.04, (-1.2, .8, .5)), (1.04, (4, -2, 1.5)), (1.0, (-6, 3, -2)), (1.04, (9, 5, 4))):
    M = rot(y, p, r); got = draw(mine[0], tex, turn(M, z)); want = room(rays(W, H, z) @ (R0 @ M).T)
    # only where the camera's picture has something to show
    T = turn(M, z); u = (np.arange(W) + .5) / W; v = (np.arange(H) + .5) / H; u, v = np.meshgrid(u, v); h = np.stack([u, v, np.ones_like(u)], -1) @ T.T; h = h[..., :2] / h[..., 2:]; tx = h[..., 0]; ty = keep * (1 - h[..., 1]) + (1 - keep) / 2; ok = (tx > .002) & (tx < .998) & (ty > .002) & (ty < .998)
    e = np.abs(got - want).mean(-1) * 255; print('turned by %5.1f %5.1f %5.1f, %.2f closer: off by %.2f of 255 in the %.1f %% the camera has seen' % (y, p, r, z, e[ok].mean(), 100 * ok.mean())); bad += e[ok].mean() > 1.6
print('ALL OK' if not bad else 'FAILED %d' % bad); sys.exit(bad)

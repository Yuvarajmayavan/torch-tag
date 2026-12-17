// Loading-time GPU warm-up: upload every texture and compile every shader the game will use, so the first
// explosion, the first robot of each kind and the first weapon swap don't stall the game for a shader compile.
// Uses KHR_parallel_shader_compile (renderer.compileAsync) where the phone has it, so the loading screen keeps moving.

const TEX_KEYS = ['map', 'normalMap', 'roughnessMap', 'metalnessMap', 'emissiveMap', 'aoMap', 'alphaMap', 'lightMap', 'bumpMap', 'envMap', 'specularMap', 'gradientMap'];
const idle = () => new Promise(r => setTimeout(r, 0));

function texturesOf(root, out) {
  root.traverse(o => {
    const mats = Array.isArray(o.material) ? o.material : o.material ? [o.material] : [];
    for (const m of mats) {
      for (const k of TEX_KEYS) if (m[k] && m[k].isTexture) out.add(m[k]);
      if (m.uniforms) for (const k in m.uniforms) { const v = m.uniforms[k].value; if (v && v.isTexture) out.add(v); }
    }
  });
  return out;
}

// jobs: [{ scene, camera, target? }] — target: the scene whose lights / environment the objects will be drawn with.
// Returns { textures, programs, ms }.
export async function prewarm(R, jobs, onStep) {
  const t0 = performance.now(), tex = new Set();
  for (const j of jobs) texturesOf(j.scene, tex);
  for (const j of jobs) if (j.target && j.target.environment) tex.add(j.target.environment);
  let n = 0;
  for (const t of tex) {               // a few uploads per task so the loading animation keeps running
    if (t.isRenderTargetTexture) continue;
    try { R.initTexture && R.initTexture(t); } catch (e) { }
    if (++n % 3 === 0) { await idle(); onStep && onStep(n / tex.size * .5); }
  }
  for (let i = 0; i < jobs.length; i++) {
    const j = jobs[i];
    try {
      // Some drivers never resolve the parallel-compile poll; never let that hold the loading screen past 4 s.
      if (R.compileAsync) await Promise.race([R.compileAsync(j.scene, j.camera, j.target || null), new Promise(r => setTimeout(r, 4000))]);
      else R.compile(j.scene, j.camera, j.target || null);
    } catch (e) { try { R.compile(j.scene, j.camera); } catch (x) { } }
    onStep && onStep(.5 + .5 * (i + 1) / jobs.length); await idle();
  }
  const info = R.info && R.info.programs;
  return { textures: tex.size, programs: info ? info.length : 0, ms: performance.now() - t0 };
}

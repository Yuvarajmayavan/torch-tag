// Loads and caches the 3D models (CC0, Quaternius) and sound samples (original + Kenney CC0).
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { MeshoptDecoder } from 'three/addons/libs/meshopt_decoder.module.js';
import { clone as skClone } from 'three/addons/utils/SkeletonUtils.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { settings } from './ui.js';

const loader = new GLTFLoader(); loader.setMeshoptDecoder(MeshoptDecoder);
const cache = {};
export function loadModel(name) {
  return cache[name] || (cache[name] = loader.loadAsync(`assets/models/${name}.glb`).then(g => {
    const aniso = settings.gfx === 'high' ? 4 : settings.gfx === 'balanced' ? 2 : 1;   // sharper armour textures at grazing angles
    g.scene.traverse(o => { if (o.isMesh) { o.frustumCulled = true; o.castShadow = false; o.receiveShadow = false; const m = o.material; if (m && m.map) m.map.anisotropy = aniso; if (m && m.normalMap) m.normalMap.anisotropy = aniso; } });
    if (name === 'Gun_Shotgun') {                         // untextured model: give it gun-metal colours
      let i = 0; g.scene.traverse(o => { if (o.isMesh) { const c = [0x2b2f36, 0x4a3a2c, 0x3c424c, 0x1b1d21][i++ % 4]; o.material = new THREE.MeshStandardMaterial({ color: c, metalness: .7, roughness: .4 }); } });
    }
    return g;
  }));
}
export async function instance(name) {
  const g = await loadModel(name);
  return { root: skClone(g.scene), clips: g.animations };
}
export const preload = names => Promise.all(names.map(loadModel));

const envCache = new WeakMap();
export function envFor(renderer) {
  if (!envCache.has(renderer)) { const pm = new THREE.PMREMGenerator(renderer); envCache.set(renderer, pm.fromScene(new RoomEnvironment(renderer), .04).texture); pm.dispose(); }
  return envCache.get(renderer);
}

// graphics quality (battery): saver / balanced / high
// dpr: starting pixel ratio; dprMin: lowest the dynamic resolution may go; fps: frame-rate cap; aa: MSAA; fx: effect density
export function quality(q) {
  const dev = typeof devicePixelRatio === 'number' ? devicePixelRatio : 1;
  return q === 'saver' ? { dpr: Math.min(dev, 1), dprMin: Math.min(dev, .75), fps: 30, aa: false, fx: .5 }
    : q === 'high' ? { dpr: Math.min(dev, 2), dprMin: Math.min(dev, 1), fps: 60, aa: true, fx: 1 }
    : { dpr: Math.min(dev, 1.5), dprMin: Math.min(dev, .85), fps: 60, aa: false, fx: .8 };
}

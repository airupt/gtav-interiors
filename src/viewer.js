import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { MeshoptDecoder } from 'three/addons/libs/meshopt_decoder.module.js';

export function createViewer(root) {
  const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
  renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  root.append(renderer.domElement);

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0xe9ecef);
  scene.add(new THREE.HemisphereLight(0xffffff, 0x8d8d8d, 2.4));
  const sun = new THREE.DirectionalLight(0xffffff, 1.2);
  sun.position.set(3, 5, 4);
  scene.add(sun);

  const camera = new THREE.PerspectiveCamera(45, 1, 0.05, 5000);
  const controls = new OrbitControls(camera, renderer.domElement);
  controls.enableDamping = true;
  controls.screenSpacePanning = true;

  const loader = new GLTFLoader();
  loader.setMeshoptDecoder(MeshoptDecoder);
  let base = null;
  const layers = new Map();
  let token = 0;

  function resize() {
    const w = root.clientWidth, h = root.clientHeight;
    if (!w || !h) return;
    renderer.setSize(w, h, false);
    camera.aspect = w / h;
    camera.updateProjectionMatrix();
  }
  new ResizeObserver(resize).observe(root);

  renderer.setAnimationLoop(() => {
    controls.update();
    renderer.render(scene, camera);
  });

  function dispose(obj) {
    obj.traverse((o) => {
      if (!o.isMesh) return;
      o.geometry.dispose();
      for (const m of [o.material].flat()) {
        m.map?.dispose();
        m.dispose();
      }
    });
  }

  function prepare(obj) {
    obj.traverse((o) => {
      if (!o.isMesh) return;
      const m = o.material;
      m.side = m.alphaTest > 0 ? THREE.DoubleSide : THREE.FrontSide;
      if (m.map) m.map.anisotropy = renderer.capabilities.getMaxAnisotropy();
    });
    return obj;
  }

  function clearLayers() {
    for (const obj of layers.values()) { scene.remove(obj); dispose(obj); }
    layers.clear();
  }

  return {
    async show(url) {
      const mine = ++token;
      const gltf = await loader.loadAsync(url);
      if (mine !== token) { dispose(gltf.scene); return false; }
      if (base) { scene.remove(base); dispose(base); }
      clearLayers();
      base = prepare(gltf.scene);
      scene.add(base);
      resize();
      const box = new THREE.Box3().setFromObject(base);
      const size = box.getSize(new THREE.Vector3());
      const center = box.getCenter(new THREE.Vector3());
      const radius = Math.max(size.length() / 2, 0.5);
      const vfov = THREE.MathUtils.degToRad(camera.fov);
      const hfov = 2 * Math.atan(Math.tan(vfov / 2) * camera.aspect);
      const dist = radius / Math.sin(Math.min(vfov, hfov) / 2);
      const dir = new THREE.Vector3(0.55, 1.1, 0.8).normalize();
      camera.position.copy(center).addScaledVector(dir, dist);
      camera.near = Math.max(dist / 500, 0.02);
      camera.far = dist * 20;
      camera.updateProjectionMatrix();
      controls.target.copy(center);
      controls.update();
      return true;
    },
    async toggle(key, url, on) {
      const mine = token;
      if (!on) {
        const obj = layers.get(key);
        if (obj) { scene.remove(obj); dispose(obj); layers.delete(key); }
        return;
      }
      if (layers.has(key)) return;
      const gltf = await loader.loadAsync(url);
      if (mine !== token || layers.has(key)) { dispose(gltf.scene); return; }
      layers.set(key, prepare(gltf.scene));
      scene.add(gltf.scene);
    },
  };
}

// 3B başlangıç menüsü: karanlık beton salon, kaidede dönen gerçek silah modelleri (sırayla değişir),
// tepeden ışık huzmesi, havada toz, arkada süzülen keşif drone'u, yavaşça dolaşan kamera.
import * as THREE from 'three';
import { clone as skelClone } from '../vendor/three/utils/SkeletonUtils.js';

const ORDER = ['ak', 'shotgun', 'sniper', 'pistol'];
const NAMES = { ak: 'AK-74M', shotgun: 'REMINGTON 870', sniper: 'KESKİN NİŞANCI', pistol: 'FN 502' };

function concreteTex(base, n = 512, cracks = 18) {
  const c = document.createElement('canvas'); c.width = c.height = n; const x = c.getContext('2d');
  x.fillStyle = base; x.fillRect(0, 0, n, n);
  const d = x.getImageData(0, 0, n, n), p = d.data;
  for (let i = 0; i < p.length; i += 4) { const v = (Math.random() - 0.5) * 26; p[i] += v; p[i + 1] += v; p[i + 2] += v; }
  x.putImageData(d, 0, 0);
  for (let i = 0; i < 40; i++) {             // lekeler
    const g = x.createRadialGradient(Math.random() * n, Math.random() * n, 0, Math.random() * n, Math.random() * n, 30 + Math.random() * 90);
    g.addColorStop(0, `rgba(0,0,0,${0.08 + Math.random() * 0.12})`); g.addColorStop(1, 'rgba(0,0,0,0)'); x.fillStyle = g; x.fillRect(0, 0, n, n);
  }
  x.strokeStyle = 'rgba(0,0,0,.35)'; x.lineWidth = 1;
  for (let i = 0; i < cracks; i++) { x.beginPath(); let px = Math.random() * n, py = Math.random() * n; x.moveTo(px, py); for (let k = 0; k < 7; k++) { px += (Math.random() - 0.5) * 40; py += (Math.random() - 0.5) * 40; x.lineTo(px, py); } x.stroke(); }
  const t = new THREE.CanvasTexture(c); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t;
}

function dotTex() {
  const c = document.createElement('canvas'); c.width = c.height = 64; const x = c.getContext('2d');
  const g = x.createRadialGradient(32, 32, 0, 32, 32, 32); g.addColorStop(0, 'rgba(255,255,255,1)'); g.addColorStop(0.4, 'rgba(255,255,255,.35)'); g.addColorStop(1, 'rgba(255,255,255,0)');
  x.fillStyle = g; x.fillRect(0, 0, 64, 64); return new THREE.CanvasTexture(c);
}

function beamMat() {     // ışık huzmesi: ortada parlak, kenarlara ve aşağı doğru sönen
  return new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, side: THREE.DoubleSide,
    uniforms: { uColor: { value: new THREE.Color(1, 0.92, 0.78) }, uOp: { value: 0.32 } },
    vertexShader: `varying float vY; varying vec3 vN; varying vec3 vV;
      void main(){ vY = uv.y; vec4 mv = modelViewMatrix * vec4(position,1.0); vN = normalize(normalMatrix*normal); vV = normalize(-mv.xyz); gl_Position = projectionMatrix*mv; }`,
    fragmentShader: `uniform vec3 uColor; uniform float uOp; varying float vY; varying vec3 vN; varying vec3 vV;
      void main(){ float edge = pow(abs(dot(vN, vV)), 1.6); float a = edge * smoothstep(0.0, 0.85, vY) * uOp; gl_FragColor = vec4(uColor * a, a); }`,
  });
}

export function createMenu({ renderer, env, getRig, getDrone, onWeapon }) {
  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0x05070a);
  scene.fog = new THREE.FogExp2(0x05070a, 0.085);
  scene.environment = env; scene.environmentIntensity = 0.35;
  const cam = new THREE.PerspectiveCamera(38, 1, 0.05, 40);

  // salon
  const floorTex = concreteTex('#3a3c40'); floorTex.repeat.set(5, 5);
  const floor = new THREE.Mesh(new THREE.PlaneGeometry(30, 30), new THREE.MeshStandardMaterial({ map: floorTex, roughness: 0.92, metalness: 0.05, color: 0x9a9a9a }));
  floor.rotation.x = -Math.PI / 2; floor.receiveShadow = true; scene.add(floor);
  const wallTex = concreteTex('#2c2e32', 512, 30); wallTex.repeat.set(4, 1.5);
  const wallMat = new THREE.MeshStandardMaterial({ map: wallTex, roughness: 0.95, color: 0x8a8a8a });
  const wall = new THREE.Mesh(new THREE.PlaneGeometry(30, 8), wallMat); wall.position.set(0, 4, -5); wall.receiveShadow = true; scene.add(wall);
  for (const x of [-3.2, 3.2, -7, 7]) { const p = new THREE.Mesh(new THREE.BoxGeometry(0.7, 8, 0.7), wallMat); p.position.set(x, 4, -4.4); p.castShadow = p.receiveShadow = true; scene.add(p); }
  for (const x of [-5, 5]) { const l = new THREE.Mesh(new THREE.BoxGeometry(0.9, 0.06, 0.06), new THREE.MeshBasicMaterial({ color: 0xffb060 })); l.position.set(x, 3.4, -4.9); scene.add(l); const pl = new THREE.PointLight(0xffa040, 8, 5, 1.6); pl.position.set(x, 3.2, -4.4); scene.add(pl); }
  // yerde dağınık sandıklar
  const crateMat = new THREE.MeshStandardMaterial({ color: 0x3b3f2e, roughness: 0.8, map: concreteTex('#4a4d38', 256, 6) });
  for (const [x, z, s, r] of [[-2.4, -2.6, 0.7, 0.3], [-1.7, -3.1, 0.5, -0.2], [2.6, -2.9, 0.8, 0.6], [2.2, -1.9, 0.45, 0.1]]) {
    const b = new THREE.Mesh(new THREE.BoxGeometry(s, s, s), crateMat); b.position.set(x, s / 2, z); b.rotation.y = r; b.castShadow = b.receiveShadow = true; scene.add(b);
  }

  // kaide
  const pedMat = new THREE.MeshStandardMaterial({ color: 0x16181c, metalness: 0.75, roughness: 0.32 });
  const ped = new THREE.Mesh(new THREE.CylinderGeometry(0.5, 0.56, 0.9, 64), pedMat); ped.position.y = 0.45; ped.castShadow = ped.receiveShadow = true; scene.add(ped);
  const plateTex = (() => { const c = document.createElement('canvas'); c.width = c.height = 512; const x = c.getContext('2d');
    const g = x.createRadialGradient(256, 256, 20, 256, 256, 256); g.addColorStop(0, '#3a3e44'); g.addColorStop(1, '#141619'); x.fillStyle = g; x.fillRect(0, 0, 512, 512);
    x.strokeStyle = 'rgba(255,255,255,.07)'; x.lineWidth = 2; for (let i = 0; i <= 512; i += 32) { x.beginPath(); x.moveTo(i, 0); x.lineTo(i, 512); x.stroke(); x.beginPath(); x.moveTo(0, i); x.lineTo(512, i); x.stroke(); }
    x.strokeStyle = 'rgba(255,60,47,.55)'; x.lineWidth = 6; x.beginPath(); x.arc(256, 256, 200, 0, 7); x.stroke(); x.lineWidth = 2; x.beginPath(); x.arc(256, 256, 150, 0, 7); x.stroke();
    const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t; })();
  const plate = new THREE.Mesh(new THREE.CircleGeometry(0.49, 64), new THREE.MeshStandardMaterial({ map: plateTex, metalness: 0.8, roughness: 0.28 }));
  plate.rotation.x = -Math.PI / 2; plate.position.y = 0.902; plate.receiveShadow = true; scene.add(plate);
  const ring = new THREE.Mesh(new THREE.TorusGeometry(0.505, 0.012, 8, 96), new THREE.MeshBasicMaterial({ color: 0xff3b2f })); ring.rotation.x = Math.PI / 2; ring.position.y = 0.9; scene.add(ring);
  const ring2 = ring.clone(); ring2.position.y = 0.06; ring2.scale.setScalar(1.11); scene.add(ring2);

  // ışıklar
  scene.add(new THREE.HemisphereLight(0x8a96a8, 0x1a1712, 1.1));
  const spot = new THREE.SpotLight(0xfff0d8, 220, 10, 0.38, 0.5, 1.4); spot.position.set(0, 5.2, 0.4); spot.target.position.set(0, 0.9, 0);
  spot.castShadow = true; spot.shadow.mapSize.set(1024, 1024); spot.shadow.bias = -0.0004; scene.add(spot, spot.target);
  const red = new THREE.PointLight(0xff2a1a, 30, 8, 1.6); red.position.set(-2.6, 1.6, -1.6); scene.add(red);
  const blue = new THREE.PointLight(0x2a6bff, 26, 8, 1.6); blue.position.set(2.8, 1.8, -1.2); scene.add(blue);
  const beam = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.95, 4.3, 48, 1, true), beamMat()); beam.position.set(0, 3.05, 0.2); scene.add(beam);

  // toz
  const N = 700, pos = new Float32Array(N * 3), vel = new Float32Array(N);
  for (let i = 0; i < N; i++) { pos[i * 3] = (Math.random() - 0.5) * 5; pos[i * 3 + 1] = Math.random() * 4; pos[i * 3 + 2] = (Math.random() - 0.5) * 4; vel[i] = 0.02 + Math.random() * 0.05; }
  const dustG = new THREE.BufferGeometry(); dustG.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  const dust = new THREE.Points(dustG, new THREE.PointsMaterial({ map: dotTex(), size: 0.035, transparent: true, opacity: 0.55, depthWrite: false, blending: THREE.AdditiveBlending, color: 0xffe9c8 }));
  scene.add(dust);

  // dönen silah
  const turn = new THREE.Group(); turn.position.y = 1.12; scene.add(turn);
  let cur = null, curKey = '', idx = 0, nextAt = 0, swapT = 1;
  const holders = {};
  function holderFor(k) {
    if (holders[k]) return holders[k];
    const r = getRig(k); if (!r) return null;
    const c = r.cfg, cl = skelClone(r.root);
    cl.visible = true; cl.position.set(0, 0, 0); cl.rotation.set(0, 0, 0); cl.scale.setScalar(1);
    cl.traverse(o => {
      if (!o.isMesh) return; o.frustumCulled = false;
      const m = o.material, isBody = c.body ? c.body.includes(m.name) : !/arm|hand/i.test(m.name);
      o.visible = !!isBody; if (o.isSprite) o.visible = false; o.castShadow = isBody;
    });
    cl.traverse(o => { if (o.isSprite) o.visible = false; });
    const h = new THREE.Group(), inner = new THREE.Group(); inner.add(cl); h.add(inner);
    scene.add(h); h.updateMatrixWorld(true);
    // silahın uzun eksenini bul (köşeleri örnekleyip ana eksen), yatay x eksenine çevir
    const pts = [], v = new THREE.Vector3();
    cl.traverse(o => { if (!o.isMesh || !o.visible) return; const n = o.geometry.attributes.position.count, step = Math.max(1, Math.floor(n / 1500));
      for (let i = 0; i < n; i += step) { o.getVertexPosition(i, v); pts.push(v.clone().applyMatrix4(o.matrixWorld)); } });
    if (pts.length > 10) {
      const m = new THREE.Vector3(); pts.forEach(q => m.add(q)); m.divideScalar(pts.length);
      let ax = new THREE.Vector3(1, 0.3, 0.2).normalize();
      for (let it = 0; it < 12; it++) { const nx = new THREE.Vector3(); for (const q of pts) { const d = q.clone().sub(m); nx.addScaledVector(d, d.dot(ax)); } ax = nx.normalize(); }
      inner.quaternion.setFromUnitVectors(ax, new THREE.Vector3(1, 0, 0));
      // üst tarafı yukarı: ikinci eksende kütle merkezinin altta kalması (dipçik ve şarjör aşağı)
      h.updateMatrixWorld(true);
    }
    const box = new THREE.Box3(); cl.traverse(o => { if (o.isMesh && o.visible) box.expandByObject(o, true); });
    scene.remove(h);
    const size = box.getSize(new THREE.Vector3()), ctr = box.getCenter(new THREE.Vector3());
    const len = Math.max(size.x, size.y, size.z) || 1, s = (k === 'pistol' ? 0.62 : 1.22) / len;
    inner.scale.setScalar(s); inner.position.copy(ctr).sub(h.position).multiplyScalar(-s);
    // namlu yana baksın: en uzun eksen x olsun
    holders[k] = h; return h;
  }
  function show(k) {
    const h = holderFor(k); if (!h) return false;
    if (cur) turn.remove(cur);
    cur = h; curKey = k; turn.add(h); swapT = 0; onWeapon?.(NAMES[k] || k); return true;
  }

  // drone
  let drone = null, blink = null;
  function ensureDrone() {
    if (drone || !getDrone()) return;
    drone = getDrone().clone(true); drone.scale.multiplyScalar(2.4); drone.position.set(-1.5, 1.75, -1.9); scene.add(drone);
    drone.traverse(o => { if (o.isMesh) o.castShadow = true; });
    blink = new THREE.Sprite(new THREE.SpriteMaterial({ map: dotTex(), color: 0xff2020, blending: THREE.AdditiveBlending, transparent: true, depthWrite: false }));
    blink.scale.setScalar(0.12); drone.add(blink); blink.position.set(0, 0, 0.2 / drone.scale.x);
  }

  let t = 0, shownAny = false;
  function update(dt, aspect) {
    t += dt;
    if (!shownAny || t > nextAt) {
      for (let tries = 0; tries < ORDER.length; tries++) { const k = ORDER[idx++ % ORDER.length]; if (show(k)) { shownAny = true; break; } }
      nextAt = t + 7;
    }
    ensureDrone();
    swapT = Math.min(1, swapT + dt * 1.6);
    const e = 1 - Math.pow(1 - swapT, 3);
    if (cur) { cur.scale.setScalar(0.6 + 0.4 * e); cur.position.y = (1 - e) * -0.25; }
    turn.rotation.y += dt * 0.45;
    turn.position.y = 1.12 + Math.sin(t * 1.3) * 0.015;
    if (drone) { drone.position.y = 1.75 + Math.sin(t * 1.1) * 0.12; drone.position.x = -1.5 + Math.sin(t * 0.37) * 0.3; drone.rotation.y = Math.sin(t * 0.3) * 0.6 + 0.5; drone.rotation.z = Math.sin(t * 1.7) * 0.05; blink.material.opacity = (Math.sin(t * 6) > 0.6) ? 1 : 0.15; }
    const a = dustG.attributes.position.array;
    for (let i = 0; i < N; i++) { a[i * 3 + 1] += vel[i] * dt; a[i * 3] += Math.sin(t * 0.3 + i) * 0.002; if (a[i * 3 + 1] > 4) a[i * 3 + 1] = 0; }
    dustG.attributes.position.needsUpdate = true;
    beam.material.uniforms.uOp.value = 0.3 + Math.sin(t * 2.3) * 0.03 + (Math.random() < 0.01 ? -0.05 : 0);
    // kamera: kaidenin etrafında yavaş yay, hafif el titremesi; yatayda silah solda, dikeyde üstte
    const ang = -0.3 + Math.sin(t * 0.08) * 0.4, R = aspect >= 1 ? 2.05 : 2.9;
    cam.position.set(Math.sin(ang) * R, 1.5 + Math.sin(t * 0.21) * 0.07, Math.cos(ang) * R);
    cam.lookAt(0, 1.08 + Math.sin(t * 0.5) * 0.01, 0);
    cam.rotation.z += Math.sin(t * 1.9) * 0.002;
    cam.aspect = aspect;
    const w = renderer.domElement.width, h = renderer.domElement.height;
    if (aspect >= 1) cam.setViewOffset(w, h, w * 0.18, 0, w, h); else cam.setViewOffset(w, h, 0, h * 0.3, w, h);
    cam.updateProjectionMatrix();
  }
  return { scene, cam, update, current: () => curKey };
}

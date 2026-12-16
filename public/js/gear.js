// Rakibin üstüne giydirilen teçhizat: kask + kar maskesi + gözlük + kulaklık, taktik yelek.
// Parçalar kamera görüntüsündeki vücut noktalarına oturtulur ve kişiyle birlikte döner.
// İleride gerçek 3B modeller gelirse yalnızca buildHead / buildVest değişir.
import * as THREE from 'three';
import { RoundedBoxGeometry } from '../vendor/three/geometries/RoundedBoxGeometry.js';

const D = 5;                       // kameradan uzaklık: silah her zaman teçhizatın önünde kalır
const V = 0.55;                    // bir noktayı "görünüyor" saymak için eşik
const rad = THREE.MathUtils.degToRad, clamp = THREE.MathUtils.clamp;
const M = (color, roughness = 0.85, metalness = 0) => new THREE.MeshStandardMaterial({ color, roughness, metalness });

function camoTexture() {
  const c = document.createElement('canvas'); c.width = c.height = 128; const x = c.getContext('2d');
  x.fillStyle = '#4a5240'; x.fillRect(0, 0, 128, 128);
  const cols = ['#353b2c', '#5d6650', '#2a2f24', '#6b6f55'];
  let s = 7; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647;
  for (let i = 0; i < 46; i++) { x.fillStyle = cols[i % 4]; x.beginPath(); x.ellipse(rnd() * 128, rnd() * 128, 6 + rnd() * 16, 4 + rnd() * 9, rnd() * 3.14, 0, 6.3); x.fill(); }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(2, 2); return t;
}

export function createGear(camera, teamColor = 0x2f7dff) {
  const camo = camoTexture();
  const fabric = new THREE.MeshStandardMaterial({ map: camo, roughness: 0.92 });
  const shell = new THREE.MeshStandardMaterial({ map: camo, roughness: 0.6, metalness: 0.05 });
  const web = M(0x2b3024, 0.88), dark = M(0x15171a, 0.96), rubber = M(0x0c0d0f, 0.65), glass = M(0x0a0d12, 0.08, 0.95), team = M(teamColor, 0.45, 0.15), metal = M(0x23262a, 0.4, 0.8);
  const add = (g, geo, m, x = 0, y = 0, z = 0) => { const o = new THREE.Mesh(geo, m); o.position.set(x, y, z); o.frustumCulled = false; g.add(o); return o; };
  const rbox = (w, h, d, r) => new RoundedBoxGeometry(w, h, d, 3, r);

  /* ---- kafa: birim = kafa yarıçapı, +z yüzün baktığı yön ---- */
  function buildHead() {
    const g = new THREE.Group(); g.rotation.order = 'ZYX';
    add(g, new THREE.SphereGeometry(1, 28, 20), dark, 0, -0.05, 0).scale.set(0.98, 1.16, 1.02);                 // kar maskesi
    add(g, new THREE.CylinderGeometry(0.6, 0.72, 0.9, 20), dark, 0, -1.2, -0.08);                               // boyunluk
    add(g, new THREE.SphereGeometry(1.14, 36, 20, 0, Math.PI * 2, 0, Math.PI * 0.56), shell, 0, 0.12, -0.05).scale.set(1, 1, 1.1);   // kask
    const ring = (r, tube, m, y, sz) => { const o = add(g, new THREE.TorusGeometry(r, tube, 8, 44), m, 0, y, -0.05); o.rotation.x = Math.PI / 2; o.scale.set(1, sz, 1); return o; };
    ring(1.12, 0.05, web, -0.09, 1.1);                                                                           // kask kenarı
    ring(1.135, 0.06, team, 0.2, 1.1);                                                                           // takım bandı
    for (const sx of [-1, 1]) {
      add(g, rbox(0.1, 0.2, 0.72, 0.04), metal, sx * 1.12, 0.02, -0.02);                                         // yan ray
      const cup = add(g, new THREE.CylinderGeometry(0.36, 0.36, 0.24, 20), rubber, sx * 1.06, -0.3, -0.02); cup.rotation.z = Math.PI / 2;   // kulaklık
      add(g, rbox(0.12, 0.5, 0.16, 0.05), web, sx * 0.86, -0.62, 0.42).rotation.z = sx * 0.25;                   // çene kayışı
    }
    ring(1.04, 0.075, rubber, 0.16, 1.03);                                                                       // gözlük kayışı
    add(g, rbox(1.3, 0.54, 0.34, 0.14), rubber, 0, 0.16, 0.84);                                                  // gözlük çerçevesi
    add(g, rbox(1.12, 0.38, 0.34, 0.12), glass, 0, 0.17, 0.89);                                                  // cam
    add(g, rbox(0.3, 0.24, 0.16, 0.05), metal, 0, 0.66, 1.16);                                                   // gece görüş yuvası
    add(g, rbox(0.34, 0.1, 0.5, 0.04), web, 0, 1.2, 0.1);                                                        // üst cırt
    const boom = add(g, new THREE.CylinderGeometry(0.03, 0.03, 0.95, 8), metal, -0.72, -0.5, 0.5);               // mikrofon kolu
    boom.rotation.set(0.9, 0, -0.95);
    add(g, new THREE.SphereGeometry(0.11, 12, 10), rubber, -0.36, -0.62, 0.9);                                   // mikrofon
    return g;
  }

  /* ---- yelek: x birimi = omuz genişliği, y birimi = omuz-kalça arası, +z göğüs ---- */
  function buildVest() {
    const g = new THREE.Group(); g.rotation.order = 'ZYX';
    add(g, rbox(0.94, 0.92, 0.5, 0.1), fabric, 0, -0.03, 0);                                                     // gövde
    add(g, rbox(0.72, 0.5, 0.12, 0.05), web, 0, 0.14, 0.24);                                                     // ön plaka
    add(g, rbox(0.66, 0.56, 0.1, 0.05), web, 0, 0.05, -0.26);                                                    // arka plaka
    for (const sx of [-1, 1]) {
      add(g, rbox(0.2, 0.2, 0.44, 0.06), web, sx * 0.3, 0.5, 0);                                                 // omuz askısı
      add(g, rbox(0.1, 0.5, 0.5, 0.04), web, sx * 0.49, -0.12, 0);                                               // yan kuşak
    }
    add(g, new THREE.CylinderGeometry(0.19, 0.22, 0.14, 18), dark, 0, 0.52, 0);                                  // yaka
    for (const px of [-0.25, 0, 0.25]) {                                                                         // şarjör cepleri
      add(g, rbox(0.21, 0.32, 0.13, 0.03), fabric, px, -0.24, 0.3);
      add(g, rbox(0.21, 0.09, 0.15, 0.03), web, px, -0.1, 0.305);
      add(g, rbox(0.11, 0.1, 0.1, 0.02), metal, px, -0.02, 0.29);
    }
    add(g, rbox(0.22, 0.1, 0.03, 0.01), team, 0.2, 0.3, 0.31);                                                   // takım arması
    add(g, rbox(0.14, 0.3, 0.13, 0.03), rubber, -0.32, 0.24, 0.29);                                              // telsiz
    add(g, new THREE.CylinderGeometry(0.012, 0.012, 0.4, 6), rubber, -0.36, 0.56, 0.3);                          // anten
    add(g, rbox(1.0, 0.11, 0.54, 0.04), web, 0, -0.52, 0);                                                       // kemer
    add(g, rbox(0.16, 0.13, 0.05, 0.02), metal, 0, -0.52, 0.28);                                                 // toka
    return g;
  }

  const head = buildHead(), vest = buildVest();
  const parts = [head, vest].map(g => { g.visible = false; camera.add(g); return { g, pos: new THREE.Vector3(), scl: new THREE.Vector3(1, 1, 1), q: new THREE.Quaternion(), seen: 0, fresh: true }; });
  const e = new THREE.Euler(0, 0, 0, 'ZYX');
  const mid = (a, b) => ({ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2, z: (a.z + b.z) / 2, v: Math.min(a.v, b.v) });
  const dist = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);

  function place(part, cx, cy, sx, sy, sz, pitch, yaw, roll, k, now) {
    part.pos.set((cx - innerWidth / 2) * k, -(cy - innerHeight / 2) * k, -D);
    part.scl.set(sx * k, sy * k, sz * k);
    part.q.setFromEuler(e.set(pitch, yaw, roll));
    part.seen = now;
  }

  /** p: ekran pikseline çevrilmiş 33 vücut noktası ({x,y,z,v}); yoksa null */
  function update(p, dt) {
    const now = performance.now(), k = 2 * Math.tan(rad(camera.fov / 2)) * D / innerHeight;   // 1 piksel = k birim
    if (p) {
      const sh = mid(p[11], p[12]), hip = mid(p[23], p[24]);
      const sw = dist(p[11], p[12]), th = hip.v > V ? dist(sh, hip) : sw * 1.45, ref = Math.max(sw, th * 0.6, 12);
      const bodyYaw = Math.atan2(p[11].z - p[12].z, p[11].x - p[12].x);
      // kafa
      const earsOk = p[7].v > V && p[8].v > V;
      if (p[0].v > V || earsOk) {
        const c = earsOk ? mid(p[7], p[8]) : p[0], ed = earsOk ? dist(p[7], p[8]) : 0;
        // kafa boyu: kişi yan dönünce kulak arası daralır; göz-ağız ve burun-kulak mesafesi dönüşten etkilenmez
        const eyeM = mid(p[2], p[5]), mouthM = mid(p[9], p[10]);
        const face = eyeM.v > V && mouthM.v > V ? dist(eyeM, mouthM) * 1.55 : 0;
        const side = earsOk ? Math.max(dist(p[0], p[7]), dist(p[0], p[8])) * 0.8 : 0;
        const r = Math.max(ed * 0.56, face, side, ref * 0.215);
        let yaw = bodyYaw, roll = 0, pitch = 0;
        if (earsOk && ed > 4) {
          yaw = Math.atan(((p[0].x - c.x) / (ed / 2)) * 0.8);
          if (Math.abs(bodyYaw) > 1.9) yaw = bodyYaw;                                   // sırtı dönükse gövdeyi izle
          roll = -Math.atan2(p[7].y - p[8].y, p[7].x - p[8].x);
          if (Math.abs(roll) > 1.57) roll -= Math.sign(roll) * Math.PI;
          pitch = clamp(((p[0].y - c.y) / r - 0.25) * 0.8, -0.55, 0.6);
        }
        place(parts[0], c.x, c.y, r, r, r, pitch, yaw, roll, k, now);
      }
      // gövde
      if (sh.v > V) {
        const w = Math.max(sw * 1.08, ref * 0.8), h = th * 0.8;
        const ax = hip.v > V ? hip.x - sh.x : 0, ay = hip.v > V ? hip.y - sh.y : th;
        const roll = -Math.atan2(ay, ax) - Math.PI / 2 + Math.PI;                       // omurga yönü
        place(parts[1], sh.x + ax * 0.4, sh.y + ay * 0.4, w, h, w, 0, bodyYaw, Math.atan2(Math.sin(roll), Math.cos(roll)), k, now);
      }
    }
    const a = 1 - Math.exp(-dt * 20);
    for (const part of parts) {
      const on = p && now - part.seen < 280;
      if (!on) { part.g.visible = false; part.fresh = true; continue; }
      if (part.fresh) { part.g.position.copy(part.pos); part.g.scale.copy(part.scl); part.g.quaternion.copy(part.q); part.fresh = false; }
      else { part.g.position.lerp(part.pos, a); part.g.scale.lerp(part.scl, a); part.g.quaternion.slerp(part.q, a); }
      part.g.visible = true;
    }
  }
  return { update, setTeamColor: c => team.color.set(c) };
}

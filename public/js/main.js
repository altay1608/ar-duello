import * as THREE from 'three';
import { GLTFLoader } from '../vendor/three/loaders/GLTFLoader.js';
import { RoomEnvironment } from '../vendor/three/environments/RoomEnvironment.js';
import { createMenu } from './menu3d.js';
import { createGear } from './gear.js';

const $ = id => document.getElementById(id);
const qs = new URLSearchParams(location.search);
const DEBUG = qs.has('debug');
const video = $('cam');
const rad = THREE.MathUtils.degToRad, clamp = THREE.MathUtils.clamp;

/* ================= ayarlar ve durum ================= */
const WEAPONS = await (await fetch('weapons.json')).json();
const WKEYS = Object.keys(WEAPONS).filter(k => !WEAPONS[k].hidden);   // bomba seçilebilir silah değil
const BOT = { playerHp: 500, enemyHp: 500, respawn: 3000 };
const ONLINE_WS = 'wss://ar.89-28-202-112.sslip.io/ws';   // mağaza uygulaması odalar için bu sunucuya bağlanır
const MODE_NAMES = { timed: 'SÜRELİ · 3 DAKİKA', onelife: 'TEK CAN', hunt: 'SAKLAMBAÇ' };

const S = {
  running: false, paused: false, dead: false, net: false, mode: 'solo', phase: 'fight', role: null,
  maxHp: 500, hp: 500, ehp: 500, emax: 500, eAlive: true, kills: 0, eKills: 0, shots: 0, hits: 0, time: 0, left: 0, dmgOut: 0, dmgIn: 0, heads: 0, best: 0, bestStreak: 0,
  w: 'ak', inv: {}, firing: false, aiming: false, reloading: false, swap: 0, lastShot: 0, bloom: 0, ads: 0, kick: 0,
  enemyDownUntil: 0, lm: null, lmAt: 0, botNext: 0, away: false, darkSince: 0, crate: null, crateNext: 0,
  score: 0, wave: 0, waveLeft: 0, lean: 0, nades: 2, flashes: 2, me: 0, foe: '', foeLvl: 0, forceZone: null, xp: 0, streak: 0, relStart: 0, relDur: 1,
};
const W = () => WEAPONS[S.w], A = () => S.inv[S.w];
function resetInv() { for (const k of WKEYS) S.inv[k] = { ammo: WEAPONS[k].mag, mags: WEAPONS[k].mags }; }
resetInv();

/* ================= profil: seviye, rütbe, kaplama (cihazda saklanır) ================= */
const RANKS = ['ACEMİ', 'NİŞANCI', 'AVCI', 'KESKİN GÖZ', 'USTA', 'EFSANE'];
const SKINS = [
  { id: 'std', name: 'STANDART', lvl: 1, css: '#2b2b2b' },
  { id: 'desert', name: 'ÇÖL', lvl: 3, color: '#c9a66b', metal: 0.3, rough: 0.72, css: '#c9a66b' },
  { id: 'forest', name: 'ORMAN', lvl: 5, color: '#5f7a45', metal: 0.3, rough: 0.72, css: '#5f7a45' },
  { id: 'arctic', name: 'KUTUP', lvl: 8, color: '#e8eef2', metal: 0.25, rough: 0.55, css: '#e8eef2' },
  { id: 'crimson', name: 'KIZIL', lvl: 11, color: '#b3202a', metal: 0.6, rough: 0.38, css: '#b3202a' },
  { id: 'gold', name: 'ALTIN', lvl: 15, color: '#ffc93c', metal: 1, rough: 0.2, css: '#ffc93c' },
];
const XP = { hit: 5, head: 15, kill: 100, botKill: 40, crate: 20, match: 50, win: 250 };
const xpTotal = n => 150 * n * (n + 1);                       // n seviyeyi bitirmek için gereken toplam XP
const levelOf = xp => { let l = 1; while (xp >= xpTotal(l)) l++; return l; };
const rankOf = l => RANKS[Math.min(RANKS.length - 1, Math.floor((l - 1) / 4))];
const P = { xp: 0, skin: 'std', matches: 0, wins: 0, kills: 0, shots: 0, hits: 0 };
try { Object.assign(P, JSON.parse(localStorage.getItem('ard_profile') || '{}')); } catch (_) {}
const saveP = () => { try { localStorage.setItem('ard_profile', JSON.stringify(P)); } catch (_) {} };
const xpLast = {};
function addXp(n, label) {
  S.xp += n; if (!label) return;
  const now = performance.now(); if (now - (xpLast[label] || 0) < 450) return; xpLast[label] = now;   // seri atışta ekranı doldurmasın
  const e = document.createElement('div'); e.className = 'xp'; e.textContent = `+${n} ${label}`; $('xpp').prepend(e); setTimeout(() => e.remove(), 1300);
}
function feed(who, whom, how, bad) {
  const e = document.createElement('div'); e.className = 'fd' + (bad ? ' bad' : '');
  const a = document.createElement('b'); a.textContent = who; const m = document.createElement('span'); m.textContent = how ? ` ▸ ${how} ▸ ` : ' ▸ '; const c = document.createElement('span'); c.textContent = whom;
  e.append(a, m, c); $('feed').prepend(e); setTimeout(() => e.remove(), 3200);
}
const STREAK = ['', 'RAKİP ELENDİ', 'ÇİFTE ELEME', 'ÜÇLEME', 'DÖRTLEME', 'DURDURULAMAZ'];
const streakText = () => STREAK[Math.min(S.streak, STREAK.length - 1)];

/* ================= titreşim =================
   Mağaza uygulamasında telefonun kendi titreşim motoru, Android tarayıcıda vibrate,
   iPhone tarayıcısında (titreşim desteği olmadığı için) anahtar düğmesi tıkı kullanılır. */
let hapLabel = null;
function buzz(power = 1) {
  if (P.vib === false) return;
  try {
    const H = window.Capacitor?.isNativePlatform?.() ? window.Capacitor.Plugins?.Haptics : null;
    if (H) { H.impact({ style: power >= 2 ? 'HEAVY' : power >= 1 ? 'MEDIUM' : 'LIGHT' }); return; }
    if (navigator.vibrate) { navigator.vibrate(Math.round(14 * power)); return; }
    if (!hapLabel) {
      hapLabel = document.createElement('label'); hapLabel.style.cssText = 'position:fixed;left:-200px;top:-200px;opacity:0;pointer-events:none';
      const i = document.createElement('input'); i.type = 'checkbox'; i.setAttribute('switch', ''); hapLabel.appendChild(i); document.body.appendChild(hapLabel);
    }
    hapLabel.click();
  } catch (_) {}
}

/* ================= ses ================= */
let AC = null, OUT = null; const BUF = {}, rawSnd = {};
const SND = { zap: 'assets/enemy_attack.mp3', reload: 'assets/weapon_change.mp3', hurt: 'assets/enemy_hurt.mp3', down: 'assets/enemy_destroy.mp3',
  shot_ak: 'assets/shot_ak.mp3', shot_pistol: 'assets/shot_pistol.mp3', shot_shotgun: 'assets/shot_shotgun.mp3', shot_sniper: 'assets/shot_sniper.mp3',
  explosion: 'assets/explosion.mp3', flashbang: 'assets/flashbang.mp3', reload_mag: 'assets/reload_mag.mp3', rack: 'assets/rack.mp3', bolt: 'assets/bolt.mp3',
  nade_bounce: 'assets/nade_bounce.mp3', body_hit: 'assets/body_hit.mp3', shell_in: 'assets/shell_in.mp3' };   // gerçek silah kayıtları
const sndReady = Promise.all(Object.entries(SND).map(async ([k, u]) => { rawSnd[k] = await (await fetch(u)).arrayBuffer(); }));
async function initAudio() {
  if (AC) { AC.resume(); return; }
  AC = new (window.AudioContext || window.webkitAudioContext)(); OUT = AC.createGain(); OUT.gain.value = P.vol ?? 1; OUT.connect(AC.destination);
  await sndReady;
  await Promise.all(Object.keys(rawSnd).map(k => new Promise(res => AC.decodeAudioData(rawSnd[k].slice(0), b => { BUF[k] = b; res(); }, () => res()))));
}
function play(name, { gain = 1, rate = 1, lp = 0, at = 0 } = {}) {
  if (!AC || !BUF[name]) return;
  const s = AC.createBufferSource(); s.buffer = BUF[name]; s.playbackRate.value = rate;
  const g = AC.createGain(); g.gain.value = gain; let node = s;
  if (lp) { const f = AC.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = lp; node.connect(f); node = f; }
  node.connect(g); g.connect(OUT); s.start(AC.currentTime + at);
}
function tone(freq, dur, { type = 'sine', gain = 0.2, to = 0, at = 0 } = {}) {
  if (!AC) return;
  const o = AC.createOscillator(), g = AC.createGain(), t = AC.currentTime + at;
  o.type = type; o.frequency.setValueAtTime(freq, t);
  if (to) o.frequency.exponentialRampToValueAtTime(to, t + dur);
  g.gain.setValueAtTime(gain, t); g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  o.connect(g); g.connect(OUT); o.start(t); o.stop(t + dur + 0.02);
}
function noise(dur, { gain = 0.3, lp = 900, at = 0 } = {}) {
  if (!AC) return;
  const n = Math.floor(AC.sampleRate * dur), b = AC.createBuffer(1, n, AC.sampleRate), d = b.getChannelData(0);
  for (let i = 0; i < n; i++) d[i] = (Math.random() * 2 - 1) * (1 - i / n) ** 2;
  const s = AC.createBufferSource(); s.buffer = b;
  const f = AC.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = lp;
  const g = AC.createGain(); g.gain.value = gain;
  s.connect(f); f.connect(g); g.connect(OUT); s.start(AC.currentTime + at);
}
const SHOT_VOL = { ak: 0.9, pistol: 0.9, shotgun: 1, sniper: 1 };
const sfx = {
  /* ateş sesi kodla üretilir (hazır ses dosyası yok): keskin çatırtı + gövde + alçak vuruş + yankı */
  shot(k, g = 1) {
    if (BUF['shot_' + k]) {                                // gerçek kayıt varsa onu çal; rakibin atışı kısık ve boğuk gelir
      play('shot_' + k, { gain: (SHOT_VOL[k] || 1) * g, rate: 0.97 + Math.random() * 0.06, lp: g < 1 ? 2200 : 0 });
      if (g === 1 && (k === 'shotgun' || k === 'sniper')) sfx.rack(k === 'shotgun' ? 0.32 : 0.45, k);
      return;
    }
    const w = WEAPONS[k], big = k === 'shotgun' ? 1.5 : k === 'sniper' ? 1.7 : k === 'pistol' ? 0.75 : 1, r = 0.95 + Math.random() * 0.1;
    noise(0.03, { gain: 0.9 * g, lp: 9000 });                                             // çatırtı
    noise(0.14 * big, { gain: 0.7 * g * Math.min(1.3, big), lp: (k === 'pistol' ? 2600 : 1500) * r });   // gövde
    tone(170 * r / big, 0.12 * big, { gain: 0.5 * g, to: 45 });                           // alçak vuruş
    noise(0.32 * big, { gain: 0.16 * g * big, lp: 520, at: 0.03 });                       // oda yankısı
    if (g === 1 && (k === 'shotgun' || k === 'sniper')) sfx.rack(k === 'shotgun' ? 0.32 : 0.45, k);
  },
  rack(at = 0, k = '') { const n = k === 'sniper' ? 'bolt' : 'rack'; if (BUF[n]) { play(n, { gain: 0.9, at }); return; } noise(0.05, { gain: 0.3, lp: 3000, at }); tone(240, 0.06, { type: 'square', gain: 0.07, at }); noise(0.05, { gain: 0.25, lp: 2500, at: at + 0.12 }); },
  dry() { tone(1800, 0.03, { type: 'square', gain: 0.08 }); noise(0.04, { gain: 0.15, lp: 4000 }); },
  hit() { tone(1250, 0.06, { type: 'triangle', gain: 0.22, to: 900 }); noise(0.04, { gain: 0.25, lp: 2400 }); },
  head() { tone(2100, 0.16, { type: 'triangle', gain: 0.24, to: 1500 }); tone(3150, 0.12, { gain: 0.1 }); tone(4200, 0.2, { gain: 0.05, at: 0.03 }); },
  reload(k = '', dur = 2) {                            // şarjör sesi; pompalıda fişekler tek tek sürülür
    if (k === 'shotgun' && BUF.shell_in) { for (let i = 0; i < 4; i++) play('shell_in', { gain: 0.8, at: 0.25 + i * (dur - 0.7) / 4, rate: 0.95 + Math.random() * 0.1 }); return; }
    BUF.reload_mag ? play('reload_mag', { gain: 0.9, rate: clamp(1.54 / Math.max(0.8, dur - 0.3), 0.8, 1.3) }) : play('reload', { gain: 0.9 });
  },
  swap() { play('reload', { gain: 0.6, rate: 1.4 }); },
  down() { play('down', { gain: 0.8 }); },
  incoming(k = 'ak') { sfx.shot(k, 0.3); },
  hurt() { noise(0.22, { gain: 0.8, lp: 520 }); tone(110, 0.25, { gain: 0.5, to: 50 }); },
  good() { tone(880, 0.08, { gain: 0.14 }); tone(1320, 0.12, { gain: 0.14, at: 0.08 }); },
  beat() { tone(62, 0.12, { gain: 0.5, to: 40 }); tone(58, 0.14, { gain: 0.4, to: 38, at: 0.22 }); },
  count() { tone(660, 0.1, { gain: 0.15 }); },
  go() { tone(990, 0.3, { gain: 0.18 }); },
};

/* ================= 3B sahne ================= */
const renderer = new THREE.WebGLRenderer({ canvas: $('gl'), alpha: true, antialias: true, powerPreference: 'high-performance' });
renderer.setClearColor(0x000000, 0); renderer.toneMapping = THREE.ACESFilmicToneMapping;
const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(50, 1, 0.01, 60); scene.add(camera);
const hemi = new THREE.HemisphereLight(0xffffff, 0x6b6257, 2.2);
const sun = new THREE.DirectionalLight(0xffffff, 2.4); sun.position.set(0.6, 1.2, 0.8); scene.add(hemi, sun);
// metal yüzeylerin (özellikle kaplamaların) parlaması için yansıma ortamı
scene.environment = new THREE.PMREMGenerator(renderer).fromScene(new RoomEnvironment(), 0.04).texture; scene.environmentIntensity = 0.7;
const muzzleLight = new THREE.PointLight(0xffb060, 0, 3); camera.add(muzzleLight); muzzleLight.position.set(0.08, -0.05, -0.5);
const gunPivot = new THREE.Group(); camera.add(gunPivot);
const ADS = { x: -0.055, y: 0.0225, z: 0, rx: -0.087, ry: -0.087, fov: 9 };   // seçili silahın nişan konumu (showRig doldurur)
/* her silahın kendi modeli: ölçek, duruş, animasyon adları, namlu ucu, nişan konumu */
const GUNS = {
  ak:      { file: 'ak74.glb',    s: 0.5, p: [0.04, -0.225, -0.02], r: [0, 180, 0], clips: { idle: 'AK_Idle', fire: 'AK_Shot', reload: 'AK_Reload', draw: 'AK_Draw' }, flash: [-0.09, 0.27, 1.2], fk: 0.1, body: ['ak74m'],
             ads: { x: -0.085, y: 0.036, z: -0.14, rx: 0, ry: 0, fov: 9 } },
  pistol:  { file: 'pistol.glb',  s: 1, p: [0.03, -0.17, -0.04], r: [0, 180, 0], clips: { idle: 'FN_Walk', idleRate: 0.2, fire: 'FN_Shot', reload: 'FN_Reload' }, flash: [-0.065, 0.105, 0.47], fk: 0.04, body: ['material'], fit: true,
             ads: { x: -0.095, y: 0.024, z: -0.02, rx: 0, ry: 0, fov: 5 } },
  shotgun: { file: 'shotgun.glb', s: 1, p: [0.05, -0.23, -0.04], r: [0, 180, 0], clips: { idle: 'SG_FPS_Idle', fire: 'SG_FPS_Shot', reload: 'SG_FPS_Reload' }, flash: [-0.055, 0.165, 0.98], fk: 0.06, body: ['remington'], fit: true,
             ads: { x: -0.11, y: 0.02, z: 0, rx: 0, ry: 0, fov: 7 } },
  sniper:  { file: 'sniper2.glb', s: 1, p: [0.07, -0.27, -0.1], r: [0, 180, 0], clips: { idle: 'SRifle_Idle', fire: 'SRifle_Shot_nosight', reload: 'SRifle_Reload' }, flash: [-0.06, 0.19, 1.22], fk: 0.05, body: ['awp_body', 'awp_glass', 'awp_scope', 'awp_lens'], fit: true,
             ads: { x: -0.14, y: 0.06, z: 0.05, rx: 0, ry: 0, fov: 9 } },
};
const PORT = { x: 0.03, y: -0.075, z: -0.2 };            // dikey tutuşta silah hedefi kapatmasın
let gun = null, mixer = null, flash = null, act = {}, rigKey = ''; const rigs = {}, gunMats = [], skinCache = {};
function skinTex(orig, sk) {
  const ck = sk.id + orig.uuid; if (skinCache[ck]) return skinCache[ck];
  const img = orig.image, c = document.createElement('canvas'); c.width = img.width; c.height = img.height; const x = c.getContext('2d');
  x.drawImage(img, 0, 0); x.globalAlpha = 0.72; x.fillStyle = sk.color; x.fillRect(0, 0, c.width, c.height);       // boya
  x.globalAlpha = 0.6; x.globalCompositeOperation = 'overlay'; x.drawImage(img, 0, 0);                              // çizik ve detaylar geri gelsin
  const t = new THREE.CanvasTexture(c); t.flipY = orig.flipY; t.colorSpace = orig.colorSpace; t.wrapS = orig.wrapS; t.wrapT = orig.wrapT; t.channel = orig.channel; t.anisotropy = 4;
  return (skinCache[ck] = t);
}
function applySkin(id) {
  const sk = SKINS.find(k => k.id === id) || SKINS[0];
  for (const m of gunMats) {
    const o = m.userData.orig;
    if (!sk.color) { m.map = o.map; m.metalness = o.metal; m.roughness = o.rough; }
    else { m.map = skinTex(o.map, sk); m.metalness = sk.metal; m.roughness = sk.rough; }
    m.needsUpdate = true;
  }
}

function flashTexture() {
  const c = document.createElement('canvas'); c.width = c.height = 128; const x = c.getContext('2d'); x.translate(64, 64);
  const g = x.createRadialGradient(0, 0, 2, 0, 0, 62);
  g.addColorStop(0, 'rgba(255,255,235,1)'); g.addColorStop(0.25, 'rgba(255,215,120,.9)'); g.addColorStop(0.6, 'rgba(255,140,40,.35)'); g.addColorStop(1, 'rgba(255,90,0,0)');
  x.fillStyle = g;
  for (let i = 0; i < 5; i++) { x.rotate(Math.PI * 0.4); x.beginPath(); x.moveTo(0, -5); x.lineTo(40 + (i % 2) * 22, 0); x.lineTo(0, 5); x.closePath(); x.fill(); }
  x.globalAlpha = 0.9; x.beginPath(); x.arc(0, 0, 34, 0, 7); x.fill();
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}
function loadRig(k) {
  const c = GUNS[k];
  return new Promise((res, rej) => new GLTFLoader().load('assets/' + c.file, g => {
    const root = g.scene; root.scale.setScalar(c.s); root.position.set(...c.p); root.rotation.set(rad(c.r[0]), rad(c.r[1]), rad(c.r[2])); root.visible = false;
    root.traverse(o => {
      if (!o.isMesh) return; o.frustumCulled = false;
      const m = o.material, isBody = c.body ? c.body.includes(m.name) : !/arm|hand/i.test(m.name);   // kol ve el dışındaki malzeme silahın kendisi
      if (m && m.map && isBody && !gunMats.includes(m)) { m.userData.orig = { map: m.map, metal: m.metalness, rough: m.roughness }; gunMats.push(m); }
    });
    gunPivot.add(root);
    const mx = new THREE.AnimationMixer(root), a = {}, find = n => n && g.animations.find(x => x.name === n || x.name.endsWith('|' + n));
    for (const n of ['idle', 'fire', 'reload', 'draw']) { const clip = find(c.clips[n]); if (clip) a[n] = mx.clipAction(clip); }
    if (a.idle) { a.idle.timeScale = c.clips.idleRate || 1; a.idle.play(); }
    for (const n of ['fire', 'reload', 'draw']) if (a[n]) a[n].setLoop(THREE.LoopOnce, 1);
    const fl = new THREE.Sprite(new THREE.SpriteMaterial({ map: flashTexture(), blending: THREE.AdditiveBlending, depthTest: false, transparent: true }));
    fl.position.set(...c.flash); fl.scale.setScalar(2 * c.fk); fl.visible = false; fl.renderOrder = 5; root.add(fl);
    rigs[k] = { root, mixer: mx, act: a, flash: fl, cfg: c }; applySkin(P.skin); res();
  }, undefined, rej));
}
function showRig(k) {                                    // elde görünen silahı değiştir
  const r = rigs[k] || rigs.ak; if (!r) return;
  for (const q in rigs) rigs[q].root.visible = rigs[q] === r;
  gun = r.root; mixer = r.mixer; act = r.act; flash = r.flash; rigKey = rigs[k] ? k : 'ak'; Object.assign(ADS, r.cfg.ads);
  for (const n of ['fire', 'reload']) act[n]?.stop();
  act.draw?.reset().play();
}
const gunReady = loadRig('ak').then(() => showRig('ak'));
/* 3B başlangıç menüsü (oyun dışındayken arkada) */
const menu3d = createMenu({ renderer, env: scene.environment, getRig: k => rigs[k], getDrone: () => droneProto, onWeapon: n => { const e = $('menuGun'); if (e) e.innerHTML = '<small>SİLAH</small>' + n; } });
const menuOn = () => !S.running && $('armory').hidden && $('hud').hidden;
for (const k of ['pistol', 'shotgun', 'sniper']) loadRig(k).catch(e => console.warn('silah modeli yüklenemedi', k, e));

/* kovanlar */
const shellGeo = new THREE.CylinderGeometry(0.0022, 0.0022, 0.011, 8), shellMat = new THREE.MeshStandardMaterial({ color: 0xc9a24a, metalness: 0.9, roughness: 0.35 });
const shells = Array.from({ length: 14 }, () => { const m = new THREE.Mesh(shellGeo, shellMat); m.visible = false; m.userData = { v: new THREE.Vector3(), life: 0, spin: new THREE.Vector3() }; camera.add(m); return m; });
let shellI = 0;
function ejectShell() {
  const m = shells[shellI++ % shells.length], u = m.userData;
  m.position.set(0.075 - 0.05 * S.ads, -0.05 + 0.02 * S.ads, -0.26); m.visible = true; u.life = 0.55;
  u.v.set(0.55 + Math.random() * 0.35, 0.45 + Math.random() * 0.3, (Math.random() - 0.5) * 0.3);
  u.spin.set(Math.random() * 30, Math.random() * 30, Math.random() * 30);
}
/* mermi izi */
const tracerGeo = new THREE.CylinderGeometry(0.004, 0.0015, 1, 6); tracerGeo.translate(0, 0.5, 0);
const tracers = Array.from({ length: 6 }, () => { const m = new THREE.Mesh(tracerGeo, new THREE.MeshBasicMaterial({ color: 0xffe2a0, transparent: true, blending: THREE.AdditiveBlending, depthTest: false })); m.visible = false; m.userData.life = 0; camera.add(m); return m; });
let tracerI = 0; const _a = new THREE.Vector3(), _b = new THREE.Vector3(), _up = new THREE.Vector3(0, 1, 0);
function tracer(pt) {
  if (!flash) return;
  const m = tracers[tracerI++ % tracers.length], th = Math.tan(rad(camera.fov / 2));
  flash.getWorldPosition(_a); camera.worldToLocal(_a);
  _b.set((pt.x / innerWidth * 2 - 1) * th * camera.aspect, -(pt.y / innerHeight * 2 - 1) * th, -1).multiplyScalar(14);
  const d = _b.clone().sub(_a), len = d.length();
  m.position.copy(_a); m.quaternion.setFromUnitVectors(_up, d.normalize()); m.scale.set(1, len, 1);
  m.visible = true; m.userData.life = 0.07; m.material.opacity = 0.9;
}
function fxUpdate(dt) {
  for (const m of shells) if (m.visible) { const u = m.userData; u.life -= dt; if (u.life <= 0) { m.visible = false; continue; } u.v.y -= 3.2 * dt; m.position.addScaledVector(u.v, dt * 0.3); m.rotation.x += u.spin.x * dt; m.rotation.z += u.spin.z * dt; }
  for (const m of tracers) if (m.visible) { m.userData.life -= dt; m.material.opacity = Math.max(0, m.userData.life / 0.07) * 0.9; if (m.userData.life <= 0) m.visible = false; }
}

/* ================= jiroskop: silah salınımı + kutuların yeri ================= */
const devQ = new THREE.Quaternion(), prevQ = new THREE.Quaternion(), dQ = new THREE.Quaternion(); let gyro = false;
const _e = new THREE.Euler(), _q0 = new THREE.Quaternion(), _q1 = new THREE.Quaternion(-Math.sqrt(0.5), 0, 0, Math.sqrt(0.5)), _z = new THREE.Vector3(0, 0, 1);
function onOrient(e) {
  if (e.alpha == null) return; gyro = true;
  _e.set(rad(e.beta), rad(e.alpha), -rad(e.gamma), 'YXZ'); devQ.setFromEuler(_e); devQ.multiply(_q1);
  devQ.multiply(_q0.setFromAxisAngle(_z, -rad(screen.orientation?.angle ?? window.orientation ?? 0)));
}
async function initGyro() {
  try {
    const asks = [];                                       // iOS: iki izin de dokunuş anında istenmeli
    if (typeof DeviceOrientationEvent !== 'undefined' && DeviceOrientationEvent.requestPermission) asks.push(DeviceOrientationEvent.requestPermission());
    if (typeof DeviceMotionEvent !== 'undefined' && DeviceMotionEvent.requestPermission) asks.push(DeviceMotionEvent.requestPermission());
    if ((await Promise.all(asks)).some(r => r !== 'granted')) return;
  } catch (_) { return; }
  addEventListener('deviceorientation', onOrient); addEventListener('devicemotion', onMotion);
}
/* adım sayar: yürürken telefon her adımda hafifçe sarsılır */
let gAvg = 9.8, stepAt = 0, stepArmed = true;
function onMotion(e) {
  const a = e.accelerationIncludingGravity; if (!a || a.x == null) return;
  const m = Math.hypot(a.x, a.y, a.z); gAvg += (m - gAvg) * 0.08; const d = m - gAvg, now = performance.now();
  if (d > 1.3 && stepArmed && now - stepAt > 300) { stepAt = now; stepArmed = false; onStep(); }
  if (d < 0.3) stepArmed = true;
}
const world = new THREE.Group(); camera.add(world);
const gear = createGear(camera);                          // rakibin üstündeki kask, maske, yelek
const gearOn = qs.get('kostum') === '1';               // deneysel, varsayılan kapalı
const sway = { x: 0, y: 0 }, _lr = new THREE.Vector3();
/* geri tepme yayı: atışta namlu kalkar, silah geri gelir, yana yatar; yay toparlar */
const RS = { rx: 0, ry: 0, rz: 0, px: 0, py: 0, pz: 0, vrx: 0, vry: 0, vrz: 0, vpx: 0, vpy: 0, vpz: 0 };
function rsStep(dt) {
  dt = Math.min(dt, 0.05);
  for (const k of ['rx', 'ry', 'rz', 'px', 'py', 'pz']) { const v = 'v' + k; RS[v] += (-RS[k] * 140 - RS[v] * 15) * dt; RS[k] += RS[v] * dt; }
}
const rnd = (a, b) => a + Math.random() * (b - a);
let lowT = 0;          // aşağı bakınca silahı indirme (0..1)
const aim = { x: 0, y: 0, roll: 0 };   // artı işaretinin kayması (px) ve dönmesi (rad)
/* oyuncunun gölgesi: görünmez vücut + silah, tahmini zemine gölge düşürür (aşağı bakınca görünür) */
renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFSoftShadowMap;
const EYE = 1.45;
const shadowSun = new THREE.DirectionalLight(0xffffff, 0.0001); shadowSun.castShadow = true;
shadowSun.shadow.mapSize.set(1024, 1024); Object.assign(shadowSun.shadow.camera, { left: -2.5, right: 2.5, top: 2.5, bottom: -2.5, near: 0.1, far: 10 });
shadowSun.shadow.bias = -0.002; shadowSun.shadow.radius = 4;
world.add(shadowSun, shadowSun.target);
const floorShadow = new THREE.Mesh(new THREE.PlaneGeometry(12, 12), new THREE.ShadowMaterial({ opacity: 0.42 }));
floorShadow.rotation.x = -Math.PI / 2; floorShadow.position.y = -EYE; floorShadow.receiveShadow = true; world.add(floorShadow);
const bodyShadow = new THREE.Group(); world.add(bodyShadow);
const ghost = new THREE.MeshBasicMaterial({ colorWrite: false, depthWrite: false });
function ghostPart(geo, parent, x, y, z, sx = 1, sy = 1, sz = 1) { const m = new THREE.Mesh(geo, ghost); m.position.set(x, y, z); m.scale.set(sx, sy, sz); m.castShadow = true; parent.add(m); return m; }
const capG = new THREE.CapsuleGeometry(0.5, 1, 4, 8), sphG = new THREE.SphereGeometry(0.5, 12, 8), boxG = new THREE.BoxGeometry(1, 1, 1);
ghostPart(sphG, bodyShadow, 0, 0.02, 0.06, 0.23, 0.25, 0.23);                 // kafa
ghostPart(capG, bodyShadow, 0, -0.33, 0.05, 0.42, 0.22, 0.24);                // gövde
ghostPart(capG, bodyShadow, 0, -0.62, 0.05, 0.34, 0.12, 0.22);                // bel
const legs = [-0.1, 0.1].map(x => { const hip = new THREE.Group(); hip.position.set(x, -0.7, 0.05); bodyShadow.add(hip); ghostPart(capG, hip, 0, -0.38, 0, 0.15, 0.5, 0.15); return hip; });
const armsG = new THREE.Group(); armsG.position.set(0, -0.25, 0.02); bodyShadow.add(armsG);
function ghostLimb(a, b, r) { const d = new THREE.Vector3().subVectors(b, a), m = ghostPart(capG, armsG, (a.x + b.x) / 2, (a.y + b.y) / 2, (a.z + b.z) / 2, r * 2, d.length() * 0.5 + r, r * 2); m.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), d.normalize()); }
ghostLimb(new THREE.Vector3(0.2, 0, 0), new THREE.Vector3(0.05, -0.12, -0.4), 0.075);
ghostLimb(new THREE.Vector3(-0.2, 0, 0), new THREE.Vector3(0, -0.08, -0.5), 0.075);
ghostPart(boxG, armsG, 0.03, -0.07, -0.62, 0.05, 0.11, 0.62);              // silah
ghostPart(boxG, armsG, 0.03, -0.16, -0.5, 0.04, 0.14, 0.07);               // şarjör
let shYaw = 0, shPitch = 0, shPhase = 0, shSpeed = 0;
const _fw = new THREE.Vector3();
function shadowAnchor() {   // ışık oyuncunun arkasında: gölge önüne düşer
  _fw.set(0, 0, -1).applyQuaternion(devQ); const yaw = Math.atan2(-_fw.x, -_fw.z);
  const el = rad(52), az = yaw + rad(18);
  shadowSun.position.set(Math.sin(az) * Math.cos(el) * 4, Math.sin(el) * 4 - EYE, Math.cos(az) * Math.cos(el) * 4);
  shadowSun.target.position.set(0, -EYE, 0);
}
function shadowUpdate(dt) {
  _fw.set(0, 0, -1).applyQuaternion(devQ);
  const yaw = Math.atan2(-_fw.x, -_fw.z), pitch = Math.asin(clamp(_fw.y, -1, 1));
  shYaw += Math.atan2(Math.sin(yaw - shYaw), Math.cos(yaw - shYaw)) * Math.min(1, dt * 8);
  shPitch += (clamp(pitch, -0.8, 1) - shPitch) * Math.min(1, dt * 10);
  bodyShadow.rotation.y = shYaw; armsG.rotation.x = shPitch * 0.85;
  shSpeed += ((stepAt && performance.now() - stepAt < 700 ? 1 : 0) - shSpeed) * Math.min(1, dt * 4);
  shPhase += dt * (2 + shSpeed * 5); const sw = Math.sin(shPhase) * 0.5 * shSpeed;
  legs[0].rotation.x = sw; legs[1].rotation.x = -sw;
}
const LEAN_DIR = qs.get('yat') === 'ters' ? -1 : 1;

/* ================= ikmal kutusu ================= */
function crateTex(kind) {
  const c = document.createElement('canvas'); c.width = c.height = 128; const x = c.getContext('2d');
  x.fillStyle = kind === 'hp' ? '#eef3ee' : '#3b4a2f'; x.fillRect(0, 0, 128, 128);
  x.strokeStyle = kind === 'hp' ? '#b9c4b9' : '#27331f'; x.lineWidth = 10; x.strokeRect(5, 5, 118, 118);
  if (kind === 'hp') { x.fillStyle = '#e53935'; x.fillRect(52, 26, 24, 76); x.fillRect(26, 52, 76, 24); }
  else { x.fillStyle = '#ffcf3a'; for (let i = 0; i < 3; i++) { x.fillRect(32 + i * 24, 42, 16, 52); x.beginPath(); x.arc(40 + i * 24, 42, 8, 0, 7); x.fill(); } }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}
const crateMesh = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.42, 0.42), new THREE.MeshStandardMaterial({ roughness: 0.6 }));
const crateGlow = new THREE.Sprite(new THREE.SpriteMaterial({ map: flashTexture(), blending: THREE.AdditiveBlending, transparent: true, opacity: 0.35, depthWrite: false }));
crateGlow.scale.setScalar(1.6); crateMesh.add(crateGlow); crateMesh.visible = false; world.add(crateMesh);
const crateTexes = { hp: crateTex('hp'), ammo: crateTex('ammo') };
function spawnCrate(c) {
  // kutu, oyuncunun o an baktığı yöne göre sağa/sola ve yukarı/aşağı yerleşir; bulmak için telefonu çevirmek gerekir
  const fwd = new THREE.Vector3(0, 0, -1).applyQuaternion(devQ); fwd.y = 0; if (fwd.lengthSq() < 1e-4) fwd.set(0, 0, -1); fwd.normalize();
  const yaw = gyro ? c.yaw : clamp(c.yaw, -16, 16), pitch = gyro ? c.pitch : clamp(c.pitch, -6, 8);
  const dir = fwd.applyAxisAngle(_up, rad(-yaw)); dir.y = Math.tan(rad(pitch)); dir.normalize();
  crateDir.copy(dir); crateShown = CRATE_START; crateMesh.position.copy(dir).multiplyScalar(CRATE_START); crateMesh.material.map = crateTexes[c.kind]; crateMesh.material.needsUpdate = true;
  crateGlow.material.color.set(c.kind === 'hp' ? 0xff6060 : 0xffd060); crateMesh.visible = true; S.crate = { ...c, dist: CRATE_START };
  toast((c.kind === 'hp' ? 'CAN' : 'MERMİ') + ' KUTUSU DÜŞTÜ · YANINA GİT YA DA VUR', 2800); sfx.good();
}
function removeCrate() { S.crate = null; crateMesh.visible = false; $('arrow').className = 'sh'; $('crateLbl').style.opacity = 0; }
const CRATE_START = 4.2, STEP_M = 0.65, CRATE_REACH = 1.0; const crateDir = new THREE.Vector3(0, 0, -1); let crateShown = CRATE_START;
function collectCrate(now = performance.now()) {
  if (!S.crate) return;
  if (S.net) { if (!S.crate.asked) { S.crate.asked = true; net.send({ t: 'pickup', id: S.crate.id }); } return; }
  const k = S.crate.kind; removeCrate(); if (k === 'hp') S.hp = Math.min(S.maxHp, S.hp + 150); grantCrate(k, true); S.crateNext = now + 25000; ui();
}
/* kutuya dönükken atılan her adım onu yaklaştırır; yanına varınca alınır */
function onStep() {
  if (!S.crate || !S.running || S.paused || !alive()) return;
  const p = crateScreen(); if (!p || p.ang > 0.5) return;
  S.crate.dist = Math.max(0.6, S.crate.dist - STEP_M); tone(520, 0.05, { gain: 0.08 });
  if (S.crate.dist <= CRATE_REACH) collectCrate();
}
function crateScreen() {
  if (!S.crate) return null;
  const v = crateMesh.getWorldPosition(new THREE.Vector3()), cs = v.clone().applyMatrix4(camera.matrixWorldInverse);
  v.project(camera);
  return { x: (v.x + 1) / 2 * innerWidth, y: (1 - v.y) / 2 * innerHeight, front: cs.z < 0, side: cs.x, ang: Math.acos(clamp(-cs.z / (cs.length() || 1), -1, 1)) };
}
function scr(mesh) {
  const v = mesh.getWorldPosition(new THREE.Vector3()), cs = v.clone().applyMatrix4(camera.matrixWorldInverse); v.project(camera);
  return { x: (v.x + 1) / 2 * innerWidth, y: (1 - v.y) / 2 * innerHeight, front: cs.z < 0, side: cs.x, d: cs.length() };
}
/* ================= drone savaşı: tek kişilik mod, karşıda kimse gerekmez =================
   Drone'lar oyuncunun etrafında uçar, şarj olup ateş eder; dalga dalga artarlar. */
const DR = { hp: 60, dmg: 10, start: 7.5, near: 3.4 };
let droneProto = null; const drones = [], rangeFwd = new THREE.Vector3(0, 0, -1), _fz = new THREE.Vector3(0, 0, 1);
const DK = 0.13, ROTORS = [[3.15, 1.32], [-3.15, 1.32], [3.15, -1.3], [-3.15, -1.3]];   // model birimi -> metre, pervane göbekleri
const droneReady = new Promise((res, rej) => new GLTFLoader().load('assets/drone.glb', g => { const m = g.scene; m.scale.setScalar(DK); m.position.y = -0.5 * DK; droneProto = new THREE.Group(); droneProto.add(m); droneProto.traverse(o => { if (o.isMesh) o.frustumCulled = false; }); res(); }, undefined, rej));
function rotorTexture() {                                // dönen pervanenin bulanık izi
  const c = document.createElement('canvas'); c.width = c.height = 128; const x = c.getContext('2d'); x.translate(64, 64);
  const g = x.createRadialGradient(0, 0, 4, 0, 0, 62); g.addColorStop(0, 'rgba(20,22,26,.55)'); g.addColorStop(0.75, 'rgba(20,22,26,.2)'); g.addColorStop(1, 'rgba(20,22,26,0)');
  x.fillStyle = g; x.beginPath(); x.arc(0, 0, 62, 0, 6.3); x.fill();
  for (let i = 0; i < 3; i++) { x.rotate(Math.PI * 2 / 3); const b = x.createLinearGradient(0, -9, 0, 9); b.addColorStop(0, 'rgba(10,10,12,0)'); b.addColorStop(0.5, 'rgba(10,10,12,.5)'); b.addColorStop(1, 'rgba(10,10,12,0)'); x.fillStyle = b; x.fillRect(4, -9, 56, 18); }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}
const rotorGeo = new THREE.CircleGeometry(1.05 * DK, 20), rotorMat = new THREE.MeshBasicMaterial({ map: rotorTexture(), transparent: true, depthWrite: false, side: THREE.DoubleSide });
function dirAt(yaw, pitch) { const d = rangeFwd.clone().applyAxisAngle(_up, rad(-yaw)); d.y = Math.tan(rad(pitch)); return d.normalize(); }
function spawnDrone() {
  const g = droneProto.clone(true); g.scale.setScalar(0.01); const rot = [];
  for (const [x, z] of ROTORS) { const r = new THREE.Mesh(rotorGeo, rotorMat); r.position.set(x * DK, 0.3 * DK, z * DK); r.rotation.x = -Math.PI / 2; r.rotation.z = Math.random() * 6; g.add(r); rot.push(r); }
  const eye = new THREE.Sprite(new THREE.SpriteMaterial({ map: flashTexture(), color: 0xff3020, blending: THREE.AdditiveBlending, transparent: true, depthTest: false, opacity: 0 }));
  eye.position.set(0, -0.04, 0.28); eye.scale.setScalar(0.12); g.add(eye); world.add(g);
  const wide = gyro ? 80 : 16;
  drones.push({ g, eye, rot, hp: DR.hp + S.wave * 12, yaw: (Math.random() * 2 - 1) * wide, pitch: gyro ? Math.random() * 22 : Math.random() * 8 - 2, dist: DR.start + Math.random() * 1.5,
    t: Math.random() * 6, grow: 0, charge: 0, nextFire: performance.now() + 1800 + Math.random() * 2600, hitAt: 0 });
}
function clearDrones() { for (const d of drones) world.remove(d.g); drones.length = 0; }
function startWave() {
  S.wave++; S.waveLeft = Math.min(2 + S.wave, 9); banner('DALGA ' + S.wave, 1500); sfx.go();
  for (let i = 0; i < S.waveLeft; i++) setTimeout(() => { if (S.mode === 'range' && S.running && !S.dead) spawnDrone(); }, i * 900);
}
function droneScreen(d) { const p = scr(d.g), r = 0.42 / (p.d * 2 * Math.tan(rad(camera.fov / 2))) * innerHeight; return { x: p.x, y: p.y, r, front: p.front, side: p.side }; }
function droneDamage(d, dmg, pt) {
  d.hp -= dmg; S.dmgOut += dmg; S.best = Math.max(S.best, dmg); d.hitAt = performance.now(); dmgNumber(pt, dmg, 'torso'); sparks(pt, false);
  if (d.hp > 0) return;
  blastAt(d.g.position, 0.45); world.remove(d.g); drones.splice(drones.indexOf(d), 1); S.score += 100; S.kills++; S.waveLeft--;
  addXp(XP.botKill, 'DRONE'); sparks(pt, true); sfx.down(); flashScreen(0.08);
  if (S.waveLeft <= 0) { S.score += 50 * S.wave; for (const k of WKEYS) S.inv[k].mags++; S.nades = Math.min(3, S.nades + 1); toast('DALGA TEMİZ · +1 ŞARJÖR · +1 BOMBA', 2000); setTimeout(() => { if (S.mode === 'range' && S.running && !S.dead) startWave(); }, 2200); }
}
function droneHit(pt, dmg) {
  for (const d of drones) {
    if (d.grow < 0.6) continue;
    const p = droneScreen(d); if (!p.front || dist(pt, p) > p.r) continue;
    S.hits++; hitMarker(false); sfx.hit(); droneDamage(d, dmg, pt); return true;
  }
  return false;
}
function dronesUpdate(dt, now) {
  let threat = null;
  for (const d of drones) {
    d.t += dt; d.grow = Math.min(1, d.grow + dt * 2.5); d.dist = Math.max(DR.near, d.dist - dt * 0.22);
    const dir = dirAt(d.yaw + Math.sin(d.t * 0.7) * 16, d.pitch + Math.sin(d.t * 1.3) * 3.5);
    d.g.position.copy(dir).multiplyScalar(d.dist); d.g.quaternion.setFromUnitVectors(_fz, dir.clone().negate());
    d.g.rotateZ(Math.cos(d.t * 0.7) * 0.24); d.g.rotateX(0.1 + Math.sin(d.t * 1.3) * 0.05); for (const r of d.rot) r.rotation.z += dt * 38;   // dönüşe yatar, pervaneler döner
    d.g.scale.setScalar(d.grow * (now - d.hitAt < 90 ? 1.12 : 1));
    if (!d.charge && now > d.nextFire && d.grow >= 1) { d.charge = 0.75; tone(900, 0.5, { type: 'square', gain: 0.05, to: 1700 }); }
    if (d.charge) {
      d.charge -= dt; d.eye.material.opacity = 1 - Math.max(0, d.charge) / 0.75; d.eye.scale.setScalar(0.1 + (1 - d.charge / 0.75) * 0.28);
      const p = scr(d.g); if (!p.front || p.x < 0 || p.x > innerWidth) threat = p.side < 0 ? 'l' : 'r';
      if (d.charge <= 0) {
        d.charge = 0; d.eye.material.opacity = 0; d.nextFire = now + 2000 + Math.random() * 2200 - Math.min(900, S.wave * 90);
        play('zap', { gain: 0.7 }); const dmg = DR.dmg + S.wave * 2; S.hp -= dmg; hurtFx(dmg); S.streak = 0;
        if (S.hp <= 0) { const acc = S.shots ? Math.round(S.hits / S.shots * 100) : 0; clearDrones(); finish("DRONE'LAR KAZANDI", `Dalga: ${S.wave} · Puan: ${S.score} · İsabet: %${acc}`); return; }
        ui();
      }
    }
  }
  const th = $('threat'); th.className = 'sh' + (threat ? ' ' + threat : ''); if (threat) th.textContent = threat === 'l' ? '◀ DRONE' : 'DRONE ▶';
}

/* ================= bomba ve flaş bombası =================
   Nişangahın olduğu yere atılır; patlama alanındaki herkes etkilenir. */
const FLOOR = -1.35, NADE_R = 0.09, NADE_BIG = 3.2;      // zemin: telefonun ~1,35 m altı; bomba uzaktan seçilsin diye biraz iri çizilir
const nadeMesh = new THREE.Group(), nadeModel = {}; nadeMesh.visible = false; nadeMesh.scale.setScalar(NADE_BIG); world.add(nadeMesh); let nade = null;
const nadeShadow = new THREE.Mesh(new THREE.CircleGeometry(0.2, 20), new THREE.MeshBasicMaterial({ color: 0x000000, transparent: true, opacity: 0.35, depthWrite: false }));
nadeShadow.rotation.x = -Math.PI / 2; nadeShadow.visible = false; world.add(nadeShadow);
for (const [k, file, h] of [['nade', 'm67.glb', 0.085], ['flash', 'm84.glb', 0.12]]) new GLTFLoader().load('assets/' + file, g => {   // M67 el bombası, M84 flaş bombası
  const m = g.scene, b = new THREE.Box3().setFromObject(m), sz = b.getSize(new THREE.Vector3()), c = b.getCenter(new THREE.Vector3()), sc = h / sz.y, w = new THREE.Group();
  m.scale.setScalar(sc); m.position.copy(c).multiplyScalar(-sc); m.traverse(o => { if (o.isMesh) o.frustumCulled = false; }); w.add(m); w.visible = false; nadeMesh.add(w); nadeModel[k] = w;
});
const fxTex = {}; for (const k of ['smoke', 'fire', 'flare']) { fxTex[k] = new THREE.TextureLoader().load('assets/fx_' + k + '.webp'); fxTex[k].colorSpace = THREE.SRGBColorSpace; }
const blasts = [];
function puff(tex, pos, o) {                             // tek duman/alev parçası
  const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: fxTex[tex], color: o.color, transparent: true, opacity: 0, depthWrite: false, depthTest: false, rotation: Math.random() * 6.28, blending: o.add ? THREE.AdditiveBlending : THREE.NormalBlending }));
  s.position.copy(pos); s.renderOrder = o.add ? 4 : 3; world.add(s); blasts.push({ s, t: -(o.delay || 0), v: o.v || new THREE.Vector3(), spin: (Math.random() - 0.5) * 0.8, ...o });
}
function rv(k, up) { return new THREE.Vector3((Math.random() - 0.5) * k, (Math.random() - 0.3) * k + up, (Math.random() - 0.5) * k); }
function blastAt(p, R, kind) {                           // p: world grubunun içinde konum, R: metre
  if (kind === 'flash') {
    puff('flare', p, { life: 0.6, s0: R * 3, s1: R * 16, o: 1, add: true, color: 0xffffff });
    for (let i = 0; i < 4; i++) puff('smoke', p, { life: 1.6, s0: R, s1: R * 3.5, o: 0.45, color: 0xdfe3e8, v: rv(0.6, 0.3), delay: 0.05 });
    return;
  }
  puff('flare', p, { life: 0.22, s0: R * 2, s1: R * 9, o: 1, add: true, color: 0xffe2b0 });
  for (let i = 0; i < 6; i++) puff('fire', p.clone().add(rv(R * 0.5, 0)), { life: 0.45 + Math.random() * 0.3, s0: R * 0.8, s1: R * 3.2, o: 1, add: true, color: i % 2 ? 0xff9a3c : 0xffc46a, v: rv(R * 2.2, R * 0.8) });
  for (let i = 0; i < 9; i++) puff('smoke', p.clone().add(rv(R * 0.6, 0)), { life: 1.3 + Math.random() * 1.0, s0: R * 1.2, s1: R * 4.6, o: 0.6, color: i % 3 ? 0x25221f : 0x4a4540, v: rv(R * 1.4, R * 0.9), delay: 0.06 + Math.random() * 0.12 });
}
function blastUpdate(dt) {
  for (let i = blasts.length - 1; i >= 0; i--) {
    const f = blasts[i]; f.t += dt; if (f.t < 0) continue; const k = f.t / f.life;
    if (k >= 1) { world.remove(f.s); f.s.material.dispose(); blasts.splice(i, 1); continue; }
    f.s.position.addScaledVector(f.v, dt); f.v.multiplyScalar(Math.max(0, 1 - dt * 1.8)); f.s.material.rotation += f.spin * dt;
    f.s.scale.setScalar(f.s0 + (f.s1 - f.s0) * (1 - (1 - k) ** 3)); f.s.material.opacity = f.o * (f.add ? (1 - k) ** 1.5 : Math.min(1, k * 8) * (1 - k) ** 1.2);
  }
}
function clearBlasts() { for (const f of blasts) { world.remove(f.s); f.s.material.dispose(); } blasts.length = 0; }
const _np = new THREE.Vector3();
function throwNade(kind) {
  if (nade || !alive() || S.paused || !canShoot() || S.away) return;
  const left = kind === 'flash' ? 'flashes' : 'nades'; if (S[left] <= 0) { sfx.dry(); return; }
  camera.updateMatrixWorld(); world.updateMatrixWorld();
  const p = world.worldToLocal(camera.localToWorld(new THREE.Vector3(-0.16, -0.1, -0.35))), f = world.worldToLocal(camera.localToWorld(new THREE.Vector3(0, 0, -1))).normalize();
  S[left]--; nade = { kind, t: 0, fuse: 2.0, p, v: f.multiplyScalar(5.0).add(new THREE.Vector3(0, 2.5, 0)), spin: 12, hits: 0 };   // elden çıkar: ileri 6 m/sn + yukarı
  for (const k in nadeModel) nadeModel[k].visible = k === kind; nadeMesh.rotation.set(0.4, 0, 0.3); nadeMesh.position.copy(p); nadeMesh.visible = true; nadeShadow.visible = true;
  tone(2400, 0.05, { type: 'square', gain: 0.05 }); tone(1500, 0.07, { type: 'triangle', gain: 0.07, at: 0.06 });   // pim ve kaşık
  noise(0.12, { gain: 0.2, lp: 1800 }); buzz(1); ui();
}
function inBlast(R, c) {                                    // rakibin gövdesi ya da kafası patlama alanında mı
  if (DEBUG && S.forceZone) return S.forceZone !== 'miss';
  const z = bodyZones(); if (!z) return false;
  return (z.torso && segDist(c, z.torso.a, z.torso.b) <= R + z.torso.r) || (z.head && dist(c, z.head.c) <= R + z.head.r);
}
function explode(kind) {
  camera.updateMatrixWorld(); world.updateMatrixWorld();   // patlama bombanın durduğu yerde olur; etki alanı ~2,4 m
  const c = scr(nadeMesh), now = performance.now(), R = clamp(2.4 / (Math.max(0.5, c.d) * 2 * Math.tan(rad(camera.fov / 2))) * innerHeight, shortSide() * 0.2, shortSide() * 0.55);
  blastAt(_np.copy(nadeMesh.position).setY(nadeMesh.position.y + 0.25).clone(), kind === 'flash' ? 0.55 : 0.8, kind);
  S.kick = 2.6; buzz(3);
  if (kind === 'flash') { tone(3200, 0.9, { gain: 0.12, to: 2600 }); if (BUF.flashbang) play('flashbang', { gain: 1 }); else { noise(0.2, { gain: 0.5, lp: 6000 }); noise(0.35, { gain: 0.7, lp: 900 }); } flashScreen(0.65); }
  else { if (BUF.explosion) play('explosion', { gain: 1, rate: 0.96 + Math.random() * 0.08 }); else { noise(0.5, { gain: 1, lp: 420 }); noise(0.12, { gain: 0.8, lp: 5000 }); noise(1.6, { gain: 0.6, lp: 160 }); tone(90, 0.5, { gain: 0.7, to: 30 }); } tone(48, 0.9, { gain: 0.5, to: 24 }); sparks(c, true); flashScreen(0.18); }
  if (S.mode === 'range') {
    for (const d of [...drones]) { const p = droneScreen(d); if (!c.front || !p.front || dist(c, p) > R + p.r) continue; if (kind === 'flash') { d.charge = 0; d.eye.material.opacity = 0; d.nextFire = now + 4500; } else droneDamage(d, 150, p); }
    return;
  }
  const up = S.net ? S.eAlive : now > S.enemyDownUntil; if (!c.front || !up || !inBlast(R, c)) return;
  if (kind === 'flash') { toast('RAKİP KÖR OLDU', 1500); if (S.net) net.send({ t: 'flash' }); else S.botNext = now + 5000; return; }
  const dmg = WEAPONS.grenade.dmg.torso; S.hits++; hitMarker(true); dmgNumber(c, dmg, 'head');
  if (S.net) net.send({ t: 'shot', w: 'grenade', hits: ['torso'] }); else { S.ehp -= dmg; if (S.ehp <= 0) botDown(now); }
}
function nadeUpdate(dt) {                               // gerçek atış: yay çizer, yere çarpar, seker, yuvarlanır, fitil bitince patlar
  if (!nade) return; const n = nade; n.t += dt;
  for (let left = Math.min(dt, 0.1); left > 0; left -= 0.016) {
    const h = Math.min(0.016, left); n.v.y -= 9.8 * h; n.p.addScaledVector(n.v, h);
    if (n.p.y < FLOOR + NADE_R) {
      n.p.y = FLOOR + NADE_R;
      if (n.v.y < -0.7) {                                // sekme: hızın bir kısmı gider
        const hard = Math.min(1, -n.v.y / 5); n.v.y *= -0.42; n.v.x *= 0.52; n.v.z *= 0.52; n.spin *= 0.55; n.hits++;
        if (BUF.nade_bounce) play('nade_bounce', { gain: 0.25 + 0.75 * hard, rate: n.kind === 'flash' ? 1.35 : 1 }); else { tone(n.kind === 'flash' ? 1900 : 1300, 0.05, { type: 'triangle', gain: 0.12 * hard + 0.03 }); noise(0.06, { gain: 0.35 * hard + 0.05, lp: 2600 }); } if (n.hits === 1) buzz(1);
      } else { n.v.y = 0; const fr = Math.max(0, 1 - h * 3.4); n.v.x *= fr; n.v.z *= fr; n.spin = Math.hypot(n.v.x, n.v.z) * 6; }   // yuvarlanma
    }
  }
  nadeMesh.position.copy(n.p); nadeMesh.rotation.x += dt * n.spin; nadeMesh.rotation.z += dt * n.spin * 0.35;
  nadeShadow.position.set(n.p.x, FLOOR + 0.01, n.p.z); nadeShadow.material.opacity = 0.4 / (1 + (n.p.y - FLOOR) * 1.5);
  if (n.t >= n.fuse) { nadeMesh.visible = false; nadeShadow.visible = false; nade = null; explode(n.kind); ui(); }
}
function blinded() {                                     // rakibin flaş bombası
  const f = $('flash'); f.style.transition = 'none'; f.style.opacity = 1; void f.offsetWidth; f.style.transition = 'opacity 2.6s ease-in'; f.style.opacity = 0;
  tone(3400, 2.2, { gain: 0.1, to: 3000 }); buzz(3); toast('FLAŞ BOMBASI!', 1500);
}
function grantCrate(kind, mine) {
  if (mine) { addXp(XP.crate, 'KUTU'); if (kind === 'ammo') { for (const k of WKEYS) S.inv[k].mags++; S.nades = Math.min(3, S.nades + 1); toast('+1 ŞARJÖR · +1 BOMBA', 1800); } else toast('+150 CAN', 1800); sfx.good(); }
  else toast('KUTUYU RAKİP ALDI', 1600);
}

/* ================= insan algılama ================= */
let pose = null;
const poseReady = (async () => {
  pose = new window.Pose({ locateFile: f => `vendor/pose/${f}` });
  pose.setOptions({ modelComplexity: qs.get('model') === '1' ? 1 : 0, smoothLandmarks: true, enableSegmentation: false, minDetectionConfidence: 0.5, minTrackingConfidence: 0.5 });
  pose.onResults(r => { if (r.poseLandmarks) { S.lm = r.poseLandmarks; S.lmAt = performance.now(); } else if (performance.now() - S.lmAt > 350) S.lm = null; });
  await pose.initialize();
})();
let poseLoopOn = false;
async function poseLoop() {
  if (poseLoopOn) return; poseLoopOn = true;
  for (;;) {
    if (S.running && !S.paused && video.readyState >= 2 && video.videoWidth) { try { await pose.send({ image: video }); } catch (e) { console.warn('pose', e); await new Promise(r => setTimeout(r, 300)); } }
    await new Promise(r => requestAnimationFrame(r));
  }
}
let zoom = 1;
/* vücut kamerası görünümü */
let camKick = 0, bcBlur = 0, bcLastBlur = -1, bcLastOn = null;
const grainUrl = (() => { const c = document.createElement('canvas'); c.width = c.height = 96; const x = c.getContext('2d'), d = x.createImageData(96, 96);
  for (let i = 0; i < d.data.length; i += 4) { const v = Math.random() * 255; d.data[i] = d.data[i + 1] = d.data[i + 2] = v; d.data[i + 3] = 26; }
  x.putImageData(d, 0, 0); return c.toDataURL(); })();
function bodycamUpdate(dt) {
  const on = P.bodycam !== false, st = $('stage');
  if (on !== bcLastOn) { bcLastOn = on; st.classList.toggle('bc', on); $('bcam').style.backgroundImage = on ? `radial-gradient(ellipse at center, transparent 48%, rgba(0,0,0,.62) 100%), url(${grainUrl})` : 'none'; }
  camKick = Math.max(0, camKick - dt * 7);
  if (!on) return;
  const speed = Math.hypot(dQ.x, dQ.y) * 2 / Math.max(dt, 0.001);      // dönme hızı (rad/sn)
  bcBlur += (clamp((speed - 0.8) * 0.9, 0, 3) - bcBlur) * Math.min(1, dt * 10);
  const b = Math.round(bcBlur * 2) / 2 + (camKick > 0.4 ? 0.5 : 0);
  if (b !== bcLastBlur) { bcLastBlur = b; st.style.setProperty('--bcblur', b + 'px'); }
  $('bcam').style.backgroundPosition = `center, ${(Math.random() * 96) | 0}px ${(Math.random() * 96) | 0}px`;
}
function toScreen(l) {
  const Wd = innerWidth, Hd = innerHeight, vw = video.videoWidth || 1280, vh = video.videoHeight || 720;
  const s = Math.max(Wd / vw, Hd / vh), dw = vw * s, dh = vh * s;
  const x0 = (Wd - dw) / 2 + l.x * dw, y0 = (Hd - dh) / 2 + l.y * dh;
  return { x: Wd / 2 + (x0 - Wd / 2) * zoom, y: Hd / 2 + (y0 - Hd / 2) * zoom, z: (l.z || 0) * dw * zoom, v: l.visibility ?? 1 };
}
const dist = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
const mid = (a, b) => ({ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2, v: Math.min(a.v, b.v) });
function segDist(p, a, b) {
  const dx = b.x - a.x, dy = b.y - a.y, l2 = dx * dx + dy * dy || 1, t = clamp(((p.x - a.x) * dx + (p.y - a.y) * dy) / l2, 0, 1);
  return Math.hypot(p.x - (a.x + dx * t), p.y - (a.y + dy * t));
}
/* Sadece kameranın gerçekten gördüğü bölgeler hedef olur: koltuğun arkasında kalan kol/bacak/gövde sayılmaz. */
function bodyZones() {
  if (!S.lm) return null;
  const p = S.lm.map(toScreen), V = 0.55;
  const sh = mid(p[11], p[12]), hip = mid(p[23], p[24]);
  if (sh.v < V && p[0].v < V) return null;
  const sw = dist(p[11], p[12]), th = hip.v > V ? dist(sh, hip) : sw * 1.5, ref = Math.max(sw, th * 0.6, 12);
  const earsOk = p[7].v > V && p[8].v > V, hc = earsOk ? mid(p[7], p[8]) : p[0];
  const z = { ref, head: p[0].v > V || earsOk ? { c: hc, r: Math.max(ref * 0.3, earsOk ? dist(p[7], p[8]) * 0.7 : 0) } : null, torso: null, limbs: [] };
  if (sh.v >= V) {
    // kalça görünmüyorsa (bir şeyin arkasında) gövdenin sadece üst kısmı vurulabilir
    const b = hip.v > V ? hip : { x: sh.x + (hip.x - sh.x) * 0.35, y: sh.y + (hip.v > 0.2 ? (hip.y - sh.y) : th) * 0.35 };
    z.torso = { a: sh, b, r: Math.max(sw * 0.5, ref * 0.36) };
  }
  const limb = (i, j, r) => { if (p[i].v > V && p[j].v > V) z.limbs.push({ a: p[i], b: p[j], r: ref * r }); };
  limb(11, 13, 0.15); limb(13, 15, 0.13); limb(12, 14, 0.15); limb(14, 16, 0.13);
  limb(23, 25, 0.2); limb(25, 27, 0.16); limb(24, 26, 0.2); limb(26, 28, 0.16);
  return z;
}
function hitTest(pt) {
  if (DEBUG && S.forceZone) return S.forceZone === 'miss' ? null : S.forceZone;
  const z = bodyZones(); if (!z) return null;
  if (z.head && dist(pt, z.head.c) <= z.head.r) return 'head';
  if (z.torso && segDist(pt, z.torso.a, z.torso.b) <= z.torso.r) return 'torso';
  for (const l of z.limbs) if (segDist(pt, l.a, l.b) <= l.r) return 'limb';
  return null;
}

/* ================= arayüz ================= */
const ammoBar = $('ammoBar');
function buildAmmoBar() { ammoBar.innerHTML = ''; for (let i = 0; i < W().mag; i++) ammoBar.appendChild(document.createElement('i')); }
buildAmmoBar();
let toastT = 0, toastSticky = false;
function toast(t, ms = 1400) { const e = $('toast'); e.textContent = t; e.classList.add('on'); toastSticky = false; clearTimeout(toastT); toastT = setTimeout(() => e.classList.remove('on'), ms); }
function banner(t, ms = 1600) { const e = $('banner'); e.textContent = t; e.classList.add('on'); setTimeout(() => e.classList.remove('on'), ms); }
const fmt = t => String(Math.floor(t / 60)).padStart(2, '0') + ':' + String(Math.floor(t % 60)).padStart(2, '0');
const canShoot = () => !(S.net && (S.phase === 'hide' || S.role === 'hider'));
function ui() {
  const a = A(), w = W(), low = Math.max(2, Math.ceil(w.mag * 0.27));
  $('ammoNum').textContent = a.ammo; $('ammoRes').textContent = '×' + a.mags; $('wname').textContent = w.name;
  [...ammoBar.children].forEach((e, i) => e.classList.toggle('f', i < a.ammo)); ammoBar.classList.toggle('low', a.ammo <= low);
  const wn = $('warn');
  if (S.reloading) wn.classList.remove('on');           // şarjör değişimi nişangahtaki halkayla gösterilir
  else if (a.ammo === 0) { wn.textContent = a.mags ? 'ŞARJÖR BOŞ' : 'MERMİ BİTTİ · SİLAH DEĞİŞTİR'; wn.classList.add('on'); }
  else if (a.ammo <= low) { wn.textContent = 'MERMİ AZ'; wn.classList.add('on'); }
  else wn.classList.remove('on');
  const k = Math.max(0, S.hp) / S.maxHp, lowHp = k < 0.3 && !S.dead && S.running;
  $('hpFill').style.height = (k * 100) + '%'; $('hpFill').style.background = k < 0.3 ? '#ff4848' : '#fff'; $('hpNum').textContent = Math.max(0, Math.round(S.hp));
  $('stage').classList.toggle('low', lowHp); $('vig').classList.toggle('pulse', lowHp);
  $('ehp').querySelector('i').style.width = (Math.max(0, S.ehp) / S.emax * 100) + '%'; $('ehpName').textContent = S.net ? S.foe.toUpperCase() : 'BOT';
  $('nadeN').textContent = S.nades; $('flashN').textContent = S.flashes; $('nadeBtn').classList.toggle('off', !S.nades || !canShoot()); $('flashBtn').classList.toggle('off', !S.flashes || !canShoot());
  $('score').textContent = S.mode === 'range' ? `DALGA ${S.wave} · PUAN ${S.score}` : S.net ? (S.mode === 'timed' ? `SEN ${S.kills} · ${S.eKills} ${S.foe.toUpperCase()}` : S.foe.toUpperCase()) : 'ELEME ' + S.kills;
  $('role').textContent = S.net && S.mode === 'hunt' ? (S.role === 'hider' ? 'SAKLANAN SENSİN · SÜRE DOLANA KADAR YAKALANMA' : 'AVCI SENSİN · SÜRE DOLMADAN BUL') : '';
  $('fireBtn').classList.toggle('off', !canShoot()); $('aimBtn').classList.toggle('off', !canShoot());
}
function dmgNumber(pt, n, zone) {
  const e = document.createElement('div'); e.className = 'dmg' + (zone === 'head' ? ' hs' : zone === 'limb' ? ' lb' : '');
  e.textContent = n; e.style.left = (pt.x + (Math.random() * 24 - 12)) + 'px'; e.style.top = (pt.y - 14) + 'px';
  $('nums').appendChild(e); setTimeout(() => e.remove(), 800);
}
function sparks(pt, head) {
  const box = $('nums');
  for (let i = 0; i < (head ? 10 : 6); i++) {
    const e = document.createElement('div'), a = Math.random() * 6.28, d = 18 + Math.random() * (head ? 46 : 28);
    e.className = 'spk' + (i % 2 ? ' r' : ''); e.style.left = pt.x + 'px'; e.style.top = pt.y + 'px';
    e.style.setProperty('--dx', Math.cos(a) * d + 'px'); e.style.setProperty('--dy', Math.sin(a) * d + 'px');
    box.appendChild(e); setTimeout(() => e.remove(), 340);
  }
  if (head) { const r = document.createElement('div'); r.className = 'ring'; r.style.left = pt.x + 'px'; r.style.top = pt.y + 'px'; box.appendChild(r); setTimeout(() => r.remove(), 420); }
}
function hitMarker(head, kill) { const h = $('hitm'); h.classList.remove('on', 'hs', 'kill'); void h.offsetWidth; h.classList.add('on'); if (head) h.classList.add('hs'); if (kill) h.classList.add('kill'); }
function bodyFlash(kill) {                               // vurulan rakibin gövdesi kırmızı parlar; elemede beyaz-kırmızı
  const z = bodyZones(); if (!z) return; const box = $('nums');
  const add = (x, y, w, h, ang) => { const e = document.createElement('div'); e.className = 'bfl' + (kill ? ' k' : ''); e.style.cssText = `left:${x}px;top:${y}px;width:${w}px;height:${h}px;margin:${-h / 2}px 0 0 ${-w / 2}px;transform:rotate(${ang}rad)`; box.appendChild(e); setTimeout(() => e.remove(), kill ? 620 : 300); };
  const seg = (c, k) => add((c.a.x + c.b.x) / 2, (c.a.y + c.b.y) / 2, c.r * k, dist(c.a, c.b) + c.r * k, Math.atan2(c.b.y - c.a.y, c.b.x - c.a.x) - Math.PI / 2);
  if (z.head) add(z.head.c.x, z.head.c.y, z.head.r * 2.6, z.head.r * 2.6, 0);
  if (z.torso) seg(z.torso, 2.6);
  for (const l of z.limbs) if (l && l.a && l.b) seg(l, 2.8);
}
function flashScreen(o) { const f = $('flash'); f.style.transition = 'none'; f.style.opacity = o; void f.offsetWidth; f.style.transition = 'opacity .25s'; f.style.opacity = 0; }

/* ================= ağ (oda sunucusu) ================= */
const net = {
  ws: null, room: null,
  url() { const s = qs.get('server'); if (s) return s; if (window.Capacitor?.isNativePlatform?.()) return ONLINE_WS; return (location.protocol === 'https:' ? 'wss://' : 'ws://') + location.host + '/ws'; },
  connect() {
    return new Promise((res, rej) => {
      if (this.ws && this.ws.readyState === 1) return res();
      const ws = this.ws = new WebSocket(this.url()); let done = false;
      ws.onopen = () => { done = true; res(); };
      ws.onerror = () => { if (!done) rej(new Error('Sunucuya bağlanılamadı.')); };
      ws.onclose = () => { if (S.net && S.running) { finish('BAĞLANTI KOPTU', 'Sunucuyla bağlantı kesildi.', false, false); } this.room = null; };
      ws.onmessage = e => { let m; try { m = JSON.parse(e.data); } catch { return; } try { onNet(m); } catch (err) { console.error(err); } };
    });
  },
  send(m) { if (this.ws && this.ws.readyState === 1) this.ws.send(JSON.stringify(m)); },
};
const meP = ps => ps.find(p => p.id === S.me), foeP = ps => ps.find(p => p.id !== S.me);
function syncPlayers(ps) {
  const me = meP(ps), fo = foeP(ps);
  if (me) { S.hp = me.hp; S.kills = me.kills; S.role = me.role; }
  if (fo) { S.ehp = fo.hp; S.eKills = fo.kills; S.eAlive = fo.alive; S.foe = fo.name; S.foeLvl = fo.lvl || 1; }
}
function onNet(m) {
  switch (m.t) {
    case 'hello': S.me = m.id; break;
    case 'err': $('startMsg').textContent = m.msg; setMenuBusy(false); break;
    case 'room': S.me = m.you; net.room = m; showLobby(m); break;
    case 'peerLeft':
      if (!$('dead').hidden) { if (!$('deadMsg').textContent.includes('ayrıldı')) $('deadMsg').textContent += ' Rakip odadan çıktı.'; $('againBtn').disabled = true; $('againBtn').textContent = 'RAKİP YOK'; }
      break;
    case 'countdown': $('lobbyMsg').textContent = 'Maç başlıyor…'; sfx.count(); setTimeout(sfx.count, 1000); setTimeout(sfx.count, 2000); break;
    case 'start': startNetMatch(m); break;
    case 'state': S.left = m.left; if (S.phase !== m.phase) { S.phase = m.phase; if (m.phase === 'seek') { banner(S.role === 'seeker' ? 'AV BAŞLADI' : 'AVCI GELİYOR'); sfx.go(); } } syncPlayers(m.players); ui(); break;
    case 'shot': if (m.w === 'grenade') { if (BUF.explosion) play('explosion', { gain: 0.6, lp: 1400 }); else { noise(0.4, { gain: 0.5, lp: 380 }); tone(80, 0.4, { gain: 0.4, to: 30 }); } } else sfx.incoming(m.w); break;
    case 'flash': blinded(); break;
    case 'hit':
      if (m.to === S.me) { const d = S.hp - m.hp; S.hp = m.hp; hurtFx(d || m.dmg, m.zone === 'penalty'); }
      else { S.ehp = m.hp; }
      ui(); break;
    case 'kill':
      syncPlayers(m.players);
      if (m.victim === S.me) { $('stage').classList.add('dying'); S.firing = false; S.streak = 0; feed(S.foe.toUpperCase(), 'SEN', '', true); if (S.mode === 'timed') { banner('ELENDİN · 3 SN', 2600); } }
      else { S.streak++; addXp(XP.kill, 'ELEME'); feed('SEN', S.foe.toUpperCase(), W().name); S.enemyDownUntil = performance.now() + 3000; sfx.down(); hitMarker(true, true); bodyFlash(true); banner(streakText()); for (const k of WKEYS) S.inv[k].mags++; toast('+1 ŞARJÖR', 2000); }
      ui(); break;
    case 'respawn': if (m.id === S.me) { $('stage').classList.remove('dying'); S.hp = m.hp; S.dead = false; resetInv(); buildAmmoBar(); banner('GERİ DÖNDÜN', 1000); } else { S.ehp = m.hp; S.eAlive = true; S.enemyDownUntil = 0; } ui(); break;
    case 'crate': spawnCrate(m); break;
    case 'crateGone': if (S.crate && S.crate.id === m.id) removeCrate(); if (m.by === S.me) S.hp = m.hp; else if (m.kind === 'hp') S.ehp = m.hp; grantCrate(m.kind, m.by === S.me); ui(); break;
    case 'end': endNetMatch(m); break;
  }
}

/* ================= oyun ================= */
const shortSide = () => Math.min(innerWidth, innerHeight);
const spreadPx = () => { const w = W(), k = S.ads > 0.5; return shortSide() * ((k ? w.ads : w.hip) + S.bloom * (k ? 0.3 : 1)); };
const alive = () => !S.dead && (!S.net || S.hp > 0);

function fire(now) {
  if (S.reloading || !alive() || S.paused || S.swap > 0.05 || !canShoot() || S.away) return;
  const w = W(), a = A();
  if (now - S.lastShot < 60000 / w.rpm) return;
  if (a.ammo <= 0) { S.lastShot = now; sfx.dry(); if (a.mags > 0) reload(); return; }
  S.lastShot = now; a.ammo--; S.shots++;
  const c = { x: innerWidth / 2 + aim.x, y: innerHeight / 2 + aim.y }, hits = []; let first = c, crateHit = false;   // artı işaretinin olduğu yer
  const cs = crateScreen();
  for (let i = 0; i < w.pellets; i++) {
    const ang = Math.random() * 6.2832, r = Math.sqrt(Math.random()) * spreadPx(), pt = { x: c.x + Math.cos(ang) * r, y: c.y + Math.sin(ang) * r };
    if (i === 0) first = pt;
    if (cs && cs.front && dist(pt, cs) < shortSide() * 0.085 * zoom * CRATE_START / S.crate.dist) crateHit = true;
    if (S.mode === 'range') { droneHit(pt, w.dmg.torso); continue; }
    const canHit = S.net ? S.eAlive : now > S.enemyDownUntil;
    const zone = canHit ? hitTest(pt) : null;
    if (zone) { hits.push(zone); dmgNumber(pt, w.dmg[zone], zone); sparks(pt, zone === 'head'); }
  }
  S.bloom = Math.min(0.035, S.bloom + 0.006 * w.kick); S.kick = Math.min(2.6, w.kick);
  { const k = w.kick * (1 - S.ads * 0.55); RS.vrx += rnd(1.75, 2.45) * k; RS.vry += rnd(-0.7, 0.7) * k; RS.vrz += rnd(-1.2, 1.2) * k; RS.vpx += rnd(-0.08, 0.08) * k; RS.vpy += 0.15 * k; RS.vpz += 0.55 * k; camKick = Math.min(3, camKick + w.kick); }
  sfx.shot(S.w); tracer(first); ejectShell();
  if (act.fire) { const cfg = rigs[rigKey].cfg, cd = act.fire.getClip().duration; act.fire.timeScale = cfg.fit ? Math.max(1, cd / (60 / w.rpm * 0.95)) : 1; act.fire.reset().play(); }
  if (flash && !(w.scope && S.ads > 0.6)) { flash.visible = true; flash.material.rotation = Math.random() * 6.28; flash.scale.setScalar((1.7 + Math.random() * 1.1) * Math.min(1.5, 0.8 + w.kick * 0.2) * rigs[rigKey].cfg.fk); muzzleLight.intensity = 6; setTimeout(() => { flash.visible = false; muzzleLight.intensity = 0; }, 45); }
  buzz(w.kick);
  if (hits.length) {
    S.hits++; const head = hits.includes('head'), total = hits.reduce((q, z) => q + w.dmg[z], 0); S.dmgOut += total; S.best = Math.max(S.best, total); if (head) S.heads++; addXp(head ? XP.head : XP.hit, head ? 'KAFA VURUŞU' : ''); hitMarker(head); bodyFlash(false); head ? sfx.head() : sfx.hit(); if (head) flashScreen(0.12);
    if (!S.net) { S.ehp -= hits.reduce((s, z) => s + w.dmg[z], 0); if (S.ehp <= 0) botDown(now); }
  }
  if (S.net) net.send({ t: 'shot', w: S.w, hits });
  if (crateHit) collectCrate(now);
  if (a.ammo === 0 && a.mags > 0) setTimeout(reload, 260);
  ui();
}
let reloadT = [];
function reload() {
  const a = A(), w = W();
  if (S.reloading || !alive() || a.ammo === w.mag || a.mags <= 0 || S.swap > 0.05) return;
  S.reloading = true; S.firing = false; sfx.reload(S.w, w.reload);
  const dur = w.reload, key = S.w, ac = act.reload; S.relStart = performance.now(); S.relDur = dur * 1000;
  if (ac) { ac.timeScale = ac.getClip().duration / dur; ac.reset().play(); }
  reloadT = [setTimeout(() => sfx.rack(0, key), dur * 1000 - 300), setTimeout(() => { S.reloading = false; const b = S.inv[key]; b.mags--; b.ammo = WEAPONS[key].mag; ui(); }, dur * 1000)];
  ui();
}
function swapWeapon() {
  if (S.reloading || !alive() || S.swap > 0.05) return;
  S.w = WKEYS[(WKEYS.indexOf(S.w) + 1) % WKEYS.length]; S.swap = 1; S.firing = false; S.bloom = 0;
  sfx.swap(); buildAmmoBar(); toast(W().name, 900); ui();
}
function hurtFx(d, penalty) {
  sfx.hurt();
  const v = $('vig'); v.classList.remove('pulse'); v.style.transition = 'none'; v.style.opacity = Math.min(1, 0.55 + d / 120); void v.offsetWidth; v.style.transition = 'opacity .7s'; v.style.opacity = 0;
  const h = $('hurt'); h.style.transition = 'none'; h.style.opacity = Math.min(1, 0.7 + d / 90); void h.offsetWidth; h.style.transition = 'opacity ' + (0.75 + Math.min(0.6, d / 80)) + 's ease-in'; h.style.opacity = 0;
  const st = $('stage'); st.classList.remove('shk'); void st.offsetWidth; st.classList.add('shk'); S.kick = Math.min(2.6, S.kick + 1.6);
  if (BUF.body_hit) play('body_hit', { gain: 1 }); noise(0.05, { gain: 0.6, lp: 3200 });   // merminin çarpması
  S.dmgIn += Math.max(0, d || 0);
  buzz(3);
  if (penalty) toast('KAÇIŞ CEZASI · KAMERAYI AÇIK TUT', 1500);
}
/* --- antrenman (bot) --- */
function botDown(now) {
  S.kills++; S.streak++; addXp(XP.botKill, 'ELEME'); feed('SEN', 'BOT', W().name); for (const k of WKEYS) S.inv[k].mags++; S.enemyDownUntil = now + BOT.respawn;
  sfx.down(); setTimeout(sfx.good, 350); banner(streakText()); toast('+1 ŞARJÖR', 2000); hitMarker(true, true); bodyFlash(true);
  setTimeout(() => { S.ehp = S.emax; ui(); }, BOT.respawn);
}
function botTick(now) {
  if (S.dead || now < S.enemyDownUntil) return;
  if (!S.lm) { S.botNext = Math.max(S.botNext, now + 900); return; }
  if (now < S.botNext) return;
  S.botNext = now + 1300 + Math.random() * 1700; sfx.incoming();
  if (Math.random() < 0.6) setTimeout(() => { if (S.dead || S.paused || S.net) return; const d = 18 + Math.round(Math.random() * 30); S.hp -= d; hurtFx(d); if (S.hp <= 0) { const acc = S.shots ? Math.round(S.hits / S.shots * 100) : 0; finish('VURULDUN', `Eleme: ${S.kills} · İsabet: %${acc} · Süre: ${fmt(S.time)}`); } ui(); }, 90);
}
function resetState() {
  clearTimeout(reloadT[0]); clearTimeout(reloadT[1]);
  $('stage').classList.remove('dying');
  Object.assign(S, { dmgOut: 0, dmgIn: 0, heads: 0, best: 0, bestStreak: 0, xp: 0, streak: 0, paused: false, dead: false, kills: 0, eKills: 0, shots: 0, hits: 0, time: 0, reloading: false, firing: false, aiming: false, bloom: 0, enemyDownUntil: 0, eAlive: true, phase: 'fight', role: null, w: 'ak', swap: 0, away: false, darkSince: 0 });
  resetInv(); buildAmmoBar(); removeCrate(); clearDrones(); S.score = 0; S.wave = 0; S.nades = 2; S.flashes = 2; nade = null; nadeMesh.visible = false; nadeShadow.visible = false; clearBlasts(); $('threat').className = 'sh'; $('vig').style.opacity = 0; $('hurt').style.opacity = 0; $('dark').classList.remove('on');
}
function startSolo() {
  resetState(); Object.assign(S, { net: false, mode: 'solo', maxHp: BOT.playerHp, hp: BOT.playerHp, emax: BOT.enemyHp, ehp: BOT.enemyHp, botNext: performance.now() + 3000, crateNext: performance.now() + 15000 });
  enterGame();
}
function startRange() {
  resetState(); Object.assign(S, { net: false, mode: 'range', maxHp: BOT.playerHp, hp: BOT.playerHp, crateNext: performance.now() + 25000 });
  for (const k of WKEYS) S.inv[k].mags = 5;
  rangeFwd.set(0, 0, -1).applyQuaternion(devQ); rangeFwd.y = 0; if (rangeFwd.lengthSq() < 1e-4) rangeFwd.set(0, 0, -1); rangeFwd.normalize();   // drone'lar oyuncunun baktığı yönde belirir
  enterGame(); startWave();
}
function startNetMatch(m) {
  resetState(); Object.assign(S, { net: true, mode: m.mode, maxHp: m.hp, emax: m.hp, left: m.left, phase: m.phase });
  syncPlayers(m.players); enterGame(); sfx.go();
  banner(m.mode === 'hunt' ? (S.role === 'hider' ? 'SAKLAN!' : 'GÖZLERİNİ KAPAT') : 'BAŞLA!', 1500);
}
function endNetMatch(m) {
  syncPlayers(m.players);
  const won = m.winner === S.me, draw = m.winner == null;
  const why = { time: 'Süre doldu.', elim: won ? 'Rakibi eledin.' : 'Elendin.', found: won ? 'Saklananı buldun.' : 'Avcı seni buldu.', left: 'Rakip maçtan ayrıldı.' }[m.reason] || '';
  const acc = S.shots ? Math.round(S.hits / S.shots * 100) : 0;
  finish(draw ? 'BERABERE' : won ? 'KAZANDIN' : 'KAYBETTİN', `${why} Skor ${S.kills} - ${S.eKills} · İsabet %${acc}`, won);
  won ? sfx.good() : sfx.down();
}
function finish(title, msg, won = false, counted = true) {
  const died = S.hp <= 0 && !won; S.dead = true; S.firing = false; S.aiming = false; $('deadT').textContent = title; $('deadMsg').textContent = msg;
  const acc = S.shots ? Math.round(S.hits / S.shots * 100) : 0;
  $('sum').innerHTML = [['ELEME', S.kills], ['İSABET', '%' + acc], ['KAFA VURUŞU', S.heads], ['VERİLEN HASAR', Math.round(S.dmgOut)], ['ALINAN HASAR', Math.round(S.dmgIn)], ['EN İYİ ATIŞ', Math.round(S.best)], ['EN UZUN SERİ', S.bestStreak]]
    .map(([k, v]) => `<div><b>${v}</b><small>${k}</small></div>`).join('');
  if (counted) {
    if (S.net) addXp(XP.match + (won ? XP.win : 0));
    const before = levelOf(P.xp); P.xp += S.xp; P.matches++; if (won) P.wins++; P.kills += S.kills; P.shots += S.shots; P.hits += S.hits; saveP();
    const after = levelOf(P.xp), opened = SKINS.filter(k => k.lvl > before && k.lvl <= after).map(k => k.name);
    $('xpLine').textContent = `+${S.xp} XP · SEVİYE ${after} · ${rankOf(after)}` + (after > before ? ' · SEVİYE ATLADIN!' : '') + (opened.length ? ' · YENİ KAPLAMA: ' + opened.join(', ') : '');
    if (after > before) setTimeout(sfx.good, 500);
  } else $('xpLine').textContent = '';
  S.xp = 0;
  $('againBtn').textContent = S.net ? 'RÖVANŞ' : 'TEKRAR OYNA'; $('againBtn').disabled = false; $('pause').hidden = true; ui();
  if (died) { $('stage').classList.add('dying'); setTimeout(() => { if (S.dead && S.running) $('dead').hidden = false; }, 1500); }   // ölüm kamerası: görüntü solar, yana devrilir
  else $('dead').hidden = false;
}
function enterGame() {
  for (const id of ['start', 'lobby', 'dead', 'pause']) $(id).hidden = true;
  $('hud').hidden = false; shadowAnchor(); S.running = true; S.lmAt = performance.now(); resize(); poseLoop(); ui();
}
function toMenu() {
  S.running = false; S.net = false; net.send({ t: 'leave' }); net.room = null;
  for (const id of ['lobby', 'dead', 'pause', 'hud']) $(id).hidden = true;
  $('start').hidden = false; $('stage').classList.remove('low', 'dying'); setMenuBusy(false); $('startMsg').textContent = ''; renderProfile();
}

/* ================= ortam ışığı + kamera kapatma tespiti ================= */
const lumC = document.createElement('canvas'); lumC.width = lumC.height = 8; const lumX = lumC.getContext('2d', { willReadFrequently: true });
let lumAt = 0, lum = 0.5, warnAt = 0; const amb = new THREE.Color(1, 1, 1);
function sampleLight(now) {
  if (now - lumAt < 400 || !video.videoWidth) return; lumAt = now;
  try {
    lumX.drawImage(video, 0, 0, 8, 8); const d = lumX.getImageData(0, 0, 8, 8).data; let r = 0, g = 0, b = 0;
    for (let i = 0; i < d.length; i += 4) { r += d[i]; g += d[i + 1]; b += d[i + 2]; }
    const n = d.length / 4 * 255; r /= n; g /= n; b /= n; lum = 0.2126 * r + 0.7152 * g + 0.0722 * b; const m = Math.max(r, g, b, 0.001);
    amb.setRGB(0.55 + 0.45 * r / m, 0.55 + 0.45 * g / m, 0.55 + 0.45 * b / m); hemi.color.lerp(amb, 0.3); sun.color.lerp(amb, 0.3);
    hemi.intensity += ((0.7 + lum * 2.0) - hemi.intensity) * 0.3; sun.intensity += ((0.8 + lum * 3.2) - sun.intensity) * 0.3;
    scene.environmentIntensity += ((0.25 + lum * 0.9) - scene.environmentIntensity) * 0.3;
  } catch (e) {}
}
function setAway(v) { if (S.away === v) return; S.away = v; if (S.net) net.send({ t: 'away', v }); if (v) S.firing = false; }
function awayCheck(now) {
  // kamerayı elle kapatmak ya da uygulamadan çıkmak saklanmak sayılmaz
  if (lum < 0.025) { if (!S.darkSince) S.darkSince = now; } else S.darkSince = 0;
  const covered = S.darkSince && now - S.darkSince > 2500;
  setAway(document.hidden || !!covered);
  if (covered && now - warnAt > 1200) { warnAt = now; toast('KAMERAYI KAPATMA · CAN KAYBEDERSİN', 1300); }
}

/* ================= ana döngü ================= */
function resize() {
  const w = innerWidth, h = innerHeight;
  renderer.setPixelRatio(Math.min(devicePixelRatio || 1, 2)); renderer.setSize(w, h, false); camera.aspect = w / h;
  const d = $('dbg'); d.width = w; d.height = h;
}
addEventListener('resize', resize); addEventListener('orientationchange', () => setTimeout(resize, 250)); resize();
let lastT = performance.now(), beatAt = 0; const dctx = $('dbg').getContext('2d');
function frame() {
  requestAnimationFrame(frame);
  const now = performance.now(), rawDt = (now - lastT) / 1000, dt = Math.min(rawDt, 0.05); lastT = now;
  const live = S.running && !S.paused, w = W();
  if (live && !S.dead) {
    S.time += Math.min(rawDt, 0.5);
    if (S.firing && w.auto) fire(now);
    if (S.mode === 'range') {
      dronesUpdate(dt, now); if (!S.dead && !S.crate && now > S.crateNext) spawnCrate({ id: now, kind: Math.random() < 0.7 ? 'hp' : 'ammo', yaw: Math.random() * 120 - 60, pitch: Math.random() * 15 });
    } else if (!S.net) { botTick(now); if (!S.crate && now > S.crateNext) spawnCrate({ id: now, kind: Math.random() < 0.5 ? 'hp' : 'ammo', yaw: Math.random() * 220 - 110, pitch: Math.random() * 25 - 5 }); }
    awayCheck(now);
    if (S.hp / S.maxHp < 0.3 && S.hp > 0 && now - beatAt > 900) { beatAt = now; sfx.beat(); }
  }
  if (!S.firing) S.bloom = Math.max(0, S.bloom - dt * 0.09);
  S.kick = Math.max(0, S.kick - dt * 9); S.swap = Math.max(0, S.swap - Math.min(rawDt, 0.3) * 2.2);   // düşük kare hızında da 0,45 sn
  S.ads += ((S.aiming && !S.reloading && S.swap < 0.05 ? 1 : 0) - S.ads) * Math.min(1, dt * 12);
  zoom = 1 + (w.zoom - 1) * S.ads;
  const scoped = !!w.scope && S.ads > 0.6;
  $('scope').style.opacity = w.scope ? clamp((S.ads - 0.6) / 0.25, 0, 1) : 0;

  const sx = (Math.random() - 0.5) * S.kick * 9, sy = -S.kick * 6 + (Math.random() - 0.5) * S.kick * 4, sr = (Math.random() - 0.5) * S.kick * 0.5;   // geri tepme sarsıntısı
  video.style.transform = `translate(${sx.toFixed(1)}px,${sy.toFixed(1)}px) rotate(${sr.toFixed(2)}deg) scale(${(zoom * (1 + S.kick * 0.006)).toFixed(3)})`;

  // jiroskop: telefonu çevirince silah hafif geriden gelir
  dQ.copy(prevQ).invert().multiply(devQ); prevQ.copy(devQ);
  sway.x += (clamp(-dQ.y * 0.9, -0.02, 0.02) - sway.x) * Math.min(1, dt * 7); sway.y += (clamp(dQ.x * 0.9, -0.02, 0.02) - sway.y) * Math.min(1, dt * 7);
  world.quaternion.copy(devQ).invert();
  // telefonu yana yatırınca silah da o yöne yatıp kayar (köşeden bakma hissi)
  const tilt = gyro ? -Math.asin(clamp(_lr.set(1, 0, 0).applyQuaternion(devQ).y, -1, 1)) : 0, dead = Math.abs(tilt) < 0.07 ? 0 : tilt - Math.sign(tilt) * 0.07;
  S.lean += ((P.lean === false ? 0 : clamp(dead, -0.6, 0.6) * LEAN_DIR) - S.lean) * Math.min(1, dt * 8); S.bestStreak = Math.max(S.bestStreak, S.streak);

  const asp = camera.aspect, baseFov = asp >= 1 ? 50 : THREE.MathUtils.radToDeg(2 * Math.atan(Math.tan(rad(25)) * Math.min(1.9, 1.15 / asp)));
  camera.fov = baseFov - ADS.fov * S.ads; camera.updateProjectionMatrix();
  const t = now / 1000, idle = 1 - S.ads * 0.8, dip = Math.sin(Math.min(1, S.swap) * Math.PI) * 0.26;
  if (rigKey !== S.w && S.swap < 0.55 && rigs[S.w]) showRig(S.w);   // silah aşağı inmişken model değişir
  gunPivot.visible = !scoped;
  const pf = asp < 1 ? (1 - S.ads) * clamp((1 - asp) * 2.2, 0, 1) : 0;
  gunPivot.position.set(ADS.x * S.ads + PORT.x * pf + Math.sin(t * 1.3) * 0.0015 * idle + sway.x, ADS.y * S.ads + PORT.y * pf + Math.sin(t * 2.1) * 0.0012 * idle + sway.y - dip, ADS.z * S.ads + PORT.z * pf + S.kick * 0.012 * (1 - S.ads * 0.5));
  gunPivot.position.x += S.lean * 0.07 * (1 - S.ads * 0.6); gunPivot.position.y -= Math.abs(S.lean) * 0.02;
  rsStep(dt);
  _fw.set(0, 0, -1).applyQuaternion(devQ);
  const lowTarget = gyro ? clamp((-0.45 - _fw.y) / 0.4, 0, 1) * (1 - S.ads) : 0;
  lowT += (lowTarget * lowTarget * (3 - 2 * lowTarget) - lowT) * Math.min(1, dt * 6);
  gunPivot.position.x += RS.px + 0.01 * lowT; gunPivot.position.y += RS.py - 0.018 * lowT; gunPivot.position.z += RS.pz + 0.03 * lowT;
  const kickRot = S.kick * 0.035 * (1 - S.ads * 0.5), roll = -S.lean * 0.55 + RS.rz + 0.24 * lowT;
  gunPivot.rotation.set(kickRot + ADS.rx * S.ads + dip * 3 + RS.rx - 0.3 * lowT, ADS.ry * S.ads - sway.x * 2 + RS.ry - 0.1 * lowT, roll);
  // artı işareti namlunun baktığı yeri izler: geri tepince kalkar, yaylanınca kayar, silah yatınca döner
  { const f = innerHeight / (2 * Math.tan(rad(camera.fov / 2))), yawD = clamp(-sway.x * 2 + RS.ry, -0.2, 0.2), upD = clamp(kickRot + RS.rx, -0.2, 0.24);
    aim.x = -Math.tan(yawD) * f * 0.85; aim.y = -Math.tan(upD) * f * 0.85; aim.roll = roll; }
  shadowUpdate(dt); bodycamUpdate(dt);
  nadeUpdate(dt); blastUpdate(dt);
  if (S.crate) { crateShown += (S.crate.dist - crateShown) * Math.min(1, dt * 6); crateMesh.position.copy(crateDir).multiplyScalar(crateShown); crateMesh.rotation.y += dt * 1.2; crateMesh.rotation.x = Math.sin(t * 1.5) * 0.15; crateGlow.material.opacity = 0.28 + Math.sin(t * 4) * 0.1; }
  gear.update(gearOn && live && S.lm && S.phase !== 'hide' ? S.lm.map(toScreen) : null, dt);
  mixer?.update(dt); fxUpdate(dt); sampleLight(now);
  if (menuOn()) { menu3d.update(dt, camera.aspect); renderer.render(menu3d.scene, menu3d.cam); } else renderer.render(scene, camera);

  // nişangah
  const g = 5 + spreadPx(), c = $('cross').children;
  c[1].style.left = (-g - 9) + 'px'; c[2].style.left = g + 'px'; c[3].style.top = (-g - 9) + 'px'; c[4].style.top = g + 'px';
  $('cross').style.opacity = scoped || lowT > 0.6 ? 0 : S.reloading || !canShoot() ? 0.3 : 1;
  $('cross').style.transform = `translate(${aim.x.toFixed(1)}px,${aim.y.toFixed(1)}px) rotate(${(-aim.roll * 57.3).toFixed(1)}deg)`;
  const onTarget = live && !S.dead && !S.reloading && canShoot() && (S.net ? S.eAlive : now > S.enemyDownUntil) && !!hitTest({ x: innerWidth / 2 + aim.x, y: innerHeight / 2 + aim.y });
  $('cross').classList.toggle('tg', onTarget);            // hedefin üstündeyken nişangah kırmızı
  const ring = $('relRing'); ring.style.opacity = S.reloading ? 1 : 0;
  if (S.reloading) $('relArc').style.strokeDashoffset = 175.9 * (1 - clamp((now - S.relStart) / S.relDur, 0, 1));

  // rakip can barı
  const z = live ? bodyZones() : null, e = $('ehp'), eUp = S.net ? S.eAlive : now > S.enemyDownUntil;
  if (z && (z.head || z.torso) && eUp && S.phase !== 'hide' && S.mode !== 'range') {
    const top = z.head ? { x: z.head.c.x, y: z.head.c.y - z.head.r * 1.9 } : { x: z.torso.a.x, y: z.torso.a.y - z.ref * 0.9 };
    e.style.opacity = 1; e.style.left = top.x + 'px'; e.style.top = Math.max(50, top.y) + 'px';
  } else e.style.opacity = 0;
  if (live && !S.dead && !S.away) {
    const lost = !S.lm && now - S.lmAt > 1500 && canShoot() && S.mode !== 'range', te = $('toast');
    if (lost && !te.classList.contains('on')) { te.textContent = 'RAKİBİ KADRAJDA TUT'; te.classList.add('on'); toastSticky = true; }
    else if (!lost && toastSticky) { te.classList.remove('on'); toastSticky = false; }
  }
  // kutu oku
  const ar = $('arrow');
  if (S.crate && live) {
    const p = crateScreen(), on = p.front && p.x > 30 && p.x < innerWidth - 30 && p.y > 0 && p.y < innerHeight, m = Math.max(1, Math.round(S.crate.dist)), lb = $('crateLbl');
    ar.className = 'sh' + (on ? '' : p.side < 0 ? ' l' : ' r'); ar.innerHTML = on ? '' : (p.side < 0 ? '◀' : '▶') + `<small>KUTU · ${m} m</small>`;
    lb.style.opacity = on ? 1 : 0;
    if (on) { lb.style.left = p.x + 'px'; lb.style.top = (p.y + shortSide() * 0.11 * CRATE_START / crateShown) + 'px'; lb.textContent = `${S.crate.kind === 'hp' ? 'CAN' : 'MERMİ'} · ${m} m`; }
  }
  // süre + saklambaç karartması
  if (S.net) {
    S.left = Math.max(0, S.left - rawDt * 1000); $('timer').textContent = fmt(S.left / 1000);
    const dark = S.phase === 'hide' && S.role === 'seeker' && !S.dead; $('dark').classList.toggle('on', dark);
    if (dark) { $('darkT').textContent = 'GÖZLERİNİ KAPAT · RAKİP SAKLANIYOR'; $('darkN').textContent = Math.ceil(S.left / 1000); }
    else if (S.phase === 'hide' && S.role === 'hider' && !toastSticky) { const te = $('toast'); te.textContent = 'SAKLAN · ' + Math.ceil(S.left / 1000) + ' SN'; te.classList.add('on'); clearTimeout(toastT); toastT = setTimeout(() => te.classList.remove('on'), 600); }
  } else $('timer').textContent = fmt(S.time);

  if (DEBUG) {
    dctx.clearRect(0, 0, innerWidth, innerHeight);
    if (z) { dctx.lineWidth = 2; dctx.strokeStyle = 'rgba(0,255,120,.9)';
      if (z.head) { dctx.beginPath(); dctx.arc(z.head.c.x, z.head.c.y, z.head.r, 0, 7); dctx.stroke(); }
      const cap = (s, col) => { dctx.strokeStyle = col; dctx.lineCap = 'round'; dctx.lineWidth = s.r * 2; dctx.globalAlpha = 0.35; dctx.beginPath(); dctx.moveTo(s.a.x, s.a.y); dctx.lineTo(s.b.x, s.b.y); dctx.stroke(); dctx.globalAlpha = 1; };
      if (z.torso) cap(z.torso, '#39f'); z.limbs.forEach(l => cap(l, '#fc3')); }
  }
}

/* ================= girişler ================= */
function hold(el, down, up) {
  el.addEventListener('pointerdown', e => { e.preventDefault(); try { el.setPointerCapture(e.pointerId); } catch (_) {} el.classList.add('dn'); down(); });
  const end = e => { e.preventDefault(); el.classList.remove('dn'); up && up(); };
  el.addEventListener('pointerup', end); el.addEventListener('pointercancel', end);
}
hold($('fireBtn'), () => { S.firing = true; fire(performance.now()); }, () => { S.firing = false; });
hold($('aimBtn'), () => { if (canShoot()) S.aiming = true; }, () => { S.aiming = false; });
hold($('relBtn'), reload); hold($('swapBtn'), swapWeapon);
hold($('nadeBtn'), () => throwNade('nade')); hold($('flashBtn'), () => throwNade('flash'));
addEventListener('keydown', e => { if (e.repeat || e.target.tagName === 'INPUT') return; if (e.code === 'Space') { S.firing = true; fire(performance.now()); } if (e.code === 'KeyR') reload(); if (e.code === 'KeyQ') swapWeapon(); if (e.code === 'KeyG') throwNade('nade'); if (e.code === 'KeyF') throwNade('flash'); if (e.code === 'ShiftLeft') S.aiming = true; });
addEventListener('keyup', e => { if (e.code === 'Space') S.firing = false; if (e.code === 'ShiftLeft') S.aiming = false; });
for (const ev of ['contextmenu', 'gesturestart', 'dblclick']) document.addEventListener(ev, e => e.preventDefault());
document.addEventListener('touchmove', e => { if (!e.target.closest('.scr')) e.preventDefault(); }, { passive: false });

function setPause(p) {
  if (!S.running || S.dead) return;
  if (S.net) { $('pauseT').textContent = 'MAÇ DEVAM EDİYOR'; $('pause').hidden = !p; return; }   // çevrimiçi maç durmaz
  S.paused = p; S.firing = false; $('pauseT').textContent = 'DURAKLATILDI'; $('pause').hidden = !p; if (!p) AC?.resume();
}
$('pauseBtn').addEventListener('click', () => setPause(true));
$('resumeBtn').addEventListener('click', () => setPause(false));
$('quitBtn').addEventListener('click', toMenu); $('menuBtn').addEventListener('click', toMenu);
document.addEventListener('visibilitychange', () => { if (document.hidden && !S.net) setPause(true); if (S.net && S.running) setAway(document.hidden); });
$('againBtn').addEventListener('click', () => {
  if (S.net) { net.send({ t: 'ready', v: true }); $('againBtn').disabled = true; $('againBtn').textContent = 'RAKİP BEKLENİYOR…'; }
  else if (S.mode === 'range') startRange(); else startSolo();
});

/* ================= menü + lobi ================= */
let camOpen = false, menuMode = 'timed';
async function openCamera() {
  if (camOpen) return;
  const tv = qs.get('testvideo');
  if (tv) { video.src = tv; video.loop = true; await video.play(); if (qs.has('still')) { video.pause(); video.currentTime = +qs.get('still'); await new Promise(r => video.addEventListener('seeked', r, { once: true })); } camOpen = true; return; }
  if (!navigator.mediaDevices?.getUserMedia) throw new Error('Bu tarayıcı kameraya erişemiyor. Sayfayı https ile Safari veya Chrome’da aç.');
  video.srcObject = await navigator.mediaDevices.getUserMedia({ audio: false, video: { facingMode: { ideal: 'environment' }, width: { ideal: 1280 }, height: { ideal: 720 } } });
  await video.play(); camOpen = true;
}
/* kamera, ses, jiroskop izinleri: hepsi kullanıcının dokunuşuyla istenir */
async function prepare() {
  const g = initGyro();                                  // iOS: izin isteği dokunuşla aynı anda başlamalı
  await initAudio().catch(() => {}); await g; await openCamera();
  if (!window.Capacitor?.isNativePlatform?.()) {        // uygulamada gereksiz: iOS 'tam ekran' şeridi çıkarıyor
    try { await document.documentElement.requestFullscreen?.({ navigationUI: 'hide' }); await screen.orientation?.lock?.('landscape'); } catch (_) {}
  }
  try { await navigator.wakeLock?.request('screen'); } catch (_) {}
}
const camErr = e => e?.name === 'NotAllowedError' ? 'Kamera izni verilmedi. Tarayıcı ayarlarından kameraya izin verip tekrar dene.' : (e?.message || String(e));
const btns = ['soloBtn', 'rangeBtn', 'createBtn', 'joinBtn'].map($);
function setMenuBusy(b) { btns.forEach(x => { x.disabled = b; }); }
const myName = () => { const n = $('nameInp').value.trim() || 'Oyuncu'; try { localStorage.setItem('ard_name', n); } catch (_) {} return n; };
try { $('nameInp').value = localStorage.getItem('ard_name') || ''; } catch (_) {}
$('modeSeg').addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; menuMode = b.dataset.m; [...$('modeSeg').children].forEach(x => x.classList.toggle('on', x === b)); });
$('rangeBtn').addEventListener('click', async () => { setMenuBusy(true); try { await prepare(); startRange(); } catch (e) { $('startMsg').textContent = camErr(e); setMenuBusy(false); } });
$('soloBtn').addEventListener('click', async () => { setMenuBusy(true); try { await prepare(); startSolo(); } catch (e) { $('startMsg').textContent = camErr(e); setMenuBusy(false); } });
async function goOnline(msg) {
  setMenuBusy(true); $('startMsg').textContent = 'Bağlanıyor…';
  try { await prepare(); await net.connect(); net.send({ ...msg, name: myName(), lvl: levelOf(P.xp) }); } catch (e) { $('startMsg').textContent = camErr(e); setMenuBusy(false); }
}
$('createBtn').addEventListener('click', () => goOnline({ t: 'create', mode: menuMode }));
$('joinBtn').addEventListener('click', () => { const c = $('codeInp').value.trim(); if (!/^\d{4}$/.test(c)) { $('startMsg').textContent = '4 haneli oda kodunu yaz.'; return; } goOnline({ t: 'join', code: c }); });
function showLobby(m) {
  if (S.running && !S.dead) return;                      // maç sırasında gelen oda bilgisi ekranı değiştirmez
  const me = meP(m.players);
  $('codeBig').textContent = m.code; $('lobbyMode').textContent = MODE_NAMES[m.mode] || '';
  $('plist').innerHTML = '';
  for (const p of m.players) { const d = document.createElement('div'), n = document.createElement('span'), s = document.createElement('i'); n.textContent = `${p.name}${p.id === S.me ? ' (sen)' : ''} · Sv. ${p.lvl || 1} ${rankOf(p.lvl || 1)}`; s.textContent = p.ready ? 'HAZIR' : 'bekliyor'; if (p.ready) s.className = 'ok'; d.append(n, s); $('plist').appendChild(d); }
  $('readyBtn').textContent = me?.ready ? 'HAZIR ✓' : 'HAZIRIM'; $('readyBtn').dataset.on = me?.ready ? '1' : '';
  if (m.state !== 'countdown') $('lobbyMsg').textContent = m.players.length < 2 ? 'Arkadaşın aynı adresi açıp bu kodu girsin.' : 'İkiniz de hazır olunca maç başlar.';
  if (S.dead && $('dead').hidden === false) return;       // maç sonu ekranı açıkken lobiye atlama
  $('start').hidden = true; $('hud').hidden = true; $('lobby').hidden = false;
}
$('readyBtn').addEventListener('click', () => net.send({ t: 'ready', v: !$('readyBtn').dataset.on }));
$('leaveBtn').addEventListener('click', toMenu);

function renderProfile() {
  const l = levelOf(P.xp), a = xpTotal(l - 1), b = xpTotal(l), acc = P.shots ? Math.round(P.hits / P.shots * 100) : 0;
  $('profRank').textContent = `SEVİYE ${l} · ${rankOf(l)}`; $('profBar').style.width = ((P.xp - a) / (b - a) * 100) + '%';
  $('profStat').textContent = `${P.xp - a} / ${b - a} XP · ${P.matches} maç · ${P.wins} galibiyet · ${P.kills} eleme · isabet %${acc}`;
}
function renderArmory() {
  const l = levelOf(P.xp), box = $('skins'); box.innerHTML = '';
  for (const k of SKINS) {
    const b = document.createElement('button'), open = l >= k.lvl; b.className = 'skin' + (P.skin === k.id ? ' on' : '') + (open ? '' : ' lock'); b.disabled = !open;
    const sw = document.createElement('i'); sw.style.background = k.css; const n = document.createElement('span'); n.textContent = k.name; const q = document.createElement('small'); q.textContent = open ? (P.skin === k.id ? 'SEÇİLİ' : 'AÇIK') : 'SEVİYE ' + k.lvl;
    b.append(sw, n, q); b.addEventListener('click', () => { P.skin = k.id; saveP(); applySkin(k.id); renderArmory(); }); box.appendChild(b);
  }
}
$('armoryBtn').addEventListener('click', () => { renderArmory(); $('start').hidden = true; $('armory').hidden = false; });
/* ayarlar: ses, titreşim, yatma, sol el */
let setFrom = 'start';
function applySettings() {
  if (OUT) OUT.gain.value = P.vol ?? 1; document.body.classList.toggle('lefty', !!P.lefty);
  $('volInp').value = Math.round((P.vol ?? 1) * 100); $('volVal').textContent = '%' + $('volInp').value;
  for (const [id, on] of [['vibSeg', P.vib !== false], ['leanSeg', P.lean !== false], ['camSeg', P.bodycam !== false], ['handSeg', !P.lefty]]) [...$(id).children].forEach((b, i) => b.classList.toggle('on', (i === 0) === on));
}
function openSettings(from) { setFrom = from; $(from).hidden = true; $('settings').hidden = false; applySettings(); }
$('setBtn').addEventListener('click', () => openSettings('start')); $('setBtn2').addEventListener('click', () => openSettings('pause'));
$('setBack').addEventListener('click', () => { $('settings').hidden = true; $(setFrom).hidden = false; });
$('volInp').addEventListener('input', e => { P.vol = e.target.value / 100; saveP(); applySettings(); });
$('volInp').addEventListener('change', () => { initAudio().then(() => sfx.shot('pistol')); });
for (const [id, key, first] of [['vibSeg', 'vib', true], ['leanSeg', 'lean', true], ['camSeg', 'bodycam', true], ['handSeg', 'lefty', false]]) [...$(id).children].forEach((b, i) => b.addEventListener('click', () => { P[key] = i === 0 ? first : !first; saveP(); applySettings(); if (key === 'vib') buzz(2); }));
applySettings();
$('armoryBack').addEventListener('click', () => { $('armory').hidden = true; $('start').hidden = false; });
/* ilk açılışta güvenlik uyarısı */
try { if (!localStorage.getItem('ard_safe')) $('safety').hidden = false; } catch (_) { $('safety').hidden = false; }
$('safeBtn').addEventListener('click', () => { $('safety').hidden = true; try { localStorage.setItem('ard_safe', '1'); } catch (_) {} });
renderProfile();

Promise.all([gunReady, poseReady, sndReady, droneReady]).then(() => {
  setMenuBusy(false); $('soloBtn').textContent = 'ANTRENMAN (BOT)';
  if (qs.has('autostart')) $('soloBtn').click();
}).catch(e => { $('startMsg').textContent = 'Yükleme hatası: ' + (e?.message || e); $('soloBtn').textContent = 'HATA'; });

ui(); frame();
if (DEBUG) Object.assign(window, { __devQ: devQ, __gyro: v => { gyro = v; }, __aim: aim, __S: S, __ADS: ADS, __zones: bodyZones, __hit: hitTest, __fire: fire, __net: net, __swap: swapWeapon, __spawnCrate: spawnCrate, __crate: crateScreen, __step: onStep, __range: startRange, __drones: drones, __scr: scr, __nade: throwNade, __rigs: rigs, __GUNS: GUNS, __showRig: showRig, __blasts: blasts, __nadeMesh: nadeMesh, __P: P, __skin: applySkin, __finish: finish, __PORT: PORT });

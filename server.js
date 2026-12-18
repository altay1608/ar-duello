// AR Düello - oyun dosyalarını sunar ve 1v1 odaları yönetir.
// Can, skor, süre ve hasar sunucuda tutulur; istemci sadece "şuraya isabet ettirdim" der.
const http = require('http');
const fs = require('fs');
const path = require('path');
const { WebSocketServer } = require('ws');

const PORT = process.env.PORT || 8080;
const PUB = path.join(__dirname, 'public');
const WEAPONS = JSON.parse(fs.readFileSync(path.join(PUB, 'weapons.json'), 'utf8'));
const ZONES = ['head', 'torso', 'limb'];

const MODES = {
  timed:   { hp: 500, duration: 180000, respawn: 3000, crates: true },   // 3 dk, en çok eleme kazanır
  onelife: { hp: 500, duration: 300000, crates: true },                  // ilk eleme maçı bitirir
  hunt:    { hp: 300, hide: 20000, duration: 90000, crates: false },     // saklambaç: avcı süre dolmadan bulmalı
};
const AWAY_GRACE = 4000, AWAY_DMG = 25, CRATE_EVERY = 25000, CRATE_HEAL = 150;
const SHIELD_MS = 4000, SHIELD_COOLDOWN = 25000;   // kalkan: 4 sn hasar almaz, 25 sn'de bir

/* ---------- sıralama: oyuncunun toplam XP / galibiyet / elemesi (dosyada saklanır) ---------- */
const DATA = process.env.STATE_DIRECTORY || path.join(__dirname, 'data');
const BOARD_FILE = path.join(DATA, 'board.json');
let board = new Map();
try { board = new Map(Object.entries(JSON.parse(fs.readFileSync(BOARD_FILE, 'utf8')))); } catch { }
let boardDirty = false;
setInterval(() => {
  if (!boardDirty) return; boardDirty = false;
  try { fs.mkdirSync(DATA, { recursive: true }); fs.writeFileSync(BOARD_FILE + '.tmp', JSON.stringify(Object.fromEntries(board))); fs.renameSync(BOARD_FILE + '.tmp', BOARD_FILE); }
  catch (e) { console.error('sıralama kaydedilemedi', e.message); }
}, 10000);
const lvlOf = xp => Math.min(99, 1 + Math.floor(Math.sqrt(xp / 120)));
const sortedBoard = () => [...board.entries()].sort((a, b) => b[1].xp - a[1].xp || b[1].wins - a[1].wins);
const rowOf = (pid, v, rank) => ({ rank, name: v.name, lvl: lvlOf(v.xp), xp: v.xp, wins: v.wins, kills: v.kills, me: false });
const scoreHits = new Map();   // ip -> {n, t}  (sel koruması)
function readBody(req, cb) {
  let n = 0, chunks = [];
  req.on('data', c => { n += c.length; if (n > 2048) { req.destroy(); return; } chunks.push(c); });
  req.on('end', () => { try { cb(JSON.parse(Buffer.concat(chunks).toString('utf8'))); } catch { cb(null); } });
}
function api(req, res, p) {
  const json = (code, o) => res.writeHead(code, { 'content-type': 'application/json; charset=utf-8', 'cache-control': 'no-store' }).end(JSON.stringify(o));
  if (p === '/api/top' && req.method === 'GET') {
    const pid = String(new URL(req.url, 'http://x').searchParams.get('pid') || '').slice(0, 80);
    const all = sortedBoard(); const top = all.slice(0, 20).map(([id, v], i) => Object.assign(rowOf(id, v, i + 1), { me: id === pid }));
    const i = pid ? all.findIndex(([id]) => id === pid) : -1;
    return json(200, { top, me: i >= 0 ? Object.assign(rowOf(pid, all[i][1], i + 1), { me: true }) : null, total: all.length });
  }
  if (p === '/api/score' && req.method === 'POST') {
    const ip = String(req.headers['x-forwarded-for'] || req.socket.remoteAddress || '').split(',')[0].trim(), t = now();
    const h = scoreHits.get(ip) || { n: 0, t }; if (t - h.t > 60000) { h.n = 0; h.t = t; } h.n++; scoreHits.set(ip, h);
    if (h.n > 20) return json(429, { ok: false });
    return readBody(req, b => {
      const pid = b && typeof b.pid === 'string' ? b.pid.replace(/[^A-Za-z0-9_-]/g, '').slice(0, 80) : '';
      if (pid.length < 8) return json(400, { ok: false });
      const n = (v, max) => Math.max(0, Math.min(max, parseInt(v, 10) || 0));
      const prev = board.get(pid) || { xp: 0, wins: 0, kills: 0 };
      // değerler sadece artabilir ve tek seferde makul ölçüde
      const v = { name: cleanName(b.name), xp: Math.max(prev.xp, n(b.xp, prev.xp + 20000)), wins: Math.max(prev.wins, n(b.wins, prev.wins + 50)), kills: Math.max(prev.kills, n(b.kills, prev.kills + 500)), at: t };
      board.set(pid, v); boardDirty = true;
      if (board.size > 50000) { const old = [...board.entries()].sort((a, c) => a[1].at - c[1].at)[0]; board.delete(old[0]); }
      const all = sortedBoard(); json(200, { ok: true, rank: all.findIndex(([id]) => id === pid) + 1, total: all.length });
    });
  }
  json(404, { ok: false });
}

/* ---------- statik dosyalar ---------- */
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.json': 'application/json; charset=utf-8', '.css': 'text/css; charset=utf-8',
  '.glb': 'model/gltf-binary', '.webp': 'image/webp', '.mp3': 'audio/mpeg', '.wasm': 'application/wasm', '.data': 'application/octet-stream', '.tflite': 'application/octet-stream',
  '.binarypb': 'application/octet-stream', '.png': 'image/png', '.jpg': 'image/jpeg', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.mp4': 'video/mp4' };
const server = http.createServer((req, res) => {
  let p;
  try { p = decodeURIComponent(new URL(req.url, 'http://x').pathname); } catch { res.writeHead(400).end(); return; }
  if (p.startsWith('/api/')) { api(req, res, p); return; }
  if (p === '/health') { res.writeHead(200, { 'content-type': 'application/json' }).end(JSON.stringify({ ok: true, rooms: rooms.size })); return; }
  if (p.endsWith('/')) p += 'index.html';
  const file = path.normalize(path.join(PUB, p));
  if (!file.startsWith(PUB + path.sep)) { res.writeHead(403).end(); return; }
  fs.stat(file, (err, st) => {
    if (err || !st.isFile()) { res.writeHead(404).end('Bulunamadı'); return; }
    const longCache = /^\/(vendor|assets)\//.test(p);
    res.writeHead(200, { 'content-type': MIME[path.extname(file)] || 'application/octet-stream', 'content-length': st.size,
      'cache-control': longCache ? 'public, max-age=604800' : 'no-cache' });
    fs.createReadStream(file).pipe(res);
  });
});

/* ---------- odalar ---------- */
const rooms = new Map();
let nextId = 1;
const now = () => Date.now();
const send = (p, m) => { if (p.ws.readyState === 1) p.ws.send(JSON.stringify(m)); };
const cast = (r, m) => r.players.forEach(p => send(p, m));
const other = (r, p) => r.players.find(q => q !== p);
const view = p => ({ id: p.id, name: p.name, lvl: p.lvl, ready: p.ready, hp: p.hp, kills: p.kills, deaths: p.deaths, alive: p.alive, role: p.role, away: !!p.awaySince });
function mkCode() { let c; do { c = String(Math.floor(1000 + Math.random() * 9000)); } while (rooms.has(c)); return c; }
function roomInfo(r) { r.players.forEach(p => send(p, { t: 'room', code: r.code, mode: r.mode, state: r.state, you: p.id, players: r.players.map(view) })); }
function remaining(r) { return Math.max(0, (r.phase === 'hide' ? r.phaseEnds : r.endsAt) - now()); }
function stateMsg(r) { return { t: 'state', left: remaining(r), phase: r.phase, players: r.players.map(view) }; }

function maybeStart(r) {
  if (r.players.length === 2 && r.players.every(p => p.ready) && (r.state === 'lobby' || r.state === 'ended')) {
    r.state = 'countdown'; r.startAt = now() + 3000; cast(r, { t: 'countdown', ms: 3000 }); roomInfo(r);
  }
}
function startMatch(r) {
  const M = MODES[r.mode], t = now();
  r.state = 'playing'; r.crate = null; r.nextCrate = t + 12000; r.lastState = 0;
  r.players.forEach(p => Object.assign(p, { hp: M.hp, kills: 0, deaths: 0, alive: true, lastShot: 0, respawnAt: 0, awaySince: 0, awayTick: 0, role: null, shieldUntil: 0, shieldReady: 0 }));
  if (r.mode === 'hunt') {
    r.flip = !r.flip;
    r.players[r.flip ? 0 : 1].role = 'seeker'; r.players[r.flip ? 1 : 0].role = 'hider';
    r.phase = 'hide'; r.phaseEnds = t + M.hide; r.endsAt = r.phaseEnds + M.duration;
  } else { r.phase = 'fight'; r.endsAt = t + M.duration; }
  cast(r, { t: 'start', mode: r.mode, hp: M.hp, left: remaining(r), phase: r.phase, players: r.players.map(view) });
}
function endMatch(r, winner, reason) {
  if (r.state !== 'playing') return;
  r.state = 'ended'; r.players.forEach(p => { p.ready = false; });
  cast(r, { t: 'end', winner: winner ? winner.id : null, reason, players: r.players.map(view) });
  roomInfo(r);
}
function damage(r, from, to, dmg, zone) {
  if (!to || !to.alive || r.state !== 'playing') return;
  if (to.shieldUntil > now() && zone !== 'penalty') { cast(r, { t: 'blocked', to: to.id }); return; }
  to.hp = Math.max(0, to.hp - dmg);
  cast(r, { t: 'hit', from: from ? from.id : null, to: to.id, dmg, zone, hp: to.hp });
  if (to.hp > 0) return;
  to.alive = false; to.deaths++;
  const killer = from || other(r, to);
  if (killer) killer.kills++;
  cast(r, { t: 'kill', killer: killer ? killer.id : null, victim: to.id, players: r.players.map(view) });
  if (r.mode === 'timed') to.respawnAt = now() + MODES.timed.respawn;
  else endMatch(r, killer, r.mode === 'hunt' ? 'found' : 'elim');
}
function tick() {
  const t = now();
  for (const r of rooms.values()) {
    if (!r.players.length) { if (t - r.emptyAt > 30000) rooms.delete(r.code); continue; }
    if (r.state === 'countdown' && t >= r.startAt) startMatch(r);
    if (r.state !== 'playing') continue;
    const M = MODES[r.mode];
    if (r.phase === 'hide' && t >= r.phaseEnds) { r.phase = 'seek'; cast(r, stateMsg(r)); }
    for (const p of r.players) {
      if (p.respawnAt && t >= p.respawnAt) { p.respawnAt = 0; p.alive = true; p.hp = M.hp; cast(r, { t: 'respawn', id: p.id, hp: p.hp }); }
      // kamerayı kapatan / uygulamadan çıkan oyuncu saklanmış sayılmaz: can kaybeder
      if (p.awaySince && p.alive && r.phase !== 'hide' && t - p.awaySince > AWAY_GRACE && t - p.awayTick >= 1000) { p.awayTick = t; damage(r, null, p, AWAY_DMG, 'penalty'); }
    }
    if (r.state !== 'playing') continue;
    if (M.crates && !r.crate && t >= r.nextCrate) {
      r.crate = { id: nextId++, kind: Math.random() < 0.5 ? 'hp' : 'ammo', yaw: Math.round(Math.random() * 220 - 110), pitch: Math.round(Math.random() * 25 - 5) };
      cast(r, { t: 'crate', ...r.crate });
    }
    if (t >= r.endsAt) {
      const [a, b] = r.players; let w = null;
      if (r.mode === 'hunt') w = r.players.find(p => p.role === 'hider');
      else if (a && b) w = a.kills !== b.kills ? (a.kills > b.kills ? a : b) : a.hp !== b.hp ? (a.hp > b.hp ? a : b) : null;
      endMatch(r, w, 'time'); continue;
    }
    if (t - r.lastState >= 1000) { r.lastState = t; cast(r, stateMsg(r)); }
  }
}
setInterval(tick, 250);

/* ---------- mesajlar ---------- */
const cleanName = s => String(s || '').replace(/[^\p{L}\p{N} _.-]/gu, '').trim().slice(0, 14) || 'Oyuncu';
const H = {
  create(p, m) {
    if (p.room) leave(p);
    const r = { code: mkCode(), mode: MODES[m.mode] ? m.mode : 'timed', state: 'lobby', players: [], flip: Math.random() < 0.5, emptyAt: 0 };
    rooms.set(r.code, r); join(p, r, m.name, m.lvl);
  },
  join(p, m) {
    const r = rooms.get(String(m.code || '').trim());
    if (!r) return send(p, { t: 'err', msg: 'Bu kodla oda bulunamadı.' });
    if (r.players.length >= 2) return send(p, { t: 'err', msg: 'Oda dolu.' });
    if (r.state === 'playing' || r.state === 'countdown') return send(p, { t: 'err', msg: 'Maç başlamış, bitmesini bekle.' });
    if (p.room) leave(p);
    join(p, r, m.name, m.lvl);
  },
  ready(p, m) { const r = p.room; if (!r || r.state === 'playing' || r.state === 'countdown') return; p.ready = m.v !== false; roomInfo(r); maybeStart(r); },
  mode(p, m) { const r = p.room; if (!r || r.players[0] !== p || r.state === 'playing' || r.state === 'countdown' || !MODES[m.mode]) return; r.mode = m.mode; roomInfo(r); },
  shot(p, m) {
    const r = p.room, w = WEAPONS[m.w];
    if (!r || r.state !== 'playing' || !p.alive || !w || r.phase === 'hide' || p.role === 'hider' || p.awaySince) return;
    const t = now();
    // tablodan hızlı ateş edilemez; silah değiştirmek de en az 300 ms sürer
    if (t - p.lastShot < (m.w === p.lastW ? 60000 / w.rpm * 0.75 : 300)) return;
    p.lastShot = t; p.lastW = m.w;
    const o = other(r, p); if (o) send(o, { t: 'shot', from: p.id, w: m.w });
    const hits = Array.isArray(m.hits) ? m.hits.slice(0, w.pellets) : [];
    let dmg = 0, best = null;
    for (const z of hits) if (ZONES.includes(z)) { dmg += w.dmg[z]; if (!best || ZONES.indexOf(z) < ZONES.indexOf(best)) best = z; }
    if (dmg > 0 && o) damage(r, p, o, dmg, best);
  },
  shield(p) {                                                      // kalkan: kısa süre hasar almaz
    const r = p.room, t = now(); if (!r || r.state !== 'playing' || !p.alive || t < (p.shieldReady || 0)) return;
    p.shieldUntil = t + SHIELD_MS; p.shieldReady = t + SHIELD_COOLDOWN;
    cast(r, { t: 'shield', id: p.id, ms: SHIELD_MS });
  },
  flash(p) {                                                       // flaş bombası: rakibin ekranı beyazlar
    const r = p.room, t = now(); if (!r || r.state !== 'playing' || !p.alive || r.phase === 'hide' || p.role === 'hider' || t - (p.lastFlash || 0) < 6000) return;
    p.lastFlash = t; const o = other(r, p); if (o) send(o, { t: 'flash' });
  },
  away(p, m) { const r = p.room; if (!r) return; p.awaySince = m.v ? (p.awaySince || now()) : 0; if (r.state === 'playing') cast(r, stateMsg(r)); },
  pickup(p, m) {
    const r = p.room; if (!r || r.state !== 'playing' || !r.crate || r.crate.id !== m.id || !p.alive) return;
    const c = r.crate; r.crate = null; r.nextCrate = now() + CRATE_EVERY;
    if (c.kind === 'hp') p.hp = Math.min(MODES[r.mode].hp, p.hp + CRATE_HEAL);
    cast(r, { t: 'crateGone', id: c.id, by: p.id, kind: c.kind, hp: p.hp });
  },
  leave(p) { leave(p); },
  ping(p, m) { send(p, { t: 'pong', c: m.c }); },
};
function join(p, r, name, lvl) {
  Object.assign(p, { room: r, name: cleanName(name), lvl: Math.min(99, Math.max(1, parseInt(lvl, 10) || 1)), ready: false, hp: MODES[r.mode].hp, kills: 0, deaths: 0, alive: true, role: null, awaySince: 0, awayTick: 0, lastShot: 0, respawnAt: 0 });
  r.players.push(p); roomInfo(r);
}
function leave(p) {
  const r = p.room; if (!r) return; p.room = null;
  const o = other(r, p);
  if (r.state === 'playing' && o) endMatch(r, o, 'left');
  r.players = r.players.filter(q => q !== p);
  if (r.state === 'countdown') r.state = 'lobby';
  if (!r.players.length) r.emptyAt = now(); else { r.players.forEach(q => { q.ready = false; }); cast(r, { t: 'peerLeft' }); roomInfo(r); }
}

const wss = new WebSocketServer({ server, path: '/ws', maxPayload: 2048 });
wss.on('connection', ws => {
  const p = { id: nextId++, ws, room: null, msgs: 0, win: now() };
  ws.isAlive = true; ws.on('pong', () => { ws.isAlive = true; });
  ws.on('message', raw => {
    const t = now(); if (t - p.win > 1000) { p.win = t; p.msgs = 0; }
    if (++p.msgs > 60) return;                                     // sel koruması
    let m; try { m = JSON.parse(raw); } catch { return; }
    const h = m && typeof m.t === 'string' && Object.prototype.hasOwnProperty.call(H, m.t) ? H[m.t] : null;
    if (h) try { h(p, m); } catch (e) { console.error('mesaj hatası', m.t, e); }
  });
  ws.on('close', () => leave(p));
  ws.on('error', () => {});
  send(p, { t: 'hello', id: p.id });
});
setInterval(() => wss.clients.forEach(ws => { if (!ws.isAlive) return ws.terminate(); ws.isAlive = false; ws.ping(); }), 15000);

// HOST=127.0.0.1 verilirse yalnızca nginx üzerinden erişilir
server.listen(PORT, process.env.HOST || '0.0.0.0', () => console.log(`AR Düello hazır: http://localhost:${PORT}`));

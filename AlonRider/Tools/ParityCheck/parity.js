// node parity.js golden           -> writes Tests/EditMode/Golden/*.json from the REAL prototype
// node parity.js compare [name]   -> replays the recorded inputs through csharp_mirror.js and compares to the prototype
"use strict";
const fs = require("fs"), path = require("path");
const { loadPrototype, defaultPath } = require("./proto_harness.js");
const { SCENARIOS } = require("./scenarios.js");
const M = require("./csharp_mirror.js");
const GOLD = path.resolve(__dirname, "../../Assets/AlonRider/Tests/EditMode/Golden");
const DT = 1 / 90, EVERY = 9;

function runPrototype(sc) {
  const pr = loadPrototype(defaultPath);
  pr.setMode(sc.mode); pr.setGameMode(sc.gameMode); pr.setAssist(sc.assist); pr.newGame(); pr.reset();
  const N = Math.round(sc.secs * 90);
  const start = { d: pr.P.d, waveZ: pr.sim.waveZ, peel: pr.sim.peel, t: pr.sim.t, x: pr.P.x, z: pr.P.z, yaw: pr.P.yaw, u: pr.P.u, w: pr.P.w };
  const inputs = [], rows = [], full = [];
  pr.EV.length = 0;
  for (let i = 0; i < N; i++) {
    const inp = sc.driver(i, pr) || {};
    const turn = inp.turn || 0;
    pr.input.axis = turn; pr.input.left = pr.input.right = false; pr.input.up = !!inp.up; pr.input.down = !!inp.down;
    if (inp.jump) pr.pressJump();
    inputs.push([turn, inp.up ? 1 : 0, inp.down ? 1 : 0, inp.jump ? 1 : 0]);
    pr.step(DT);
    const P = pr.P, row = { i: i + 1, x: P.x, z: P.z, y: P.y, yaw: P.yaw, u: P.u, w: P.w, lean: P.lean, d: P.d, broken: P.broken, vy: P.vy, tubeT: P.tubeT, fall: P.state, air: P.air, waveZ: pr.sim.waveZ, peel: pr.sim.peel };
    full.push(row);
    if ((i + 1) % EVERY === 0) rows.push(row);
  }
  const events = pr.EV.map(e => ({ ...e, step: Math.round(e.t * 90) }));
  return { start, inputs, rows, full, events, N };
}

function rle(inputs) {                                  // persistent channels as change lists, jump as pulse list
  const ch = [], jumps = []; let last = null;
  inputs.forEach((v, i) => {
    if (!last || v[0] !== last[0] || v[1] !== last[1] || v[2] !== last[2]) ch.push([i, v[0], v[1], v[2]]);
    if (v[3]) jumps.push(i);
    last = v;
  });
  return { ch, jumps };
}
function unrle(r, N) {
  const inputs = []; let k = 0, cur = [0, 0, 0]; const jset = new Set(r.jumps);
  for (let i = 0; i < N; i++) { while (k < r.ch.length && r.ch[k][0] === i) { cur = [r.ch[k][1], r.ch[k][2], r.ch[k][3]]; k++; } inputs.push([cur[0], cur[1], cur[2], jset.has(i) ? 1 : 0]); }
  return inputs;
}

function runMirror(sc, g, cfgOverride = {}) {
  const proto = loadPrototype(defaultPath);                 // used ONLY as the water (displace/bend), time driven by us
  const water = process.env.PROTO_WATER ? M.makeWater(proto, { relax: 10, ru: 0.85, rv: 0.8, tol: 0, newton: 0, eps: 0.02, detMin: 0.12, clampStep: 1, nEps: 0.12 }) : M.makeWater(proto);
  const c = Object.assign(M.loadConfig(M.csConfigPath), { coyoteTime: 0 }, cfgOverride);   // coyote 0 = exact prototype
  const WAVE = proto.WAVE;
  const sim = proto.sim; sim.t = g.start.t; sim.waveZ = g.start.waveZ; sim.peel = g.start.peel;
  const s = M.createInitial(c); s.x = g.start.x; s.time = g.start.t;
  const wave = { crestZ: sim.waveZ, uShift: 0, peelX: sim.peel, speed: WAVE.speed, tubeCapable: true, scoreMultiplier: 1, water };
  M.resetInPlace(s, wave, c); s.fade = 0; s.d = g.start.d;   // prototype P.d starts at 0 (stale value used by step 1)
  const rules = { play: sc.mode === "play", chill: sc.gameMode === "chill", assist: sc.assist, autopilot: sc.mode === "demo", autoRespawn: true };
  const ev = [], out = [];
  for (let i = 0; i < g.N; i++) {
    const v = g.inputsFull[i];
    // wave driver = prototype step(): sim.t, waveZ, peel (uses the rider X of the previous step)
    sim.t += DT; sim.waveZ += WAVE.speed * DT;
    sim.peel += (WAVE.peelSpeed + 0.9 * Math.sin(sim.t * 0.23)) * DT;
    if (s.x - sim.peel > 42) sim.peel = s.x - 42;
    wave.crestZ = sim.waveZ; wave.peelX = sim.peel;
    // NOTE: sim.t is advanced by the driver AND by Step (s.time); the water only reads sim.t
    const n0 = ev.length;
    M.step(s, { turn: v[0], pump: !!v[1], stallGrab: !!v[2], jumpPressed: !!v[3] }, wave, c, rules, DT, ev);
    for (let k = n0; k < ev.length; k++) ev[k].step = i + 1;
    if (s.respawned) { sim.peel = s.x - 14; wave.peelX = sim.peel; }
    out.push({ i: i + 1, x: s.x, z: s.z, y: s.y, yaw: s.yaw, u: s.u, w: s.w, lean: s.lean, d: s.d, broken: s.broken, vy: s.vy, tubeT: s.tubeT, fall: s.fall, air: s.air });
  }
  return { out, ev };
}

function evKey(e, fromMirror) {
  if (!fromMirror) {
    if (e.k === "trick") return "trick:" + e.name + ":" + e.pts;
    if (e.k === "land") return "land:" + e.q + ":" + (e.big ? "big" : "small");
    if (e.k === "wipeout") return "wipeout:" + e.reason;
    if (e.k === "takeoff") return "takeoff:" + (e.big ? "big" : "small");
    if (e.k === "reset") return "respawn";
    return null;
  }
  if (e.type === "trick") return "trick:" + e.text + ":" + e.a;
  if (e.type === "land") return "land:" + e.q + ":" + (e.big ? "big" : "small");
  if (e.type === "wipeout") return "wipeout:" + e.reason;
  if (e.type === "takeoff") return "takeoff:" + (e.a ? "big" : "small");
  if (e.type === "respawn") return "respawn";
  return null;
}

// ---- the criteria the C# EditMode test uses (RiderParityTests.cs). Kept here so they can be calibrated on the mirror.
const TOL = { default: { pos: 0.5, evStep: 3, transient: 4 }, tube_run: { pos: 2.5, evStep: 25, transient: 4 } };
const evName = n => n.startsWith("Tube") ? "Tube" : n;
function goldenEventKeys(doc) {
  return doc.events.map(e => {
    if (e.k === "trick") return { key: "trick:" + evName(e.name), step: e.step };
    if (e.k === "land") return { key: "land:" + e.q + ":" + (e.big ? "big" : "small"), step: e.step };
    if (e.k === "wipeout") return { key: "wipeout:" + e.reason, step: e.step };
    if (e.k === "takeoff") return { key: "takeoff:" + (e.big ? "big" : "small"), step: e.step };
    if (e.k === "reset") return e.step > 0 ? { key: "respawn", step: e.step } : null;
    return null;
  }).filter(Boolean);
}
function fromFile(f) {
  const FALLN = ["ok", "slam", "foam", "back", "front"];
  const rows = [];
  for (let i = 0; i < f.rows.length; i += f.rowStride) { const r = f.rows.slice(i, i + f.rowStride); r[12] = FALLN[r[12]]; rows.push(r); }
  const ch = []; for (let i = 0; i < f.ch.length; i += 4) ch.push(f.ch.slice(i, i + 4));
  return { name: f.name, mode: f.mode, gameMode: f.gameMode, assist: f.assist, steps: f.steps, start: f.start, input: { ch, jumps: f.jumps }, rows, events: f.events };
}
function checkOne(doc) {
  const sc = { mode: doc.mode, gameMode: doc.gameMode, assist: doc.assist };
  const g = { N: doc.steps, start: doc.start, inputsFull: unrle(doc.input, doc.steps) };
  const m = runMirror(sc, g);
  const tol = TOL[doc.name] || TOL.default;
  const gk = goldenEventKeys(doc);
  const mk = m.ev.map(e => { const k = evKey(e, true); return k ? { key: k.replace(/^trick:(Tube)[^:]*:.*$/, "trick:Tube").replace(/^(trick:[^:]*):\d+$/, "$1"), step: e.step } : null; }).filter(Boolean)
    .map(e => ({ key: e.key.replace(/^trick:Tube.*/, "trick:Tube"), step: e.step }));
  const seqEq = JSON.stringify(gk.map(k => k.key)) === JSON.stringify(mk.map(k => k.key));
  let maxEv = 0; if (seqEq) gk.forEach((k, i) => { maxEv = Math.max(maxEv, Math.abs(k.step - mk[i].step)); });
  let maxPos = 0, rows = 0;
  for (const r of doc.rows) {
    const i = r[0];
    if (gk.some(k => Math.abs(k.step - i) <= tol.transient) ) continue;
    const b = m.out[i - 1]; rows++;
    maxPos = Math.max(maxPos, Math.hypot(r[1] - b.x, r[2] - b.z));
  }
  const ok = seqEq && maxEv <= tol.evStep && maxPos <= tol.pos;
  return { ok, seqEq, maxEv, maxPos, rows, gk, mk, tol };
}

const mode = process.argv[2], only = process.argv[3];
if (mode === "golden") {
  fs.mkdirSync(GOLD, { recursive: true });
  for (const [name, sc] of Object.entries(SCENARIOS)) {
    if (only && name !== only) continue;
    const r = runPrototype(sc);
    const FALL = { ok: 0, slam: 1, foam: 2, back: 3, front: 4 };
    const rl = rle(r.inputs);
    const q = v => +v.toFixed(4);
    const doc = {
      name, mode: sc.mode, gameMode: sc.gameMode, assist: sc.assist, steps: r.N, every: EVERY,
      start: { d: q(r.start.d), waveZ: q(r.start.waveZ), peel: q(r.start.peel), t: q(r.start.t), x: q(r.start.x) },
      ch: rl.ch.flat().map(v => typeof v === "number" ? +v.toFixed(5) : v),          // stride 4: step, turn, pump, stall
      jumps: rl.jumps,
      rowStride: 14,
      rows: r.rows.flatMap(w => [w.i, w.x, w.z, w.y, w.yaw, w.u, w.w, w.lean, w.d, w.broken, w.vy, w.tubeT, FALL[w.fall], w.air ? 1 : 0].map(q)),
      events: r.events.filter(e => e.k !== "reset" || e.step > 0).map(e => ({
        k: e.k, step: e.step, name: e.name || "", pts: e.pts || 0, q: e.q || "", big: !!e.big, reason: e.reason || "", airT: q(e.airT || 0) })),
    };
    fs.writeFileSync(path.join(GOLD, name + ".json"), JSON.stringify(doc));
    console.log(name.padEnd(16), "steps", r.N, "rows", doc.rows.length / 14, "events", doc.events.length, "bytes", fs.statSync(path.join(GOLD, name + ".json")).size);
  }
} else if (mode === "check") {
  let allOk = true;
  for (const f of fs.readdirSync(GOLD).filter(f => f.endsWith(".json")).sort()) {
    const doc = fromFile(JSON.parse(fs.readFileSync(path.join(GOLD, f), "utf8")));
    if (only && doc.name !== only) continue;
    const r = checkOne(doc); allOk = allOk && r.ok;
    console.log((r.ok ? "PASS " : "FAIL ") + doc.name.padEnd(16), "events", r.seqEq ? "same(" + r.gk.length + ")" : "DIFFER", "maxEventStepShift", r.maxEv, "(tol " + r.tol.evStep + ")", "maxPos", r.maxPos.toFixed(3) + "m (tol " + r.tol.pos + ", " + r.rows + " rows)");
    if (!r.seqEq) { console.log("   golden:", r.gk.map(k => k.key + "@" + k.step).join(" | ")); console.log("   mirror:", r.mk.map(k => k.key + "@" + k.step).join(" | ")); }
  }
  process.exit(allOk ? 0 : 1);
} else if (mode === "compare") {
  let allOk = true;
  for (const [name, sc] of Object.entries(SCENARIOS)) {
    if (only && name !== only) continue;
    const proto = runPrototype(sc);
    const g = { N: proto.N, start: proto.start, inputsFull: proto.inputs };
    const m = runMirror(sc, g);
    let maxPos = 0, maxYaw = 0, maxSpd = 0, firstBad = -1, worstAt = 0;
    for (let i = 0; i < g.N; i++) {
      const a = proto.full[i], b = m.out[i];
      const pos = Math.hypot(a.x - b.x, a.z - b.z), yaw = Math.abs(a.yaw - b.yaw), spd = Math.abs(Math.hypot(a.u, a.w) - Math.hypot(b.u, b.w));
      if (pos > maxPos) { maxPos = pos; worstAt = i; }
      maxYaw = Math.max(maxYaw, yaw); maxSpd = Math.max(maxSpd, spd);
      if (firstBad < 0 && pos > 0.25) firstBad = i;
      if (process.env.DEBUG_FIRST && pos > 1e-7 && !global.__shown) { global.__shown = 1; console.log("first diff step", i, "\n proto", JSON.stringify(proto.full[i - 1]), "\n proto", JSON.stringify(a), "\n mirror", JSON.stringify(b)); }
    }
    const pk = proto.events.map(e => [evKey(e, false), e.step]).filter(k => k[0] && !(k[0] === "respawn" && k[1] === 0));
    const mk = m.ev.map(e => [evKey(e, true), e.step]).filter(k => k[0]);
    const seqEq = JSON.stringify(pk.map(k => k[0])) === JSON.stringify(mk.map(k => k[0]));
    let maxDt = 0; if (seqEq) pk.forEach((k, i) => { maxDt = Math.max(maxDt, Math.abs(k[1] - mk[i][1])); });
    const fallEq = proto.full.every((a, i) => a.fall === m.out[i].fall && a.air === m.out[i].air);
    const ok = seqEq && maxPos < 0.6 && maxDt <= 3;
    allOk = allOk && ok;
    console.log((ok ? "PASS " : "FAIL ") + name.padEnd(16), "maxPos", maxPos.toFixed(3) + "m@" + (worstAt / 90).toFixed(1) + "s", "maxYaw", maxYaw.toFixed(3), "maxSpeedDiff", maxSpd.toFixed(3), "events", seqEq ? "identical(" + pk.length + ")" : "DIFFER", "maxEventStepDiff", maxDt, "stateFlagsEqual", fallEq);
    if (!seqEq) { console.log("   proto :", pk.map(k => k[0] + "@" + k[1]).join(" | ")); console.log("   mirror:", mk.map(k => k[0] + "@" + k[1]).join(" | ")); }
  }
  process.exit(allOk ? 0 : 1);
}

// Calibrates the hand-written scenarios used by RiderSimTests.cs on the JS mirror of RiderSim.cs.
"use strict";
const { loadPrototype, defaultPath } = require("./proto_harness.js");
const M = require("./csharp_mirror.js");
const DT = 1 / 90;

function rig(over = {}) {
  const proto = loadPrototype(defaultPath);
  const water = M.makeWater(proto);
  const c = Object.assign(M.loadConfig(M.csConfigPath), over);
  const r = { proto, water, c, sim: proto.sim, s: M.createInitial(c), log: [], rules: { play: true, chill: false, assist: false, autopilot: false, autoRespawn: true } };
  r.sim.t = 0; r.sim.waveZ = 0; r.sim.peel = -14;
  r.wave = { crestZ: 0, uShift: 0, peelX: -14, speed: 6, tubeCapable: true, scoreMultiplier: 1, water };
  r.put = (x, d, u, w, relAhead = 14) => {   // put the rider on the face at distance d, heading along its velocity
    r.s = M.createInitial(c); r.s.x = x; r.s.u = u; r.s.w = w; r.s.yaw = Math.atan2(u, w);
    r.sim.peel = x - relAhead; r.wave.peelX = r.sim.peel; r.wave.crestZ = r.sim.waveZ;
    r.s.z = r.wave.crestZ + water.bend(x) + d; r.s.d = d; r.s.carry = 1; r.s.time = r.sim.t;
  };
  r.step = (inp = {}) => {
    r.sim.t += DT; r.sim.waveZ += 6 * DT;
    r.sim.peel += (6.1 + 0.9 * Math.sin(r.sim.t * 0.23)) * DT; if (r.s.x - r.sim.peel > 42) r.sim.peel = r.s.x - 42;
    r.wave.crestZ = r.sim.waveZ; r.wave.peelX = r.sim.peel;
    const ev = [];
    M.step(r.s, { turn: inp.turn || 0, pump: !!inp.pump, stallGrab: !!inp.stall, jumpPressed: !!inp.jump }, r.wave, r.c, r.rules, DT, ev);
    ev.forEach(e => { e.step = Math.round(r.s.time * 90); r.log.push(e); });
    if (r.s.respawned) { r.sim.peel = r.s.x - 14; r.wave.peelX = r.sim.peel; }
    return ev;
  };
  return r;
}
const kinds = r => r.log.map(e => e.type + (e.q ? ":" + e.q : "") + (e.reason ? ":" + e.reason : "") + (e.type === "takeoff" ? ":" + (e.a ? "big" : "small") : "") + (e.text ? ":" + e.text : ""));
let fails = 0;
const check = (name, cond, extra = "") => { console.log((cond ? "ok   " : "FAIL ") + name + (extra ? "  " + extra : "")); if (!cond) fails++; };

// 1 CanLaunch truth table
{ const r = rig(); const c = r.c, base = { air: false, d: 2, w: -3, u: 7, broken: 0 };
  const can = o => M.canLaunch(Object.assign({}, base, o), c);
  check("canLaunch base", can({}));
  check("canLaunch not in air", !can({ air: true }));
  check("canLaunch d too big", !can({ d: 3.0 })); check("canLaunch d too small", !can({ d: -2.5 }));
  check("canLaunch w not up the face", !can({ w: -1.0 })); check("canLaunch slow", !can({ u: 3, w: -3 })); check("canLaunch foamy", !can({ broken: 0.35 })); }

// 2 jump pressed in the zone -> big takeoff on the same step
{ const r = rig(); r.put(0, 2.0, 7, -3); const ev = r.step({ jump: true });
  check("jump in zone -> big takeoff immediately", r.s.air && r.s.big, kinds(r).join(",")); }

// 3 jump buffer: press just BEFORE the zone (d 3.2), becomes launchable within 0.18 s -> big
{ const r = rig(); r.put(0, 3.2, 7, -3); r.step({ jump: true });
  let n = 0; while (!r.s.air && n < 30) { r.step(); n++; }
  check("buffered press launches big when the zone is reached", r.s.air && r.s.big && n * DT < 0.18, "steps " + (n + 1) + " d " + r.s.d.toFixed(2)); }

// 4 not in the zone at all -> small hop after the buffer
{ const r = rig(); r.put(0, 6.0, 8, 2); r.step({ jump: true }); let n = 1; while (!r.s.air && n < 40) { r.step(); n++; }
  check("press outside zone -> small hop after buffer", r.s.air && !r.s.big && Math.abs(n * DT - 0.18) < 0.03, "steps " + n + " vy " + r.s.vy.toFixed(2)); }

// 5 coyote: launchable at step 0, conditions lapse, press 0.05 s later
{ const r = rig(); r.put(0, 2.0, 7, -3); r.step(); r.put(0, 4.5, 7, -3); r.s.sinceLaunchable = 0.05;
  r.step({ jump: true }); let n = 0; while (!r.s.air && n < 40) { r.step(); n++; }
  check("coyote 0.10: late press still gives big", r.s.air && r.s.big, "d " + r.s.d.toFixed(2));
  const q = rig({ coyoteTime: 0 }); q.put(0, 4.5, 7, -3); q.s.sinceLaunchable = 0.05; q.step({ jump: true }); n = 0; while (!q.s.air && n < 40) { q.step(); n++; }
  check("coyote 0: same press -> small hop (prototype)", q.s.air && !q.s.big); }

// 6 landing thresholds
function landWith(errRad, over) {
  const r = rig(over); r.rules.assist = false; r.put(0, 2.5, 8, 1);
  const surf = r.water.surface(0, r.s.z, 8).y;
  r.s.air = true; r.s.big = true; r.s.airT = 1.0; r.s.vy = -4; r.s.y = surf + 0.0; r.s.yaw = Math.atan2(r.s.u, r.s.w) + errRad;
  r.step(); return r;
}
{ let r = landWith(0.5); check("land err 0.5 -> clean", kinds(r).includes("land:clean") && !r.s.air && r.s.fall === "ok", kinds(r).join(","));
  r = landWith(1.1); check("land err 1.1 -> sketchy", kinds(r).includes("land:sketchy") && r.s.fall === "ok", kinds(r).join(","));
  r = landWith(1.6); check("land err 1.6 -> slam + wipeout", kinds(r).includes("land:slam") && kinds(r).includes("wipeout:slam") && r.s.fall === "slam", kinds(r).join(","));
  r = landWith(0.5); check("clean big landing reports an Air trick", kinds(r).some(k => k.startsWith("trick:") && k.endsWith("Air")), kinds(r).join(",")); }

// 7 tube: events only in play mode, gated by capable wave when requested
function tubeRun(over, wavecap, play) {
  const r = rig(over); r.rules.play = play; r.rules.assist = false; r.wave.tubeCapable = wavecap;
  r.put(0, 2.0, 9, 0, 5.0);
  for (let i = 0; i < 90 * 2; i++) { r.s.d = 2.0; r.put0 = 1; r.step({ turn: 0 }); r.s.z = r.sim.waveZ + r.water.bend(r.s.x) + 2.0; r.s.u = 9; r.s.w = 0; r.s.yaw = Math.PI / 2; r.sim.peel = r.s.x - 5; r.wave.peelX = r.sim.peel; }
  return r;
}
{ let r = tubeRun({}, true, true); check("tube: TubeStart + TubeTime events in play", r.log.some(e => e.type === "tubeStart") && r.log.filter(e => e.type === "tubeTime").length > 50, r.log.filter(e => e.type === "tubeTime").length + " tubeTime events, tubeT " + r.s.tubeT.toFixed(2));
  r = tubeRun({}, true, false); check("tube: nothing in demo", !r.log.some(e => e.type.startsWith("tube")));
  r = tubeRun({ tubeNeedsCapableWave: true }, false, true); check("tube: gated when wave is not capable", !r.log.some(e => e.type.startsWith("tube")));
  r = tubeRun({ tubeNeedsCapableWave: true }, true, true); check("tube: allowed when wave is capable", r.log.some(e => e.type === "tubeStart")); }

// 8 foam wipeout, hold time, respawn
{ const r = rig(); r.put(0, 1.0, 8, 0, -10); r.step(); check("foam: rel < -9 and d > -4 -> wipeout foam", r.s.fall === "foam", kinds(r).join(","));
  let n = 0; while (r.s.fall !== "ok" && n < 90 * 5) { r.step(); n++; }
  check("foam: auto respawn after holdTimeHard 3.1 s", r.log.some(e => e.type === "respawn") && Math.abs(n * DT - 3.1) < 0.1, "t " + (n * DT).toFixed(2));
  const q = rig(); q.rules.autoRespawn = false; q.put(0, 1.0, 8, 0, -10); q.step(); n = 0; while (n < 90 * 6) { q.step(); n++; }
  check("autoRespawn off: respawnDue once, still fallen", q.log.filter(e => e.type === "respawnDue").length === 1 && q.s.fall === "foam"); }

// 9 back / front
{ let r = rig(); r.put(0, -10.5, 8, 0); r.step(); check("d < -10 -> back", r.s.fall === "back");
  r = rig(); r.put(0, 17.5, 8, 0); r.step(); check("d > 17 -> front", r.s.fall === "front"); }

// 10 slow-mo
{ const c = rig().c, rules = { play: true };
  const w = (s) => rules.play && s.air && s.big && s.airT > c.slowMoMinAirT && s.vy > c.slowMoMaxFallVy;
  check("slowmo window", w({ air: true, big: true, airT: 0.5, vy: 1 }) && !w({ air: true, big: true, airT: 0.1, vy: 1 }) && !w({ air: true, big: true, airT: 0.5, vy: -4 }) && !w({ air: true, big: false, airT: 0.5, vy: 1 })); }

// 11 determinism
{ const run = () => { const r = rig(); r.rules.assist = true; r.put(0, 4, 8, 2); for (let i = 0; i < 400; i++) r.step({ turn: Math.sin(i / 20), pump: i % 50 < 30, jump: i === 200 }); return JSON.stringify(r.s); };
  check("determinism: identical runs are identical", run() === run()); }
console.log(fails ? fails + " FAILED" : "all unit scenario checks pass"); process.exit(fails ? 1 : 0);

// JS transcription of Runtime/Rider/RiderSim.cs (same structure, same order of operations, same names).
// Purpose: I cannot compile C# in this environment, so this mirror lets the C# LOGIC be checked against the
// prototype's golden traces. Config defaults are parsed out of RiderConfig.cs, so they cannot drift from it.
"use strict";
const fs = require("fs");
const path = require("path");

function loadConfig(csPath) {
  const src = fs.readFileSync(csPath, "utf8");
  const cfg = {};
  const re = /public\s+(float|int|bool)\s+([A-Za-z0-9_]+)\s*=\s*([^;]+);/g;
  let m;
  while ((m = re.exec(src))) {
    let v = m[3].trim();
    if (m[1] === "bool") cfg[m[2]] = v === "true";
    else cfg[m[2]] = parseFloat(v.replace(/f$/, ""));
  }
  // multiple fields in one declaration e.g. "public float a = 1f; public float b = 2f;" are matched individually above
  return cfg;
}

const clamp = (v, a, b) => Math.min(b, Math.max(a, v));
const smoothstep = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
const sign = x => (x > 0 ? 1 : x < 0 ? -1 : 0);
const wrap = a => Math.atan2(Math.sin(a), Math.cos(a));
const roundJs = v => Math.floor(v + 0.5);
const TWO_PI = Math.PI * 2;

// ---------------------------------------------------------------- water = prototype displace + Part 1 solver
function makeWater(proto, cfgOcean = { relax: 8, ru: 0.85, rv: 0.8, tol: 0.0003, newton: 3, eps: 0.02, detMin: 0.12, clampStep: 1.0, nEps: 0.12 }) {
  const D = (u, v) => { const o = {}; proto.displace(u, v, o); return { x: o.x, y: o.y, z: o.z }; };
  function solve(x, z, iters) {
    let u = x, v = z, p = { x, y: 0, z };
    const tol2 = cfgOcean.tol * cfgOcean.tol;
    const relax = (cfgOcean.newton === 0 && iters) ? iters : cfgOcean.relax;   // C# ignores the per-call count (config driven)
    for (let i = 0; i < relax; i++) {
      p = D(u, v);
      const ex = x - p.x, ez = z - p.z;
      if (ex * ex + ez * ez <= tol2) break;
      u += ex * cfgOcean.ru; v += ez * cfgOcean.rv;
    }
    for (let k = 0; k < cfgOcean.newton; k++) {
      p = D(u, v);
      const ex = x - p.x, ez = z - p.z;
      if (ex * ex + ez * ez <= tol2) break;
      const e = cfgOcean.eps, pu = D(u + e, v), pv = D(u, v + e);
      const a = (pu.x - p.x) / e, b = (pv.x - p.x) / e, c = (pu.z - p.z) / e, d = (pv.z - p.z) / e;
      const det = a * d - b * c;
      if (det < cfgOcean.detMin) break;
      const du = (d * ex - b * ez) / det, dv = (-c * ex + a * ez) / det;
      u += clamp(du, -cfgOcean.clampStep, cfgOcean.clampStep); v += clamp(dv, -cfgOcean.clampStep, cfgOcean.clampStep);
    }
    p = D(u, v);
    return { u, v, p };
  }
  return {
    surface(x, z, iters) {
      const { u, v, p } = solve(x, z, iters), e = cfgOcean.nEps, pa = D(u + e, v), pb = D(u, v + e);
      const ax = pa.x - p.x, ay = pa.y - p.y, az = pa.z - p.z, bx = pb.x - p.x, by = pb.y - p.y, bz = pb.z - p.z;
      let nx = by * az - bz * ay, ny = bz * ax - bx * az, nz = bx * ay - by * ax;
      const l = Math.hypot(nx, ny, nz) || 1;
      return { y: p.y, nx: nx / l, ny: ny / l, nz: nz / l };
    },
    bend: x => proto.bend(x),
  };
}

// ---------------------------------------------------------------- RiderSim.cs
const AirName = (n, gr) => (n ? (n * 360) + " " : "") + (gr ? "Grab " : "") + "Air";
const TubeName = t => "Tube " + t.toFixed(1) + "s";

function crestAt(w, x) { return w.crestZ + w.water.bend(x + w.uShift); }
function canLaunch(s, c) {
  return !s.air && s.d < c.launchMaxD && s.d > c.launchMinD && s.w < c.launchMaxW && Math.hypot(s.u, s.w) > c.launchMinSpeed && s.broken < c.launchMaxBroken;
}
function assistYaw(s, c) { return c.assistYawBase + clamp((s.d - c.assistYawCenter) * c.assistYawGain, c.assistYawMin, c.assistYawMax); }
function autopilot(s, w, c) {
  const err = wrap(assistYaw(s, c) - s.yaw), rel = s.x - w.peelX;
  return { turn: clamp(err * c.autopilotGain, -1, 1), pump: rel < c.autopilotPumpBelowRel, stallGrab: rel > c.autopilotStallAboveRel };
}
const holdTime = (s, c) => (s.fall === "slam" || s.fall === "foam") ? c.holdTimeHard : c.holdTime;

function createInitial(c) {
  const s = { x: 0, z: 0, y: 0, yaw: c.respawnYaw, u: 0, w: 0, lean: 0, d: c.respawnDistance, carry: 1, broken: 0, rel: 0,
    ride: 0, dist: 0, lost: 0, fall: "ok", snap: false, up: false, down: false, air: false, big: false, airFree: false, grabbing: false,
    vy: 0, airT: 0, spin: 0, grabT: 0, jumpBuf: 0, jumpOK: false, sinceLaunchable: 99, bt: 0, tt: 0, cut: 0, side: 0, sideT: 0,
    tubeT: 0, tubeV: 0, pumpT: 0, time: 0, fade: 0, respawned: false, respawnDueSent: false };
  s.u = Math.sin(s.yaw) * c.respawnSpeed; s.w = Math.cos(s.yaw) * c.respawnSpeed;
  return s;
}

function resetInPlace(s, w, c) {
  s.z = crestAt(w, s.x) + c.respawnDistance;
  s.yaw = c.respawnYaw; s.u = Math.sin(s.yaw) * c.respawnSpeed; s.w = Math.cos(s.yaw) * c.respawnSpeed;
  s.ride = 0; s.lost = 0; s.fall = "ok"; s.lean = 0;
  s.air = false; s.big = false; s.vy = 0; s.jumpBuf = 0; s.jumpOK = false; s.snap = false;
  s.bt = 0; s.tt = 0; s.cut = 0; s.side = 0; s.grabT = 0; s.grabbing = false; s.tubeT = 0;
  s.fade = 1; s.sinceLaunchable = 99; s.respawnDueSent = false;
}

function emitTrick(s, rules, ev, name, points, kind, value, w) {
  if (!rules.play || s.fall !== "ok") return;
  ev.push({ type: "trick", step: null, text: name, a: points, b: kind, f0: value, t: s.time });
}
function lose(s, reason, ev) { s.fall = reason; s.lost = 0; s.tubeT = 0; ev.push({ type: "wipeout", reason, t: s.time }); }

function step(s, input, w, c, rules, dt, ev) {
  s.respawned = false;
  if (input.jumpPressed && rules.play && !s.air && s.fall === "ok") {
    s.jumpBuf = c.jumpBuffer;
    s.jumpOK = canLaunch(s, c) || (c.coyoteTime > 0 && s.sinceLaunchable <= c.coyoteTime);
  }
  s.time += dt;
  s.fade = Math.max(0, s.fade - dt * 2.4);

  let turnIn, up, down;
  if (rules.autopilot) { const a = autopilot(s, w, c); turnIn = a.turn; up = a.pump; down = a.stallGrab; }
  else { turnIn = input.turn; up = input.pump; down = input.stallGrab; }

  s.d = s.z - crestAt(w, s.x);
  s.carry = smoothstep(c.carryBackStart, c.carryBackEnd, s.d) * (1 - smoothstep(c.carryFrontStart, c.carryFrontEnd, s.d));
  const rel = s.x - w.peelX; s.rel = rel;
  const pocket = (s.d - c.brokenPocketCenter) / c.brokenPocketWidth;
  const faceTerm = s.d > c.brokenPocketCenter ? 1 - c.brokenFaceFadeAmount * smoothstep(c.brokenFaceFadeStart, c.brokenFaceFadeEnd, s.d) : Math.exp(-(pocket * pocket));
  s.broken = (1 - smoothstep(c.brokenRelStart, c.brokenRelEnd, rel)) * faceTerm;
  s.up = up && s.fall === "ok"; s.down = down && s.fall === "ok";

  if (s.air) airStep(s, dt, turnIn, input.stallGrab, w, c, rules, ev);
  else groundStep(s, dt, turnIn, up, down, rel, w, c, rules, ev);

  if (s.fall === "ok") {
    if (rules.play && rules.chill) {
      if (!s.air && (s.d < -c.chillLostDistance || s.d > c.chillLostDistance)) { resetInPlace(s, w, c); s.respawned = true; ev.push({ type: "respawn", a: 1, t: s.time }); }
      else if (!s.air && rel < c.fallFoamRel && s.d > c.fallFoamMinD) lose(s, "foam", ev);
      else s.ride += dt;
    }
    else if (!s.air && s.d < c.fallBackD) lose(s, "back", ev);
    else if (!s.air && s.d > c.fallFrontD) lose(s, "front", ev);
    else if (!s.air && rel < c.fallFoamRel && s.d > c.fallFoamMinD) lose(s, "foam", ev);
    else s.ride += dt;
  } else {
    s.lost += dt;
    if (s.lost > holdTime(s, c)) {
      if (rules.autoRespawn) { resetInPlace(s, w, c); s.respawned = true; ev.push({ type: "respawn", a: 0, t: s.time }); }
      else if (!s.respawnDueSent) { s.respawnDueSent = true; ev.push({ type: "respawnDue", t: s.time }); }
    }
  }

  const speedNow = Math.sqrt(s.u * s.u + s.w * s.w);
  const inTube = rules.play && s.fall === "ok" && !s.air && rel > c.tubeMinRel && rel < c.tubeMaxRel && s.d > c.tubeMinD && s.d < c.tubeMaxD && speedNow > c.tubeMinSpeed && (!c.tubeNeedsCapableWave || w.tubeCapable);
  if (inTube) {
    s.tubeT += dt;
    if (s.tubeT > c.tubeCreditAfter) {
      if (s.tubeT - dt <= c.tubeCreditAfter) ev.push({ type: "tubeStart", t: s.time });
      ev.push({ type: "tubeTime", f0: dt, f1: s.tubeT, t: s.time });
    }
  } else {
    if (s.tubeT > c.tubeTrickAfter && s.fall === "ok") emitTrick(s, rules, ev, TubeName(s.tubeT), roundJs(s.tubeT * c.tubePointsPerSecond), "Tube", s.tubeT, w);
    s.tubeT = 0;
  }
  s.tubeV += (((inTube && s.tubeT > c.tubeCreditAfter) ? 1 : 0) - s.tubeV) * Math.min(1, dt * c.tubeBlendRate);
  s.dist += Math.sqrt(s.u * s.u + (s.w + s.carry * w.speed) * (s.w + s.carry * w.speed)) * dt;
  if (canLaunch(s, c)) s.sinceLaunchable = 0; else s.sinceLaunchable += dt;
}

function groundStep(s, dt, turnIn, up, down, rel, w, c, rules, ev) {
  const fq = (s.d - c.faceCenter) / c.faceWidth;
  const face = Math.exp(-(fq * fq)) * (rel > c.faceBehindPeelRel ? 1 : c.faceBehindPeelFactor);
  const S = w.water.surface(s.x, s.z, 10); s.y = S.y;
  const gx = -S.nx / S.ny, gz = -S.nz / S.ny, g2 = 1 + gx * gx + gz * gz;
  const ax = -c.gravity * gx / g2, az = -c.gravity * gz / g2;
  const speed = Math.sqrt(s.u * s.u + s.w * s.w);
  const slam = s.fall === "slam";
  const free = rules.play && rules.chill;
  if (free) s.pumpT = up ? Math.min(c.chillRampTime, s.pumpT + dt) : Math.max(0, s.pumpT - dt * 2);
  if (slam) { turnIn = 0; up = false; down = false; }

  const rate = turnIn === 0 ? c.railCenterRate : (turnIn * s.lean < 0 ? c.railSwitchRate : c.railHoldRate);
  s.lean += (turnIn - s.lean) * Math.min(1, dt * rate);
  const hard = Math.abs(s.lean);
  s.snap = down && hard > c.snapMinLean && speed > c.snapMinSpeed;
  const maxRate = Math.min(c.turnRateMax, (free ? c.chillTurnSpeed : c.turnSpeedBudget) / Math.max(speed, c.turnSpeedFloor)) * clamp(speed / c.turnLowSpeedRef, c.turnLowSpeedMin, 1);
  const dyaw = sign(s.lean) * Math.pow(hard, c.leanExponent) * maxRate * (s.snap ? c.snapTurnMultiplier : 1) * dt;
  s.yaw += dyaw;
  const turningUp = -Math.sin(s.yaw) * dyaw;

  if (rules.assist && turnIn === 0 && !slam) {
    const err = wrap(assistYaw(s, c) - s.yaw);
    if (Math.abs(err) < c.assistMaxError) s.yaw += err * c.assistRate * dt;
    if (!free && s.d < c.assistFoamD && Math.cos(s.yaw) < c.assistFoamCos)
      s.yaw += wrap((Math.sin(s.yaw) >= 0 ? c.assistFoamYaw : -c.assistFoamYaw) - s.yaw) * c.assistFoamRate * dt;
  }

  const follow = dyaw * (s.snap ? c.snapMomentumFollow : c.momentumFollow), cr = Math.cos(follow), sr = Math.sin(follow);
  const u0 = s.u * cr + s.w * sr, w0 = -s.u * sr + s.w * cr;
  const fx = Math.sin(s.yaw), fz = Math.cos(s.yaw), lx = fz, lz = -fx;
  let vf = u0 * fx + w0 * fz, vl = u0 * lx + w0 * lz;

  let acc = (ax * fx + az * fz) * c.gradientAccelScale + (slam ? 0 : face * c.faceAccel);
  if (up) acc += free ? c.chillPump * (0.55 + 0.45 * s.pumpT / c.chillRampTime) + c.pumpFaceAccel * face : c.pumpAccel + c.pumpFaceAccel * face;
  if (down && vf > c.stallBrakeMinSpeed) acc -= s.snap ? c.stallBrakeSnap : c.stallBrake;
  acc -= free
    ? c.chillDragLinear * vf + c.chillDragQuadratic * vf * Math.abs(vf) + c.chillDragTurn * hard * vf
    : c.dragLinear * vf + c.dragQuadratic * vf * Math.abs(vf) + c.dragTurn * hard * vf;
  acc -= s.broken * vf * c.foamDrag * (free ? c.chillFoamDrag : 1);
  if (slam) acc -= vf * c.slamDrag;

  if (turningUp < 0 && s.d > c.bottomTurnMinD && speed > c.bottomTurnMinSpeed && hard > c.bottomTurnMinLean) {
    acc += c.bottomTurnAccel * hard; s.bt += dt;
    if (s.bt > c.bottomTurnTime && s.bt - dt <= c.bottomTurnTime) emitTrick(s, rules, ev, "Bottom turn", c.bottomTurnPoints, "BottomTurn", 0, w);
  } else if (hard < 0.25) s.bt = 0;

  if (turningUp > 0 && s.d < c.topTurnMaxD && speed > c.topTurnMinSpeed && hard > c.topTurnMinLean) {
    acc += c.topTurnAccel; s.tt += dt;
    if (s.tt > c.topTurnTime && s.tt - dt <= c.topTurnTime) {
      if (s.snap) emitTrick(s, rules, ev, "Snap!", c.snapPoints, "Snap", 0, w);
      else emitTrick(s, rules, ev, "Top turn", c.topTurnPoints, "TopTurn", 0, w);
    }
  } else if (hard < 0.25) s.tt = 0;

  if (Math.sin(s.yaw) < c.cutbackSinThreshold && speed > c.cutbackMinSpeed) s.cut = c.cutbackWindow;
  else if (s.cut > 0) {
    s.cut -= dt;
    if (Math.sin(s.yaw) > c.cutbackReturnSin && rel > c.cutbackMinRel && speed > c.cutbackMinSpeed) {
      s.cut = 0; vf += c.cutbackBoost; emitTrick(s, rules, ev, "Cutback", c.cutbackPoints, "Cutback", 0, w);
    }
  }

  const side = s.lean > c.rhythmLean ? 1 : (s.lean < -c.rhythmLean ? -1 : 0);
  if (side !== 0 && side !== s.side) {
    if (s.side !== 0 && s.time - s.sideT < c.rhythmWindow && face > c.rhythmMinFace) vf += c.rhythmBoost * face;
    s.side = side; s.sideT = s.time;
  }

  vf = clamp(vf + acc * dt, c.minForwardSpeed, free ? c.chillMaxSpeed : c.maxForwardSpeed);
  vl += (ax * lx + az * lz) * dt;
  vl *= Math.exp(-(s.snap ? c.sidewaysDampingSnap : c.sidewaysDamping + c.sidewaysDampingPerLean * hard) * dt);
  s.u = fx * vf + lx * vl; s.w = fz * vf + lz * vl;
  s.x += s.u * dt;
  s.z += (s.w + s.carry * w.speed) * dt;

  if (s.jumpBuf > 0 && !slam) {
    s.jumpBuf -= dt;
    if (s.jumpOK || canLaunch(s, c)) { s.jumpOK = false; takeoff(s, true, turnIn, w, c, rules, ev); }
    else if (s.jumpBuf <= 0) takeoff(s, false, turnIn, w, c, rules, ev);
  }
}

function takeoff(s, big, turnIn, w, c, rules, ev) {
  s.y = w.water.surface(s.x, s.z, 10).y;
  s.air = true; s.big = big; s.airT = 0; s.spin = 0; s.airFree = turnIn === 0; s.jumpBuf = 0; s.snap = false; s.grabT = 0;
  ev.push({ type: "takeoff", a: big ? 1 : 0, t: s.time });
  if (!big) { s.vy = c.smallHopVy; return; }
  s.vy = clamp(c.bigVyBase + (-s.w) * c.bigVyPerW, c.bigVyMin, c.bigVyMax);
  if (rules.assist || s.u > c.bigKeepUThreshold) s.u = Math.max(Math.abs(s.u) * c.bigSpeedKeep, c.bigMinU);
  const ga = c.gravity * c.airGravityScale;
  let T = c.landInitialT;
  for (let i = 0; i < c.landIterations; i++) {
    const x = s.x + s.u * T;
    const zs = w.crestZ + (c.landPredictAddsWaveTravel ? w.speed * T : 0) + w.water.bend(x + w.uShift) + c.landTargetD;
    const ly = w.water.surface(x, zs, 8).y;
    T = (s.vy + Math.sqrt(Math.max(0, s.vy * s.vy + 2 * ga * (s.y - ly)))) / ga;
  }
  s.w = (c.landTargetD - s.d) / T;
}

function airStep(s, dt, turnIn, rawStall, w, c, rules, ev) {
  const ga = c.gravity * c.airGravityScale;
  s.airT += dt; s.vy -= ga * dt; s.y += s.vy * dt;
  s.grabbing = rules.play && s.fall === "ok" && rawStall && s.airT > c.grabMinAirT;
  if (s.grabbing) s.grabT += dt;
  if (turnIn === 0) s.airFree = true;
  const spinIn = s.airFree ? turnIn : 0;
  if (spinIn !== 0) { const a = spinIn * c.spinRate * dt; s.yaw += a; s.spin += a; }
  else if (rules.assist && s.big) s.yaw += wrap(Math.atan2(s.u, s.w) - s.yaw) * Math.min(1, dt * c.airAlignRate);
  s.lean += (spinIn * c.airLeanFromSpin - s.lean) * Math.min(1, dt * c.airLeanRate);
  s.carry = 1; s.x += s.u * dt; s.z += (s.w + w.speed) * dt;
  const sy = w.water.surface(s.x, s.z, 8).y;
  s.d = s.z - crestAt(w, s.x);
  if (s.vy < 0 && s.y <= sy + 0.02) { s.y = sy; land(s, w, c, rules, ev); }
}

function land(s, w, c, rules, ev) {
  s.air = false;
  const err = wrap(s.yaw - Math.atan2(s.u, s.w)), a = Math.abs(err);
  const n = Math.abs(s.spin) > c.spinMinForTurn ? roundJs(Math.abs(s.spin) / TWO_PI) : 0;
  const gr = s.grabT > c.grabTrickMin;
  const q = a > c.slamYawError ? "slam" : (a > c.sketchyYawError ? "sketchy" : "clean");
  ev.push({ type: "land", q, big: s.big, airT: s.airT, err: a, spins: n, grabT: s.grabT, t: s.time });
  if (q === "slam") { lose(s, "slam", ev); return; }
  if (q === "sketchy") { s.u *= c.sketchyPenalty; s.w *= c.sketchyPenalty; s.yaw -= err * 0.6; return; }
  s.u *= c.cleanPenalty; s.w *= c.cleanPenalty;
  if (s.big) {
    const pts = c.airPoints + roundJs(s.airT * c.airPointsPerSecond) + n * c.spinPoints + (gr ? roundJs(s.grabT * c.grabPointsPerSecond) : 0);
    emitTrick(s, rules, ev, AirName(n, gr), pts, "Air", n, w);
  } else if (gr) emitTrick(s, rules, ev, "Mini Grab", c.miniGrabPoints, "MiniGrab", 0, w);
  s.grabT = 0; s.grabbing = false;
}

module.exports = { loadConfig, makeWater, step, createInitial, resetInPlace, canLaunch, assistYaw,
  csConfigPath: path.resolve(__dirname, "../../Assets/AlonRider/Runtime/Rider/RiderConfig.cs") };

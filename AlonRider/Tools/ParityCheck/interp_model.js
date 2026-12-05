// Models Unity's frame loop: scaled time advances by unscaledDelta * timeScale, FixedUpdate runs while fixedTime + fdt <= time,
// RiderView blends prev/cur with alpha = (time - fixedTime) / fdt (RiderInterpolation.Alpha).
"use strict";
const FDT = 1 / 90;
function lcg(seed) { let s = seed >>> 0; return () => ((s = (Math.imul(s, 1664525) + 1013904223) >>> 0) / 4294967296); }
// a curved, speed-varying path (like a carve): x(t), z(t)
const P = t => ({ x: 8 * t + 0.6 * Math.sin(1.7 * t), z: 3 * Math.sin(0.9 * t) + 0.3 * t });
const speedAt = t => { const h = 1e-4, a = P(t - h), b = P(t + h); return Math.hypot(b.x - a.x, b.z - a.z) / (2 * h); };

function run(displayHz, { jitterFrac = 0.15, slowmo = false, mode = "interp", seconds = 12, seed = 7 } = {}) {
  const rnd = lcg(seed);
  let time = 0, fixedTime = 0, prev = P(0), cur = P(0), fixedSteps = 0, frames = 0;
  let last = null, ratios = [], maxErr = 0, scale = 1, vel = 0, realT = 0;
  while (realT < seconds) {
    const raw = (1 / displayHz) * (1 + (rnd() * 2 - 1) * jitterFrac);
    realT += raw;
    // slow-mo: critically damped ease to 0.55 between 4 s and 7 s, back to 1 after (driven by UNSCALED time)
    const target = slowmo && realT > 4 && realT < 7 ? 0.55 : 1;
    const smooth = 0.15, om = 2 / smooth, x = om * raw, e = 1 / (1 + x + 0.48 * x * x + 0.235 * x * x * x);
    const ch = scale - target, tmp = (vel + om * ch) * raw; vel = (vel - om * tmp) * e; scale = target + (ch + tmp) * e;
    time += raw * scale;                                  // Time.time uses the scale in effect for this frame
    while (fixedTime + FDT <= time + 1e-12) { fixedTime += FDT; prev = cur; cur = P(fixedTime); fixedSteps++; }
    const alpha = Math.min(1, Math.max(0, (time - fixedTime) / FDT));
    const vis = mode === "interp" ? { x: prev.x + (cur.x - prev.x) * alpha, z: prev.z + (cur.z - prev.z) * alpha } : { x: cur.x, z: cur.z };
    const ideal = P(time - FDT);                          // the visual lags by exactly one fixed step
    if (mode === "interp" && realT > 0.2) maxErr = Math.max(maxErr, Math.hypot(vis.x - ideal.x, vis.z - ideal.z));
    const dtScaled = raw * scale;
    if (last && dtScaled > 1e-5) ratios.push(Math.hypot(vis.x - last.x, vis.z - last.z) / (speedAt(time - FDT) * dtScaled));
    last = vis; frames++;
  }
  ratios = ratios.slice(5);
  const mean = ratios.reduce((a, b) => a + b, 0) / ratios.length;
  const sd = Math.sqrt(ratios.reduce((a, b) => a + (b - mean) ** 2, 0) / ratios.length);
  return { frames, fixedSteps, min: Math.min(...ratios), max: Math.max(...ratios), sdPct: sd * 100, maxErrMm: maxErr * 1000 };
}
const f = (n, d = 3) => n.toFixed(d);
console.log("visual speed per frame / true speed  (1.000 = perfectly smooth)\n");
console.log("display  timeScale  mode     frames  steps   min     max     sigma%   max path error");
for (const hz of [60, 90, 120, 144])
  for (const slowmo of [false, true])
    for (const mode of ["interp", "naive"]) {
      if (mode === "naive" && slowmo) continue;
      const r = run(hz, { slowmo, mode });
      console.log(String(hz).padStart(4) + " Hz  " + (slowmo ? "1 -> 0.55" : "1.00     ") + "  " + mode.padEnd(7) + " " + String(r.frames).padStart(6) + " " + String(r.fixedSteps).padStart(6) + "  " + f(r.min) + "  " + f(r.max) + "  " + f(r.sdPct, 2).padStart(6) + "   " + (mode === "interp" ? f(r.maxErrMm, 4) + " mm" : "-"));
    }

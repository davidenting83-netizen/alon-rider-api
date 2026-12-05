// dumps prototype vs C#-mirror (Part 1 water) traces for plotting: node dump_paths.js > paths.json
const fs = require("fs"), path = require("path");
const src = fs.readFileSync(path.join(__dirname, "parity.js"), "utf8");
// reuse parity.js internals without running its CLI: evaluate with a fake argv
process.argv[2] = "none";
const m = new Function("require", "process", "__dirname", "module", src + "\nreturn { runPrototype, runMirror, SCENARIOS };");
const { runPrototype, runMirror, SCENARIOS } = m(require, process, __dirname, { exports: {} });
const out = {};
for (const name of ["s_turns", "air_clean", "air_spin_grab", "bottom_top_snap", "cutback", "tube_run"]) {
  const sc = SCENARIOS[name], p = runPrototype(sc);
  const mm = runMirror(sc, { N: p.N, start: p.start, inputsFull: p.inputs });
  out[name] = { proto: p.full.map(r => [r.x, r.z - r.waveZ, r.y, Math.hypot(r.u, r.w), r.air ? 1 : 0]), port: mm.out.map((r, i) => [r.x, r.z - p.full[i].waveZ, r.y, Math.hypot(r.u, r.w), r.air ? 1 : 0]) };
}
fs.writeFileSync(path.join(__dirname, "paths.json"), JSON.stringify(out));

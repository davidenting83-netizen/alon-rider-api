const { loadPrototype, defaultPath } = require("./proto_harness.js");
const { SCENARIOS } = require("./scenarios.js");
const [name, from = "0", to = "99", every = "0.2"] = process.argv.slice(2);
const sc = SCENARIOS[name];
const pr = loadPrototype(defaultPath);
pr.setMode(sc.mode); pr.setGameMode(sc.gameMode); pr.setAssist(sc.assist); pr.newGame(); pr.reset();
const N = Math.round(sc.secs * 90), ev = Math.round(+every * 90);
for (let i = 0; i < N; i++) {
  const inp = sc.driver(i, pr) || {};
  pr.input.axis = inp.turn || 0; pr.input.left = pr.input.right = false; pr.input.up = !!inp.up; pr.input.down = !!inp.down;
  if (inp.jump) pr.pressJump();
  pr.step(1 / 90);
  const t = i / 90;
  if (t >= +from && t <= +to && i % ev === 0) { const P = pr.P;
    console.log(t.toFixed(1).padStart(5), "in", String((inp.turn||0).toFixed(1)).padStart(4), inp.up?"U":"-", inp.down?"D":"-", "| d", P.d.toFixed(1).padStart(5), "rel", (P.x-pr.sim.peel).toFixed(1).padStart(5), "yaw", P.yaw.toFixed(2).padStart(5), "spd", Math.hypot(P.u,P.w).toFixed(1).padStart(4), "u,w", P.u.toFixed(1), P.w.toFixed(1), "lean", P.lean.toFixed(2), P.state, P.air?("AIR spin"+P.spin.toFixed(1)):"", "br", P.broken.toFixed(2)); }
}

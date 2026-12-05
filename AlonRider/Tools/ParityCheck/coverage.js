const { loadPrototype, defaultPath } = require("./proto_harness.js");
const { SCENARIOS } = require("./scenarios.js");
const only = process.argv[2];
for (const [name, sc] of Object.entries(SCENARIOS)) {
  if (only && name !== only) continue;
  const pr = loadPrototype(defaultPath);
  pr.setMode(sc.mode); pr.setGameMode(sc.gameMode); pr.setAssist(sc.assist);
  pr.newGame(); pr.reset();
  const N = Math.round(sc.secs * 90);
  let maxTube = 0, airMax = 0;
  for (let i = 0; i < N; i++) {
    const inp = sc.driver(i, pr) || {};
    pr.input.axis = inp.turn || 0; pr.input.left = pr.input.right = false; pr.input.up = !!inp.up; pr.input.down = !!inp.down;
    if (inp.jump) pr.pressJump();
    pr.step(1 / 90);
    maxTube = Math.max(maxTube, pr.P.tubeT);
  }
  const ev = pr.EV.filter(e => e.k !== "reset" || e.t > 0).map(e => e.k === "trick" ? `T:${e.name}(${e.pts})@${e.t.toFixed(1)}` : e.k === "land" ? `L:${e.q}(err ${e.err.toFixed(2)})${e.big ? "/big" : ""}@${e.t.toFixed(1)}` : e.k === "wipeout" ? `W:${e.reason}@${e.t.toFixed(1)}` : e.k === "takeoff" ? `TO:${e.big ? "big" : "small"}@${e.t.toFixed(1)}` : `R@${e.t.toFixed(1)}`);
  console.log(name.padEnd(16), "maxTube", maxTube.toFixed(2), "state", pr.P.state, "\n   ", ev.join("  "));
}

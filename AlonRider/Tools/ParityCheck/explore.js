const { loadPrototype, defaultPath } = require("./proto_harness.js");
function run(driver, secs, opts = {}) {
  const pr = loadPrototype(defaultPath);
  pr.setMode(opts.mode || "play"); pr.setGameMode(opts.gameMode || "score"); pr.setAssist(opts.assist !== false);
  pr.newGame(); pr.reset();
  const dt = 1/90, N = Math.round(secs*90), log = [];
  for (let i = 0; i < N; i++) {
    const inp = driver(i, pr) || {};
    pr.input.axis = inp.turn || 0; pr.input.left = pr.input.right = false; pr.input.up = !!inp.up; pr.input.down = !!inp.down;
    if (inp.jump) pr.pressJump();
    pr.step(dt);
    if (opts.verbose && i % (opts.every||9) === 0) log.push([ (i*dt).toFixed(1), "x",pr.P.x.toFixed(1),"d",pr.P.d.toFixed(2),"rel",(pr.P.x-pr.sim.peel).toFixed(1),"yaw",pr.P.yaw.toFixed(2),"u,w",pr.P.u.toFixed(1),pr.P.w.toFixed(1),"spd",Math.hypot(pr.P.u,pr.P.w).toFixed(1),"lean",pr.P.lean.toFixed(2),pr.P.state, pr.P.air?"AIR vy"+pr.P.vy.toFixed(1):"", "tube",pr.P.tubeT.toFixed(2)].join(" "));
  }
  return { pr, log };
}
module.exports = { run };
if (require.main === module) {
  // Try: climb the face until d<2.4 then jump
  let jumped = false;
  const { pr, log } = run((i, pr) => {
    const P = pr.P;
    const a = pr.autopilot();
    if (!jumped && i > 90*2 && pr.canLaunch()) { jumped = true; return { turn: 0, up: a.up, jump: true }; }
    if (i < 90*2) return { turn: a.turn, up: true };
    if (!P.air && P.d > 2.4 && !jumped) return { turn: 1, up: true };
    return { turn: a.turn, up: a.up };
  }, 12, { verbose: true });
  console.log(log.join("\n")); console.log(pr.EV.filter(e=>e.k!=="reset"));
}

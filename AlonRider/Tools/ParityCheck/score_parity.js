// Part 3 scoring parity: the prototype's REAL scoring code (sliced out of index.html, nothing re-typed) against score_mirror.js
// (the JS transcription of ScoreSystem.cs). Two checks:
//   fuzz  : random op sequences (tricks, big airs, tube steps, wipeouts, ticks) applied to both; state compared after EVERY op.
//           Also writes Tests/EditMode/Golden/score/score_ops.json, which ScoreParityTests.cs replays through the C# ScoreSystem.
//   sim   : the prototype's whole simulation in Score mode (scenarios + a seeded monkey driver); its events and tube/air state are
//           turned into ScoreSystem calls in the same order GameManager uses, and the score state is compared after EVERY step.
// Usage: node score_parity.js [fuzz|sim|all] [--golden]
"use strict";
const fs = require("fs"), path = require("path");
const { ScoreMirror } = require("./score_mirror.js");
const { loadPrototype, defaultPath } = require("./proto_harness.js");
const { SCENARIOS } = require("./scenarios.js");

const GOLD_DIR = path.resolve(__dirname, "../../Assets/AlonRider/Tests/EditMode/Golden/score");
const EPS = 1e-9;

// ------------------------------------------------------------------ slice the real scoring code
function loadScoring(html) {
  const must = (s, from = 0) => { const i = html.indexOf(s, from); if (i < 0) throw new Error("prototype marker not found: " + s); return i; };
  const lineEnd = i => { const j = html.indexOf("\n", i); return j < 0 ? html.length : j; };

  const fmtN = html.slice(must("const fmtN="), lineEnd(must("const fmtN=")));
  const core = html.slice(must("const C={airs:0"), must("function gameOver(){"));            // C, GOALS, resetC, newGame, restart, trick, bank, checkGoal
  const saveBest = html.slice(must("function saveBest(){"), lineEnd(must("function saveBest(){")));
  const loseSrc = html.slice(must("function lose(state){"), lineEnd(must("function lose(state){")));

  const landA = must("C.airs++;");
  const landCounters = html.slice(landA, lineEnd(landA));                                    // "C.airs++; if(n) C.spins++; if(gr) C.grabs++;"
  const tubeA = must("if(inTube){ P.tubeT+=dt;");
  const tubeB = lineEnd(must('if(P.tubeT>0.5){ if(gameMode==="score")', tubeA));
  const tubeStep = html.slice(tubeA, tubeB);                                                 // the two lines of the in-tube branch
  const exitA = must('else { if(P.tubeT>1.2&&P.state==="ok") trick(', tubeB);
  const tubeExit = html.slice(exitA + "else ".length, lineEnd(exitA));
  const tickA = must('if(mode==="play"&&gameMode==="score"&&P.state==="ok"){ if(P.pend>0&&!P.air)');
  const tickStep = html.slice(tickA, lineEnd(tickA));

  let src = fmtN + "\n" + core + "\n" + saveBest + "\n" + loseSrc + "\n";
  // logging only: record the tricks the prototype accepted (same idea as proto_harness.js)
  const a = 'function trick(name,pts){ if(mode!=="play"||P.state!=="ok") return;';
  if (!src.includes(a)) throw new Error("trick() header changed");
  src = src.replace(a, a + " EV.push({k:'trick',pts:pts});");
  src += `
  function landCounters(n,gr){ ${landCounters} }
  function tubeStep(dt){ const inTube=true; ${tubeStep} }
  function tubeExit(){ ${tubeExit} }
  function tickStep(dt){ ${tickStep} }
  return { P, C, EV, newGame, trick, bank, checkGoal, lose, saveBest, landCounters, tubeStep, tubeExit, tickStep, setState:(m,g)=>{mode=m;gameMode=g;} };`;
  const noop = () => {};
  const stubs = { EV: [], say: noop, sfxTone: noop, sfxNoise: noop, stateVoice: noop, localStorage: { setItem: noop, getItem: () => null },
    P: { score: 0, pend: 0, chain: 0, mult: 1, comboT: 0, lives: 3, goal: 0, round: 0, state: "ok", air: false, tubeT: 0, best: 0, sess: 0, pumpT: 0, lost: 0, popT: 0 } };
  const names = Object.keys(stubs);
  const fn = new Function(...names, '"use strict"; let mode="play", gameMode="score";\n' + src);
  const api = fn(...names.map(n => stubs[n]));
  api.guards = { landCounters, tubeStep, tubeExit, tickStep };
  return api;
}

// ------------------------------------------------------------------ comparison
function snapshotProto(pr) {
  const P = pr.P, C = pr.C;
  return [P.score, P.pend, P.chain, P.mult, P.comboT, P.lives, P.goal, P.round, P.best, C.airs, C.grabs, C.spins, C.mult, C.tube > 0.5 ? C.tube : 0];
}
function snapshotMirror(m) {
  return [m.score, m.pending, m.chain, m.mult, m.comboT, m.lives, m.goalIndex, m.round, m.best, m.c.airs, m.c.grabs, m.c.spins, m.c.mult, m.c.tube];
}
const FIELDS = ["score", "pending", "chain", "mult", "comboT", "lives", "goal", "round", "best", "airs", "grabs", "spins", "cmult", "tube"];
function diff(a, b) {
  for (let i = 0; i < a.length; i++) if (!(Math.abs(a[i] - b[i]) <= EPS)) return FIELDS[i] + ": prototype " + a[i] + " vs port " + b[i];
  return null;
}

// ------------------------------------------------------------------ fuzz
function rng(seed) { let a = seed >>> 0; return () => { a |= 0; a = (a + 0x6D2B79F5) | 0; let t = Math.imul(a ^ (a >>> 15), 1 | a); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }
const DTS = [1 / 64, 1 / 32, 1 / 16, 1 / 8, 1 / 4, 1 / 2, 1];     // exact in binary: float and double agree bit for bit

function fuzzOne(html, seed, nOps, golden) {
  const compact = !!golden;                                  // golden runs use fewer, longer tube steps so the file stays small
  const pr = loadScoring(html);
  const m = new ScoreMirror({ waveSizeGoals: false, backflipGoal: false, useWaveMultiplier: false });
  const r = rng(seed), pick = a => a[Math.floor(r() * a.length)];
  const cov = { goalsDone: new Array(6).fill(0), maxRound: 0, banks: 0, wipeouts: 0, newGames: 0, tubeSteps: 0, tubeTricks: 0, lands: 0, maxMult: 0, maxLifeLoss: 0 };
  const rows = [];
  const sync = (op, a, b, dt, air) => {
    const pp = snapshotProto(pr), mm = snapshotMirror(m);
    const d = diff(pp, mm);
    if (d) throw new Error(`fuzz seed ${seed} op ${rows.length} (${op}): ${d}`);
    if (golden) rows.push({ o: op, a, b, dt, air: air ? 1 : 0, s: pp });
    cov.maxRound = Math.max(cov.maxRound, pr.P.round); cov.maxMult = Math.max(cov.maxMult, pr.P.mult);
  };
  const goalBefore = () => pr.P.goal;

  pr.P.best = 0; pr.newGame(); pr.P.state = "ok"; pr.P.air = false; pr.P.tubeT = 0;
  for (let k = 0; k < nOps; k++) {
    const g0 = goalBefore();
    const alive = pr.P.state === "ok";
    const x = r();
    if (!alive) {                                            // respawn (reset) or game over, like the prototype's step()
      if (pr.P.lives <= 0) { pr.P.best = pr.P.best; pr.newGame(); m.newGame(); cov.newGames++; pr.P.state = "ok"; sync("new", 0, 0, 0, false); }
      else { pr.P.state = "ok"; pr.P.tubeT = 0; sync("respawn", 0, 0, 0, false); }
      continue;
    }
    if (x < 0.18) {                                           // a trick from the ground
      const pts = pick([80, 100, 120, 150, 200, 260, 320, 400, 640, 1000]);
      pr.EV.length = 0; pr.trick("x", pts); if (pr.EV.length) m.trick(pts, 1);
      sync("trick", pts, 0, 0, false);
    } else if (x < 0.28) {                                    // a clean big air: counters, then the trick (as land() does)
      const n = pick([0, 0, 1, 2]), gr = pick([0, 1]);
      const airT = 0.6 + r() * 2.2, grabT = gr ? 0.4 + r() : 0;
      const pts = 300 + Math.round(airT * 250) + n * 500 + (gr ? Math.round(grabT * 180) : 0);
      pr.landCounters(n, gr); m.landedBigAir(n, !!gr, 1);
      pr.EV.length = 0; pr.trick("Air", pts); if (pr.EV.length) m.trick(pts, 1);
      cov.lands++;
      sync("land", n, gr, 0, false);
      rows.length && golden && (rows[rows.length - 1].c = pts);
    } else if (x < 0.38) {                                    // tube: a run of steps in the tube, then leaving it
      const steps = compact ? 5 + Math.floor(r() * 8) : 4 + Math.floor(r() * 30), dt = compact ? pick([1 / 8, 1 / 4]) : pick([1 / 64, 1 / 32, 1 / 16, 1 / 8]);
      for (let i = 0; i < steps; i++) {
        pr.P.tubeT += 0; pr.tubeStep(dt);                     // prototype adds dt to tubeT itself
        if (pr.P.tubeT > 0.5) m.tubeTime(dt, pr.P.tubeT, 1);
        cov.tubeSteps++;
        sync("tube", pr.P.tubeT, 0, dt, false);
        // the combo timer runs in the same step, after the tube lines (prototype order)
        pr.P.air = false; pr.tickStep(dt); m.tick(dt, false); sync("tick", 0, 0, dt, false);
        if (pr.P.state !== "ok") break;
      }
      pr.EV.length = 0; const t0 = pr.P.tubeT; pr.tubeExit();
      if (pr.EV.length) { m.trick(Math.round(t0 * 160), 1); cov.tubeTricks++; }
      sync("tubeExit", Math.round(t0 * 160), pr.EV.length ? 1 : 0, 0, false);
    } else if (x < (compact ? 0.88 : 0.90)) {                 // time passes on the water or in the air
      const dt = pick(DTS), air = r() < 0.25;
      pr.P.air = air; pr.tickStep(dt); m.tick(dt, air);
      sync("tick", 0, 0, dt, air);
    } else if (x < (compact ? 0.905 : 0.92)) {                // wipeout (rarer in the golden runs so a whole round fits)
      pr.lose("slam"); m.wipeout(); cov.wipeouts++;
      sync("lose", 0, 0, 0, false);
    } else {                                                  // a big trick, to reach the score goals
      const pts = pick([1500, 2500, 4000, 7000]);
      pr.EV.length = 0; pr.trick("Big", pts); if (pr.EV.length) m.trick(pts, 1);
      sync("trick", pts, 0, 0, false);
    }
    if (pr.P.goal > g0) { for (let i = g0; i < pr.P.goal; i++) cov.goalsDone[i % 6]++; }
    if (m.goalIndex !== pr.P.goal) throw new Error("goal index drift");
  }
  cov.banks = m.events.bank;
  return { rows, cov, mirror: m };
}

function runFuzz(html, writeGolden) {
  const seeds = (process.env.GOLDEN_SEEDS ? process.env.GOLDEN_SEEDS.split(",").map(Number) : [1, 2, 3]).concat([90210, 424242]);
  const total = { goalsDone: new Array(6).fill(0), maxRound: 0, banks: 0, wipeouts: 0, newGames: 0, tubeSteps: 0, tubeTricks: 0, lands: 0, maxMult: 0 };
  const goldenSets = [];
  seeds.forEach((s, i) => {
    const keep = i < (process.env.GOLDEN_SEEDS ? process.env.GOLDEN_SEEDS.split(",").length : 3);                                       // only 3 seeds go into the golden file (size)
    const res = fuzzOne(html, s, keep ? 420 : 4000, keep && writeGolden);
    for (let g = 0; g < 6; g++) total.goalsDone[g] += res.cov.goalsDone[g];
    for (const k of ["banks", "wipeouts", "newGames", "tubeSteps", "tubeTricks", "lands"]) total[k] += res.cov[k];
    total.maxRound = Math.max(total.maxRound, res.cov.maxRound); total.maxMult = Math.max(total.maxMult, res.cov.maxMult);
    if (keep && writeGolden) goldenSets.push({ seed: s, rows: res.rows });
  });
  // long runs for coverage of goals and rounds (not stored)
  for (const s of [1, 2, 3, 4, 5, 6]) {
    const res = fuzzOne(html, 1000 + s, 20000, false);
    for (let g = 0; g < 6; g++) total.goalsDone[g] += res.cov.goalsDone[g];
    for (const k of ["banks", "wipeouts", "newGames", "tubeSteps", "tubeTricks", "lands"]) total[k] += res.cov[k];
    total.maxRound = Math.max(total.maxRound, res.cov.maxRound); total.maxMult = Math.max(total.maxMult, res.cov.maxMult);
  }
  if (writeGolden) {
    total.golden = goldenSets.map(g => g.rows.length);
    fs.mkdirSync(GOLD_DIR, { recursive: true });
    const doc = { note: "Recorded from the prototype's own scoring code by Tools/ParityCheck/score_parity.js. Rules: waveSizeGoals=false, backflipGoal=false, useWaveMultiplier=false. s = [score, pending, chain, mult, comboT, lives, goal, round, best, airs, grabs, spins, comboMultReached, tube(0 until credited)]. Ops: trick(a=pts) land(a=spins,b=grab,c=pts) tube(a=total tube seconds,dt) tick(dt,air) tubeExit(a=pts,b=1 if a trick was scored) lose new respawn.",
      fields: FIELDS, sets: goldenSets };
    fs.writeFileSync(path.join(GOLD_DIR, "score_ops.json"), JSON.stringify(doc));
  }
  return total;
}

// ------------------------------------------------------------------ whole prototype simulation
function runSimOne(name, sc, secs) {
  const pr = loadPrototype(defaultPath);
  const DT = 1 / 90;
  const m = new ScoreMirror({ waveSizeGoals: false, backflipGoal: false, useWaveMultiplier: false });
  pr.setMode("play"); pr.setGameMode("score"); pr.setAssist(sc.assist); pr.newGame(); pr.reset(); m.newGame();
  pr.EV.length = 0;
  let evDone = 0, prevTube = 0, restarts = 0, steps = 0;
  const stat = { tricks: 0, banks: 0, goals: 0, wipeouts: 0 };
  const N = Math.round(secs * 90);
  for (let i = 0; i < N; i++) {
    const inp = sc.driver(i, pr) || {};
    pr.input.axis = inp.turn || 0; pr.input.left = pr.input.right = false; pr.input.up = !!inp.up; pr.input.down = !!inp.down;
    if (inp.jump) pr.pressJump();
    pr.step(DT); steps++;
    const P = pr.P;
    // the rider's events of this step, in order (what RiderController dispatches)
    for (; evDone < pr.EV.length; evDone++) {
      const e = pr.EV[evDone];
      if (e.k === "land" && e.q === "clean" && e.big) {
        const n = Math.abs(e.spin) > 5 ? Math.round(Math.abs(e.spin) / (Math.PI * 2)) : 0;
        m.landedBigAir(n, e.grabT > 0.35, 1);
      } else if (e.k === "trick") { m.trick(e.pts, 1); stat.tricks++; }
      else if (e.k === "wipeout") { m.wipeout(); stat.wipeouts++; }
    }
    // tube time: credited once the stay passes half a second (RiderSim emits TubeTime then)
    if (P.tubeT > prevTube && P.tubeT > 0.5) m.tubeTime(DT, P.tubeT, 1);
    prevTube = P.tubeT;
    // GameManager.FixedUpdate: only while the rider is not fallen
    if (P.state === "ok") m.tick(DT, P.air);
    const d = diff(snapshotProto(pr), snapshotMirror(m));
    if (d) throw new Error(`sim ${name} step ${i + 1} (t=${(i / 90).toFixed(2)}s): ${d}`);
    if (pr.getMode() !== "play") {                           // game over: the prototype went to demo; start a new game
      pr.setMode("play"); pr.setGameMode("score"); pr.newGame(); pr.reset(); m.newGame(); prevTube = 0; restarts++;
    }
  }
  stat.banks = m.events.bank; stat.goals = m.events.goal; stat.restarts = restarts; stat.steps = steps; stat.best = m.best;
  return stat;
}

function monkey(seed) {
  const r = rng(seed);
  let turn = 0, until = 0, up = false, down = false, mode = 0;
  return (i, pr) => {
    if (i >= until) { until = i + 20 + Math.floor(r() * 120); mode = Math.floor(r() * 4); turn = [0, 1, -1, 0.5][Math.floor(r() * 4)]; up = r() < 0.7; down = r() < 0.2; }
    const a = pr.autopilot();
    const useAuto = mode === 0 || mode === 3;
    const jump = pr.canLaunch() && r() < 0.03;
    return { turn: useAuto ? a.turn : turn, up: useAuto ? a.up : up, down: down && !useAuto, jump };
  };
}

function runSim() {
  const out = {};
  const scen = ["s_turns", "bottom_top_snap", "cutback", "air_clean", "air_early_press"].filter(n => SCENARIOS[n] && SCENARIOS[n].mode === "play" && SCENARIOS[n].gameMode === "score");
  for (const n of scen) out[n] = runSimOne(n, SCENARIOS[n], SCENARIOS[n].secs);
  for (const seed of [1, 2, 3, 4, 5, 6]) out["monkey" + seed] = runSimOne("monkey" + seed, { assist: seed % 2 === 0, driver: monkey(seed) }, 240);
  return out;
}

// ------------------------------------------------------------------ main
const mode = process.argv[2] || "all", writeGolden = process.argv.includes("--golden");
const html = fs.readFileSync(defaultPath, "utf8");
loadScoring(html);                                           // fails loudly when a marker moved
let failed = false;
if (mode === "fuzz" || mode === "all") {
  try {
    const t = runFuzz(html, writeGolden);
    console.log("FUZZ OK  (state compared after every op)");
    console.log("  goals finished by index [Air x2, Grab, Tube 2s, 360, Combo x4, Score]:", t.goalsDone.join(", "));
    console.log("  max round", t.maxRound, "| max multiplier", t.maxMult, "| banks", t.banks, "| wipeouts", t.wipeouts, "| game overs", t.newGames, "| big airs", t.lands, "| tube steps", t.tubeSteps, "| tube exit tricks", t.tubeTricks);
    if (t.goalsDone.some(v => v === 0) || t.maxRound < 1) { console.log("  COVERAGE GAP: every goal and at least one full round must occur"); failed = true; }
    if (writeGolden) console.log("  golden rows per set", t.golden.join(", "), "| written to", path.relative(process.cwd(), path.join(GOLD_DIR, "score_ops.json")));
  } catch (e) { console.log("FUZZ FAIL:", e.message); failed = true; }
}
if (mode === "sim" || mode === "all") {
  try {
    const t = runSim();
    let tr = 0, bk = 0, gl = 0, wp = 0, st = 0, ro = 0;
    for (const k in t) { tr += t[k].tricks; bk += t[k].banks; gl += t[k].goals; wp += t[k].wipeouts; st += t[k].steps; ro += t[k].restarts; }
    console.log("SIM OK   (prototype simulation, state compared after every step)");
    console.log("  runs", Object.keys(t).length, "| steps", st, "| tricks", tr, "| banks", bk, "| Hamon finished", gl, "| wipeouts", wp, "| game overs", ro);
    if (!tr || !bk || !wp) { console.log("  COVERAGE GAP in sim runs"); failed = true; }
  } catch (e) { console.log("SIM FAIL:", e.message); failed = true; }
}
process.exit(failed ? 1 : 0);

// Closed-loop DRIVERS that read the prototype's state and decide inputs. The recorded per-step inputs are what gets
// replayed (open loop) against the C# port, so the drivers themselves never need porting.
"use strict";
const T = s => Math.round(s * 90);

// helper: autopilot input from the prototype's own assist logic
const auto = pr => pr.autopilot();

// Phase machine helper: phases is [{until:(i,pr,ctx)=>bool, input:(i,pr,ctx)=>input}], runs in order.
function phased(phases) {
  let k = 0, started = -1;
  const ctx = {};
  return (i, pr) => {
    while (k < phases.length) {
      if (started < 0) { started = i; ctx.t0 = i; if (phases[k].enter) phases[k].enter(i, pr, ctx); }
      if (phases[k].until(i, pr, ctx)) { k++; started = -1; continue; }
      break;
    }
    if (k >= phases.length) { const a = auto(pr); return { turn: a.turn, up: a.up, down: a.down }; }
    return phases[k].input(i, pr, ctx);
  };
}
const elapsed = (i, ctx) => (i - ctx.t0) / 90;
// P-controller that keeps the rider at distance dT from the crest by steering the heading
const holdD = (pr, dT, k = 0.25) => {
  const P = pr.P, want = Math.PI / 2 + pr.clamp((P.d - dT) * k, -0.5, 0.7);
  return pr.clamp(pr.wrap(want - P.yaw) * 2.2, -1, 1);
};

const SCENARIOS = {
  // 0 demo autopilot (main-menu background)
  demo_autopilot: { secs: 25, mode: "demo", gameMode: "score", assist: true, driver: () => ({}) },

  // 1 alternating carves with pumping (rail rates, snap-free)
  s_turns: { secs: 16, mode: "play", gameMode: "score", assist: true, driver: (i, pr) => {
      const t = i / 90, ph = Math.floor(t / 1.1) % 4;
      return { turn: [1, 0, -1, 0][ph] * 0.9, up: (t % 2) < 1.2 };
  } },

  // 2 bottom turn then top turn then snap (down+turn)
  bottom_top_snap: { secs: 14, mode: "play", gameMode: "score", assist: true, driver: phased([
      { until: (i, pr, c) => elapsed(i, c) > 1.3, input: () => ({ turn: 1, up: true }) },                        // bottom turn (nose up the face, d>3.4)
      { until: (i, pr, c) => elapsed(i, c) > 1.3, input: () => ({ turn: -1, up: true }) },                       // head back down
      { until: (i, pr, c) => elapsed(i, c) > 1.5, input: (i, pr) => ({ turn: pr.P.d > 2.0 ? 1 : 0, up: true }) },
      { until: (i, pr, c) => elapsed(i, c) > 1.4, input: () => ({ turn: -1, down: true, up: false }) },          // snap at the top
  ]) },

  // 3 cutback: carve back toward the foam via the base, then return
  cutback: { secs: 14, mode: "play", gameMode: "score", assist: false, driver: phased([
      { until: (i, pr, c) => elapsed(i, c) > 1.0, input: () => ({ turn: 0, up: true }) },
      { until: (i, pr) => Math.sin(pr.P.yaw) < -0.6, input: () => ({ turn: -1, up: true }) },
      { until: (i, pr) => Math.sin(pr.P.yaw) > 0.6, input: () => ({ turn: 1, up: true }) },
  ]) },

  // 4 big air, straight, clean landing (assist on)
  air_clean: { secs: 12, mode: "play", gameMode: "score", assist: true, driver: (() => {
      let jumped = false;
      return (i, pr) => {
        const P = pr.P, a = auto(pr);
        if (!jumped && i > T(2) && pr.canLaunch()) { jumped = true; return { turn: 0, up: a.up, jump: true }; }
        if (i < T(2)) return { turn: a.turn, up: true };
        if (!P.air && P.d > 2.4 && !jumped) return { turn: 1, up: true };
        return { turn: a.turn, up: a.up };
      };
  })() },

  // 5 360 Grab Air: turn in the air + hold stall/grab
  air_spin_grab: { secs: 12, mode: "play", gameMode: "score", assist: true, driver: (() => {
      let jumped = false, tj = 0;
      return (i, pr) => {
        const P = pr.P, a = auto(pr);
        if (!jumped && i > T(2) && pr.canLaunch()) { jumped = true; tj = i; return { turn: 0, up: a.up, jump: true }; }
        if (i < T(2)) return { turn: a.turn, up: true };
        if (!P.air && P.d > 2.4 && !jumped) return { turn: 1, up: true };
        if (P.air) { const ta = (i - tj) / 90; return { turn: (ta > 0.1 && P.spin < 5.6) ? 1 : 0, down: ta > 0.2 }; }
        return { turn: a.turn, up: a.up };
      };
  })() },

  // 6 slam: no assist, turn about half way round then release -> lands backwards
  air_slam: { secs: 12, mode: "play", gameMode: "score", assist: false, driver: (() => {
      let jumped = false, tj = 0;
      return (i, pr) => {
        const P = pr.P;
        if (!jumped && i > T(2) && pr.canLaunch()) { jumped = true; tj = i; return { turn: 0, up: true, jump: true }; }
        if (i < T(2)) return { turn: 0.0, up: true };
        if (!P.air && P.d > 2.4 && !jumped) return { turn: 1, up: true };
        if (P.air) { return { turn: (P.spin < 2.9) ? 1 : 0 }; }
        return { turn: 0 };
      };
  })() },

  // 7 sketchy landing: spin ~1.2 rad without assist
  air_sketchy: { secs: 12, mode: "play", gameMode: "score", assist: false, driver: (() => {
      let jumped = false;
      return (i, pr) => {
        const P = pr.P;
        if (!jumped && i > T(2) && pr.canLaunch()) { jumped = true; return { turn: 0, up: true, jump: true }; }
        if (i < T(2)) return { turn: 0.0, up: true };
        if (!P.air && P.d > 2.4 && !jumped) return { turn: 1, up: true };
        if (P.air) { return { turn: (P.spin < 1.15) ? 1 : 0 }; }
        return { turn: 0 };
      };
  })() },

  // 8 small hop + mini grab (jump while NOT launchable)
  small_hop_grab: { secs: 8, mode: "play", gameMode: "score", assist: true, driver: (() => {
      let jumped = false;
      return (i, pr) => {
        const a = auto(pr);
        if (!jumped && i === T(1.0)) { jumped = true; return { turn: a.turn, up: true, jump: true }; }
        return { turn: a.turn, up: a.up, down: pr.P.air };
      };
  })() },

  // 9 tube: stay deep in the pocket (rel 1.2..9.5, d 0.7..3.2) at speed
  tube_run: { secs: 18, mode: "play", gameMode: "score", assist: true, driver: (() => {
      return (i, pr) => {
        const P = pr.P, rel = P.x - pr.sim.peel;
        let turn = 0;
        const dT = 2.0;                              // target distance from the crest line
        const want = Math.PI / 2 + pr.clamp((P.d - dT) * 0.25, -0.5, 0.7);
        turn = pr.clamp(pr.wrap(want - P.yaw) * 2.2, -1, 1);
        const up = rel < 8.0, down = rel > 9.0;
        return { turn, up, down: false && down };
      };
  })() },

  // 10 foam wipeout: stall until the foam eats the rider, then respawn
  foam_wipeout: { secs: 22, mode: "play", gameMode: "score", assist: true, driver: (i, pr) => ({ turn: 0, down: i > T(0.5) && i < T(40) }) },

  // 11 chill mode: free speed everywhere
  chill_pump: { secs: 16, mode: "play", gameMode: "chill", assist: true, driver: (i, pr) => {
      const a = auto(pr); return { turn: a.turn * 0.8 + ((i / 90) % 3 < 1.2 ? 0.2 : 0), up: true };
  } },

  // 12 jump buffer / early press: press jump ~0.1 s before the launch zone is reached
  air_early_press: { secs: 10, mode: "play", gameMode: "score", assist: true, driver: (() => {
      let pressed = false;
      return (i, pr) => {
        const P = pr.P, a = auto(pr);
        if (i < T(2)) return { turn: a.turn, up: true };
        if (!P.air && P.d > 2.4 && !pressed) return { turn: 1, up: true };
        return { turn: a.turn, up: a.up };
      };
  })() },
};


// ---------- reworked drivers (feedback based) ----------
SCENARIOS.s_turns = { secs: 16, mode: "play", gameMode: "score", assist: true, driver: (i, pr) => {
  const t = i / 90, rel = pr.P.x - pr.sim.peel;
  const dT = 3.0 + 1.8 * Math.sin(2 * Math.PI * t / 3.2);
  return { turn: holdD(pr, dT, 0.3), up: rel < 15 };
} };

SCENARIOS.bottom_top_snap = { secs: 16, mode: "play", gameMode: "score", assist: true, driver: phased([
  { until: (i, pr, c) => elapsed(i, c) > 1.3, input: () => ({ turn: 1, up: true }) },                                   // bottom turn (hard, d>3.4)
  { until: (i, pr, c) => elapsed(i, c) > 1.6 && pr.P.d < 2.2, input: (i, pr) => ({ turn: holdD(pr, 1.5), up: true }) },
  { until: (i, pr, c) => elapsed(i, c) > 0.55, input: () => ({ turn: -1, up: true }) },                                 // top turn
  { until: (i, pr, c) => elapsed(i, c) > 2.2, input: (i, pr) => ({ turn: holdD(pr, 3.0), up: true }) },
  { until: (i, pr, c) => elapsed(i, c) > 1.6 && pr.P.d < 2.0, input: (i, pr) => ({ turn: holdD(pr, 1.3), up: true }) },
  { until: (i, pr, c) => elapsed(i, c) > 0.6, input: () => ({ turn: -1, down: true }) },                                 // snap (stall + turn)
  { until: (i, pr, c) => elapsed(i, c) > 3.0, input: (i, pr) => ({ turn: holdD(pr, 3.2), up: true }) },
]) };

SCENARIOS.cutback = { secs: 14, mode: "play", gameMode: "score", assist: false, driver: phased([
  { until: (i, pr, c) => elapsed(i, c) > 1.5 && pr.P.d < 2.3, input: (i, pr) => ({ turn: holdD(pr, 1.8), up: true }) },  // up near the lip
  { until: (i, pr) => Math.sin(pr.P.yaw) < -0.40, input: () => ({ turn: -1, down: true }) },                            // snap-carve back toward the foam
  { until: (i, pr) => Math.sin(pr.P.yaw) > 0.60, input: () => ({ turn: 1, down: true }) },                              // and come back out
  { until: (i, pr, c) => elapsed(i, c) > 3.0, input: (i, pr) => ({ turn: holdD(pr, 3.2), up: true }) },
]) };

SCENARIOS.air_early_press = { secs: 10, mode: "play", gameMode: "score", assist: true, driver: (() => {
  let pressed = false;
  return (i, pr) => {
    const P = pr.P, a = auto(pr);
    if (i < T(2)) return { turn: a.turn, up: true };
    if (!pressed && !P.air && P.d < 3.3 && P.w < -0.4 && !pr.canLaunch()) { pressed = true; return { turn: 0, up: true, jump: true }; }
    if (!pressed && !P.air) return { turn: 1, up: true };
    return { turn: a.turn, up: a.up };
  };
})() };

SCENARIOS.air_sketchy = { secs: 12, mode: "play", gameMode: "score", assist: false, driver: (() => {
  let jumped = false;
  return (i, pr) => {
    const P = pr.P;
    if (!jumped && i > T(2) && pr.canLaunch()) { jumped = true; return { turn: 0, up: true, jump: true }; }
    if (i < T(2)) return { turn: 0.0, up: true };
    if (!P.air && P.d > 2.4 && !jumped) return { turn: 1, up: true };
    if (P.air) { return { turn: (P.spin < 2.3) ? 1 : 0 }; }
    return { turn: 0 };
  };
})() };

module.exports = { SCENARIOS, T };

// Loads the ACTUAL simulation code out of the HTML prototype (index.html) and runs it headless in Node.
// Nothing is re-typed: the sim text is sliced from the file, a few logging lines are injected
// (they only record events, they do not change behaviour), and browser/three.js side effects are stubbed.
"use strict";
const fs = require("fs");
const path = require("path");

function loadPrototype(htmlPath) {
  const html = fs.readFileSync(htmlPath, "utf8");
  const a0 = html.indexOf("const G = 9.81;");
  const a1 = html.indexOf("/* ---------- Renderer ---------- */");
  const b0 = html.indexOf("const P = {x:0,z:0,yaw:1.3");
  const b1 = html.indexOf("const _m={}, _t={};");
  if (a0 < 0 || a1 < 0 || b0 < 0 || b1 < 0) throw new Error("prototype markers not found");
  let src = html.slice(a0, a1) + "\n" + html.slice(b0, b1 + "const _m={}, _t={};".length);

  // ---- logging-only instrumentation (events the C# port must also emit)
  const rep = (from, to) => { if (!src.includes(from)) throw new Error("marker missing: " + from); src = src.replace(from, to); };
  rep('function trick(name,pts){ if(mode!=="play"||P.state!=="ok") return;',
      'function trick(name,pts){ if(mode!=="play"||P.state!=="ok") return; EV.push({k:"trick",name:name,pts:pts,t:sim.t});');
  rep('function lose(state){', 'function lose(state){ EV.push({k:"wipeout",reason:state,t:sim.t});');
  rep('function land(){', 'function land(){ { const _e=wrap(P.yaw-Math.atan2(P.u,P.w)), _a=Math.abs(_e); EV.push({k:"land",err:_a,q:_a>1.4?"slam":(_a>0.95?"sketchy":"clean"),big:P.big,airT:P.airT,spin:P.spin,grabT:P.grabT,t:sim.t}); }');
  rep('function takeoff(big,turnIn){', 'function takeoff(big,turnIn){ EV.push({k:"takeoff",big:big,t:sim.t});');
  // reset() is a respawn: log it
  rep('function reset(){', 'function reset(){ EV.push({k:"reset",t:sim.t});');

  const stubs = {
    EV: [],
    $: () => ({ style: {}, classList: { toggle() {} }, addEventListener() {}, setAttribute() {}, dataset: {}, hidden: false, textContent: "" }),
    Audio: function () { this.addEventListener = () => {}; this.play = () => ({ catch() {} }); this.pause = () => {}; },
    localStorage: { getItem: () => null, setItem() {} },
    performance: { now: () => 0 },
    document: { hidden: false },
    window: {},
    tilt: { rotation: { set() {}, x: 0, z: 0 } },
    trail: [], TN: 8, camInit: false,
    spray: { emit() {}, clear() {}, step() {} },
    mist: { emit() {}, step() {} },
    R: { wiping: false, wet: false }, MSG: {}, MSGC: {},
  };
  const names = Object.keys(stubs);
  const body = '"use strict"; let paused=false;\n' + src + `
  return { P, C, sim, input, step, reset, pressJump, canLaunch, surface, G, GA, WAVE, wrap, clamp, smooth, bend,
           displace, setMode:v=>{mode=v;}, getMode:()=>mode, setAssist:v=>{assist=v;}, setGameMode:v=>{gameMode=v;}, newGame, CHILL, EV, assistYaw, autopilot };`;
  const fn = new Function(...names, body);
  return fn(...names.map(n => stubs[n]));
}

module.exports = { loadPrototype, defaultPath: path.resolve(__dirname, "../../../index.html") };

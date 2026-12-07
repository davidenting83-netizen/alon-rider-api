// JS transcription of Runtime/Game/ScoreSystem.cs + Goals.cs (Part 3). Keep in step with the C# by hand.
// It exists so the scoring rules can be checked against the prototype's real code without a Unity install (score_parity.js).
"use strict";

const toInt = v => Math.round(v);     // C#: Math.Round(v, MidpointRounding.AwayFromZero); same for the non-negative values scored here

function defaultRules() {
  return { maxMultiplier: 8, comboWindow: 4, tubePointsPerSecond: 230, tubeComboRefresh: 2.5, lives: 3,
           goalBonusBase: 500, scoreGoalBase: 4000, useWaveMultiplier: true, waveSizeGoals: true, backflipGoal: false };
}

function buildGoals(rules) {
  const g = [["AirCount", 2], ["Grab", 1], ["Tube", 2], ["Spin360", 1], ["Combo", 4]];
  if (rules.waveSizeGoals) { g.push(["AirOnMediumUp", 1]); g.push(["AirOnLarge", 1]); }
  if (rules.backflipGoal) g.push(["Backflip", 1]);
  g.push(["ScoreTarget", 0]);
  return g.map(([kind, target]) => ({ kind, target }));
}

function isMet(g, c, score, round, rules) {
  switch (g.kind) {
    case "AirCount": return c.airs >= g.target;
    case "Grab": return c.grabs >= g.target;
    case "Tube": return c.tube >= g.target;
    case "Spin360": return c.spins >= g.target;
    case "Combo": return c.mult >= g.target;
    case "AirOnMediumUp": return c.airsMediumUp >= g.target;
    case "AirOnLarge": return c.airsLarge >= g.target;
    case "Backflip": return c.backflips >= g.target;
    case "ScoreTarget": return score >= rules.scoreGoalBase * (round + 1);
  }
  return false;
}

class ScoreMirror {
  constructor(rules) {
    this.R = Object.assign(defaultRules(), rules || {});
    this.goals = buildGoals(this.R);
    this.best = 0;
    this.events = { goal: 0, bank: 0, wipeout: 0 };
    this.newGame();
  }
  resetC() { this.c = { airs: 0, grabs: 0, spins: 0, mult: 0, tube: 0, airsMediumUp: 0, airsLarge: 0, backflips: 0 }; }
  newGame() {
    this.score = 0; this.pending = 0; this.chain = 0; this.mult = 1; this.comboT = 0;
    this.lives = this.R.lives; this.goalIndex = 0; this.round = 0; this.resetC();
  }
  trick(basePoints, waveMult = 1) {
    this.chain++;
    this.mult = Math.min(this.R.maxMultiplier, this.chain);
    if (this.mult > this.c.mult) this.c.mult = this.mult;
    const wave = this.R.useWaveMultiplier ? waveMult : 1;
    const v = toInt(basePoints * wave * this.mult);
    this.pending += v;
    this.comboT = this.R.comboWindow;
    return v;
  }
  tubeTime(dt, total, waveMult = 1) {
    if (total > this.c.tube) this.c.tube = total;
    const wave = this.R.useWaveMultiplier ? waveMult : 1;
    this.pending += this.R.tubePointsPerSecond * Math.max(1, this.mult) * dt * wave;
    if (this.comboT < this.R.tubeComboRefresh) this.comboT = this.R.tubeComboRefresh;
  }
  landedBigAir(spins, grab, waveSize) {
    this.c.airs++;
    if (spins > 0) this.c.spins++;
    if (grab) this.c.grabs++;
    if (waveSize >= 1) this.c.airsMediumUp++;
    if (waveSize >= 2) this.c.airsLarge++;
  }
  landedBackflip() { this.c.backflips++; }
  tick(dt, airborne) {
    if (this.pending > 0 && !airborne) {
      this.comboT -= dt;
      if (this.comboT <= 0) this.bank();
    }
    this.checkGoal();
  }
  bank() {
    this.score += this.pending; this.pending = 0; this.chain = 0; this.mult = 1; this.comboT = 0;
    this.events.bank++;
    this.updateBest();
  }
  wipeout() {
    this.updateBest();
    this.lives--; this.pending = 0; this.chain = 0; this.mult = 1; this.comboT = 0;
    this.events.wipeout++;
  }
  checkGoal() {
    const g = this.goals[this.goalIndex % this.goals.length];
    if (!isMet(g, this.c, this.score, this.round, this.R)) return;
    const bonus = this.R.goalBonusBase * (this.round + 1);
    this.score += bonus; this.goalIndex++;
    if (this.goalIndex % this.goals.length === 0) this.round++;
    this.resetC();
    this.events.goal++;
    this.updateBest();
  }
  updateBest() { if (this.score > this.best) { const r = toInt(this.score); if (r !== this.best) this.best = r; } }
}

module.exports = { ScoreMirror, defaultRules, buildGoals };

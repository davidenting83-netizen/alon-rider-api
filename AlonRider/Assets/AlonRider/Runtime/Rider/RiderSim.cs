using System.Globalization;
using Unity.Mathematics;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>
    /// Deterministic rider simulation, a line-by-line port of the prototype's step / groundStep / airStep / takeoff / land.
    /// Pure: state in, state out. No UnityEngine objects, no randomness, no allocation (after the name caches warm up).
    /// Operation order is the prototype's on purpose (for example d, carry and broken are computed ONCE at the start of a
    /// step and the ground step uses those values) so that the same inputs give the same path.
    /// </summary>
    public static class RiderSim
    {
        private const float TwoPi = 6.2831855f;

        // ------------------------------------------------------------------ helpers
        public static float Wrap(float a)
        {
            return math.atan2(math.sin(a), math.cos(a));
        }

        /// <summary>JS Math.round (halves round up), used for point values so they match the prototype.</summary>
        private static int RoundJs(float v)
        {
            return (int)math.floor(v + 0.5f);
        }

        /// <summary>Crest line Z at world X for this wave (prototype waveZ + bend(x)).</summary>
        public static float CrestAt(in RiderWaveContext wave, float x)
        {
            return wave.crestZ + OceanSurface.Bend(wave.frame, x + wave.uShift);
        }

        /// <summary>Prototype canLaunch(), evaluated on the state as it stands (d and broken are from the last step).</summary>
        public static bool CanLaunch(in RiderState s, RiderConfig c)
        {
            return !s.air && s.d < c.launchMaxD && s.d > c.launchMinD && s.w < c.launchMaxW
                && math.sqrt(s.u * s.u + s.w * s.w) > c.launchMinSpeed && s.broken < c.launchMaxBroken;
        }

        /// <summary>Prototype assistYaw(): the heading the assist steers toward for this distance from the crest.</summary>
        public static float AssistYaw(in RiderState s, RiderConfig c)
        {
            return c.assistYawBase + math.clamp((s.d - c.assistYawCenter) * c.assistYawGain, c.assistYawMin, c.assistYawMax);
        }

        /// <summary>Prototype autopilot(): the input used in demo mode.</summary>
        public static RiderInput Autopilot(in RiderState s, in RiderWaveContext wave, RiderConfig c)
        {
            float err = Wrap(AssistYaw(s, c) - s.yaw);
            float rel = s.x - wave.peelX;
            RiderInput i = default;
            i.turn = math.clamp(err * c.autopilotGain, -1f, 1f);
            i.pump = rel < c.autopilotPumpBelowRel;
            i.stallGrab = rel > c.autopilotStallAboveRel;
            return i;
        }

        public static float HoldTime(in RiderState s, RiderConfig c)
        {
            return (s.fall == RiderFallState.Slam || s.fall == RiderFallState.Foam) ? c.holdTimeHard : c.holdTime;
        }

        /// <summary>True while the game should be in big-air slow motion (prototype loop() + Part 6 backflip).</summary>
        public static bool WantsSlowMotion(in RiderState s, in RiderRules rules, RiderConfig c)
        {
            if (!rules.play || !s.air || !s.big || s.fall != RiderFallState.Ok) return false;
            if (s.flipActive) return true;
            return s.airT > c.slowMoMinAirT && s.vy > c.slowMoMaxFallVy;
        }

        /// <summary>World quaternion combining yaw heading (around Y) and rider-local backflip pitch (around -X) with zero gimbal lock.</summary>
        public static quaternion BoardWorldQuaternion(float yawRad, float flipAngleRad)
        {
            return math.mul(quaternion.RotateY(yawRad), quaternion.AxisAngle(new float3(1f, 0f, 0f), -flipAngleRad));
        }

        /// <summary>
        /// Part 6 airtime check: computes remaining time T = (vy + sqrt(vy^2 + 2*GA*(y - landingY))) / GA using OceanSurface.
        /// </summary>
        public static float ComputeRemainingAirTime(in RiderState s, in RiderWaveContext wave, RiderConfig c)
        {
            if (!s.air) return 0f;
            float ga = c.gravity * c.airGravityScale;
            float T = math.max(0.15f, (s.vy + math.sqrt(math.max(0f, s.vy * s.vy))) / ga);
            for (int i = 0; i < 3; i++)
            {
                float px = s.x + s.u * T;
                float pz = s.z + (s.w + wave.speed) * T;
                float3 n;
                float ly = OceanSurface.GetSurface(wave.frame, px, pz, out n);
                float disc = s.vy * s.vy + 2f * ga * (s.y - ly);
                T = disc > 0f ? (s.vy + math.sqrt(disc)) / ga : math.max(0f, s.vy / ga);
            }
            return math.max(0f, T);
        }

        /// <summary>
        /// Pitch error in degrees relative to the water surface normal using quaternion rider-up projection (gimbal-free across spins).
        /// </summary>
        public static float ComputeFlipPitchErrorDeg(float yawRad, float flipAngleRad, float3 surfaceNormal)
        {
            if (flipAngleRad < math.PI)
                return math.degrees(TwoPi - flipAngleRad);

            quaternion qBoard = BoardWorldQuaternion(yawRad, flipAngleRad);
            float3 riderUp = math.mul(qBoard, new float3(0f, 1f, 0f));
            float3 surfUp = math.normalizesafe(surfaceNormal, new float3(0f, 1f, 0f));
            float3 flatFwd = new float3(math.sin(yawRad), 0f, math.cos(yawRad));
            float3 surfRight = math.normalizesafe(math.cross(surfUp, flatFwd), new float3(1f, 0f, 0f));
            float3 surfFwd = math.cross(surfRight, surfUp);
            float upProj = math.dot(riderUp, surfUp);
            float fwdProj = math.dot(riderUp, surfFwd);
            return math.degrees(math.abs(math.atan2(fwdProj, upProj)));
        }

        /// <summary>Prototype reset(), done in place on the current wave. The caller must also move the peel line (WaveManager).</summary>
        public static void ResetInPlace(ref RiderState s, in RiderWaveContext wave, RiderConfig c)
        {
            s.z = CrestAt(wave, s.x) + c.respawnDistance;
            s.yaw = c.respawnYaw;
            s.u = math.sin(s.yaw) * c.respawnSpeed;
            s.w = math.cos(s.yaw) * c.respawnSpeed;
            s.ride = 0f; s.lost = 0f; s.fall = RiderFallState.Ok; s.lean = 0f;
            s.air = false; s.big = false; s.vy = 0f; s.jumpBuf = 0f; s.jumpOK = false; s.snap = false;
            s.bt = 0f; s.tt = 0f; s.cut = 0f; s.side = 0; s.grabT = 0f; s.grabbing = false; s.tubeT = 0f;
            s.flipActive = false; s.flipAngle = 0f; s.flipRateMult = 1f; s.flipAvail = false; s.flipTooLow = false;
            s.flipRemTime = 0f; s.flipGrabbed = false; s.lastLandPitchErrDeg = 0f; s.lastLandDiskarsya = false;
            s.fade = 1f;
            s.sinceLaunchable = 99f;
            s.respawnDueSent = false;
        }

        // ------------------------------------------------------------------ events
        private static void Emit(RiderEventBuffer ev, in RiderEvent e)
        {
            if (ev != null) ev.Add(e);
        }

        private static void EmitTrick(ref RiderState s, in RiderRules rules, RiderEventBuffer ev, string name, int points, TrickKind kind, float value, in RiderWaveContext wave, int flags = 0, float spins = 0f, float pitchErrDeg = 0f)
        {
            // prototype trick(): only while playing and not fallen
            if (!rules.play || s.fall != RiderFallState.Ok) return;
            var e = new RiderEvent();
            e.type = RiderEventType.Trick; e.time = s.time; e.text = name; e.a = points; e.b = (int)kind; e.c = flags;
            e.f0 = value; e.f1 = spins; e.f2 = pitchErrDeg;
            e.scoreMultiplier = wave.scoreMultiplier;
            Emit(ev, e);
        }

        private static void EmitSpray(in RiderState s, RiderEventBuffer ev, SprayKind kind, float3 pos, float3 vel, float count, float sideSpeed, float hard, bool snap, float power)
        {
            var e = new RiderEvent();
            e.type = RiderEventType.Spray; e.time = s.time; e.a = (int)kind; e.pos = pos; e.vel = vel;
            e.f0 = count; e.f1 = sideSpeed; e.f2 = hard; e.f3 = snap ? 1f : 0f; e.f4 = power; e.yaw = s.yaw;
            Emit(ev, e);
        }

        private static readonly string[] AirNames = BuildAirNames();
        private static readonly string[] TubeNames = new string[601];

        private static string[] BuildAirNames()
        {
            // index = spins * 2 + (grab ? 1 : 0), spins 0..9
            var names = new string[20];
            for (int n = 0; n < 10; n++)
            {
                string spin = n > 0 ? (n * 360).ToString(CultureInfo.InvariantCulture) + " " : "";
                names[n * 2] = spin + "Air";
                names[n * 2 + 1] = spin + "Grab Air";
            }
            return names;
        }

        private static string AirName(int spins, bool grab)
        {
            if (spins >= 0 && spins < 10) return AirNames[spins * 2 + (grab ? 1 : 0)];
            return (spins * 360).ToString(CultureInfo.InvariantCulture) + " " + (grab ? "Grab " : "") + "Air";
        }

        private static string TubeName(float seconds)
        {
            int k = (int)math.floor(seconds * 10f + 0.5f);
            if (k < 0) k = 0;
            if (k > 600) return "Tube " + seconds.ToString("0.0", CultureInfo.InvariantCulture) + "s";
            string n = TubeNames[k];
            if (n == null) { n = "Tube " + (k / 10f).ToString("0.0", CultureInfo.InvariantCulture) + "s"; TubeNames[k] = n; }
            return n;
        }

        // ------------------------------------------------------------------ one fixed step
        /// <summary>
        /// Advances the rider by dt. The wave / ocean must already have been advanced to the same instant (WaveManager runs first).
        /// </summary>
        public static void Step(ref RiderState s, in RiderInput input, in RiderWaveContext wave, RiderConfig c, in RiderRules rules, float dt, RiderEventBuffer ev)
        {
            s.respawned = false;

            // TALON press. In the prototype this happens between two steps, so it sees the state at the end of the previous step.
            if (input.jumpPressed && rules.play && !s.air && s.fall == RiderFallState.Ok)
            {
                s.jumpBuf = c.jumpBuffer;
                s.jumpOK = CanLaunch(s, c) || (c.coyoteTime > 0f && s.sinceLaunchable <= c.coyoteTime);
            }

            s.time += dt;                                   // sim.t
            s.fade = math.max(0f, s.fade - dt * 2.4f);

            float turnIn; bool up, down;
            if (rules.autopilot)
            {
                RiderInput a = Autopilot(s, wave, c);
                turnIn = a.turn; up = a.pump; down = a.stallGrab;
            }
            else
            {
                turnIn = input.turn; up = input.pump; down = input.stallGrab;
            }

            s.d = s.z - CrestAt(wave, s.x);
            s.carry = math.smoothstep(c.carryBackStart, c.carryBackEnd, s.d) * (1f - math.smoothstep(c.carryFrontStart, c.carryFrontEnd, s.d));
            float rel = s.x - wave.peelX;
            s.rel = rel;
            float pocket = (s.d - c.brokenPocketCenter) / c.brokenPocketWidth;
            float faceTerm = s.d > c.brokenPocketCenter
                ? 1f - c.brokenFaceFadeAmount * math.smoothstep(c.brokenFaceFadeStart, c.brokenFaceFadeEnd, s.d)
                : math.exp(-(pocket * pocket));
            s.broken = (1f - math.smoothstep(c.brokenRelStart, c.brokenRelEnd, rel)) * faceTerm;

            s.up = up && s.fall == RiderFallState.Ok;
            s.down = down && s.fall == RiderFallState.Ok;

            if (s.air) AirStep(ref s, dt, turnIn, input.stallGrab, input.flipPressed, wave, c, rules, ev);
            else GroundStep(ref s, dt, turnIn, up, down, rel, wave, c, rules, ev);

            // ---- status
            if (s.fall == RiderFallState.Ok)
            {
                if (rules.play && rules.chill)
                {
                    if (!s.air && (s.d < -c.chillLostDistance || s.d > c.chillLostDistance))
                    {
                        ResetInPlace(ref s, wave, c);
                        s.respawned = true;
                        var r = new RiderEvent(); r.type = RiderEventType.Respawn; r.time = s.time; r.a = 1; Emit(ev, r);
                    }
                    else if (!s.air && rel < c.fallFoamRel && s.d > c.fallFoamMinD) Lose(ref s, RiderFallState.Foam, ev);
                    else s.ride += dt;
                }
                else if (!s.air && s.d < c.fallBackD) Lose(ref s, RiderFallState.Back, ev);
                else if (!s.air && s.d > c.fallFrontD) Lose(ref s, RiderFallState.Front, ev);
                else if (!s.air && rel < c.fallFoamRel && s.d > c.fallFoamMinD) Lose(ref s, RiderFallState.Foam, ev);
                else s.ride += dt;
            }
            else
            {
                s.lost += dt;
                if (s.lost > HoldTime(s, c))
                {
                    if (rules.autoRespawn)
                    {
                        ResetInPlace(ref s, wave, c);
                        s.respawned = true;
                        var r = new RiderEvent(); r.type = RiderEventType.Respawn; r.time = s.time; r.a = 0; Emit(ev, r);
                    }
                    else if (!s.respawnDueSent)
                    {
                        s.respawnDueSent = true;
                        var r = new RiderEvent(); r.type = RiderEventType.RespawnDue; r.time = s.time; Emit(ev, r);
                    }
                }
            }

            // ---- tube
            float speedNow = math.sqrt(s.u * s.u + s.w * s.w);
            bool inTube = rules.play && s.fall == RiderFallState.Ok && !s.air
                && rel > c.tubeMinRel && rel < c.tubeMaxRel && s.d > c.tubeMinD && s.d < c.tubeMaxD && speedNow > c.tubeMinSpeed
                && (!c.tubeNeedsCapableWave || wave.tubeCapable);
            if (inTube)
            {
                s.tubeT += dt;
                if (s.tubeT > c.tubeCreditAfter)
                {
                    if (s.tubeT - dt <= c.tubeCreditAfter)
                    {
                        var st = new RiderEvent(); st.type = RiderEventType.TubeStart; st.time = s.time; st.a = wave.tubeCapable ? 1 : 0; st.scoreMultiplier = wave.scoreMultiplier; Emit(ev, st);
                    }
                    var te = new RiderEvent();
                    te.type = RiderEventType.TubeTime; te.time = s.time; te.f0 = dt; te.f1 = s.tubeT; te.a = wave.tubeCapable ? 1 : 0; te.scoreMultiplier = wave.scoreMultiplier;
                    Emit(ev, te);
                }
            }
            else
            {
                if (s.tubeT > c.tubeTrickAfter && s.fall == RiderFallState.Ok)
                    EmitTrick(ref s, rules, ev, TubeName(s.tubeT), RoundJs(s.tubeT * c.tubePointsPerSecond), TrickKind.Tube, s.tubeT, wave);
                s.tubeT = 0f;
            }
            s.tubeV += (((inTube && s.tubeT > c.tubeCreditAfter) ? 1f : 0f) - s.tubeV) * math.min(1f, dt * c.tubeBlendRate);

            s.dist += math.sqrt(s.u * s.u + (s.w + s.carry * wave.speed) * (s.w + s.carry * wave.speed)) * dt;

            // keeps the coyote window up to date (state as the NEXT press will see it)
            if (CanLaunch(s, c)) s.sinceLaunchable = 0f;
            else s.sinceLaunchable += dt;
        }

        private static void Lose(ref RiderState s, RiderFallState reason, RiderEventBuffer ev, bool isDiskarsya = false)
        {
            s.fall = reason; s.lost = 0f; s.tubeT = 0f; s.lastLandDiskarsya = isDiskarsya;
            var e = new RiderEvent(); e.type = RiderEventType.Wipeout; e.time = s.time; e.a = (int)reason; e.b = isDiskarsya ? 1 : 0;
            Emit(ev, e);
        }

        // ------------------------------------------------------------------ ground
        private static void GroundStep(ref RiderState s, float dt, float turnIn, bool up, bool down, float rel, in RiderWaveContext wave, RiderConfig c, in RiderRules rules, RiderEventBuffer ev)
        {
            float fq = (s.d - c.faceCenter) / c.faceWidth;
            float face = math.exp(-(fq * fq)) * (rel > c.faceBehindPeelRel ? 1f : c.faceBehindPeelFactor);

            float3 n;
            s.y = OceanSurface.GetSurface(wave.frame, s.x, s.z, out n);
            float gx = -n.x / n.y, gz = -n.z / n.y, g2 = 1f + gx * gx + gz * gz;
            float ax = -c.gravity * gx / g2, az = -c.gravity * gz / g2;

            float speed = math.sqrt(s.u * s.u + s.w * s.w);
            bool slam = s.fall == RiderFallState.Slam;
            bool free = rules.play && rules.chill;
            if (free) s.pumpT = up ? math.min(c.chillRampTime, s.pumpT + dt) : math.max(0f, s.pumpT - dt * 2f);
            if (slam) { turnIn = 0f; up = false; down = false; }

            // rail: builds slowly while held, flips quickly to the other side
            float rate = turnIn == 0f ? c.railCenterRate : (turnIn * s.lean < 0f ? c.railSwitchRate : c.railHoldRate);
            s.lean += (turnIn - s.lean) * math.min(1f, dt * rate);
            float hard = math.abs(s.lean);
            s.snap = down && hard > c.snapMinLean && speed > c.snapMinSpeed;
            float maxRate = math.min(c.turnRateMax, (free ? c.chillTurnSpeed : c.turnSpeedBudget) / math.max(speed, c.turnSpeedFloor))
                * math.clamp(speed / c.turnLowSpeedRef, c.turnLowSpeedMin, 1f);
            float dyaw = math.sign(s.lean) * math.pow(hard, c.leanExponent) * maxRate * (s.snap ? c.snapTurnMultiplier : 1f) * dt;
            s.yaw += dyaw;
            float turningUp = -math.sin(s.yaw) * dyaw;      // negative = nose going up the face

            if (rules.assist && turnIn == 0f && !slam)
            {
                float err = Wrap(AssistYaw(s, c) - s.yaw);
                if (math.abs(err) < c.assistMaxError) s.yaw += err * c.assistRate * dt;
                if (!free && s.d < c.assistFoamD && math.cos(s.yaw) < c.assistFoamCos)
                    s.yaw += Wrap((math.sin(s.yaw) >= 0f ? c.assistFoamYaw : -c.assistFoamYaw) - s.yaw) * c.assistFoamRate * dt;
            }

            // most of the momentum follows the turn
            float follow = dyaw * (s.snap ? c.snapMomentumFollow : c.momentumFollow);
            float cr = math.cos(follow), sr = math.sin(follow);
            float u0 = s.u * cr + s.w * sr, w0 = -s.u * sr + s.w * cr;
            float fx = math.sin(s.yaw), fz = math.cos(s.yaw), lx = fz, lz = -fx;
            float vf = u0 * fx + w0 * fz, vl = u0 * lx + w0 * lz;

            float acc = (ax * fx + az * fz) * c.gradientAccelScale + (slam ? 0f : face * c.faceAccel);
            if (up) acc += free ? c.chillPump * (0.55f + 0.45f * s.pumpT / c.chillRampTime) + c.pumpFaceAccel * face : c.pumpAccel + c.pumpFaceAccel * face;
            if (down && vf > c.stallBrakeMinSpeed) acc -= s.snap ? c.stallBrakeSnap : c.stallBrake;
            acc -= free
                ? c.chillDragLinear * vf + c.chillDragQuadratic * vf * math.abs(vf) + c.chillDragTurn * hard * vf
                : c.dragLinear * vf + c.dragQuadratic * vf * math.abs(vf) + c.dragTurn * hard * vf;
            acc -= s.broken * vf * c.foamDrag * (free ? c.chillFoamDrag : 1f);
            if (slam) acc -= vf * c.slamDrag;

            // bottom turn: rail loaded low on the face, then up
            if (turningUp < 0f && s.d > c.bottomTurnMinD && speed > c.bottomTurnMinSpeed && hard > c.bottomTurnMinLean)
            {
                acc += c.bottomTurnAccel * hard; s.bt += dt;
                if (s.bt > c.bottomTurnTime && s.bt - dt <= c.bottomTurnTime) EmitTrick(ref s, rules, ev, "Bottom turn", c.bottomTurnPoints, TrickKind.BottomTurn, 0f, wave);
            }
            else if (hard < 0.25f) s.bt = 0f;

            // top turn or snap at the top
            if (turningUp > 0f && s.d < c.topTurnMaxD && speed > c.topTurnMinSpeed && hard > c.topTurnMinLean)
            {
                acc += c.topTurnAccel; s.tt += dt;
                if (s.tt > c.topTurnTime && s.tt - dt <= c.topTurnTime)
                {
                    if (s.snap) EmitTrick(ref s, rules, ev, "Snap!", c.snapPoints, TrickKind.Snap, 0f, wave);
                    else EmitTrick(ref s, rules, ev, "Top turn", c.topTurnPoints, TrickKind.TopTurn, 0f, wave);
                }
            }
            else if (hard < 0.25f) s.tt = 0f;

            // cutback: go back toward the foam, then return
            if (math.sin(s.yaw) < c.cutbackSinThreshold && speed > c.cutbackMinSpeed) s.cut = c.cutbackWindow;
            else if (s.cut > 0f)
            {
                s.cut -= dt;
                if (math.sin(s.yaw) > c.cutbackReturnSin && rel > c.cutbackMinRel && speed > c.cutbackMinSpeed)
                {
                    s.cut = 0f; vf += c.cutbackBoost;
                    EmitTrick(ref s, rules, ev, "Cutback", c.cutbackPoints, TrickKind.Cutback, 0f, wave);
                }
            }

            // pump rhythm: alternating turns on the face
            int side = s.lean > c.rhythmLean ? 1 : (s.lean < -c.rhythmLean ? -1 : 0);
            if (side != 0 && side != s.side)
            {
                if (s.side != 0 && s.time - s.sideT < c.rhythmWindow && face > c.rhythmMinFace) vf += c.rhythmBoost * face;
                s.side = side; s.sideT = s.time;
            }

            vf = math.clamp(vf + acc * dt, c.minForwardSpeed, free ? c.chillMaxSpeed : c.maxForwardSpeed);
            vl += (ax * lx + az * lz) * dt;
            vl *= math.exp(-(s.snap ? c.sidewaysDampingSnap : c.sidewaysDamping + c.sidewaysDampingPerLean * hard) * dt);
            s.u = fx * vf + lx * vl; s.w = fz * vf + lz * vl;
            s.x += s.u * dt;
            s.z += (s.w + s.carry * wave.speed) * dt;

            if (s.jumpBuf > 0f && !slam)
            {
                s.jumpBuf -= dt;
                if (s.jumpOK || CanLaunch(s, c)) { s.jumpOK = false; Takeoff(ref s, true, turnIn, wave, c, rules, ev); }
                else if (s.jumpBuf <= 0f) Takeoff(ref s, false, turnIn, wave, c, rules, ev);
            }

            // tail spray (event only)
            if (!s.air)
            {
                float tx = s.x - fx * 1.05f, tz = s.z - fz * 1.05f;
                float power = math.clamp((speed - 4f) / 9f, 0f, 1f) * (0.18f + hard * (s.snap ? 2.4f : 1f));
                float sd = -s.lean * (s.snap ? 6f : 3.4f);
                float count = 260f * power * dt;
                if (count > 0f)
                    EmitSpray(s, ev, SprayKind.Tail, new float3(tx, s.y + 0.1f, tz), new float3(s.u, 0f, s.w + s.carry * wave.speed), count, sd, hard, s.snap, power);
            }
        }

        // ------------------------------------------------------------------ takeoff
        private static void Takeoff(ref RiderState s, bool big, float turnIn, in RiderWaveContext wave, RiderConfig c, in RiderRules rules, RiderEventBuffer ev)
        {
            float3 n;
            s.y = OceanSurface.GetSurface(wave.frame, s.x, s.z, out n);
            s.air = true; s.big = big; s.airT = 0f; s.spin = 0f; s.airFree = turnIn == 0f; s.jumpBuf = 0f; s.snap = false; s.grabT = 0f;
            s.flipActive = false; s.flipAngle = 0f; s.flipRateMult = 1f; s.flipAvail = false; s.flipTooLow = false;
            s.flipRemTime = 0f; s.flipGrabbed = false; s.lastLandDiskarsya = false; s.lastLandPitchErrDeg = 0f;

            var te = new RiderEvent(); te.type = RiderEventType.Takeoff; te.time = s.time; te.a = big ? 1 : 0; Emit(ev, te);

            if (!big) { s.vy = c.smallHopVy; return; }

            s.vy = math.clamp(c.bigVyBase + (-s.w) * c.bigVyPerW, c.bigVyMin, c.bigVyMax);
            // big air carries the speed down the line
            if (rules.assist || s.u > c.bigKeepUThreshold) s.u = math.max(math.abs(s.u) * c.bigSpeedKeep, c.bigMinU);

            // how long in the air so that the landing is on the face of the wave
            float ga = c.gravity * c.airGravityScale;
            float T = c.landInitialT;
            for (int i = 0; i < c.landIterations; i++)
            {
                float x = s.x + s.u * T;
                float zs = wave.crestZ + (c.landPredictAddsWaveTravel ? wave.speed * T : 0f) + OceanSurface.Bend(wave.frame, x + wave.uShift) + c.landTargetD;
                float ly = OceanSurface.GetSurface(wave.frame, x, zs, out n);
                T = (s.vy + math.sqrt(math.max(0f, s.vy * s.vy + 2f * ga * (s.y - ly)))) / ga;
            }
            s.w = (c.landTargetD - s.d) / T;
            s.flipRemTime = T;

            EmitSpray(s, ev, SprayKind.Takeoff, new float3(s.x, s.y + 0.12f, s.z), new float3(s.u, 0f, s.w + wave.speed), 40f, 0f, 0f, false, 2.5f);
        }

        // ------------------------------------------------------------------ air
        private static void AirStep(ref RiderState s, float dt, float turnIn, bool rawStall, bool flipPressed, in RiderWaveContext wave, RiderConfig c, in RiderRules rules, RiderEventBuffer ev)
        {
            float ga = c.gravity * c.airGravityScale;
            s.airT += dt; s.vy -= ga * dt; s.y += s.vy * dt;
            s.grabbing = rules.play && s.fall == RiderFallState.Ok && rawStall && s.airT > c.grabMinAirT;
            if (s.grabbing) s.grabT += dt;
            if (turnIn == 0f) s.airFree = true;
            float spinIn = s.airFree ? turnIn : 0f;
            if (spinIn != 0f) { float a = spinIn * c.spinRate * dt; s.yaw += a; s.spin += a; }
            else if (rules.assist && s.big) s.yaw += Wrap(math.atan2(s.u, s.w) - s.yaw) * math.min(1f, dt * c.airAlignRate);
            s.lean += (spinIn * c.airLeanFromSpin - s.lean) * math.min(1f, dt * c.airLeanRate);
            s.carry = 1f; s.x += s.u * dt; s.z += (s.w + wave.speed) * dt;

            // ---- Part 6: remaining airtime T check & quaternion backflip integration
            s.flipRemTime = s.big ? ComputeRemainingAirTime(in s, in wave, c) : 0f;
            bool smallWaveBlocked = c.flipBlockSmallWaves && wave.hasWaveSize && wave.waveSize == 0;
            float reqFlipT = TwoPi / math.max(1f, c.flipBaseRate) + c.flipMinSafetyMargin;
            bool canStartFlip = rules.play && s.fall == RiderFallState.Ok && s.big && !s.flipActive && !smallWaveBlocked && s.flipRemTime >= reqFlipT;
            s.flipAvail = canStartFlip;
            s.flipTooLow = rules.play && s.fall == RiderFallState.Ok && s.big && !s.flipActive && !canStartFlip;

            if (flipPressed && rules.play && s.fall == RiderFallState.Ok)
            {
                if (!s.flipActive && canStartFlip)
                {
                    s.flipActive = true;
                    s.flipAngle = 0f;
                    s.flipRateMult = 1f;
                    s.flipGrabbed = s.grabbing;
                    s.flipAvail = false;
                    s.flipTooLow = false;
                }
                else if (s.flipActive)
                {
                    s.flipRateMult = math.min(c.flipMaxSpeedBoost, math.max(1f, s.flipRateMult) + c.flipBoostPerPress);
                }
            }

            if (s.flipActive)
            {
                if (s.grabbing) s.flipGrabbed = true;
                float rate = c.flipBaseRate * math.max(1f, s.flipRateMult);
                if (rules.assist && s.flipRateMult <= 1.05f)
                {
                    float revFrac = (s.flipAngle % TwoPi) / TwoPi;
                    if (s.flipAngle >= TwoPi && s.flipAngle < TwoPi + 0.60f)
                        rate *= c.flipAssistUprightScale;
                    else if (revFrac >= 0.75f)
                        rate *= math.lerp(1f, c.flipAssistLast25Scale, (revFrac - 0.75f) / 0.25f);
                }
                s.flipAngle += rate * dt;
            }

            float3 n;
            float sy = OceanSurface.GetSurface(wave.frame, s.x, s.z, out n);
            s.d = s.z - CrestAt(wave, s.x);
            if (s.vy < 0f && s.y <= sy + 0.02f) { s.y = sy; Land(ref s, wave, n, c, rules, ev); }
        }

        private static void Land(ref RiderState s, in RiderWaveContext wave, float3 surfaceNormal, RiderConfig c, in RiderRules rules, RiderEventBuffer ev)
        {
            s.air = false;
            float err = Wrap(s.yaw - math.atan2(s.u, s.w)), a = math.abs(err);
            int n = math.abs(s.spin) > c.spinMinForTurn ? RoundJs(math.abs(s.spin) / TwoPi) : 0;
            bool gr = s.grabT > c.grabTrickMin;

            if (s.flipActive)
            {
                bool flipGrab = s.flipGrabbed || gr;
                float pitchErrDeg = ComputeFlipPitchErrorDeg(s.yaw, s.flipAngle, surfaceNormal);
                s.lastLandPitchErrDeg = pitchErrDeg;
                int flips = math.max(1, RoundJs(s.flipAngle / TwoPi));
                float cleanPitchTol = rules.assist ? c.flipCleanPitchAssistDeg : c.flipCleanPitchStrictDeg;

                LandQuality fq = (s.flipAngle < math.PI || pitchErrDeg > c.flipSketchyPitchDeg || a > c.slamYawError)
                    ? LandQuality.Slam
                    : ((pitchErrDeg > cleanPitchTol || a > c.sketchyYawError) ? LandQuality.Sketchy : LandQuality.Clean);

                var fle = new RiderEvent();
                fle.type = RiderEventType.Land; fle.time = s.time; fle.a = (int)fq; fle.b = 1;
                fle.c = flipGrab ? 2 : 1;
                fle.f0 = s.airT; fle.f1 = err; fle.f2 = n; fle.f3 = s.grabT; fle.f4 = pitchErrDeg;
                fle.scoreMultiplier = wave.scoreMultiplier;
                Emit(ev, fle);

                float sprayCount = fq == LandQuality.Slam ? 175f : (fq == LandQuality.Clean ? 150f : 95f);
                float sprayPow = fq == LandQuality.Slam ? 7.0f : (fq == LandQuality.Clean ? 5.8f : 3.6f);
                EmitSpray(s, ev, SprayKind.Land, new float3(s.x, s.y + 0.12f, s.z), new float3(s.u, 0f, s.w + wave.speed), sprayCount, 0f, 0f, false, sprayPow);

                s.flipActive = false; s.flipAngle = 0f; s.flipRateMult = 1f; s.flipAvail = false; s.flipTooLow = false; s.flipRemTime = 0f; s.flipGrabbed = false;
                if (fq == LandQuality.Slam)
                {
                    Lose(ref s, RiderFallState.Slam, ev, true);
                    s.grabT = 0f; s.grabbing = false;
                    return;
                }
                if (fq == LandQuality.Sketchy)
                {
                    s.lastLandDiskarsya = false;
                    s.u *= c.flipSketchySpeedPenalty; s.w *= c.flipSketchySpeedPenalty; s.yaw -= err * 0.6f;
                    s.grabT = 0f; s.grabbing = false;
                    return;
                }

                // CLEAN Backflip!
                s.lastLandDiskarsya = false;
                s.u += math.sin(s.yaw) * c.flipCleanSpeedBoost;
                s.w += math.cos(s.yaw) * c.flipCleanSpeedBoost;
                int fPts = c.flipBasePoints * flips + (flipGrab ? c.flipGrabBonusPoints : 0) + n * c.spinPoints;
                int trickFlags = (flipGrab ? 1 : 0) | (n > 0 ? 2 : 0);
                EmitTrick(ref s, rules, ev, flipGrab ? "GRAB BACKFLIP!" : "BACKFLIP!", fPts, TrickKind.Backflip, flips, wave, trickFlags, n, pitchErrDeg);
                s.grabT = 0f; s.grabbing = false;
                return;
            }

            s.flipAvail = false; s.flipTooLow = false; s.flipRemTime = 0f; s.flipGrabbed = false;
            s.lastLandDiskarsya = false; s.lastLandPitchErrDeg = 0f;

            LandQuality q = a > c.slamYawError ? LandQuality.Slam : (a > c.sketchyYawError ? LandQuality.Sketchy : LandQuality.Clean);
            var le = new RiderEvent();
            le.type = RiderEventType.Land; le.time = s.time; le.a = (int)q; le.b = s.big ? 1 : 0;
            le.f0 = s.airT; le.f1 = err; le.f2 = n; le.f3 = s.grabT; le.scoreMultiplier = wave.scoreMultiplier;
            Emit(ev, le);
            EmitSpray(s, ev, SprayKind.Land, new float3(s.x, s.y + 0.12f, s.z), new float3(s.u, 0f, s.w + wave.speed), s.big ? 120f : 35f, 0f, 0f, false, s.big ? 4.5f : 2f);

            if (q == LandQuality.Slam) { Lose(ref s, RiderFallState.Slam, ev); return; }
            if (q == LandQuality.Sketchy) { s.u *= c.sketchyPenalty; s.w *= c.sketchyPenalty; s.yaw -= err * 0.6f; return; }
            s.u *= c.cleanPenalty; s.w *= c.cleanPenalty;
            if (s.big)
            {
                int pts = c.airPoints + RoundJs(s.airT * c.airPointsPerSecond) + n * c.spinPoints + (gr ? RoundJs(s.grabT * c.grabPointsPerSecond) : 0);
                EmitTrick(ref s, rules, ev, AirName(n, gr), pts, TrickKind.Air, n, wave);
            }
            else if (gr) EmitTrick(ref s, rules, ev, "Mini Grab", c.miniGrabPoints, TrickKind.MiniGrab, 0f, wave);
            s.grabT = 0f; s.grabbing = false;
        }
    }
}

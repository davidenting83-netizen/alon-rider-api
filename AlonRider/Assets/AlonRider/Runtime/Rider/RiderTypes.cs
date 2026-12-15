using System;
using Unity.Mathematics;
using AlonRider.Ocean;

namespace AlonRider.Rider
{
    /// <summary>Prototype P.state. Ok = riding, the other four are the ways a ride ends.</summary>
    public enum RiderFallState : byte
    {
        Ok = 0,
        /// <summary>Bad landing (board not pointing where the rider travels).</summary>
        Slam = 1,
        /// <summary>Caught by the white water behind the peel line.</summary>
        Foam = 2,
        /// <summary>Left behind the crest ("Naiwan ka ng alon").</summary>
        Back = 3,
        /// <summary>Too far down the face / in front of the wave ("Lumayo ka sa alon").</summary>
        Front = 4
    }

    public enum LandQuality : byte { Clean = 0, Sketchy = 1, Slam = 2 }

    public enum TrickKind : byte { BottomTurn = 0, TopTurn = 1, Snap = 2, Cutback = 3, MiniGrab = 4, Air = 5, Tube = 6, Backflip = 7 }

    /// <summary>Player = input drives the rider. Demo = autopilot (main-menu background), no tricks are reported.</summary>
    public enum RiderRunMode : byte { Player = 0, Demo = 1 }

    /// <summary>Prototype gameMode. Chill = free speed everywhere, no scoring by the game layer.</summary>
    public enum RiderStyle : byte { Score = 0, Chill = 1 }

    public enum RiderEventType : byte { Trick = 0, TubeStart = 1, TubeTime = 2, Takeoff = 3, Land = 4, Wipeout = 5, Respawn = 6, RespawnDue = 7, Spray = 8 }

    public enum SprayKind : byte { Tail = 0, Takeoff = 1, Land = 2 }

    /// <summary>
    /// The ONLY thing the physics reads from the player. One snapshot per fixed step.
    /// Sign convention: turn &gt; 0 increases yaw. Unity is left-handed, so +yaw is a turn to the RIGHT as seen from behind
    /// the rider (the HTML prototype is right-handed, where +yaw is a turn to the left; the numbers are identical).
    /// </summary>
    public struct RiderInput
    {
        /// <summary>-1..1. Exactly 0 means "no steering" (it selects the rail-centering rate and the assist).</summary>
        public float turn;
        /// <summary>PUMP (prototype "up").</summary>
        public bool pump;
        /// <summary>STALL-GRAB (prototype "down"): brake, snap with a turn, grab in the air.</summary>
        public bool stallGrab;
        /// <summary>TALON (jump). True only for the first fixed step after the press (edge, latched by the input layer).</summary>
        public bool jumpPressed;
        /// <summary>FLIP (backflip). True only for the first fixed step after press or swipe-down gesture.</summary>
        public bool flipPressed;
    }

    /// <summary>Everything the simulation knows about the rider. Mirrors the prototype's P (physics fields only).</summary>
    public struct RiderState
    {
        // --- kinematics
        public float x, z;
        /// <summary>Water height under the board when riding, free height in the air.</summary>
        public float y;
        /// <summary>Heading in radians, forward = (sin yaw, cos yaw) on the XZ plane. Not wrapped (spins accumulate).</summary>
        public float yaw;
        /// <summary>Velocity along world X (lateral).</summary>
        public float u;
        /// <summary>Velocity along world Z RELATIVE to the wave. World Z speed = w + carry * waveSpeed.</summary>
        public float w;
        /// <summary>Rail / steering lean, -1..1.</summary>
        public float lean;

        // --- relation to the wave
        /// <summary>Distance in front of the crest line (z - crestLine(x)). About 2..3 = pocket.</summary>
        public float d;
        /// <summary>How much the wave carries the rider along Z (0..1).</summary>
        public float carry;
        /// <summary>Foam factor 0..1.</summary>
        public float broken;
        /// <summary>x - peelX (distance ahead of the breaking point along the wave).</summary>
        public float rel;

        // --- ride
        public float ride;
        public float dist;
        public float lost;
        public RiderFallState fall;
        public bool snap;
        /// <summary>P.up / P.down: pump and stall as the pose and VFX should see them (false while fallen).</summary>
        public bool up, down;

        // --- air
        public bool air;
        public bool big;
        public bool airFree;
        public bool grabbing;
        public float vy, airT, spin, grabT;

        // --- Part 6: backflip & landing risk
        public bool flipActive;
        /// <summary>Total backward pitch rotation accumulated during the current backflip (radians, local +X/-X axis).</summary>
        public float flipAngle;
        /// <summary>Active rotation speed multiplier (1 = base; repeat FLIP taps speed up rotation).</summary>
        public float flipRateMult;
        /// <summary>True while in big air with enough remaining airtime T (and wave size) to start a backflip.</summary>
        public bool flipAvail;
        /// <summary>True in big air when not flipping and airtime T (or wave size) is too short ('Mababa pa!').</summary>
        public bool flipTooLow;
        /// <summary>Remaining predicted airtime T in seconds using OceanSurface.</summary>
        public float flipRemTime;
        /// <summary>True if a rail grab was held during this backflip (awards grab bonus).</summary>
        public bool flipGrabbed;
        /// <summary>Pitch error in degrees against surface normal at the last touchdown.</summary>
        public float lastLandPitchErrDeg;
        /// <summary>True if the last wipeout came from a violent Diskarsya backflip landing.</summary>
        public bool lastLandDiskarsya;

        // --- jump
        public float jumpBuf;
        public bool jumpOK;
        /// <summary>Seconds since CanLaunch was last true (coyote window).</summary>
        public float sinceLaunchable;

        // --- trick bookkeeping
        public float bt, tt, cut;
        public int side;
        public float sideT;
        public float tubeT, tubeV;
        public float pumpT;

        // --- clocks / flags
        /// <summary>Prototype sim.t: seconds simulated so far.</summary>
        public float time;
        /// <summary>1 right after a respawn, fades to 0 (screen fade).</summary>
        public float fade;
        /// <summary>One-shot: the last Step reset the rider. The controller re-seats the wave focus and snaps the visuals.</summary>
        public bool respawned;
        /// <summary>RespawnDue was already reported for this fall.</summary>
        public bool respawnDueSent;

        public float Speed { get { return math.sqrt(u * u + w * w); } }

        public static RiderState CreateInitial(RiderConfig c)
        {
            var s = new RiderState();
            s.yaw = c.respawnYaw;
            s.u = math.sin(s.yaw) * c.respawnSpeed;
            s.w = math.cos(s.yaw) * c.respawnSpeed;
            s.d = c.respawnDistance;
            s.carry = 1f;
            s.sinceLaunchable = 99f;
            s.flipRateMult = 1f;
            return s;
        }
    }

    /// <summary>How the rules differ per frame. Kept separate from RiderConfig because the game layer flips them at runtime.</summary>
    public struct RiderRules
    {
        /// <summary>Prototype mode === "play". False in demo: no tricks, no tube, no grab.</summary>
        public bool play;
        /// <summary>Prototype gameMode === "chill" (only matters while play is true).</summary>
        public bool chill;
        public bool assist;
        /// <summary>Autopilot drives the rider (demo). The RiderInput is ignored.</summary>
        public bool autopilot;
        /// <summary>Reset automatically after a fall. Turn off to let the game layer handle game over, then call Respawn().</summary>
        public bool autoRespawn;
    }

    /// <summary>The wave the rider is on, sampled at the start of the fixed step (after WaveManager advanced the water).</summary>
    public struct RiderWaveContext
    {
        public bool valid;
        /// <summary>OceanSurface.Physics (or a test frame).</summary>
        public OceanFrame frame;
        /// <summary>Crest parameter Z (WaveInfo.crestZ).</summary>
        public float crestZ;
        public float uShift;
        public float peelX;
        public float speed;
        public bool tubeCapable;
        public float scoreMultiplier;
        public int waveId;
        /// <summary>WaveSizeClass as int (0 = Small, 1 = Medium, 2 = Large).</summary>
        public int waveSize;
        public bool hasWaveSize;
    }

    /// <summary>
    /// One thing that happened during a fixed step. Plain data so the simulation never allocates or calls back
    /// into game code; <see cref="RiderController"/> turns these into C# events right after the step.
    /// </summary>
    public struct RiderEvent
    {
        public RiderEventType type;
        public float time;

        // Trick: text = name, a = points, b = (int)TrickKind, f0 = spins (360s) or tube seconds
        // TubeTime: f0 = dt, f1 = total tube seconds, a = 1 when the wave is tube capable
        // Takeoff: a = 1 big / 0 small
        // Land: a = (int)LandQuality, b = 1 big, f0 = airTime, f1 = yaw error (rad), f2 = 360s, f3 = grab seconds
        // Wipeout: a = (int)RiderFallState
        // Respawn: a = 0 after a fall, 1 chill "lost the wave"
        // Spray: a = (int)SprayKind, pos/vel = emitter position and world velocity of the rider,
        //        f0 = expected particle count this step (fractional, the VFX stochastically rounds), f1 = sideways speed,
        //        f2 = rail hardness 0..1, f3 = 1 when snapping, f4 = power (burst size / strength), yaw = heading
        public int a, b, c;
        public float f0, f1, f2, f3, f4;
        public float yaw;
        public float3 pos, vel;
        public string text;
        public float scoreMultiplier;
    }

    /// <summary>Fixed-capacity event list filled by RiderSim.Step. No allocation after construction.</summary>
    public sealed class RiderEventBuffer
    {
        public const int Capacity = 64;
        public readonly RiderEvent[] Items = new RiderEvent[Capacity];
        public int Count;
        public bool Overflowed;

        public void Clear()
        {
            Count = 0;
        }

        public void Add(in RiderEvent e)
        {
            if (Count < Capacity) Items[Count++] = e;
            else Overflowed = true;
        }
    }
}

using System.Runtime.InteropServices;
using Unity.Mathematics;
using UnityEngine;

namespace Slimes
{
    /// <summary>Kinds of events a slime reports.</summary>
    public enum SlimeImpactKind
    {
        Landed,
        Launched,
        Bumped,
        Poked,
        TipFlicked,
        Squeezed,
        Torn,
        Grabbed,
        Released,

        /// <summary>Another slime has completely flowed into this one.</summary>
        Merged,

        /// <summary>Worked by a hand that carries it, see <see cref="SlimeHand.Knead"/>.</summary>
        Kneaded
    }

    /// <summary>Something noticeable happened to a slime. Effects, sound and living slimes react to it.</summary>
    public readonly struct SlimeImpact
    {
        public readonly SlimeImpactKind Kind;
        public readonly SlimeBody Body;
        public readonly Vector3 Point;

        /// <summary>Speed in m/s for landings and bumps, otherwise about 1 for a firm touch.</summary>
        public readonly float Strength;

        /// <summary>Creates an event. For the meaning of strength see <see cref="Strength"/>.</summary>
        public SlimeImpact(SlimeImpactKind kind, SlimeBody body, Vector3 point, float strength)
        {
            Kind = kind;
            Body = body;
            Point = point;
            Strength = strength;
        }
    }

    /// <summary>
    /// Heights of the ground around the foot of a slime, relative to its base and at scale 1. Two rings of eight places,
    /// starting at object +X and turning towards +Z. The gel bends after them, so it lies close to rocks and edges.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SlimeGround
    {
        /// <summary>One ray in the middle and eight per ring.</summary>
        public const int Samples = 17;

        /// <summary>Radii of both rings. The shader uses the same numbers.</summary>
        public const float InnerRadius = 0.28f;
        public const float OuterRadius = 0.56f;

        // Further than this the gel does not stretch. It hangs over an edge instead.
        private const float MaxRise = 0.3f;
        private const float MaxDrop = 0.35f;
        // Level floors stay exactly level.
        private const float Level = 0.015f;

        public float4 Inner0;
        public float4 Inner1;
        public float4 Outer0;
        public float4 Outer1;

        /// <summary>x: height in the middle, y: 1 if the ground is not level.</summary>
        public float4 Middle;

        /// <summary>Place of a sample in object space at scale 1. 0 is the middle, then the inner and the outer ring follow.</summary>
        public static float3 Offset(int sample)
        {
            if (sample == 0)
            {
                return float3.zero;
            }

            math.sincos((sample - 1) % 8 * (math.PI / 4f), out float sin, out float cos);
            return new float3(cos, 0f, sin) * (sample > 8 ? OuterRadius : InnerRadius);
        }

        /// <summary>Stores the height of one sample.</summary>
        public void Set(int sample, float height)
        {
            height = math.abs(height) < Level ? 0f : math.clamp(height, -MaxDrop, MaxRise);
            Middle.y = height != 0f ? 1f : Middle.y;
            int slot = (sample - 1) % 4;
            switch ((sample + 3) / 4)
            {
                case 0: Middle.x = height; break;
                case 1: Inner0[slot] = height; break;
                case 2: Inner1[slot] = height; break;
                case 3: Outer0[slot] = height; break;
                default: Outer1[slot] = height; break;
            }
        }

        /// <summary>Lets the gel flow towards a new shape of the ground.</summary>
        public static SlimeGround Lerp(in SlimeGround from, in SlimeGround to, float amount)
        {
            var result = new SlimeGround
            {
                Inner0 = math.lerp(from.Inner0, to.Inner0, amount),
                Inner1 = math.lerp(from.Inner1, to.Inner1, amount),
                Outer0 = math.lerp(from.Outer0, to.Outer0, amount),
                Outer1 = math.lerp(from.Outer1, to.Outer1, amount),
                Middle = math.lerp(from.Middle, to.Middle, amount)
            };
            return result;
        }
    }

    /// <summary>What living slimes add to the bare body. All zero for ordinary slime.</summary>
    public struct SlimeFacePose
    {
        /// <summary>0 hides the face completely.</summary>
        public float Visible;
        public float Blink;
        public float Happy;
        public float MouthOpen;
        public float Blush;

        /// <summary>1 smiles, -1 frowns.</summary>
        public float Smile;

        /// <summary>Above 0 angry, below 0 sad.</summary>
        public float LidTilt;

        /// <summary>0 wide awake, 1 half closed.</summary>
        public float LidDrop;
        public float EyeSize;
        public bool Wink;

        /// <summary>Viewing direction, -1..1. x points to the right as seen by someone facing the slime.</summary>
        public Vector2 Look;

        public Vector4 Tip0;
        public Vector4 Tip1;

        /// <summary>Idle waves on the skin.</summary>
        public float Wobble;
        public float Phase;

        /// <summary>Resting squash (negative) or stretch (positive).</summary>
        public float Squash;
    }

    /// <summary>State of one slime that the physics jobs work on.</summary>
    internal struct SlimeCore
    {
        public int Id;
        public float Scale;
        public float Firmness;
        public float Stickiness;
        public float3 Position;
        public float3 Velocity;
        public float3 PreviousVelocity;

        public bool Awake;
        public float CalmTime;
        // Acceleration by contacts while asleep. Any change of it wakes the slime.
        public float3 RestPush;

        public bool Grounded;
        public bool WasGrounded;
        public float AirTime;
        public float3 GroundVelocity;
        public float GroundGrip;
        public float GroundBounce;

        /// <summary>Velocity a living slime wants relative to the ground.</summary>
        public float3 Drive;
        public bool Held;
        /// <summary>Stands on the ground, directly or on top of other slimes that do.</summary>
        public bool Footed;
        /// <summary>In a hand, carried by a slime in a hand, or not landed since. Players pass through it.</summary>
        public bool Loose;
        public float LooseTime;
        public float BumpCooldown;
        public float ReboundDelay;
        public float ReboundSpeed;
        public float Pressure;

        /// <summary>Ordinary slime sticks and flows together, living slimes only press against each other.</summary>
        public bool Merges;
        /// <summary>Id of the slime this one is flowing into, or 0, and how much of it is already gone.</summary>
        public int MergeTarget;
        public float MergeProgress;
        /// <summary>True for both sides while one flows into the other.</summary>
        public bool Merging;

        /// <summary>Height of the body and radius of its level top, both for scale 1.</summary>
        public float Top;
        public float LevelTop;

        public float Radius => SlimeBody.SoftRadius * Scale;
        public float3 Center => Position + new float3(0f, SlimeBody.RestCenterHeight * Scale, 0f);
    }

    /// <summary>
    /// How two slimes touch. A slime is wider than high and stands on a flat foot, so upwards and downwards it
    /// reaches less far than sideways.
    /// </summary>
    internal struct SlimeTouch
    {
        /// <summary>From the first slime to the second.</summary>
        public float3 Direction;
        public float Distance;
        /// <summary>How far both reach towards each other when undisturbed.</summary>
        public float OwnReach;
        public float OtherReach;

        public float Sum => OwnReach + OtherReach;

        /// <summary>1 if one lies on top of the other, 0 if they stand side by side.</summary>
        public float Stacked => math.smoothstep(0.7f, 0.95f, math.abs(Direction.y));

        /// <summary>
        /// Measures how two slimes touch, seen from the first one. Mirrored results for swapped slimes keep the forces
        /// equal.
        /// </summary>
        public static SlimeTouch Between(in SlimeCore own, float3 ownCenter, in SlimeCore other, float3 otherCenter)
        {
            float3 offset = otherCenter - ownCenter;
            bool above = offset.y > 0f;
            float lowerScale = above ? own.Scale : other.Scale;
            float upperScale = above ? other.Scale : own.Scale;
            float lowerTop = above ? own.Top : other.Top;
            float level = (above ? own.LevelTop : other.LevelTop) * lowerScale;
            // On a level top it does not matter how far from the middle the upper one stands.
            float height = UpReach(lowerTop) * lowerScale + SlimeBody.RestCenterHeight * upperScale;
            level *= math.smoothstep(0.45f, 0.7f, math.abs(offset.y) / height);
            float sideways = math.length(offset.xz);
            offset.xz *= sideways > 1e-4f ? math.max(sideways - level, 0f) / sideways : 0f;

            var touch = new SlimeTouch { Distance = math.length(offset) };
            touch.Direction = touch.Distance > 0.001f ? offset / touch.Distance : new float3(own.Id > other.Id ? 1f : -1f, 0f, 0f);
            touch.OwnReach = Reach(own.Top, touch.Direction.y) * own.Scale;
            touch.OtherReach = Reach(other.Top, -touch.Direction.y) * other.Scale;
            return touch;
        }

        /// <summary>
        /// How far the body extends from its centre in a direction at scale 1. Same formula as SlimeReach in
        /// SlimeDeformation.hlsl.
        /// </summary>
        private static float Reach(float top, float up)
        {
            float vertical = up > 0f ? UpReach(top) : SlimeBody.RestCenterHeight;
            return math.sqrt(math.lerp(SlimeBody.SoftRadius * SlimeBody.SoftRadius, vertical * vertical, up * up));
        }

        /// <summary>Distance from the centre to the top of the body without tips, at scale 1.</summary>
        private static float UpReach(float top)
        {
            return math.max(top - SlimeBody.RestCenterHeight, 0.1f);
        }
    }

    /// <summary>Up to four neighbours a slime has started to stick to, by id. Strength grows from 0 to 1.</summary>
    internal struct SlimeBonds
    {
        public int4 Partners;
        public float4 Strengths;

        /// <summary>Strength of the bond with a slime, 0 if there is none.</summary>
        public float Find(int id)
        {
            for (var i = 0; i < 4; i++)
            {
                if (Partners[i] == id)
                {
                    return Strengths[i];
                }
            }

            return 0f;
        }

        /// <summary>Stores a bond. If all four places are taken, it replaces the weakest one or is dropped.</summary>
        public void Add(int id, float strength)
        {
            var weakest = 0;
            for (var i = 1; i < 4; i++)
            {
                if (Strengths[i] < Strengths[weakest])
                {
                    weakest = i;
                }
            }

            if (strength > Strengths[weakest])
            {
                Partners[weakest] = id;
                Strengths[weakest] = strength;
            }
        }
    }

    /// <summary>A slime touching something from the side or from below. <see cref="SlimeEffects"/> leaves slime there.</summary>
    internal struct SlimeContact
    {
        public SlimeBody Body;
        public Collider Other;
        public Vector3 Point;

        /// <summary>From the surface towards the slime.</summary>
        public Vector3 Normal;

        /// <summary>How fast the slime moves into the surface.</summary>
        public float Speed;
    }

    /// <summary>Walls, players and machines close to a slime. xyz: direction towards it, w: plane offset along it.</summary>
    internal struct SlimeObstacles
    {
        public const int Max = 2;

        public int Count;
        public float4 Plane0;
        public float4 Plane1;
        public float3 Velocity0;
        public float3 Velocity1;

        /// <summary>Reads one of the stored obstacles. Valid below <see cref="Count"/>.</summary>
        public void Get(int index, out float4 plane, out float3 velocity)
        {
            plane = index == 0 ? Plane0 : Plane1;
            velocity = index == 0 ? Velocity0 : Velocity1;
        }

        /// <summary>Stores an obstacle. If there is no room, the last one is replaced.</summary>
        public void Add(float4 plane, float3 velocity)
        {
            if (Count == 0)
            {
                Plane0 = plane;
                Velocity0 = velocity;
            }
            else
            {
                Plane1 = plane;
                Velocity1 = velocity;
            }

            Count = math.min(Count + 1, Max);
        }
    }

    /// <summary>What one physics step decided for a slime. Applied on the main thread, because jobs cannot touch rigidbodies.</summary>
    internal struct SlimeStepResult
    {
        public float3 VelocityChange;
        public bool Apply;
        public bool Wake;
        public bool Sleep;
        public float LandingSpeed;
        public float BumpSpeed;
        public bool OnFooted;
        public bool TouchesLoose;
        public float3 BumpPoint;
        public bool Squeezed;
        public bool Torn;
        public float3 TearPoint;

        /// <summary>Index + 1 of the larger neighbour this slime can flow into, or 0.</summary>
        public int MergeInto;
    }

    /// <summary>State behind the visible deformation.</summary>
    internal struct SlimeVisual
    {
        public SlimeJiggleSolver Solver;
        public SlimeJiggleParams Params;
        public float3 LastPosition;
        public float3 Velocity;
        public float LastYaw;
        public float YawRate;
        public float PendingTime;
        public float Sag;
        public float Airborne;
        public float3 ImpactPoint;
        public bool Tracked;
        public bool Visible;
        public byte Tier;
        // In slime heights, for choosing the tier.
        public float ViewDistance;

        // Pulled out by a hand: point on the rest shape and offset, both in object space.
        public float3 GrabPoint;
        public float3 GrabPull;
        public float3 GrabVelocity;
        public float3 GrabTarget;
        public bool Grabbed;

        /// <summary>Two hands pull it apart (up to 1) or press it together (down to -1) along an axis in object space.</summary>
        public SlimeSpring Work;
        public float3 WorkAxis;
        public float WorkTarget;
        public bool Worked;

        /// <summary>Drawn out to a strand, see <see cref="SlimeInstance.Lobes"/> and <see cref="SlimeInstance.Strand"/>.</summary>
        public float4 Lobes;
        public float4 LobesTarget;
        public float4 Strand;
        /// <summary>One torn half stretches towards the other because the hands bring them together.</summary>
        public bool Reaching;

        /// <summary>1 while joined with another slime, see <see cref="SlimeInstance.Top"/>.</summary>
        public float Dense;

        public float4 Body;
        public float4 Deep;
        public float4 Glow;

        /// <summary>Ground as the gel follows it, and as it was measured last.</summary>
        public SlimeGround Ground;
        public SlimeGround GroundTarget;
        public float3 GroundPosition;
        public float3 GroundForward;
        public bool GroundKnown;
    }

    /// <summary>One entry of the buffer read by SlimeDeformation.hlsl. Keep both in step.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SlimeInstance
    {
        public const int Size = 31 * 16;

        /// <summary>x and z: sway at half height, y: height of the body without tips, w: squash.</summary>
        public float4 Middle;

        /// <summary>x and z: sway at full height, y: 1 dense gel while joined with another slime, w: squash.</summary>
        public float4 Top;
        public float4 Stretch;
        public float4 Dent;
        public float4 Wave;
        public float4 Body;
        public float4 Deep;
        public float4 Glow;
        public float4 Face;
        public float4 Mood;
        public float4 Expression;
        public float4 Tip0;
        public float4 Tip1;
        public float4 GrabPoint;
        public float4 GrabPull;
        public float4 Work;

        /// <summary>
        /// x: 0 usual shape, 1 drawn out to a strand, y: length from the middle of a lobe to the end of its strand,
        /// z: radius there, w: sag.
        /// </summary>
        public float4 Lobes;

        /// <summary>xyz: axis of the strand, w: 1 two lobes joined by it, 0 one lobe with a loose end along the axis.</summary>
        public float4 Strand;
        public float4 Contact0;
        public float4 Contact1;
        public float4 Contact2;
        public float4 Contact3;
        public float4 Necks;
        public float4 Partners;

        /// <summary>Per contact: 0 only stuck together, 1 the smaller one of both sinks into the other.</summary>
        public float4 Melts;

        /// <summary>Per contact: distance between the centres, only while they melt.</summary>
        public float4 Apart;

        /// <summary>Shape of the ground below the slime, see <see cref="SlimeGround"/>.</summary>
        public float4 GroundInner0;
        public float4 GroundInner1;
        public float4 GroundOuter0;
        public float4 GroundOuter1;
        public float4 GroundMiddle;

        /// <summary>Contact plane in object space, xyz: direction, w: distance from the centre.</summary>
        public float4 GetContact(int index)
        {
            switch (index)
            {
                case 0: return Contact0;
                case 1: return Contact1;
                case 2: return Contact2;
                default: return Contact3;
            }
        }

        /// <summary>Stores a contact plane, see <see cref="GetContact"/>.</summary>
        public void SetContact(int index, float4 value)
        {
            switch (index)
            {
                case 0: Contact0 = value; break;
                case 1: Contact1 = value; break;
                case 2: Contact2 = value; break;
                default: Contact3 = value; break;
            }
        }
    }
}

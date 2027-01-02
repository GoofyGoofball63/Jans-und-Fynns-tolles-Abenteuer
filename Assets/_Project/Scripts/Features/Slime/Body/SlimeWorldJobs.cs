using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;

namespace Slimes
{
    /// <summary>Uniform grid that keeps the neighbour search cheap with thousands of slimes.</summary>
    internal struct SlimeGrid
    {
        [ReadOnly] public NativeParallelMultiHashMap<int, int> Cells;
        /// <summary>Centre and radius. Small enough to reject most candidates in a dense heap without loading everything else.</summary>
        [ReadOnly] public NativeArray<float4> Spheres;
        public float CellSize;

        /// <summary>Key of a cell. Different cells can share one, see <see cref="IsNear"/>.</summary>
        public static int Hash(int3 cell)
        {
            return cell.x * 73856093 ^ cell.y * 19349663 ^ cell.z * 83492791;
        }

        /// <summary>Cell that contains a position.</summary>
        public static int3 CellOf(float3 position, float cellSize)
        {
            return (int3)math.floor(position / cellSize);
        }

        /// <summary>Quick check before the exact contact is calculated.</summary>
        /// <returns>True if the slime lies in this cell and may touch the sphere. Different cells can share a hash;
        /// checking the cell avoids counting a neighbour twice.</returns>
        public bool IsNear(int other, int3 otherCell, float4 sphere, float reach)
        {
            float4 candidate = Spheres[other];
            float limit = (sphere.w + candidate.w) * reach;
            return math.distancesq(candidate.xyz, sphere.xyz) <= limit * limit && math.all(CellOf(candidate.xyz, CellSize) == otherCell);
        }
    }

    [BurstCompile]
    internal struct BuildGridJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<SlimeCore> Cores;
        public NativeParallelMultiHashMap<int, int>.ParallelWriter Cells;
        [WriteOnly] public NativeArray<float4> Spheres;
        public float CellSize;

        /// <summary>Enters one slime into the grid.</summary>
        public void Execute(int index)
        {
            SlimeCore core = Cores[index];
            float3 center = core.Center;
            Spheres[index] = new float4(center, core.Radius);
            Cells.Add(SlimeGrid.Hash(SlimeGrid.CellOf(center, CellSize)), index);
        }
    }

    /// <summary>One physics step: soft pushes, sticking, grip on the ground. Every slime only writes its own result.</summary>
    [BurstCompile]
    internal struct SlimeForceJob : IJobParallelFor
    {
        private const float CalmSpeed = 0.07f;
        // Slimes only fall asleep on ground slower than this, and wake up once it is faster.
        private const float CalmGroundSpeed = 0.01f;
        private const float CalmDuration = 0.5f;
        private const float WakeChange = 5f;
        private const float MaxChangePerStep = 3f;
        private const float MinBump = 0.7f;
        private const float MinRebound = 1.6f;
        private const float SqueezePressure = 0.34f;
        private const float BumpPause = 0.25f;
        // Slimes that do not merge bounce off each other like balloons instead of absorbing the hit.
        private const float BalloonStiffness = 1.5f;
        private const float BalloonDamping = 0.3f;
        // One that lies on top of another settles instead of bouncing on.
        private const float StackDamping = 2f;
        // Share of the ground grip that is left right after a bump, so the hit can carry the slime away.
        private const float BumpedGrip = 0.12f;

        public SlimeGrid Grid;
        [ReadOnly] public NativeArray<SlimeCore> Cores;
        [ReadOnly] public NativeArray<SlimeBonds> Bonds;
        [ReadOnly] public NativeArray<SlimeObstacles> Obstacles;
        [WriteOnly] public NativeArray<SlimeCore> NextCores;
        [WriteOnly] public NativeArray<SlimeBonds> NextBonds;
        [WriteOnly] public NativeArray<SlimeStepResult> Results;
        public SlimeForces Forces;
        public bool Merging;
        public float Gravity;
        public float DeltaTime;

        /// <summary>
        /// Calculates forces, bonds and events of one slime. Reads the old state of all others, so the order does not
        /// matter.
        /// </summary>
        public void Execute(int index)
        {
            SlimeCore core = Cores[index];
            var result = new SlimeStepResult();
            var bonds = new SlimeBonds();
            float3 push = float3.zero;
            var pressure = 0f;
            var supported = false;

            PressNeighbours(index, in core, ref push, ref pressure, ref supported, ref bonds, ref result);
            PressObstacles(index, in core, ref push, ref pressure);
            FindFooting(ref core, in result);
            Finish(ref core, push, pressure, supported, ref result);

            NextCores[index] = core;
            NextBonds[index] = bonds;
            Results[index] = result;
        }

        /// <summary>Lets the slime press against all others in its own and the surrounding cells.</summary>
        private void PressNeighbours(int index, in SlimeCore core, ref float3 push, ref float pressure, ref bool supported,
            ref SlimeBonds bonds, ref SlimeStepResult result)
        {
            float3 center = core.Center;
            var sphere = new float4(center, core.Radius);
            int3 cell = SlimeGrid.CellOf(center, Grid.CellSize);
            for (int z = -1; z <= 1; z++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        int3 neighbourCell = cell + new int3(x, y, z);
                        if (!Grid.Cells.TryGetFirstValue(SlimeGrid.Hash(neighbourCell), out int other, out var iterator))
                        {
                            continue;
                        }

                        do
                        {
                            if (other != index && Grid.IsNear(other, neighbourCell, sphere, 1f + Forces.BondReach))
                            {
                                PressSlime(in core, center, other, Cores[other], Bonds[index], Bonds[other], ref push, ref pressure, ref supported, ref bonds, ref result);
                            }
                        }
                        while (Grid.Cells.TryGetNextValue(out other, ref iterator));
                    }
                }
            }
        }

        /// <summary>
        /// Contact with one other slime: pushing apart, sticking, bumping and the wish to merge. Only changes the own
        /// slime.
        /// </summary>
        private void PressSlime(in SlimeCore core, float3 center, int otherIndex, in SlimeCore other, in SlimeBonds own, in SlimeBonds theirs, ref float3 push,
            ref float pressure, ref bool supported, ref SlimeBonds bonds, ref SlimeStepResult result)
        {
            SlimeTouch touch = SlimeTouch.Between(in core, center, in other, other.Center);
            float sum = touch.Sum;
            float distance = touch.Distance;
            if (distance > sum * (1f + Forces.BondReach))
            {
                // Bonds end here at the latest, for example after a teleport.
                return;
            }

            float3 direction = touch.Direction;
            float mass = core.Scale * core.Scale * core.Scale;
            float otherMass = other.Scale * other.Scale * other.Scale;
            // Large slimes shove small ones, not the other way round.
            float share = 2f * otherMass / (mass + otherMass);
            float size = (core.Scale + other.Scale) * 0.5f;
            float3 relative = core.Velocity - other.Velocity;
            float approach = math.dot(relative, direction);
            float stick = math.sqrt(core.Stickiness * other.Stickiness);
            // Both sides use the weaker of their two memories, so they always agree.
            float bond = math.min(own.Find(other.Id), theirs.Find(core.Id));
            bool sticks = core.Merges && other.Merges && stick > 0.05f;
            // Connected slimes sink into each other, one that flows into the other nearly completely.
            float melted = core.MergeTarget == other.Id ? core.MergeProgress : other.MergeTarget == core.Id ? other.MergeProgress : 0f;
            float overlap = sum * SlimeMerge.RestDistance(bond, melted) - distance;
            // A little tolerance, because fresh contacts push the bodies just apart before they hold on to each other.
            bool touching = distance < sum * 1.08f;
            bool below = touching && direction.y < -0.35f;
            supported |= below;
            result.OnFooted |= below && other.Footed;
            result.TouchesLoose |= other.Loose && (touching || bond > 0.03f);
            if (sticks && touching)
            {
                float limit = Merging ? 1f : stick;
                bonds.Add(other.Id, math.min(math.max(own.Find(other.Id), 0.02f) + DeltaTime * math.lerp(0.35f, 1f, stick) / Forces.BondTime, limit));
                bool smaller = core.Scale < other.Scale || (core.Scale == other.Scale && core.Id > other.Id);
                if (Merging && smaller && bond > 0.98f && !core.Held && !other.Held && core.MergeTarget == 0 && other.MergeTarget == 0)
                {
                    result.MergeInto = otherIndex + 1;
                }
            }

            if (overlap > 0f)
            {
                float firmness = (core.Firmness + other.Firmness) * 0.5f;
                bool balloon = !core.Merges || !other.Merges;
                float stiffness = Forces.Stiffness * math.lerp(0.55f, 1.6f, firmness) * (balloon ? BalloonStiffness : 1f) / size;
                push -= direction * (overlap * stiffness * share);
                // Braking hard while closing in and softly while parting gives the elastic rebound.
                float stacked = touch.Stacked;
                float loss = balloon ? math.lerp(BalloonDamping, StackDamping, stacked) : approach > 0f ? 1f : 0.25f + stick;
                float damping = Forces.Damping * loss * math.lerp(1.5f, 0.8f, firmness);
                push -= direction * (approach * damping * share);
                float3 sliding = relative - direction * approach;
                push -= sliding * (math.lerp(1.5f, 9f, balloon ? stacked : stick) * share);

                pressure = math.max(pressure, overlap / sum);
                if (approach > MinBump && overlap < sum * 0.2f && core.BumpCooldown <= 0f && approach > result.BumpSpeed)
                {
                    result.BumpSpeed = approach;
                    result.BumpPoint = center + direction * touch.OwnReach;
                }

                return;
            }

            if (bond <= 0.03f)
            {
                return;
            }

            float stretch = -overlap;
            float longest = sum * Forces.BondReach * math.lerp(0.35f, 1f, bond);
            if (stretch > longest)
            {
                result.Torn = true;
                result.TearPoint = center + direction * (distance * touch.OwnReach / sum);
                return;
            }

            push += direction * (stretch * Forces.BondPull * bond * (1f + 2f * melted) * share / size);
            push -= direction * (approach * Forces.Damping * bond * share);
            if (!touching)
            {
                // Stretching thins the bridge, so a steady pull finally tears it.
                bonds.Add(other.Id, bond - DeltaTime * 0.35f * stretch / longest);
            }
        }

        /// <summary>Pushes the slime out of walls, objects and players. Sticky slime also clings to them.</summary>
        private void PressObstacles(int index, in SlimeCore core, ref float3 push, ref float pressure)
        {
            SlimeObstacles obstacles = Obstacles[index];
            for (var i = 0; i < obstacles.Count; i++)
            {
                obstacles.Get(i, out float4 plane, out float3 velocity);
                float distance = plane.w - math.dot(plane.xyz, core.Center);
                float overlap = core.Radius - distance;
                if (overlap <= 0f)
                {
                    continue;
                }

                float3 relative = core.Velocity - velocity;
                float approach = math.dot(relative, plane.xyz);
                push -= plane.xyz * (overlap * Forces.Stiffness * 1.6f / core.Scale + math.max(approach, approach * 0.3f) * Forces.Damping);
                pressure = math.max(pressure, overlap / core.Radius);
                // Sticky slime clings to walls and creeps down.
                float3 sliding = relative - plane.xyz * approach;
                push -= sliding * (core.Stickiness * 14f * math.saturate(1f - math.abs(plane.y)));
            }
        }

        /// <summary>
        /// Nobody may climb on slime that is carried, so whatever a hand lifts, also indirectly, is loose until
        /// it has found its footing again.
        /// </summary>
        private void FindFooting(ref SlimeCore core, in SlimeStepResult result)
        {
            if (core.Held)
            {
                core.Footed = !core.Loose;
                return;
            }

            // Slime that got stuck somewhere without ground below also counts as landed after a moment.
            bool still = math.lengthsq(core.Velocity) < CalmSpeed * CalmSpeed && !result.TouchesLoose;
            core.LooseTime = core.Loose && still ? core.LooseTime + DeltaTime : 0f;
            core.Footed = core.Grounded || result.OnFooted;
            core.Loose = !core.Footed && (core.Loose || result.TouchesLoose) && core.LooseTime < CalmDuration;
        }

        /// <summary>
        /// Turns the collected push into a velocity change, adds grip and rebound, and decides about waking and sleeping.
        /// </summary>
        private void Finish(ref SlimeCore core, float3 push, float pressure, bool supported, ref SlimeStepResult result)
        {
            core.BumpCooldown = result.BumpSpeed > 0f ? BumpPause : core.BumpCooldown - DeltaTime;
            result.Squeezed = pressure > SqueezePressure && core.Pressure <= SqueezePressure;
            core.Pressure = pressure;

            bool groundMoves = math.lengthsq(core.GroundVelocity) >= CalmGroundSpeed * CalmGroundSpeed;
            if (!core.Awake)
            {
                if (!groundMoves && math.distance(push, core.RestPush) < WakeChange)
                {
                    return;
                }

                result.Wake = true;
                core.CalmTime = 0f;
            }

            float3 change = push * DeltaTime;
            float3 slip = core.GroundVelocity + core.Drive - core.Velocity;
            slip.y = 0f;
            if (core.Grounded)
            {
                float hold = core.GroundGrip * math.lerp(0.75f, 1.6f, core.Stickiness);
                if (!core.Merges && core.BumpCooldown > 0f)
                {
                    hold *= math.lerp(1f, BumpedGrip, core.BumpCooldown / BumpPause);
                }

                float3 grip = slip * (1f - math.exp(-Forces.Grip * hold * DeltaTime));
                change += ClampLength(grip, Forces.MaxGrip * hold * DeltaTime);
                Land(ref core, ref result);
            }
            else if (!core.Held)
            {
                core.AirTime += DeltaTime;
                change += ClampLength(slip * (math.any(core.Drive != 0f) ? (supported ? 12f : 3f) * DeltaTime : 0f), DeltaTime * 6f);
                if (!supported)
                {
                    change.y -= Gravity * Forces.AirWeight * DeltaTime;
                }
            }

            if (core.ReboundDelay > 0f)
            {
                core.ReboundDelay -= DeltaTime;
                if (core.ReboundDelay <= 0f && core.Grounded)
                {
                    change.y += core.ReboundSpeed;
                }
            }

            core.WasGrounded = core.Grounded;
            bool calm = math.lengthsq(core.Velocity) < CalmSpeed * CalmSpeed && !groundMoves
                        && core.ReboundDelay <= 0f && (core.Grounded || supported) && !core.Held && !core.Merging
                        && !math.any(core.Drive != 0f);
            core.CalmTime = calm ? core.CalmTime + DeltaTime : 0f;
            if (core.CalmTime > CalmDuration)
            {
                core.RestPush = push;
                result.Sleep = true;
                return;
            }

            result.VelocityChange = ClampLength(change, MaxChangePerStep + core.ReboundSpeed);
            result.Apply = math.lengthsq(change) > 1e-7f;
        }

        /// <summary>Detects a landing and prepares the rebound that follows shortly after.</summary>
        private void Land(ref SlimeCore core, ref SlimeStepResult result)
        {
            float fallSpeed = -core.PreviousVelocity.y;
            if (!core.WasGrounded && core.AirTime > 0.04f && fallSpeed > 0.3f)
            {
                result.LandingSpeed = fallSpeed;
                if (fallSpeed > MinRebound)
                {
                    // The foot stays down until the squash has built up, then the gel throws it back.
                    float bounce = Forces.Bounce * core.GroundBounce * math.lerp(0.25f, 1f, core.Firmness) * (1f - 0.7f * core.Stickiness);
                    core.ReboundSpeed = fallSpeed * bounce;
                    core.ReboundDelay = 0.07f;
                }
            }

            core.AirTime = 0f;
        }

        /// <summary>Shortens a vector if it is longer than the limit.</summary>
        private static float3 ClampLength(float3 value, float limit)
        {
            float length = math.length(value);
            return length > limit ? value * (limit / length) : value;
        }
    }

    /// <summary>What physics and picture have to agree on while two slimes become one.</summary>
    internal static class SlimeMerge
    {
        /// <summary>Distance two slimes settle at, relative to just touching each other.</summary>
        public static float RestDistance(float bond, float melted)
        {
            return 1f - 0.22f * bond - 0.5f * melted;
        }
    }

    [BurstCompile]
    internal struct ReadPosesJob : IJobParallelForTransform
    {
        [WriteOnly] public NativeArray<RigidTransform> Poses;

        /// <summary>Copies the interpolated pose of one slime, so the other jobs do not need its transform.</summary>
        public void Execute(int index, TransformAccess transform)
        {
            transform.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
            Poses[index] = new RigidTransform(rotation, position);
        }
    }

    internal struct SlimeTierSettings
    {
        public int Rate;
        public int FrameInterval;
        public bool SurfaceDetail;
        public float MaxDistance;
    }

    /// <summary>Turns motion and contacts into the pose that the shader bends the mesh with.</summary>
    [BurstCompile]
    internal struct SlimePoseJob : IJobParallelFor
    {
        private const float VelocitySmoothingTime = 0.02f;
        private const float TeleportSpeed = 80f;
        private const float MaxCatchUpTime = 0.1f;
        // Planes appear slightly before touching, so the body is never flattened from one frame to the next.
        private const float Anticipation = 1.15f;
        // Share of a merge after which the smaller slime sinks into the larger one, even if it began while pulled apart.
        private const float MeltedAt = 0.1f;
        private const float GrabFrequency = 3.1f;
        private const float GrabDamping = 0.13f;
        // The gel takes a moment to settle into a new shape of the ground.
        private const float GroundFlowRate = 12f;
        private const float StrandDrawRate = 16f;
        private const float StrandFillRate = 7f;
        // The loose end of a torn half: how quickly it returns, and its length once nothing is left of it.
        private const float StrandReturnRate = 3.2f;
        private const float StrandGone = 0.56f;
        private const float LooseEndRadius = 0.06f;
        private const float LooseEndSag = 0.4f;

        public SlimeGrid Grid;
        [ReadOnly] public NativeArray<RigidTransform> Poses;
        [ReadOnly] public NativeArray<SlimeCore> Cores;
        [ReadOnly] public NativeArray<SlimeBonds> Bonds;
        [ReadOnly] public NativeArray<SlimeObstacles> Obstacles;
        [ReadOnly] public NativeArray<SlimeFacePose> Faces;
        [ReadOnly] public NativeArray<float4> Frustum;
        public NativeArray<SlimeVisual> Visuals;
        [WriteOnly] public NativeArray<SlimeInstance> Instances;
        public SlimeTierSettings High;
        public SlimeTierSettings Medium;
        public SlimeTierSettings Low;
        public SlimeTierSettings Minimal;
        public float BondReach;
        /// <summary>0 while merging is switched off.</summary>
        public float MaxMergedVolume;
        public float3 Viewer;
        public int BestTier;
        public int Frame;
        public float DeltaTime;

        /// <summary>Animates one slime and writes the data for the shader. Invisible slimes only get a pose at rest.</summary>
        public void Execute(int index)
        {
            SlimeVisual visual = Visuals[index];
            SlimeCore core = Cores[index];
            RigidTransform pose = Poses[index];
            float3 center = CenterOf(index);
            quaternion toLocal = math.inverse(pose.rot);

            PickTier(ref visual, center, core.Scale);
            bool moved = Track(ref visual, pose, in core);
            if (!visual.Visible)
            {
                visual.Sag = SagOf(in core);
                visual.Solver.Reset(visual.Sag + Faces[index].Squash);
                visual.PendingTime = 0f;
                visual.Ground = visual.GroundKnown ? visual.GroundTarget : default;
                // Other cameras may still see it: at rest and without contacts, but in its colours.
                var still = new SlimeInstance();
                WritePose(ref still, in visual, Faces[index], Low, toLocal, core.Scale);
                Visuals[index] = visual;
                Instances[index] = still;
                return;
            }

            SlimeTierSettings tier = visual.Tier == 0 ? High : visual.Tier == 1 ? Medium : visual.Tier == 2 ? Low : Minimal;
            SlimeFacePose face = Faces[index];
            Animate(ref visual, in core, in face, tier, index, moved);

            var instance = new SlimeInstance();
            WritePose(ref instance, in visual, in face, tier, toLocal, core.Scale);
            WriteContacts(ref instance, ref visual, index, in core, center, toLocal);
            Visuals[index] = visual;
            Instances[index] = instance;
        }

        /// <summary>Centre of the visible body, which lies between two physics steps.</summary>
        private float3 CenterOf(int index)
        {
            return Poses[index].pos + new float3(0f, SlimeBody.RestCenterHeight * Cores[index].Scale, 0f);
        }

        /// <summary>Checks whether the slime is in view and picks its quality tier by its size on the screen.</summary>
        private void PickTier(ref SlimeVisual visual, float3 center, float scale)
        {
            visual.Visible = true;
            for (var i = 0; i < Frustum.Length; i++)
            {
                visual.Visible &= math.dot(Frustum[i].xyz, center) + Frustum[i].w > -1.8f * scale;
            }

            // The current tier is kept slightly longer, so slimes on the border do not flicker.
            float distance = math.distance(Viewer, center) / math.max(scale * SlimeBody.RestHeight, 0.05f);
            float high = High.MaxDistance * (visual.Tier == 0 ? 1.12f : 1f);
            float medium = Medium.MaxDistance * (visual.Tier <= 1 ? 1.12f : 1f);
            float low = Low.MaxDistance * (visual.Tier <= 2 ? 1.12f : 1f);
            int tier = distance <= high ? 0 : distance <= medium ? 1 : distance <= low ? 2 : 3;
            // Outside the view a slime can only throw a shadow into it.
            visual.Tier = (byte)math.max(tier, visual.Visible ? BestTier : 2);
            visual.ViewDistance = distance;
        }

        /// <summary>Measures speed and turning since the last frame and passes changes on to the gel.</summary>
        private bool Track(ref SlimeVisual visual, RigidTransform pose, in SlimeCore core)
        {
            float3 forward = math.mul(pose.rot, new float3(0f, 0f, 1f));
            float yaw = math.atan2(forward.x, forward.z);
            float3 raw = (pose.pos - visual.LastPosition) / (DeltaTime * core.Scale);
            float turned = yaw - visual.LastYaw;
            float rawYawRate = math.atan2(math.sin(turned), math.cos(turned)) / DeltaTime;
            bool jumped = !visual.Tracked || math.lengthsq(raw) > TeleportSpeed * TeleportSpeed;
            visual.LastPosition = pose.pos;
            visual.LastYaw = yaw;
            visual.Tracked = true;
            if (jumped)
            {
                visual.Solver.Reset(visual.Sag);
                visual.Velocity = float3.zero;
                visual.YawRate = 0f;
                return true;
            }

            float blend = 1f - math.exp(-DeltaTime / VelocitySmoothingTime);
            float3 velocity = math.lerp(visual.Velocity, raw, blend);
            float yawRate = math.lerp(visual.YawRate, rawYawRate, blend);
            visual.Solver.AddVelocityChange(visual.Velocity, velocity, visual.Params);
            visual.Solver.AddTurn(yawRate - visual.YawRate, visual.Params);
            visual.Velocity = velocity;
            visual.YawRate = yawRate;
            return math.lengthsq(velocity) > 1e-5f || math.abs(yawRate) > 1e-3f;
        }

        /// <summary>Updates sagging, stretching and the springs. Distant slimes skip frames and catch up later.</summary>
        private void Animate(ref SlimeVisual visual, in SlimeCore core, in SlimeFacePose face, SlimeTierSettings tier, int index, bool moved)
        {
            // Soft slime spreads under its own weight. That creeps in slowly instead of swinging.
            float sag = SagOf(in core);
            bool resting = sag < 0f;
            visual.Sag = math.lerp(visual.Sag, sag, 1f - math.exp(-DeltaTime * (resting ? 1.6f : 9f)));
            float air = core.Grounded || core.Pressure > 0.02f ? 0f : 1f;
            visual.Airborne = math.lerp(visual.Airborne, air, 1f - math.exp(-DeltaTime * (air > 0f ? 9f : 26f)));
            SlimeGround ground = visual.GroundKnown ? visual.GroundTarget : default;
            visual.Ground = SlimeGround.Lerp(visual.Ground, ground, 1f - math.exp(-GroundFlowRate * DeltaTime));
            PullOut(ref visual);
            FollowWork(ref visual);
            FollowStrand(ref visual);

            visual.PendingTime += DeltaTime;
            if (tier.FrameInterval > 1 && (Frame + index) % tier.FrameInterval != 0)
            {
                return;
            }

            float target = visual.Sag + face.Squash;
            if (!moved && visual.Solver.IsCalm(target))
            {
                visual.PendingTime = 0f;
                return;
            }

            float step = 1f / tier.Rate;
            float frequencyScale = math.min(1f / math.sqrt(core.Scale), 1.7f);
            visual.Solver.Advance(visual.PendingTime, step, (int)math.ceil(MaxCatchUpTime * tier.Rate), visual.Velocity, target, frequencyScale, visual.Params);
            visual.PendingTime = 0f;
        }

        /// <summary>Squash caused by the own weight. Slimes in the air or in a hand do not sag.</summary>
        private static float SagOf(in SlimeCore core)
        {
            return core.Grounded && !core.Held ? SagOf(core.Firmness) : 0f;
        }

        /// <summary>Squash at rest for a firmness, 0 for firm slime and negative for soft slime.</summary>
        public static float SagOf(float firmness)
        {
            return -0.34f * math.pow(math.saturate(1f - firmness / 0.65f), 1.2f);
        }

        /// <summary>Follows the hand while grabbed. Let go, it snaps back past its rest position and swings out.</summary>
        private void PullOut(ref SlimeVisual visual)
        {
            if (visual.Grabbed)
            {
                visual.GrabVelocity = (visual.GrabTarget - visual.GrabPull) * 14f;
                visual.GrabPull += (visual.GrabTarget - visual.GrabPull) * (1f - math.exp(-14f * DeltaTime));
                return;
            }

            if (math.lengthsq(visual.GrabPull) + math.lengthsq(visual.GrabVelocity) * 0.01f < 1e-7f)
            {
                visual.GrabPull = float3.zero;
                return;
            }

            const float omega = GrabFrequency * 2f * math.PI;
            int steps = (int)math.ceil(math.min(DeltaTime, 0.1f) * 120f);
            float step = math.min(DeltaTime, 0.1f) / steps;
            for (var i = 0; i < steps; i++)
            {
                visual.GrabVelocity -= (visual.GrabPull * (omega * omega) + visual.GrabVelocity * (2f * GrabDamping * omega)) * step;
                visual.GrabPull += visual.GrabVelocity * step;
            }
        }

        /// <summary>Follows two hands that pull or press the gel. Let go, it swings back like a pulled out strand.</summary>
        private void FollowWork(ref SlimeVisual visual)
        {
            if (visual.Worked)
            {
                float before = visual.Work.Value;
                visual.Work.Value = math.lerp(before, visual.WorkTarget, 1f - math.exp(-16f * DeltaTime));
                visual.Work.Velocity = math.clamp((visual.Work.Value - before) / DeltaTime, -8f, 8f);
                return;
            }

            if (math.abs(visual.Work.Value) + math.abs(visual.Work.Velocity) * 0.1f < 1e-3f)
            {
                visual.Work = default;
                return;
            }

            int steps = (int)math.ceil(math.min(DeltaTime, 0.1f) * 120f);
            float step = math.min(DeltaTime, 0.1f) / steps;
            for (var i = 0; i < steps; i++)
            {
                visual.Work.Step(0f, GrabFrequency, GrabDamping, step);
            }

            visual.Work.Value = math.clamp(visual.Work.Value, -1f, 1f);
        }

        /// <summary>
        /// Lets the middle flow out to a strand while two hands pull. The loose end of a torn half droops, thickens to a
        /// drop and creeps back into the body.
        /// </summary>
        private void FollowStrand(ref SlimeVisual visual)
        {
            bool joined = visual.Strand.w > 0.5f;
            if (visual.Reaching || (joined && visual.Worked))
            {
                // Also after joining again, when the strand is still thin and fills up from both sides.
                float rate = visual.LobesTarget.x < visual.Lobes.x ? StrandFillRate : StrandDrawRate;
                visual.Lobes = math.lerp(visual.Lobes, visual.LobesTarget, 1f - math.exp(-rate * DeltaTime));
                return;
            }

            if (visual.Lobes.x < 0.005f)
            {
                visual.Lobes = float4.zero;
                return;
            }

            if (joined)
            {
                visual.Lobes.x *= math.exp(-StrandFillRate * DeltaTime);
                return;
            }

            float left = math.saturate((visual.Lobes.y - StrandGone) / 0.5f);
            var loose = new float4(math.smoothstep(0f, 0.5f, left), StrandGone * 0.9f, LooseEndRadius, LooseEndSag * left);
            visual.Lobes = math.lerp(visual.Lobes, loose, 1f - math.exp(-new float4(9f, StrandReturnRate, 5f, 6f) * DeltaTime));
        }

        /// <summary>Translates the animated state to the layout of the shader. Contacts are added by <see cref="WriteContacts"/>.</summary>
        private static void WritePose(ref SlimeInstance instance, in SlimeVisual visual, in SlimeFacePose face, SlimeTierSettings tier,
            quaternion toLocal, float scale)
        {
            SlimeJiggleSolver solver = visual.Solver;
            float3 body = math.mul(toLocal, new float3(solver.BodySway.x, 0f, solver.BodySway.y));
            float3 top = math.mul(toLocal, new float3(solver.TipSway.x, 0f, solver.TipSway.y));
            float3 stretch = math.mul(toLocal, new float3(solver.Stretch.x, 0f, solver.Stretch.y));
            instance.Middle = new float4(body.x, 0f, body.z, solver.Squash);
            instance.Top = new float4(top.x, 0f, top.z, solver.TipSquash);
            instance.Stretch = new float4(stretch.x, stretch.z, visual.Airborne, solver.Twist);
            instance.Dent = new float4(visual.ImpactPoint, tier.SurfaceDetail ? solver.Dent : 0f);
            instance.Wave = new float4(tier.SurfaceDetail ? solver.Ripple : 0f, solver.RippleAge, tier.SurfaceDetail ? face.Wobble : 0f, face.Phase);
            instance.Body = visual.Body;
            instance.Deep = visual.Deep;
            instance.Glow = visual.Glow;
            instance.Face = new float4(face.Blink, face.MouthOpen, face.Look.x, face.Look.y);
            instance.Mood = new float4(face.Happy, face.Blush, face.Visible, face.LidTilt);
            instance.Expression = new float4(face.Smile, face.EyeSize, face.LidDrop, face.Wink ? 2f : 1f);
            instance.Tip0 = face.Tip0;
            instance.Tip1 = face.Tip1;
            instance.GrabPoint = new float4(visual.GrabPoint, math.length(visual.GrabPull));
            instance.GrabPull = new float4(visual.GrabPull, scale);
            instance.Work = new float4(visual.WorkAxis, visual.Work.Value);
            instance.Lobes = visual.Lobes;
            instance.Strand = visual.Strand;
            instance.GroundInner0 = visual.Ground.Inner0;
            instance.GroundInner1 = visual.Ground.Inner1;
            instance.GroundOuter0 = visual.Ground.Outer0;
            instance.GroundOuter1 = visual.Ground.Outer1;
            instance.GroundMiddle = visual.Ground.Middle;
        }

        /// <summary>Writes the closest contacts, so the shader can flatten the gel there or join it with the neighbour.</summary>
        private void WriteContacts(ref SlimeInstance instance, ref SlimeVisual visual, int index, in SlimeCore core, float3 center, quaternion toLocal)
        {
            var count = 0;
            float4 distances = float.MaxValue;
            SlimeObstacles obstacles = Obstacles[index];
            for (var i = 0; i < obstacles.Count; i++)
            {
                obstacles.Get(i, out float4 plane, out _);
                float distance = plane.w - math.dot(plane.xyz, center);
                if (distance < core.Radius * Anticipation)
                {
                    AddContact(ref instance, ref count, ref distances, math.mul(toLocal, plane.xyz), distance / core.Scale, 0f, -1f, 0f, 0f);
                }
            }

            var joined = 0f;
            instance.Middle.y = core.Top;
            SlimeBonds own = Bonds[index];
            // Everything below is measured between the visible bodies.
            var sphere = new float4(core.Center, core.Radius);
            // The visible bodies are up to one physics step away from the centres in the grid.
            float reachInGrid = 1f + BondReach + 0.1f;
            int3 cell = SlimeGrid.CellOf(core.Center, Grid.CellSize);
            for (int z = -1; z <= 1; z++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        int3 neighbourCell = cell + new int3(x, y, z);
                        if (!Grid.Cells.TryGetFirstValue(SlimeGrid.Hash(neighbourCell), out int other, out var iterator))
                        {
                            continue;
                        }

                        do
                        {
                            if (other == index || !Grid.IsNear(other, neighbourCell, sphere, reachInGrid))
                            {
                                continue;
                            }

                            SlimeCore neighbour = Cores[other];
                            float3 otherCenter = CenterOf(other);
                            SlimeTouch touch = SlimeTouch.Between(in core, center, in neighbour, otherCenter);
                            float sum = touch.Sum;
                            float progress = core.MergeTarget == neighbour.Id ? core.MergeProgress
                                : neighbour.MergeTarget == core.Id ? neighbour.MergeProgress : 0f;
                            float melt = math.max(MeltOf(in core, in neighbour, touch, own), math.smoothstep(0f, MeltedAt, progress));
                            if (melt > 0f)
                            {
                                // The shader needs the real way to the other centre then.
                                touch.Direction = math.normalizesafe(math.lerp(touch.Direction, math.normalizesafe(otherCenter - center), melt), touch.Direction);
                            }

                            // Measured along the contact, so both sides end at the same plane.
                            float distance = math.dot(otherCenter - center, touch.Direction);
                            float bond = math.min(own.Find(neighbour.Id), Bonds[other].Find(core.Id));
                            joined = math.max(joined, bond);
                            float reach = math.max(Anticipation, bond > 0.03f ? 1f + BondReach : 0f);
                            if (distance > sum * reach || distance < 0.001f)
                            {
                                continue;
                            }

                            // Grows while together, thins out while being pulled apart.
                            float apart = math.saturate((distance / sum - 0.92f) / (BondReach + 0.08f));
                            float neck = 0.37f * math.sqrt(math.saturate(bond * 1.6f)) * math.pow(1f - apart, 0.8f) * math.min(core.Scale, neighbour.Scale);
                            float plane = distance * touch.OwnReach / sum;
                            if (bond > 0.03f && !JoinSurfaces(touch.OwnReach, touch.OtherReach, distance, bond, ref plane, ref neck))
                            {
                                if (melt <= 0f)
                                {
                                    continue;
                                }

                                neck = 0f;
                            }

                            AddContact(ref instance, ref count, ref distances, math.mul(toLocal, touch.Direction), plane / core.Scale, neck / core.Scale, other,
                                melt, distance / core.Scale);
                        }
                        while (Grid.Cells.TryGetNextValue(out other, ref iterator));
                    }
                }
            }

            // Joined bodies reach into each other. The gel becomes dense, so nobody sees those parts inside.
            float dense = math.smoothstep(0.03f, 0.3f, joined);
            visual.Dense = math.lerp(visual.Dense, dense, 1f - math.exp(-DeltaTime * (dense > visual.Dense ? 14f : 2.5f)));
            instance.Top.y = visual.Dense;
        }

        /// <summary>
        /// Slimes that are going to merge already run into each other while the bond grows, as long as nobody pulls them
        /// apart. All others only stick together.
        /// </summary>
        private float MeltOf(in SlimeCore core, in SlimeCore neighbour, in SlimeTouch touch, in SlimeBonds own)
        {
            if (!core.Merges || !neighbour.Merges
                || SlimeProperties.VolumeForScale(core.Scale) + SlimeProperties.VolumeForScale(neighbour.Scale) > MaxMergedVolume)
            {
                return 0f;
            }

            return math.smoothstep(0.02f, 0.16f, own.Find(neighbour.Id)) * (1f - math.smoothstep(0.95f, 1.1f, touch.Distance / touch.Sum));
        }

        /// <summary>
        /// Moves the shared plane to where both surfaces cut each other and widens the bridge to that circle,
        /// so connected slimes have one common outline instead of a waist.
        /// </summary>
        /// <returns>False if one slime is completely inside the other.</returns>
        private static bool JoinSurfaces(float own, float other, float distance, float bond, ref float plane, ref float neck)
        {
            if (distance <= math.abs(own - other))
            {
                return false;
            }

            float share = math.smoothstep(0f, 0.7f, bond);
            float cut = (distance * distance + own * own - other * other) / (2f * distance);
            float smaller = math.min(own, other);
            float circle = math.sqrt(math.max(own * own - cut * cut, 0f));
            // A slime that is nearly swallowed leaves only a flat bump that fades away.
            float swallowed = math.saturate((distance - math.abs(own - other)) / (0.5f * smaller));
            float joined = math.min(circle * 1.04f + 0.10f * smaller * math.saturate(circle / smaller * 2f), 0.98f * smaller);
            plane = math.lerp(plane, cut, share);
            neck = math.lerp(neck, math.max(joined, neck), share) * math.sqrt(swallowed);
            if (own > other)
            {
                // The larger one closes its surface over the smaller one instead of keeping a cut there.
                float open = math.smoothstep(0f, 1f, swallowed);
                plane = math.lerp(own, plane, open);
                neck *= open;
            }

            return true;
        }

        /// <summary>Stores a contact in the shader data. If all four places are taken, only the closest ones stay.</summary>
        private static void AddContact(ref SlimeInstance instance, ref int count, ref float4 distances, float3 direction, float distance, float neck, float partner,
            float melt, float apart)
        {
            int slot = count;
            if (count == 4)
            {
                // Full: keep the closest contacts.
                slot = 0;
                for (var i = 1; i < 4; i++)
                {
                    slot = distances[i] > distances[slot] ? i : slot;
                }

                if (distance >= distances[slot])
                {
                    return;
                }
            }
            else
            {
                count++;
            }

            distances[slot] = distance;
            instance.SetContact(slot, new float4(direction, distance));
            instance.Necks[slot] = partner < 0f ? 0f : neck;
            instance.Partners[slot] = math.max(partner, 0f);
            instance.Melts[slot] = melt;
            instance.Apart[slot] = apart;
        }
    }

    /// <summary>
    /// Finds out how far each quality tier may reach so that only a limited number of slimes on screen uses it.
    /// That keeps the costs under control, no matter how many slimes crowd in front of the camera.
    /// </summary>
    [BurstCompile]
    internal struct SlimeTierBudgetJob : IJob
    {
        public const float Farthest = 128f;

        private const int Bins = 512;

        [ReadOnly] public NativeArray<SlimeVisual> Visuals;
        [WriteOnly] public NativeArray<float3> Reach;
        public int3 MaxCounts;
        public int Count;

        /// <summary>Counts the visible slimes by distance and shortens the reach of tiers that would show too many.</summary>
        public void Execute()
        {
            var bins = new NativeArray<int>(Bins, Allocator.Temp);
            for (var i = 0; i < Count; i++)
            {
                SlimeVisual visual = Visuals[i];
                if (visual.Visible)
                {
                    bins[math.min((int)(visual.ViewDistance * (Bins / Farthest)), Bins - 1)]++;
                }
            }

            float3 reach = Farthest;
            int3 limits = new int3(MaxCounts.x, MaxCounts.x + MaxCounts.y, MaxCounts.x + MaxCounts.y + MaxCounts.z);
            var sum = 0;
            for (var i = 0; i < Bins; i++)
            {
                sum += bins[i];
                reach = math.select(reach, math.min(reach, i * (Farthest / Bins)), sum > limits);
            }

            Reach[0] = reach;
        }
    }
}

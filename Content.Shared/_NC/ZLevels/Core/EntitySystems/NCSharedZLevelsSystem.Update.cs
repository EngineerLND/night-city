/*
 * This file is sublicensed under MIT License
 * https://github.com/space-wizards/space-station-14/blob/master/LICENSE.TXT
 */

// Stair surface tracking and transition grace adapted from KingdomDream #104,
// commit b66ee37c2466c9556e021db68534db892ba0614b, CESharedZLevelsSystem.Update.cs (MIT).

using Content.Shared._NC.ZLevels.Core.Components;
using Content.Shared.Throwing;
using Robust.Shared.Physics.Components;

namespace Content.Shared._NC.ZLevels.Core.EntitySystems;

public abstract partial class NCSharedZLevelsSystem
{
    private const float ClimbHoldTime = 3.0f;
    private const float ClimbDownGraceTime = 3.0f;

    public int UpdateCalls { get; private set; }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateCalls = 0;

        if (_net.IsClient && !_clientSimulation)
            return;

        // NC-Edit-Start: terminal Z-level falls are not owned by the vanilla chasm system.
        UpdateTerminalFalls();
        // NC-Edit-End

        _accumulatedTime += TimeSpan.FromSeconds(frameTime);

        var steps = 0;
        while (_accumulatedTime >= _fixedTimestep && steps < MaxStepsPerFrame)
        {
            UpdateZPhysics((float) _fixedTimestep.TotalSeconds);
            _accumulatedTime -= _fixedTimestep;

            steps++;
        }
    }

    // NC-Edit-Start: delete bottom-level fallers after their visual animation finishes.
    private void UpdateTerminalFalls()
    {
        var query = EntityQueryEnumerator<NCZLevelTerminalFallComponent>();
        while (query.MoveNext(out var uid, out var terminalFall))
        {
            if (_timing.CurTime < terminalFall.DeleteAt)
                continue;

            PredictedQueueDel(uid);
        }
    }
    // NC-Edit-End

    private void UpdateZPhysics(float frameTime)
    {
        UpdateDirtyMovement();

        for (var i = _activeBodies.Count - 1; i >= 0; i--)
        {
            var uid = _activeBodies[i];

            if (!ZPhysicsQuery.TryComp(uid, out var zPhysicsComponent) ||
                !_transformQuery.TryComp(uid, out var xform) ||
                !_physicsQuery.TryComp(uid, out var physics))
            {
                _activeBodies.RemoveAt(i);
                continue;
            }

            if (!_zMapQuery.HasComp(xform.MapUid))
            {
                _activeBodies.RemoveAt(i);
                continue;
            }

            ProcessZPhysics((uid, zPhysicsComponent, physics), frameTime);
        }
    }

    // NC-Edit-Start
    /// <summary>Descent speed of a body falling through levels, in levels per second.</summary>
    public const float LevelFallSpeed = 1f / LevelFallTime;

    /// <summary>
    /// How hard a body hits the ground: its real speed or, after a slow fall through levels, the speed a free fall
    /// from the same height would have reached.
    /// </summary>
    private static float LandingImpact(NCZPhysicsComponent body)
    {
        var speed = -body.Velocity;
        if (!body.LevelFall || body.FallDistance <= 0f)
            return speed;

        var fromHeight = MathF.Sqrt(2f * ZGravityForce * MathF.Max(body.GravityMultiplier, 0f) * body.FallDistance);
        return MathF.Max(speed, MathF.Min(fromHeight, ZVelocityLimit));
    }

    private void ResetLevelFall(Entity<NCZPhysicsComponent> body)
    {
        if (body.Comp.LevelFall)
        {
            body.Comp.LevelFall = false;
            DirtyField(body, body.Comp, nameof(NCZPhysicsComponent.LevelFall));
        }

        if (body.Comp.FallDistance != 0f)
        {
            body.Comp.FallDistance = 0f;
            DirtyField(body, body.Comp, nameof(NCZPhysicsComponent.FallDistance));
        }
    }
    // NC-Edit-End

    private void ProcessZPhysics(Entity<NCZPhysicsComponent, PhysicsComponent> entity, float frameTime)
    {
        UpdateCalls++;

        var zPhysicsComponent = entity.Comp1;

        var oldVelocity = zPhysicsComponent.Velocity;
        var oldHeight = zPhysicsComponent.LocalPosition;
        var oldHold = zPhysicsComponent.ClimbHoldTimer;
        var oldGrace = zPhysicsComponent.ClimbDownGraceTimer;

        // Hold bodies on the transit map until arrival, including objects that leave the platform.
        if (HasComp<NCZGridMotionMapComponent>(Transform(entity).MapUid))
        {
            SetZPosition((entity.Owner, zPhysicsComponent), float.Max(0f, zPhysicsComponent.CachedGroundHeight));
            SetZVelocity((entity.Owner, zPhysicsComponent), 0f);
            ResetLevelFall((entity.Owner, zPhysicsComponent)); // NC
            return;
        }

        if (oldHold > 0f)
            zPhysicsComponent.ClimbHoldTimer = MathF.Max(0f, oldHold - frameTime);

        var climbHoldActive = zPhysicsComponent.ClimbHoldTimer > 0f;
        var slopeFromBelow = zPhysicsComponent.CachedGroundFromBelow && zPhysicsComponent.CachedGroundIsSlope;
        var canStickToGround = zPhysicsComponent.AutoStep && zPhysicsComponent.CachedStickyGround &&
            oldVelocity is > -2f and <= 0f;
        // Use the previous step's support state, before gravity runs against the newly sampled slope.
        var followingStairDown = slopeFromBelow && oldHold <= 0f && canStickToGround &&
            entity.Comp2.BodyStatus == BodyStatus.OnGround;
        var dropThroughBelow = slopeFromBelow && zPhysicsComponent.CachedGroundHeight > 0f &&
            !climbHoldActive && !followingStairDown;
        var onStickySupport = canStickToGround && (!slopeFromBelow || climbHoldActive || followingStairDown);

        if (!onStickySupport)
        {
            if (zPhysicsComponent.VelocityGravity)
                zPhysicsComponent.Velocity -= ZGravityForce * zPhysicsComponent.GravityMultiplier * frameTime;

            if (zPhysicsComponent.VelocityRaiseEvent)
            {
                var velocityEvent = new NCGetZVelocityEvent((entity, zPhysicsComponent));
                RaiseLocalEvent(entity, ref velocityEvent);
                zPhysicsComponent.Velocity += velocityEvent.VelocityDelta * frameTime;
            }

            // NC-Edit-Start: a body falling through levels drops one level per LevelFallTime.
            if (zPhysicsComponent.LevelFall && zPhysicsComponent.Velocity < -LevelFallSpeed)
                zPhysicsComponent.Velocity = -LevelFallSpeed;
            // NC-Edit-End
        }

        zPhysicsComponent.LocalPosition += zPhysicsComponent.Velocity * frameTime;
        // NC-Edit-Start: the whole height fallen counts at the landing.
        if (!onStickySupport && zPhysicsComponent.Velocity < 0f)
            zPhysicsComponent.FallDistance += -zPhysicsComponent.Velocity * frameTime;
        // NC-Edit-End
        var distanceToGround = zPhysicsComponent.LocalPosition - zPhysicsComponent.CachedGroundHeight;

        if (onStickySupport)
        {
            zPhysicsComponent.LocalPosition = zPhysicsComponent.CachedGroundHeight;
            zPhysicsComponent.Velocity = 0f;
            distanceToGround = 0f;
            ResetLevelFall((entity.Owner, zPhysicsComponent)); // NC
        }
        else if (zPhysicsComponent is { AutoStep: true, CachedGroundIsSlope: true } &&
            distanceToGround < 0f && !dropThroughBelow)
        {
            // Walls remain high ground, but only explicitly traversable slopes allow auto-stepping.
            zPhysicsComponent.LocalPosition = zPhysicsComponent.CachedGroundHeight;
            distanceToGround = 0f;
        }

        var heldOverOpening = false;
        if (climbHoldActive)
        {
            if (zPhysicsComponent.CachedGroundHeight is > 0f and < 1f &&
                zPhysicsComponent.CachedGroundIsSlope)
            {
                zPhysicsComponent.LocalPosition = zPhysicsComponent.CachedGroundHeight;
                if (zPhysicsComponent.Velocity < 0f)
                    zPhysicsComponent.Velocity = 0f;
            }
            else if (zPhysicsComponent.CachedGroundHeight < 0f)
            {
                zPhysicsComponent.LocalPosition = MathF.Max(0f, zPhysicsComponent.LocalPosition);
                if (zPhysicsComponent.Velocity < 0f)
                    zPhysicsComponent.Velocity = 0f;

                heldOverOpening = true;
            }
            else
            {
                zPhysicsComponent.ClimbHoldTimer = 0f;
            }
            distanceToGround = zPhysicsComponent.LocalPosition - zPhysicsComponent.CachedGroundHeight;
        }

        if (zPhysicsComponent.ClimbDownGraceTimer > 0f)
            zPhysicsComponent.ClimbDownGraceTimer = MathF.Max(0f, zPhysicsComponent.ClimbDownGraceTimer - frameTime);

        if (zPhysicsComponent is { Velocity: < 0, Fallable: true } && !dropThroughBelow)
        {
            if (distanceToGround <= 0.05f)
            {
                // NC-Edit-Start: a slow fall through levels lands as hard as a free fall from the same height.
                var impact = LandingImpact(zPhysicsComponent);
                ResetLevelFall((entity.Owner, zPhysicsComponent));
                if (impact >= ImpactVelocityLimit)
                {
                    var hitEv = new NCZLevelHitEvent(impact);
                    // NC-Edit-End
                    RaiseLocalEvent(entity, ref hitEv);

                    var land = new LandEvent(null, true);
                    RaiseLocalEvent(entity, ref land);
                }

                if (float.Abs(zPhysicsComponent.Velocity) < zPhysicsComponent.SleepThreshold)
                {
                    zPhysicsComponent.Velocity = 0;
                    zPhysicsComponent.LocalPosition = zPhysicsComponent.CachedGroundHeight;
                }
                else
                {
                    zPhysicsComponent.Velocity = -zPhysicsComponent.Velocity * zPhysicsComponent.Bounciness;
                }
            }
        }

        // NC-Edit-Start: a solid floor on this level can never be tunnelled through. A fast landing overshoots the
        // floor within one physics step; without this clamp the body would be moved to the map below (sinking under
        // the ground) or, on the lowest map, deleted by the terminal fall.
        if (zPhysicsComponent is { Fallable: true } && !dropThroughBelow &&
            zPhysicsComponent.CachedGroundHeight >= 0f &&
            zPhysicsComponent.LocalPosition < 0f)
        {
            zPhysicsComponent.LocalPosition = 0f;
            if (zPhysicsComponent.Velocity < 0f)
                zPhysicsComponent.Velocity = 0f;
        }
        // NC-Edit-End

        var heightBeforeDescent = zPhysicsComponent.LocalPosition;
        var steppedDownStair = followingStairDown && heightBeforeDescent < 0f && TryMoveDown(entity);
        if (steppedDownStair || zPhysicsComponent.LocalPosition < 0f && TryMoveDownOrChasm(entity))
        {
            if (steppedDownStair)
            {
                zPhysicsComponent.LocalPosition = heightBeforeDescent + 1f;
                zPhysicsComponent.Velocity = 0f;
            }
            else
            {
                zPhysicsComponent.LocalPosition += 1f;
                // NC-Edit-Start: dropped through a level boundary: from here on it falls one level per LevelFallTime.
                if (zPhysicsComponent.Fallable)
                {
                    zPhysicsComponent.LevelFall = true;
                    zPhysicsComponent.Velocity = MathF.Max(zPhysicsComponent.Velocity, -LevelFallSpeed);
                    DirtyField(entity, zPhysicsComponent, nameof(NCZPhysicsComponent.LevelFall));
                }
                // NC-Edit-End
            }

            zPhysicsComponent.ClimbHoldTimer = 0f;
            zPhysicsComponent.ClimbDownGraceTimer = steppedDownStair || zPhysicsComponent.CachedGroundIsSlope
                ? ClimbDownGraceTime
                : 0f;
            if (!steppedDownStair && zPhysicsComponent is { CachedStickyGround: false, Fallable: true })
            {
                var fallEv = new NCZLevelFallMapEvent();
                RaiseLocalEvent(entity, ref fallEv);
            }
        }

        if (zPhysicsComponent.LocalPosition >= 1)
        {
            if (HasTileAbove(entity) && !HasConnectedSlopeAbove(entity))
            {
                if (zPhysicsComponent.AutoStep && zPhysicsComponent.CachedGroundIsSlope &&
                    zPhysicsComponent.CachedGroundHeight >= 1f && zPhysicsComponent.Velocity <= 0f)
                {
                    // Keep a supported climber on the stair surface instead of bouncing into the ceiling.
                    zPhysicsComponent.LocalPosition = zPhysicsComponent.CachedGroundHeight;
                }
                else
                {
                    if (float.Abs(zPhysicsComponent.Velocity) >= ImpactVelocityLimit)
                    {
                        var hitEv = new NCZLevelHitEvent(zPhysicsComponent.Velocity);
                        RaiseLocalEvent(entity, ref hitEv);

                        var land = new LandEvent(null, true);
                        RaiseLocalEvent(entity, ref land);
                    }
                    zPhysicsComponent.LocalPosition = 1;
                    zPhysicsComponent.Velocity = -zPhysicsComponent.Velocity * zPhysicsComponent.Bounciness;
                }
            }
            else if ((zPhysicsComponent.Velocity > 0f || zPhysicsComponent.ClimbDownGraceTimer <= 0f) &&
                TryMoveUp(entity))
            {
                zPhysicsComponent.LocalPosition -= 1;
                if (zPhysicsComponent.AutoStep && zPhysicsComponent.CachedGroundIsSlope)
                    zPhysicsComponent.ClimbHoldTimer = ClimbHoldTime;
            }
        }

        if (float.Abs(zPhysicsComponent.Velocity) > ZVelocityLimit)
            zPhysicsComponent.Velocity = float.Sign(zPhysicsComponent.Velocity) * ZVelocityLimit;

        if (float.Abs(oldVelocity - zPhysicsComponent.Velocity) > 0.001f)
            DirtyField(entity, zPhysicsComponent, nameof(NCZPhysicsComponent.Velocity));

        if (float.Abs(oldHeight - zPhysicsComponent.LocalPosition) > 0.001f)
        {
            DirtyField(entity, zPhysicsComponent, nameof(NCZPhysicsComponent.LocalPosition));
            DirtyField(entity, zPhysicsComponent, nameof(NCZPhysicsComponent.FallDistance)); // NC
        }

        if (!oldHold.Equals(zPhysicsComponent.ClimbHoldTimer))
            DirtyField(entity, zPhysicsComponent, nameof(NCZPhysicsComponent.ClimbHoldTimer));
        if (!oldGrace.Equals(zPhysicsComponent.ClimbDownGraceTimer))
            DirtyField(entity, zPhysicsComponent, nameof(NCZPhysicsComponent.ClimbDownGraceTimer));

        if (zPhysicsComponent.VelocityGravity)
        {
            // While held over an opening, use the upper floor's height for movement.
            var distanceForMovement = heldOverOpening ? zPhysicsComponent.LocalPosition : distanceToGround;
            var targetStatus = !steppedDownStair && (dropThroughBelow || distanceForMovement > AirborneHeightThreshold)
                ? BodyStatus.InAir
                : BodyStatus.OnGround;
            if (entity.Comp2.BodyStatus != targetStatus)
            {
                _physicsSystem.SetBodyStatus(entity, entity.Comp2, targetStatus);
                var statusEv = new NCZBodyStatusChangedEvent(targetStatus);
                RaiseLocalEvent(entity, ref statusEv);
            }
        }

        SleepUpdate((entity, entity.Comp1), frameTime);
    }

    /// <summary>
    /// Whether an idle body may leave the Z-physics update list. Explicit lifecycle deactivation is separate.
    /// </summary>
    protected virtual bool CanAutomaticallySleep(EntityUid uid) => true;

    private void SleepUpdate(Entity<NCZPhysicsComponent> entity, float frameTime)
    {
        if (!CanAutomaticallySleep(entity))
        {
            entity.Comp.SleepTimer = 0f;
            return;
        }

        var distanceToGround = entity.Comp.LocalPosition - entity.Comp.CachedGroundHeight;
        var almostStopped = float.Abs(entity.Comp.Velocity) < entity.Comp.SleepThreshold && float.Abs(distanceToGround) <= 0.01f;

        if (!almostStopped)
        {
            entity.Comp.SleepTimer = 0f;
            return;
        }

        entity.Comp.SleepTimer += frameTime;
        if (entity.Comp.SleepTimer < entity.Comp.TimeToSleep)
            return;

        SleepBody((entity, entity));
    }
}

/// <summary>
/// Raised directed on an entity when its BodyStatus changes due to Z-physics height sync.
/// </summary>
[ByRefEvent]
public readonly record struct NCZBodyStatusChangedEvent(BodyStatus NewStatus);

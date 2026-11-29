// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Numerics;

namespace Content.Shared._NC.Vehicle;

/// <summary>Pure crash-response math shared with content tests.</summary>
public static class NCVehicleDamageMath
{
    /// <summary>Returns injury delta-V only when the chassis itself moves into the pedestrian.</summary>
    public static float PedestrianImpact(float chassisClosingSpeed, float minimumSpeed, float transfer)
    {
        if (!float.IsFinite(chassisClosingSpeed) || !float.IsFinite(minimumSpeed) || !float.IsFinite(transfer) ||
            chassisClosingSpeed <= minimumSpeed || minimumSpeed < 0 || transfer < 0)
            return 0;
        return chassisClosingSpeed * transfer;
    }

    public static float OccupantTrauma(float deltaV, float transfer, float threshold, float traumaPerDeltaV, float maximum)
    {
        if (!float.IsFinite(deltaV) || !float.IsFinite(transfer) || !float.IsFinite(threshold) ||
            !float.IsFinite(traumaPerDeltaV) || !float.IsFinite(maximum) || deltaV <= 0 || transfer < 0 ||
            threshold < 0 || traumaPerDeltaV < 0 || maximum <= 0)
            return 0;
        return Math.Min(Math.Max(0, deltaV * transfer - threshold) * traumaPerDeltaV, maximum);
    }

    /// <summary>A single non-catastrophic collision can impair a module, while repeated hits can still destroy it.</summary>
    public static float ModuleConditionLoss(float energy, float capacity, int count, float deltaV,
        float catastrophicDeltaV, float nonCatastrophicMaximum)
    {
        if (!float.IsFinite(energy) || !float.IsFinite(capacity) || energy <= 0 || capacity <= 0 || count <= 0)
            return 0;
        var loss = energy / capacity / count;
        if (deltaV > 0 && deltaV < catastrophicDeltaV)
            loss = Math.Min(loss, nonCatastrophicMaximum);
        return Math.Max(0, loss);
    }

    /// <summary>Velocity change a pedestrian takes from a vehicle: a heavy car carries them along at nearly its own
    /// speed, a light one gives way.</summary>
    public static float PedestrianDeltaV(float impactSpeed, float vehicleMass, float pedestrianMass)
    {
        if (!float.IsFinite(impactSpeed) || !float.IsFinite(vehicleMass) || !float.IsFinite(pedestrianMass) ||
            impactSpeed <= 0 || vehicleMass <= 0 || pedestrianMass < 0)
            return 0;
        return impactSpeed * vehicleMass / (vehicleMass + pedestrianMass);
    }

    /// <summary>Landing speed squared above what the suspension soaks up.</summary>
    public static float LandingExcess(float impactSpeed, float threshold)
    {
        if (!float.IsFinite(impactSpeed) || !float.IsFinite(threshold))
            return 0;
        return Math.Max(0, impactSpeed * impactSpeed - Math.Max(0, threshold));
    }

    /// <summary>Kinetic energy of a landing beyond the suspension's own travel.</summary>
    public static float LandingEnergy(float mass, float impactSpeed, float threshold)
    {
        if (!float.IsFinite(mass) || mass <= 0)
            return 0;
        return 0.5f * mass * LandingExcess(impactSpeed, threshold);
    }

    /// <summary>Which side of the hull a contact point lies on, measured against the hull's half extents.</summary>
    public static NCVehicleImpactSide Side(Vector2 localPoint, Vector2 halfExtents)
    {
        var x = halfExtents.X > 0 ? localPoint.X / halfExtents.X : localPoint.X;
        var y = halfExtents.Y > 0 ? localPoint.Y / halfExtents.Y : localPoint.Y;
        if (!float.IsFinite(x) || !float.IsFinite(y))
            return NCVehicleImpactSide.Front;
        if (Math.Abs(y) >= Math.Abs(x))
            return y >= 0 ? NCVehicleImpactSide.Front : NCVehicleImpactSide.Rear;
        return x < 0 ? NCVehicleImpactSide.Left : NCVehicleImpactSide.Right;
    }

    /// <summary>How long a jolt leaves someone dazed: nothing below the threshold, then growing to a cap.</summary>
    public static float DazeSeconds(float deltaV, float threshold, float secondsPerDeltaV, float maximum)
    {
        if (!float.IsFinite(deltaV) || !float.IsFinite(threshold) || !float.IsFinite(secondsPerDeltaV) ||
            !float.IsFinite(maximum) || deltaV < threshold || threshold <= 0 || secondsPerDeltaV <= 0 || maximum <= 0)
            return 0;
        return Math.Min(maximum, secondsPerDeltaV * deltaV);
    }
}

/// <summary>Where a blow lands on a vehicle, which decides how its occupants are thrown about.</summary>
public enum NCVehicleImpactSide : byte
{
    Front,
    Rear,
    Left,
    Right,
    Bottom,
    Top,
}

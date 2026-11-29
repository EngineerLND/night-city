// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System;
using System.Numerics;
using Content.Shared._NC.Vehicle;
using NUnit.Framework;

namespace Content.Tests.Shared._NC.Vehicle;

[TestFixture]
[TestOf(typeof(NCVehicleDamageMath))]
public sealed class NCVehicleDamageMathTest
{
    private const float OneFloor = 19.6f; // landing speed squared after one 1 m level at 9.8 m/s²

    [Test]
    public void HeavyVehiclesCarryPedestriansAlongLightOnesGiveWay()
    {
        var car = NCVehicleDamageMath.PedestrianDeltaV(10, 1200, 80);
        var bike = NCVehicleDamageMath.PedestrianDeltaV(10, 150, 80);
        Assert.That(car, Is.EqualTo(9.375f).Within(0.001f));
        Assert.That(bike, Is.LessThan(car));
        Assert.That(NCVehicleDamageMath.PedestrianDeltaV(0, 1200, 80), Is.Zero);
        Assert.That(NCVehicleDamageMath.PedestrianDeltaV(10, 0, 80), Is.Zero);
        Assert.That(NCVehicleDamageMath.PedestrianDeltaV(float.NaN, 1200, 80), Is.Zero);
    }

    [Test]
    public void SuspensionSoaksUpSmallDrops()
    {
        var oneFloor = MathF.Sqrt(OneFloor);
        var twoFloors = MathF.Sqrt(OneFloor * 2);
        Assert.That(NCVehicleDamageMath.LandingExcess(oneFloor, 25), Is.Zero);
        Assert.That(NCVehicleDamageMath.LandingEnergy(1000, oneFloor, 25), Is.Zero);
        Assert.That(NCVehicleDamageMath.LandingExcess(twoFloors, 25), Is.EqualTo(14.2f).Within(0.01f));
        Assert.That(NCVehicleDamageMath.LandingEnergy(1000, twoFloors, 25), Is.EqualTo(7100f).Within(5f));
        Assert.That(NCVehicleDamageMath.LandingEnergy(0, twoFloors, 25), Is.Zero);
    }

    [Test]
    public void ImpactSideFollowsTheHullShape()
    {
        var half = new Vector2(0.725f, 1.75f);
        Assert.That(NCVehicleDamageMath.Side(new Vector2(0.3f, 1.7f), half), Is.EqualTo(NCVehicleImpactSide.Front));
        Assert.That(NCVehicleDamageMath.Side(new Vector2(-0.2f, -1.7f), half), Is.EqualTo(NCVehicleImpactSide.Rear));
        // A door hit lies close to the middle of the long side, nearer in metres to the front than to the side.
        Assert.That(NCVehicleDamageMath.Side(new Vector2(-0.725f, 0.9f), half), Is.EqualTo(NCVehicleImpactSide.Left));
        Assert.That(NCVehicleDamageMath.Side(new Vector2(0.725f, -0.5f), half), Is.EqualTo(NCVehicleImpactSide.Right));
    }

    [Test]
    public void OnlyHardJoltsDaze()
    {
        Assert.That(NCVehicleDamageMath.DazeSeconds(8, 9, 0.25f, 5), Is.Zero);
        Assert.That(NCVehicleDamageMath.DazeSeconds(12, 9, 0.25f, 5), Is.EqualTo(3f));
        Assert.That(NCVehicleDamageMath.DazeSeconds(40, 9, 0.25f, 5), Is.EqualTo(5f));
    }
}

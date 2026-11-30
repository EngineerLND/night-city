// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared._NC.Medical.Wounds;
using NUnit.Framework;

namespace Content.Tests.Shared._NC.Medical;

[TestFixture]
[TestOf(typeof(NCWoundClotMath))]
public sealed class NCWoundClotMathTest
{
    private static float Run(float maximum, float halfLife, float seconds, float speed = 1f, float lossPerSecond = 0f)
    {
        var clot = 0f;
        for (var t = 0f; t < seconds; t += 0.5f)
            clot = NCWoundClotMath.Advance(clot, maximum, halfLife, 0.5f, speed, lossPerSecond * 0.5f);
        return clot;
    }

    [Test]
    public void HalfTheGapClosesEachHalfLife()
    {
        Assert.That(NCWoundClotMath.Advance(0f, 1f, 45f, 45f, 1f, 0f), Is.EqualTo(0.5f).Within(0.001f));
        Assert.That(NCWoundClotMath.Advance(0.5f, 1f, 45f, 45f, 1f, 0f), Is.EqualTo(0.75f).Within(0.001f));
        Assert.That(NCWoundClotMath.Advance(0f, 0.6f, 120f, 120f, 1f, 0f), Is.EqualTo(0.3f).Within(0.001f));
    }

    [Test]
    public void MinorCutStopsWithinMinutesWhileArteriesKeepBleeding()
    {
        Assert.That(Run(1f, 45f, 180f), Is.GreaterThan(0.93f));
        Assert.That(Run(1f, 0f, 600f), Is.Zero);
        Assert.That(Run(0.9f, 120f, 600f), Is.EqualTo(0.9f).Within(0.05f));
    }

    [Test]
    public void MovementAndAnticoagulantsHoldTheClotBack()
    {
        var resting = Run(0.9f, 120f, 300f);
        var walking = Run(0.9f, 120f, 300f, lossPerSecond: 4 * 0.0005f);
        var anticoagulated = Run(0.9f, 120f, 300f, NCWoundClotMath.Speed(2f, 0.25f, 4f));
        Assert.That(walking, Is.LessThan(resting));
        Assert.That(walking, Is.GreaterThan(0.3f));
        Assert.That(anticoagulated, Is.LessThan(resting));
        Assert.That(NCWoundClotMath.Speed(0.5f, 0.25f, 4f), Is.EqualTo(2f));
        Assert.That(NCWoundClotMath.Speed(100f, 0.25f, 4f), Is.EqualTo(0.25f));
    }

    [Test]
    public void ClotNeverLeavesItsBounds()
    {
        Assert.That(NCWoundClotMath.Advance(0.2f, 1f, 45f, 0f, 1f, 5f), Is.Zero);
        Assert.That(NCWoundClotMath.Advance(float.NaN, 1f, 45f, 1f, 1f, 0f), Is.InRange(0f, 1f));
        Assert.That(NCWoundClotMath.Advance(0.99f, 1f, 45f, 10000f, 4f, 0f), Is.LessThanOrEqualTo(1f));
    }
}

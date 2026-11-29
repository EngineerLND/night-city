// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System;
using System.Collections.Generic;
using Content.Shared._NC.Combat.Physical;
using Content.Shared._NC.ZLevels.Damage;
using NUnit.Framework;

namespace Content.Tests.Shared._NC.ZLevels;

[TestFixture]
[TestOf(typeof(NCZLevelDamageSystem))]
public sealed class NCFallDamageTest
{
    private static float Floors(int floors) => MathF.Sqrt(19.6f * floors);

    [Test]
    public void EachFloorHurtsMoreThanTheOneBefore()
    {
        var one = NCZLevelDamageSystem.SelfDamage(Floors(1), 0.95f, 14);
        var two = NCZLevelDamageSystem.SelfDamage(Floors(2), 0.95f, 14);
        var three = NCZLevelDamageSystem.SelfDamage(Floors(3), 0.95f, 14);
        Assert.That(one, Is.EqualTo(5.32f).Within(0.01f));
        Assert.That(two - one, Is.GreaterThan(one));
        Assert.That(three, Is.GreaterThan(two));
        Assert.That(NCZLevelDamageSystem.SelfDamage(3, 0.95f, 14), Is.Zero);
        Assert.That(NCZLevelDamageSystem.SelfDamage(float.NaN, 0.95f, 14), Is.Zero);
    }

    [Test]
    public void ImpactUsesTheHighestStageReached()
    {
        var stages = new List<NCBodyImpactStage>
        {
            new() { Minimum = 0 },
            new() { Minimum = 35 },
            new() { Minimum = 15 },
        };
        Assert.That(NCBodyImpactPatternPrototype.StageFor(stages, 5)?.Minimum, Is.EqualTo(0));
        Assert.That(NCBodyImpactPatternPrototype.StageFor(stages, 20)?.Minimum, Is.EqualTo(15));
        Assert.That(NCBodyImpactPatternPrototype.StageFor(stages, 50)?.Minimum, Is.EqualTo(35));
        Assert.That(NCBodyImpactPatternPrototype.StageFor(new List<NCBodyImpactStage> { new() { Minimum = 10 } }, 5),
            Is.Null);
    }
}

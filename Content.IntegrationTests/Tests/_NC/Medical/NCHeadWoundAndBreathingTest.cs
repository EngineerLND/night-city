// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Combat.Damage;
using Content.Server.Body.Systems;
using Content.Shared._NC.ActionResolution;
using Content.Shared._NC.Combat.Damage;
using Content.Shared._NC.Combat.Targeting;
using Content.Shared._NC.Medical.Physiology;
using Content.Shared._NC.Medical.Wounds;
using Content.Server.Body.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._NC.Medical;

/// <summary>
/// A light head wound bleeds only outward while a penetrating one fills the skull, and a body in shock or out
/// cold keeps breathing until clinical death.
/// </summary>
[TestFixture]
public sealed class NCHeadWoundAndBreathingTest : GameTest
{
    [SidedDependency(Side.Server)] private IPrototypeManager _prototypes = default!;
    [SidedDependency(Side.Server)] private NCCombatTraumaDeliverySystem _delivery = default!;
    [SidedDependency(Side.Server)] private RespiratorSystem _respirator = default!;
    [SidedDependency(Side.Server)] private SharedMapSystem _maps = default!;

    [Test, RunOnSide(Side.Server)]
    public void LightHeadWoundBleedsOnlyOutward()
    {
        var wound = HitHead(3);
        Assert.That(wound.Severity, Is.LessThan(NCWoundSeverity.Severe));
        Assert.That(wound.ExternalBleedRate, Is.GreaterThan(0f));
        Assert.That(wound.InternalBleedRate, Is.Zero, "a graze does not bleed inside the skull");
    }

    [Test, RunOnSide(Side.Server)]
    public void PenetratingHeadWoundBleedsIntoTheSkull()
    {
        var wound = HitHead(20);
        Assert.That(wound.Severity, Is.GreaterThanOrEqualTo(NCWoundSeverity.Severe));
        Assert.That(wound.InternalBleedRate, Is.GreaterThan(0f));
    }

    [Test, RunOnSide(Side.Server)]
    public void ShockedAndUnconsciousBodiesKeepBreathing()
    {
        var body = Human();
        var respirator = SComp<RespiratorComponent>(body);
        var physiology = SComp<NCPhysiologyComponent>(body);

        physiology.Condition = NCPhysiologicalCondition.Critical;
        physiology.Consciousness = NCConsciousnessState.Unconscious;
        Assert.That(_respirator.IsBreathing((body, respirator)), Is.True);

        physiology.Condition = NCPhysiologicalCondition.ClinicalArrest;
        Assert.That(_respirator.IsBreathing((body, respirator)), Is.False, "clinical death stops breathing");
    }

    private NCWoundRecord HitHead(float piercing)
    {
        var body = Human();
        ProtoId<DamageTypePrototype> piercingId = "Piercing";
        var damage = new DamageSpecifier(_prototypes.Index(piercingId), piercing);
        var impact = new NCResolvedCombatImpact(
            new NCActionResolutionId(Guid.NewGuid()),
            0,
            0,
            0xBEEFUL,
            body,
            null,
            null,
            null,
            body,
            NCTargetingMode.SelectedZone,
            "NCZoneHead",
            "NCBallisticStandard",
            damage,
            Vector2.Zero,
            Vector2.UnitX,
            0f,
            TimeSpan.FromSeconds(1)) { ForcedZone = "NCZoneHead" };

        Assert.That(_delivery.TryDeliver(impact, out var delivered), Is.True);
        Assert.That(delivered.Applied, Is.True);
        // A through-and-through wound also leaves a lighter exit wound; the entry wound is the worst one.
        return SComp<NCWoundContainerComponent>(body).Wounds.Values
            .Where(wound => wound.TargetZone == "NCZoneHead")
            .OrderByDescending(wound => wound.Severity)
            .First();
    }

    private EntityUid Human()
    {
        _maps.CreateMap(out var map);
        return SEntMan.SpawnEntity("MobHuman", new MapCoordinates(Vector2.Zero, map));
    }
}

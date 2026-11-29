// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Combat.Hazards;
using Content.Server._NC.Medical.Pharmacology;
using Content.Shared._NC.Combat.Hazards;
using Content.Shared._NC.Medical.Pharmacology;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._NC.Medical;

/// <summary>Where rare research stock comes from, and gangers who dose themselves in a fight.</summary>
[TestFixture]
public sealed class NCRareStockTest : GameTest
{
    [SidedDependency(Side.Server)] private NCCombatDoseSystem _doses = default!;
    [SidedDependency(Side.Server)] private NCHazardSampleSystem _samples = default!;
    [SidedDependency(Side.Server)] private SharedSolutionContainerSystem _solutions = default!;
    [SidedDependency(Side.Server)] private MobStateSystem _mobState = default!;
    [SidedDependency(Side.Server)] private SharedMapSystem _maps = default!;
    [SidedDependency(Side.Server)] private EntityLookupSystem _lookup = default!;

    public override PoolSettings PoolSettings => new() { Connected = false };

    private EntityCoordinates Coords()
    {
        _maps.CreateMap(out var map);
        return new EntityCoordinates(_maps.GetMap(map), Vector2.Zero);
    }

    [Test, RunOnSide(Side.Server)]
    public void AGangerDosesOnceAndTheDrugTakes()
    {
        var ganger = SEntMan.SpawnEntity("NCMobHumanGangMaelstromGanger", Coords());
        var dose = SComp<NCCombatDoseComponent>(ganger);
        Assert.That(dose.Drug.Id, Is.EqualTo("NCDrugBlackLace"));

        Assert.That(_doses.TryDose(ganger), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(dose.Charges, Is.Zero);
            Assert.That(SComp<NCPharmacologyComponent>(ganger).ActiveDrugs.ContainsKey("NCDrugBlackLace"), Is.True);
            Assert.That(_doses.TryDose(ganger), Is.False, "one dose carried, one dose used");
        });
        SEntMan.DeleteEntity(ganger);
    }

    [Test, RunOnSide(Side.Server)]
    public void AnUnusedDoseIsFoundOnTheBody()
    {
        var at = Coords();
        var ganger = SEntMan.SpawnEntity("NCMobHumanGangMaelstromGanger", at);
        SComp<NCCombatDoseComponent>(ganger).DropChance = 1f;
        _mobState.ChangeMobState(ganger, MobState.Dead);

        var found = _lookup.GetEntitiesInRange(at, 2f)
            .Any(uid => SEntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "NCStreetBlackLace");
        Assert.That(found, Is.True);
        SEntMan.DeleteEntity(ganger);
    }

    [Test]
    public async Task ASampleIsDrawnFromNaniteFogAndTheFogRunsDry()
    {
        EntityUid vial = default;
        EntityUid fog = default;
        await Server.WaitPost(() =>
        {
            var at = Coords();
            var user = SEntMan.SpawnEntity("MobHuman", at);
            fog = SEntMan.SpawnEntity("NCHazardNaniteFog", at);
            vial = SEntMan.SpawnEntity("ChemistryEmptyVial", at);
            Assert.That(_samples.TryStartDraw((fog, SComp<NCHazardSampleComponent>(fog)), user, vial), Is.True);
        });
        await RunTicksSync(600);
        await Server.WaitPost(() =>
        {
            Assert.That(_solutions.TryGetRefillableSolution(vial, out _, out var solution), Is.True);
            Assert.That((float) solution!.GetTotalPrototypeQuantity("NCPharmaNaniteSuspension"), Is.GreaterThan(1f));
            Assert.That(SComp<NCHazardSampleComponent>(fog).Stock, Is.LessThan(SComp<NCHazardSampleComponent>(fog).Capacity));
        });
    }
}

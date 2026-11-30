// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Medical.Cyberware;
using Content.Server._NC.Medical.Surgery;
using Content.Server._NC.Combat.Targeting;
using Content.Shared._NC.ActionResolution;
using Content.Shared._NC.Combat.Targeting;
using Content.Shared._NC.Medical.Anatomy;
using Content.Shared._NC.Medical.Cyberware;
using Content.Shared._NC.Medical.Surgery;
using Content.Shared._NC.Medical.Wounds;
using Content.Shared.Body;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._NC.Medical;

/// <summary>
/// Manual installation as a surgeon does it: the implant's bay has to be drawn on the operative field, and the
/// operation stays on the region the surgeon opened even when the bay sits on an organ inside it.
/// </summary>
[TestFixture]
public sealed class NCCyberwareManualInstallTest : GameTest
{
    private static readonly ProtoId<NCFreeformSurgeryProfilePrototype> HumanField = "NCHumanFreeformSurgery";
    [SidedDependency(Side.Server)] private NCCyberwareSystem _cyberware = default!;
    [SidedDependency(Side.Server)] private NCSurgeryInteractionSystem _surgeryInteraction = default!;
    [SidedDependency(Side.Server)] private NCTargetingSelectionSystem _targeting = default!;
    [SidedDependency(Side.Server)] private NCFreeformSurgeryEffectSystem _effects = default!;
    [SidedDependency(Side.Server)] private SharedMapSystem _maps = default!;
    [SidedDependency(Side.Server)] private SharedBatterySystem _battery = default!;
    [SidedDependency(Side.Server)] private ItemSlotsSystem _slots = default!;
    [SidedDependency(Side.Server)] private IPrototypeManager _prototypes = default!;

    public override PoolSettings PoolSettings => new() { Connected = false };

    [Test]
    [RunOnSide(Side.Server)]
    public void EveryImplantBayIsDrawnOnTheOperativeField()
    {
        var field = _prototypes.Index(HumanField);
        var missing = _prototypes.EnumeratePrototypes<NCCyberwarePrototype>()
            .Where(profile => profile.Form == NCCyberwareForm.Implant)
            .SelectMany(profile => profile.CompatibleSlots)
            .Distinct()
            .Where(slot => !field.CyberwareSlots.ContainsKey(slot))
            .Select(slot => slot.Id)
            .OrderBy(id => id)
            .ToList();
        Assert.That(missing, Is.Empty, "A bay without a place on the field cannot be fitted by hand.");
    }

    [TestCase("NCSandevistanImplant")]
    [TestCase("NCImplantLinearFrameSigma")]
    [RunOnSide(Side.Server)]
    public void SpinalImplantKeepsTheOperationOnTheOpenedChest(string implantId)
    {
        _maps.CreateMap(out var map);
        var body = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(Vector2.Zero, map));
        var user = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(new Vector2(0, 1), map));
        NCCyberwareTestPower.Install(SEntMan, _cyberware, _slots, _battery, body, 1000f);
        var thorax = Organ(body, "Thorax");
        var spine = Organ(body, "Spine");
        var implant = SEntMan.SpawnEntity(implantId, SComp<TransformComponent>(user).Coordinates);

        Assert.That(_targeting.TrySetSelection(user, new NCTargetingState(NCTargetingMode.SelectedZone, "NCZoneChest"),
            out _, out _), Is.True);
        Assert.That(_surgeryInteraction.TryStageCyberware(user, body, implant), Is.True);
        var field = SComp<NCSurgeryGameplaySelectionComponent>(user).TargetRegion;
        Assert.That(field, Is.EqualTo(thorax), "The operation stays on the chest the surgeon cuts, not the spine.");

        // The surgeon opens whatever region the field shows, then fits the implant there.
        Open(field, "NCZoneChest");
        var tool = SEntMan.SpawnEntity("NCCyberwareServiceTool", SComp<TransformComponent>(user).Coordinates);
        var mount = _effects.ApplyStroke(Stroke(body, user, field, tool, null, "NCSurgeryToolCyberware"));
        Assert.That(mount.Accepted, Is.True, mount.Failure.ToString());
        Assert.That(SComp<ChildOrganComponent>(implant).Parent, Is.EqualTo(spine), "The bay on the spine takes the implant.");

        // Anchoring and fixing go on through the same opening.
        foreach (var capability in new[] { "NCSurgeryToolSkeletalAnchoring", "NCSurgeryToolFixMedical" })
        {
            var step = _effects.ApplyStroke(Stroke(body, user, field, tool, implant, capability));
            Assert.That(step.Failure, Is.Not.EqualTo(NCFreeformSurgeryFailure.SurgicalAccessTooShallow), capability);
        }

        Assert.That(SComp<NCSurgicalSiteComponent>(thorax).Incisions, Is.Not.Empty, "The opening stays where it was cut.");
    }

    private EntityUid Organ(EntityUid body, ProtoId<OrganCategoryPrototype> category) =>
        SComp<BodyComponent>(body).Organs!.ContainedEntities.Single(uid => SComp<OrganComponent>(uid).Category == category);

    private void Open(EntityUid region, ProtoId<NCTargetZonePrototype> zone)
    {
        SComp<NCSurgicalSiteComponent>(region).Incisions.Add(new NCSurgicalIncisionRecord
        {
            IncisionId = Guid.NewGuid(), TargetZone = zone, Depth = 0.9f,
            EdgeSeparation = 0.3f, BoneCasingOpen = true, Surface = NCWoundSurface.Front,
            Polyline = [new Vector2(0.45f, 0.5f), new Vector2(0.55f, 0.5f)],
            SourceResolutionId = NCActionResolutionId.New(),
            CreatedAt = SGameTiming.CurTime, ModifiedAt = SGameTiming.CurTime,
        });
    }

    private NCFreeformSurgeryEffectContext Stroke(EntityUid body, EntityUid user, EntityUid region, EntityUid tool,
        EntityUid? target, ProtoId<NCSurgeryToolCapabilityPrototype> capability)
    {
        var profile = _prototypes.Index(HumanField);
        return new NCFreeformSurgeryEffectContext(user, body, region, tool, SComp<NCSurgeryToolComponent>(tool), "NCZoneChest",
            NCWoundSurface.Front, 0.9f, [new Vector2(0.45f, 0.5f), new Vector2(0.55f, 0.5f)],
            profile.Tools[capability], 1f, 1f, profile.UnpreparedFieldContamination, profile.MinimumOpenRetraction,
            target, false, false, profile.IncidentalTendonRuptureThreshold,
            profile.IncidentalBoneCrackThreshold, profile.IncidentalBoneBreakThreshold, ResolutionId: NCActionResolutionId.New());
    }
}

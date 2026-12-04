// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Combat.Armor;
using Content.Shared._NC.Combat.Armor;
using Content.Shared._NC.Combat.Targeting;
using Content.Shared.Clothing.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Foldable;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._NC.Combat;

/// <summary>Edgerunner jackets are kevlar-lined outerwear that stacks with a vest, glows and unzips.</summary>
[TestFixture]
public sealed class NCEdgerunnerJacketTest : GameTest
{
    private static readonly ProtoId<NCTargetZonePrototype> Chest = "NCZoneChest";
    private static readonly string[] Jackets =
    [
        "NCClothingOuterJacketEdgerunnerBlack",
        "NCClothingOuterJacketEdgerunnerMaroon",
        "NCClothingOuterJacketEdgerunnerRed",
        "NCClothingOuterJacketEdgerunnerTurquoise",
        "NCClothingOuterJacketEdgerunnerViolet",
    ];

    [SidedDependency(Side.Server)] private InventorySystem _inventory = default!;
    [SidedDependency(Side.Server)] private NCArmorResolutionSystem _armor = default!;
    [SidedDependency(Side.Server)] private SharedMapSystem _maps = default!;
    [SidedDependency(Side.Server)] private FoldableSystem _foldable = default!;

    [Test, RunOnSide(Side.Server)]
    public void JacketsAreKevlarLinedGlowingOuterwear()
    {
        foreach (var id in Jackets)
        {
            var human = Spawn("MobHuman");
            var jacket = Spawn(id);
            Assert.That(SComp<ItemToggleComponent>(jacket).Activated, Is.True, $"{id} glows from the start");
            Assert.That(_inventory.TryEquip(human, jacket, "outerClothing"), Is.True, id);

            var request = new NCArmorResolveRequest(human, Chest, NCArmorDamageClass.Ballistic, 20, 1);
            Assert.That(_armor.ResolveBound(request).EffectiveSp, Is.EqualTo(FixedPoint2.New(14)), id);
        }
    }

    /// <summary>The coloured jackets unzip while worn; folding needs a real floor under the wearer.</summary>
    [Test]
    public async Task ColouredJacketsUnzipWhileWorn()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            foreach (var id in Jackets)
            {
                var human = SEntMan.SpawnEntity("MobHuman", map.GridCoords);
                var jacket = SEntMan.SpawnEntity(id, map.GridCoords);
                Assert.That(_inventory.TryEquip(human, jacket, "outerClothing"), Is.True, id);
                if (!SEntMan.TryGetComponent<FoldableComponent>(jacket, out var fold))
                {
                    Assert.That(id, Is.EqualTo("NCClothingOuterJacketEdgerunnerBlack"), "only the black jacket has no zip");
                    continue;
                }

                Assert.That(_foldable.TrySetFolded(jacket, fold, true), Is.True, $"{id} unzips");
                Assert.That(SComp<ClothingComponent>(jacket).EquippedPrefix, Is.EqualTo("open"), id);
            }
        });
    }

    [Test, RunOnSide(Side.Server)]
    public void JacketStacksWithAVest()
    {
        var human = Spawn("MobHuman");
        Assert.That(_inventory.TryEquip(human, Spawn("NCClothingOuterJacketEdgerunnerRed"), "outerClothing"), Is.True);
        Assert.That(_inventory.TryEquip(human, Spawn("ClothingOuterArmorBasic"), "armor"), Is.True);

        // Kevlar 14 over the armorjack 22.
        var request = new NCArmorResolveRequest(human, Chest, NCArmorDamageClass.Ballistic, 20, 1);
        Assert.That(_armor.ResolveBound(request).EffectiveSp, Is.EqualTo(FixedPoint2.New(36)));
    }

    private new EntityUid Spawn(string prototype)
    {
        _maps.CreateMap(out var map);
        return SEntMan.SpawnEntity(prototype, new MapCoordinates(Vector2.Zero, map));
    }
}

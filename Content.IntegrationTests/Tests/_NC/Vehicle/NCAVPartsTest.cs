// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Construction.Components;
using Content.Shared.Lathe;
using Content.Shared.Research.Prototypes;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._NC.Vehicle;

/// <summary>Replacement AV parts are printed at the weapon fabricator and unpack into the real part.</summary>
[TestFixture]
public sealed class NCAVPartsTest : GameTest
{
    private static readonly (string Flatpack, string Part)[] Parts =
    {
        ("NCAVLifterFlatpack", "NCAVLifter"),
        ("NCAVFuelTankFlatpack", "NCAVFuelTankEmpty"),
        ("NCAVPilotConsoleFlatpack", "NCAVPilotConsole"),
        ("NCAVGunnerConsoleTraumaTeamFlatpack", "NCAVGunnerConsoleTraumaTeam"),
        ("NCAVGunnerConsoleMilitechFlatpack", "NCAVGunnerConsoleMilitech"),
    };

    [Test]
    public async Task WeaponFabricatorPrintsPartsAndAmmo()
    {
        var protos = Server.ResolveDependency<IPrototypeManager>();
        var fab = protos.Index<EntityPrototype>(new ProtoId<EntityPrototype>("NCWeaponFabricator"));
        Assert.That(fab.TryGetComponent<LatheComponent>(out var lathe, SEntMan.ComponentFactory), Is.True);
        var recipes = lathe!.StaticPacks
            .SelectMany(p => protos.Index(p).Recipes)
            .Select(r => protos.Index<LatheRecipePrototype>(r).Result?.Id)
            .ToHashSet();

        Assert.Multiple(() =>
        {
            Assert.That(recipes, Does.Contain("NCAVCannonAmmoBox"));
            foreach (var (flatpack, part) in Parts)
            {
                Assert.That(recipes, Does.Contain(flatpack));
                var proto = protos.Index<EntityPrototype>(flatpack);
                Assert.That(proto.TryGetComponent<FlatpackComponent>(out var pack, SEntMan.ComponentFactory), Is.True);
                Assert.That(pack!.Entity?.Id, Is.EqualTo(part));
            }
        });
        await Task.CompletedTask;
    }

    [Test]
    public async Task ReplacementTankStartsEmpty()
    {
        await Server.WaitAssertion(() =>
        {
            Server.System<Robust.Shared.GameObjects.SharedMapSystem>().CreateMap(out var map);
            var tank = SEntMan.SpawnEntity("NCAVFuelTankEmpty", new MapCoordinates(0, 0, map));
            var solutions = Server.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(tank, "tank", out _, out var solution), Is.True);
            Assert.That(solution!.Volume.Float(), Is.Zero);
            Assert.That(solution.MaxVolume.Float(), Is.EqualTo(600f));
        });
    }
}

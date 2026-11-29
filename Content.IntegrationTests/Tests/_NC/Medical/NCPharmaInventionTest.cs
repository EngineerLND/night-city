// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

#nullable enable annotations

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Medical.Pharmacology;
using Content.Server._NC.Medical.Pharmacology.Batch;
using Content.Shared._NC.Medical.Pharmacology;
using Content.Shared._NC.Medical.Pharmacology.Batch;
using Content.Shared._NC.Medical.Pharmacology.Lab;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._NC.Medical;

/// <summary>
/// A player invents a compound in the research console from ingredient reagents in a beaker. Integration tests run
/// only on the owner's request.
/// </summary>
[TestFixture]
public sealed class NCPharmaInventionTest : GameTest
{
    [SidedDependency(Side.Server)] private NCPharmaRdSystem _console = default!;
    [SidedDependency(Side.Server)] private NCPharmaBatchSystem _batches = default!;
    [SidedDependency(Side.Server)] private SharedSolutionContainerSystem _solutions = default!;
    [SidedDependency(Side.Server)] private ItemSlotsSystem _slots = default!;
    [SidedDependency(Side.Server)] private SharedMapSystem _maps = default!;
    [SidedDependency(Side.Server)] private IPrototypeManager _prototypes = default!;

    public override PoolSettings PoolSettings => new() { Connected = false };

    private (Entity<NCPharmaRdConsoleComponent> Console, EntityUid Beaker, EntityUid User) Setup(params (string Reagent, float Amount)[] contents)
    {
        _maps.CreateMap(out var map);
        var at = new MapCoordinates(Vector2.Zero, map);
        var user = SEntMan.SpawnEntity("MobHuman", at);
        var console = SEntMan.SpawnEntity("NCPharmaRdConsole", at);
        var beaker = SEntMan.SpawnEntity("Beaker", at);
        Assert.That(_solutions.TryGetSolution(beaker, "beaker", out var soln, out _), Is.True);
        foreach (var (reagent, amount) in contents)
            Assert.That(_solutions.TryAddReagent(soln!.Value, reagent, amount), Is.True);
        Assert.That(_slots.TryInsert(console, "reagents", beaker, user), Is.True, "the console takes a beaker");
        return ((console, SEntMan.GetComponent<NCPharmaRdConsoleComponent>(console)), beaker, user);
    }

    private float Held(EntityUid beaker, string reagent)
    {
        Assert.That(_solutions.TryGetSolution(beaker, "beaker", out _, out var solution), Is.True);
        return (float) solution!.GetTotalPrototypeQuantity(reagent);
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void ACompoundIsInventedFromTheBeakerAndSpendsTheIngredients()
    {
        var (console, beaker, user) = Setup(("Inaprovaline", 20f), ("Bicaridine", 20f), ("Ethanol", 10f));
        var notice = _console.TryInvent(console, user, ["Inaprovaline", "Bicaridine"]);

        Assert.That(notice, Is.EqualTo(NCPharmaRdNotice.Invented));
        Assert.Multiple(() =>
        {
            Assert.That(Held(beaker, "Inaprovaline"), Is.EqualTo(15f).Within(0.01f));
            Assert.That(Held(beaker, "Bicaridine"), Is.EqualTo(15f).Within(0.01f));
            Assert.That(Held(beaker, "Ethanol"), Is.EqualTo(10f), "what is not an ingredient is left alone");
        });

        var id = Content.Shared._NC.Medical.Pharmacology.Lab.NCPharmaInvention.IdFor(
            Content.Shared._NC.Medical.Pharmacology.Lab.NCPharmaInvention.KeyOf(["Inaprovaline", "Bicaridine"]));
        Assert.That(_prototypes.TryIndex<NCDrugProfilePrototype>(id, out var drug), Is.True, "a real drug profile exists");
        Assert.That(NCPharmacologySystem.ValidateDrug(drug!), Is.True);
        Assert.That(drug!.Category, Is.EqualTo(NCDrugCategory.Analgesic));
        Assert.That(_batches.TryGetFormula($"NCPharmaFormulaIsolated.{id}", out var formula), Is.True, "and a formula for it");
        Assert.That(formula!.RegulatoryStatus, Is.EqualTo(NCPharmaRegulatoryStatus.Experimental));
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void TheSameIngredientsMakeTheSameCompoundAgain()
    {
        var (console, _, user) = Setup(("Ephedrine", 30f), ("Synaptizine", 30f));
        Assert.That(_console.TryInvent(console, user, ["Ephedrine", "Synaptizine"]), Is.EqualTo(NCPharmaRdNotice.Invented));
        var first = console.Comp.Selected;
        Assert.That(_console.TryInvent(console, user, ["Synaptizine", "Ephedrine"]), Is.EqualTo(NCPharmaRdNotice.Invented));
        Assert.That(console.Comp.Selected, Is.EqualTo(first), "order does not matter, and the compound is not made twice");
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void NothingIsSpentWhenTheBeakerLacksAnIngredientOrTheMixDoesNothing()
    {
        var (console, beaker, user) = Setup(("Inaprovaline", 20f), ("Bicaridine", 2f), ("Charcoal", 20f));
        Assert.That(_console.TryInvent(console, user, ["Inaprovaline", "Bicaridine"]), Is.EqualTo(NCPharmaRdNotice.NoReagents));
        Assert.That(_console.TryInvent(console, user, ["Inaprovaline", "Water"]), Is.EqualTo(NCPharmaRdNotice.NoReagents));
        Assert.That(_console.TryInvent(console, user, ["Inaprovaline"]), Is.Not.EqualTo(NCPharmaRdNotice.Invented));
        Assert.That(Held(beaker, "Inaprovaline"), Is.EqualTo(20f), "a refused invention costs nothing");
        Assert.That(Held(beaker, "Charcoal"), Is.EqualTo(20f));
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void EveryClassAnIngredientLeansTowardsCanBeInventedAndMakesAWorkingDrug()
    {
        var byCategory = _prototypes.EnumeratePrototypes<NCPharmaIngredientPrototype>()
            .Where(ingredient => ingredient.Category.Length > 0)
            .GroupBy(ingredient => ingredient.Category)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(i => i.Potency).ToList());

        foreach (var category in Enum.GetNames<NCDrugCategory>()
                     .Where(name => name is not ("Withdrawal")))
        {
            Assert.That(byCategory.ContainsKey(category), Is.True, $"some ingredient leans towards {category}");
        }

        foreach (var (category, ingredients) in byCategory)
        {
            Assert.That(NCPharmaInvention.IsCategory(category), Is.True, $"{category} can be invented");
            var reagents = ingredients.Count >= 2
                ? new List<string> { ingredients[0].Reagent.Id, ingredients[1].Reagent.Id }
                : new List<string> { ingredients[0].Reagent.Id, "Charcoal" };
            Assert.That(_batches.TryInventCompound("test", reagents, out _, out var notice), Is.True,
                $"{category} from {string.Join(", ", reagents)}: {notice}");

            var id = NCPharmaInvention.IdFor(NCPharmaInvention.KeyOf(reagents));
            Assert.That(_prototypes.TryIndex<NCDrugProfilePrototype>(id, out var drug), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(NCPharmacologySystem.ValidateDrug(drug!), Is.True, $"the invented {category} is a valid drug");
                Assert.That(drug!.Category.ToString(), Is.EqualTo(category));
            });
        }
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void AStrongerInventionIsHarderToMake()
    {
        // One fight ingredient against a neutraliser, then the two strongest together.
        Assert.That(_batches.TryInventCompound("test", ["Stimulants", "Charcoal"], out _, out _), Is.True);
        Assert.That(_batches.TryInventCompound("test", ["Stimulants", "NCPharmaAdrenalStack"], out _, out _), Is.True);
        var weak = _prototypes.Index<NCDrugProfilePrototype>(NCPharmaInvention.IdFor(NCPharmaInvention.KeyOf(["Stimulants", "Charcoal"])));
        var strong = _prototypes.Index<NCDrugProfilePrototype>(
            NCPharmaInvention.IdFor(NCPharmaInvention.KeyOf(["Stimulants", "NCPharmaAdrenalStack"])));

        Assert.Multiple(() =>
        {
            Assert.That(strong.MovementSpeedMultiplierAtTherapeutic, Is.GreaterThan(weak.MovementSpeedMultiplierAtTherapeutic));
            Assert.That(NCPharmaComplexity.ResolveTier(strong), Is.GreaterThan(NCPharmaComplexity.ResolveTier(weak)));
        });
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void APoisonStrikesItsOrganAndAHighColoursSight()
    {
        Assert.That(_batches.TryInventCompound("test", ["Mercury", "Charcoal"], out _, out _), Is.True);
        Assert.That(_batches.TryInventCompound("test", ["SpaceDrugs", "THC"], out _, out _), Is.True);
        var poison = _prototypes.Index<NCDrugProfilePrototype>(NCPharmaInvention.IdFor(NCPharmaInvention.KeyOf(["Mercury", "Charcoal"])));
        var high = _prototypes.Index<NCDrugProfilePrototype>(NCPharmaInvention.IdFor(NCPharmaInvention.KeyOf(["SpaceDrugs", "THC"])));

        Assert.Multiple(() =>
        {
            Assert.That(poison.OrganToxicityPerSecondAtTherapeutic.Keys,
                Is.EquivalentTo(new[] { Content.Shared._NC.Medical.Anatomy.NCOrganFunctionType.Brain }));
            Assert.That(high.VisualsAtTherapeutic.ContainsKey(NCDrugVisualEffect.Rainbow), Is.True, "space drugs sort first");
            Assert.That(high.HallucinationsPerMinuteAtTherapeutic.ContainsKey(NCDrugHallucination.Elation), Is.True);
            Assert.That(high.Dependence, Is.Not.Null);
        });
    }
}

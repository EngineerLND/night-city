// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._NC.Combat.Damage;
using Content.Server._NC.Factions;
using Content.Server._NC.Fixers;
using Content.Shared._NC.Factions;
using Content.Shared._NC.Fixers;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._NC.Factions;

[TestFixture]
public sealed class NCFactionStandingTest : GameTest
{
    private static readonly string Valentinos = "NCValentinos";
    private static readonly string SixthStreet = "NCSixthStreet";
    private static readonly string BiotechnicaSecurity = "NCBiotechnicaSecurity";
    private static readonly string MilitechSecurity = "NCMilitechSecurity";

    public override PoolSettings PoolSettings => new() { Connected = false, Dirty = true };

    private MapCoordinates _origin;

    private EntityUid Guard(string mob, int group = -7)
    {
        return Server.System<NCMissionGuardSystem>()
            .SpawnGuard(mob, Server.System<SharedTransformSystem>().ToCoordinates(_origin), group, null);
    }

    private NCFactionAttitude Attitude(EntityUid guard, EntityUid person)
    {
        return Server.System<NCMissionGuardSystem>()
            .GetAttitude((guard, SEntMan.GetComponent<NCMissionGuardComponent>(guard)), person);
    }

    private void CreateMap()
    {
        Server.System<SharedMapSystem>().CreateMap(out var map);
        _origin = new MapCoordinates(Vector2.Zero, map);
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void CorporateGuardsTreatTheirIdAsOneOfTheirOwn()
    {
        CreateMap();
        var guard = Guard("NCMobHumanSecurityBiotechnicaGuard");
        var employee = SEntMan.SpawnEntity("MobHuman", _origin);
        Assert.That(Attitude(guard, employee), Is.EqualTo(NCFactionAttitude.Neutral),
            "A stranger without an ID is neither friend nor foe.");

        var card = SEntMan.SpawnEntity("BiotechnicaTechIDCard", _origin);
        Assert.That(Server.System<SharedHandsSystem>().TryPickupAnyHand(employee, card), Is.True);
        Assert.That(Attitude(guard, employee), Is.EqualTo(NCFactionAttitude.Ally),
            "Biotechnica security must not shoot whoever carries a Biotechnica ID.");

        // Someone the corporation has turned against loses the protection of the ID.
        Server.System<NCFactionStandingSystem>().ChangeStanding(employee, "Biotechnica", -80);
        Assert.That(Attitude(guard, employee), Is.EqualTo(NCFactionAttitude.Hostile));

        var militech = Guard("NCMobHumanSecurityMilitechGuard");
        var other = SEntMan.SpawnEntity("MobHuman", _origin);
        var foreignCard = SEntMan.SpawnEntity("BiotechnicaTechIDCard", _origin);
        Assert.That(Server.System<SharedHandsSystem>().TryPickupAnyHand(other, foreignCard), Is.True);
        Assert.That(Attitude(militech, other), Is.EqualTo(NCFactionAttitude.Neutral),
            "Another corporation's ID means nothing to Militech.");
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void AggressiveGroupsAndScavengersAttackStrangers()
    {
        CreateMap();
        var person = SEntMan.SpawnEntity("MobHuman", _origin);
        var scavenger = Guard("NCMobHumanGangScavengersGanger");
        Assert.That(Attitude(scavenger, person), Is.EqualTo(NCFactionAttitude.Hostile));

        var ganger = Guard("NCMobHumanGangValentinosGanger");
        Assert.That(Attitude(ganger, person), Is.EqualTo(NCFactionAttitude.Neutral),
            "Street gangs leave unarmed passers-by alone.");
        SEntMan.GetComponent<NCMissionGuardComponent>(ganger).Aggressive = true;
        Assert.That(Attitude(ganger, person), Is.EqualTo(NCFactionAttitude.Hostile));

        Server.System<NCFactionStandingSystem>().ChangeStanding(person, "Valentinos", 70);
        Assert.That(Attitude(ganger, person), Is.EqualTo(NCFactionAttitude.Ally),
            "Even an aggressive group spares its allies.");
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void StandingChangesRippleToEnemiesAndFriends()
    {
        CreateMap();
        var person = SEntMan.SpawnEntity("MobHuman", _origin);
        var standing = Server.System<NCFactionStandingSystem>();
        standing.ChangeStanding(person, "Valentinos", -20);
        Assert.That(standing.GetStanding(person, "Valentinos"), Is.EqualTo(-20));
        Assert.That(standing.GetStanding(person, "SixthStreet"), Is.EqualTo(10),
            "Hurting the Valentinos pleases their enemies.");
        Assert.That(standing.GetStanding(person, "Maelstrom"), Is.EqualTo(10));
        Assert.That(standing.GetStanding(person, "TygerClaws"), Is.EqualTo(0));
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void HurtingAndKillingAFactionMemberCostsStandingOnce()
    {
        CreateMap();
        var attacker = SEntMan.SpawnEntity("MobHuman", _origin);
        var minds = Server.System<SharedMindSystem>();
        minds.TransferTo(minds.CreateMind(null).Owner, attacker);
        var victim = SEntMan.SpawnEntity("NCMobHumanGangTygerClawsGanger", _origin);
        // Two confirmed hits, as the NC trauma pipeline reports them.
        for (var i = 0; i < 2; i++)
        {
            var hit = new NCCombatImpactConfirmedEvent(default, attacker, victim, 5f);
            SEntMan.EventBus.RaiseLocalEvent(victim, ref hit);
        }

        var standing = Server.System<NCFactionStandingSystem>();
        Assert.That(standing.GetStanding(attacker, "TygerClaws"), Is.EqualTo(-NCFactionStandingSystem.AttackPenalty));

        Server.System<Content.Shared.Mobs.Systems.MobStateSystem>().ChangeMobState(victim, Content.Shared.Mobs.MobState.Dead);
        Assert.That(standing.GetStanding(attacker, "TygerClaws"),
            Is.EqualTo(-NCFactionStandingSystem.AttackPenalty - NCFactionStandingSystem.KillPenalty));
    }

    [Test]
    [RunOnSide(Side.Server)]
    public void GangHostilityIsMutualAndEveryFactionMapsToNpcs()
    {
        var prototypes = Server.ResolveDependency<IPrototypeManager>();
        var npcFactions = Server.System<NpcFactionSystem>();
        var mapped = new HashSet<string>();
        foreach (var faction in prototypes.EnumeratePrototypes<NCFactionPrototype>())
        {
            Assert.That(faction.NpcFactions, Is.Not.Empty, faction.ID);
            mapped.UnionWith(faction.NpcFactions.Select(f => f.Id));
        }

        foreach (var faction in prototypes.EnumeratePrototypes<NpcFactionPrototype>().Where(f => mapped.Contains(f.ID)))
        {
            foreach (var enemy in faction.Hostile)
            {
                Assert.That(npcFactions.IsFactionHostile(enemy, faction.ID), Is.True,
                    $"{faction.ID} is hostile to {enemy} but not the other way round.");
            }
        }

        Assert.That(npcFactions.IsFactionHostile(Valentinos, SixthStreet), Is.True);
        Assert.That(npcFactions.IsFactionHostile(BiotechnicaSecurity, MilitechSecurity), Is.False);
    }
}

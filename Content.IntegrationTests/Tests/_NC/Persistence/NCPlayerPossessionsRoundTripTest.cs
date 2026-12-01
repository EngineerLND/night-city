// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.GameTicking;
using Content.Server.Preferences.Managers;
using Content.Server._NC.Persistence.RoundSnapshot;
using Content.Shared.CCVar;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._NC.Persistence;

/// <summary>
/// A character keeps what they carry across rounds: what is in their hands at the end of a round is in their hands
/// when they join the next one with the same character.
/// </summary>
[TestFixture]
[TestOf(typeof(NCPlayerPossessionsSnapshotSystem))]
public sealed class NCPlayerPossessionsRoundTripTest : GameTest
{
    private const string MapId = "NCVanillaJobSpawnTestMap";
    private const string CityMap = "NCALifeTest";
    private const string KeptName = "nc possessions test crowbar";

    public override PoolSettings PoolSettings => new()
    {
        DummyTicker = false,
        Connected = true,
        InLobby = true,
        Dirty = true,
    };

    [TestCase(MapId, null)]
    [TestCase(MapId, "NCPDOfficerGear")]
    [TestCase(MapId, "TraumaTeamOperativeGear")]
    [TestCase(MapId, "MilitechOperativeGear")]
    [TestCase(MapId, "BiotechnicaMedTechGear")]
    [TestCase(MapId, "NCMedicalDoctorGear")]
    [TestCase(MapId, "ZhirafaJanitorGear")]
    [TestCase(CityMap, null)]
    public async Task HeldItemSurvivesTheRoundBoundary(string map, string? gear)
    {
        var pair = Pair;
        var server = pair.Server;
        server.CfgMan.SetCVar(CCVars.GameMap, map);
        var ticker = server.System<GameTicker>();
        var userId = pair.Client.User!.Value;

        ticker.ToggleReadyAll(true);
        await server.WaitPost(() => ticker.StartRound());
        await pair.RunTicksSync(30);

        await server.WaitAssertion(() =>
        {
            Assert.That(server.ResolveDependency<IServerPreferencesManager>()
                .TryGetSelectedNCCharacterId(userId, out _), Is.True, "The player's character has no persistent id.");
            var body = server.PlayerMan.SessionsDict[userId].AttachedEntity;
            Assert.That(body, Is.Not.Null);
            if (gear != null)
            {
                // Dress the character in a real role's starting gear: ID, PDA, headset and the rest.
                var slots = server.System<Content.Server.Inventory.ServerInventorySystem>().GetSlotEnumerator(body.Value);
                var worn = new List<EntityUid>();
                while (slots.NextItem(out var wornItem))
                    worn.Add(wornItem);
                foreach (var old in worn)
                    server.EntMan.DeleteEntity(old);
                server.System<Content.Shared.Station.SharedStationSpawningSystem>().EquipStartingGear(body.Value,
                    (Robust.Shared.Prototypes.ProtoId<Content.Shared.Roles.StartingGearPrototype>) gear);
            }

            var item = server.EntMan.SpawnEntity("Crowbar", server.EntMan.GetComponent<TransformComponent>(body!.Value).Coordinates);
            server.System<MetaDataSystem>().SetEntityName(item, KeptName);
            var hands = server.System<SharedHandsSystem>();
            foreach (var held in hands.EnumerateHeld(body.Value).ToList())
                server.EntMan.DeleteEntity(held);
            Assert.That(hands.TryPickupAnyHand(body.Value, item), Is.True);
        });

        await server.WaitPost(() => ticker.RestartRound());
        await pair.RunTicksSync(30);

        await server.WaitAssertion(() =>
        {
            var coordinator = server.System<NCRoundSnapshotCoordinatorSystem>();
            Assert.That(coordinator.State, Is.EqualTo(NCRoundSnapshotCoordinatorState.Committed),
                $"The end-of-round snapshot did not commit: {coordinator.LastError}");
        });

        ticker.ToggleReadyAll(true);
        await server.WaitPost(() => ticker.StartRound());
        await pair.RunTicksSync(60);

        await server.WaitAssertion(() =>
        {
            Assert.That(server.System<NCRoundRestoreContextSystem>().Manifest, Is.Not.Null,
                "The new round found no committed snapshot to restore from.");
            var body = server.PlayerMan.SessionsDict[userId].AttachedEntity;
            Assert.That(body, Is.Not.Null);
            var held = server.System<SharedHandsSystem>().EnumerateHeld(body!.Value)
                .Select(uid => server.EntMan.GetComponent<MetaDataComponent>(uid).EntityName)
                .ToList();
            Assert.That(held, Does.Contain(KeptName), $"Held after rejoining: {string.Join(", ", held)}");
        });

        await server.WaitPost(() => ticker.RestartRound());
    }
}

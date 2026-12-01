// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.GameTicking;
using Content.Server._NC.Persistence.RoundSnapshot;
using Content.Shared._NC.Coordinates;
using Content.Shared._NC.Coordinates.Systems;
using Content.Shared.CCVar;
using Content.Shared.DeviceLinking;
using Content.Shared.Item;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.IntegrationTests.Tests._NC.Persistence;

/// <summary>
/// The city keeps its round state across a restart: furniture stays, a dropped item stays where it was left, and
/// buttons stay wired to the doors they open. Regression for a city save that failed on linked buttons and left
/// later rounds with nothing but floors and walls.
/// </summary>
[TestFixture]
[TestOf(typeof(NCCityMapDeltaSnapshotSystem))]
public sealed class NCCityMapDeltaRoundTripTest : GameTest
{
    private const string CityMap = "NCALifeTest";
    private const string DroppedItem = "Crowbar";
    private const string DroppedName = "nc city delta test crowbar";

    public override PoolSettings PoolSettings => new()
    {
        DummyTicker = false,
        Connected = false,
        InLobby = true,
        Dirty = true,
    };

    [Test]
    public async Task CityStateSurvivesRoundRestart()
    {
        var pair = Pair;
        var server = pair.Server;
        server.CfgMan.SetCVar(CCVars.GameMap, CityMap);
        var ticker = server.System<GameTicker>();
        var coordinates = server.System<NCMapCoordinatesSystem>();

        await server.WaitPost(() => ticker.StartRound());
        await pair.RunTicksSync(30);

        var firstCount = 0;
        NCMapCoordinates buttonPosition = default;
        var buttonLinks = 0;
        NCMapCoordinates dropPosition = default;
        await server.WaitAssertion(() =>
        {
            firstCount = CountEntities(server.EntMan);

            // A button wired to several devices is what broke the old root-by-root save.
            var query = server.EntMan.EntityQueryEnumerator<DeviceLinkSourceComponent>();
            while (query.MoveNext(out var uid, out var source))
            {
                if (source.LinkedPorts.Count < 2 || !coordinates.TryGetCoordinates(uid, out buttonPosition))
                    continue;
                buttonLinks = source.LinkedPorts.Count;
                break;
            }
            Assert.That(buttonLinks, Is.GreaterThanOrEqualTo(2), "The city map has no button wired to several devices.");

            // Drop the item on a free floor tile next to an existing loose item, so physics leaves it in place.
            var items = server.EntMan.EntityQueryEnumerator<ItemComponent, TransformComponent>();
            while (items.MoveNext(out var item, out _, out var xform))
            {
                if (xform.Anchored || !server.EntMan.HasComponent<MapGridComponent>(xform.ParentUid) ||
                    !coordinates.TryGetCoordinates(item, out dropPosition))
                {
                    continue;
                }
                break;
            }
            Assert.That(coordinates.TryResolve(dropPosition, out var mapPosition), Is.True);
            var dropped = server.EntMan.SpawnEntity(DroppedItem, mapPosition);
            server.System<MetaDataSystem>().SetEntityName(dropped, DroppedName);
        });

        await server.WaitPost(() => ticker.RestartRound());
        await pair.RunTicksSync(30);
        await server.WaitPost(() => ticker.StartRound());
        await pair.RunTicksSync(30);

        await server.WaitAssertion(() =>
        {
            var secondCount = CountEntities(server.EntMan);
            Assert.That(secondCount, Is.GreaterThan(firstCount * 0.9),
                $"The city lost its contents across the restart: {firstCount} -> {secondCount} entities.");

            var restored = FindNamed(server.EntMan, DroppedName);
            Assert.That(restored, Is.Not.Null, "An item left in the city did not survive the restart.");
            Assert.That(coordinates.TryGetCoordinates(restored!.Value, out var restoredPosition), Is.True);
            Assert.That(restoredPosition.NetworkId, Is.EqualTo(dropPosition.NetworkId));
            Assert.That(restoredPosition.Z, Is.EqualTo(dropPosition.Z));
            Assert.That((restoredPosition.Position - dropPosition.Position).Length(), Is.LessThan(1f),
                "The item came back somewhere else.");

            var relinked = false;
            var query = server.EntMan.EntityQueryEnumerator<DeviceLinkSourceComponent>();
            while (query.MoveNext(out var uid, out var source))
            {
                if (!coordinates.TryGetCoordinates(uid, out var position) || !SamePlace(position, buttonPosition))
                    continue;
                relinked |= source.LinkedPorts.Count == buttonLinks &&
                            source.LinkedPorts.Keys.All(server.EntMan.EntityExists);
            }
            Assert.That(relinked, Is.True, "The wired button lost its links across the restart.");
            Assert.That(server.EntMan.Count<NCCityMapDeltaRootComponent>(), Is.Zero,
                "Save markers must not stay on live entities.");
        });

        await server.WaitPost(() => ticker.RestartRound());
    }

    private static int CountEntities(IEntityManager entities)
    {
        var count = 0;
        var query = entities.AllEntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out _))
            count++;
        return count;
    }

    private static EntityUid? FindNamed(IEntityManager entities, string name)
    {
        var query = entities.AllEntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out var uid, out var meta))
        {
            if (meta.EntityName == name)
                return uid;
        }
        return null;
    }

    private static bool SamePlace(NCMapCoordinates a, NCMapCoordinates b) =>
        a.NetworkId == b.NetworkId && a.Z == b.Z && (a.Position - b.Position).Length() < 0.01f;
}

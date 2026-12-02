// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
using Content.Server.Database;
using Content.Shared.GameTicking;
using Content.Server.GameTicking.Events;
using Content.Server._NC.LivingCity.Time;
using Robust.Shared.Asynchronous;

namespace Content.Server._NC.Persistence.RoundSnapshot;

/// <summary>
/// Chooses one committed manifest per round, including later player-inventory restores. The choice is made when the
/// round starts, before the round-start players spawn, so their possessions, medical state and the city map all come
/// from the same snapshot. The world session start only selects if the round start did not.
/// </summary>
public sealed partial class NCRoundRestoreContextSystem : EntitySystem
{
    [Dependency] private IServerDbManager _database = default!;
    [Dependency] private ITaskManager _tasks = default!;
    [Dependency] private NCPersistenceModeSystem _mode = default!;
    public NCRoundSnapshotManifestData? Manifest { get; private set; }
    public bool SelectionFailed { get; private set; }
    private bool _selected;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundStartingEvent>(OnRoundStarting);
        SubscribeLocalEvent<NCActiveWorldSessionStartedEvent>(OnSessionStarted,
            before: [typeof(NCCityMapDeltaSnapshotSystem)]);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnRoundStarting(RoundStartingEvent args)
    {
        Select();
    }

    private void OnSessionStarted(NCActiveWorldSessionStartedEvent args)
    {
        if (!_selected)
            Select();
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        Manifest = null;
        SelectionFailed = false;
        _selected = false;
    }

    private void Select()
    {
        Manifest = null;
        SelectionFailed = false;
        _selected = true;

        // Without persistence the round starts from the mapper baseline and fresh characters.
        if (!_mode.Enabled)
            return;

        try
        {
            var task = _database.GetLatestCommittedNCRoundSnapshotAsync();
            _tasks.BlockWaitOnTask(task);
            Manifest = task.GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            SelectionFailed = true;
            Log.Error($"Could not select committed world snapshot: {exception}");
        }
    }
}

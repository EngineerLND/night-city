// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Threading.Tasks;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Server.Preferences.Managers;
using Content.Shared.GameTicking;
using Robust.Server.Player;
using Robust.Shared.Asynchronous;

namespace Content.Server._NC.Persistence;

[Flags]
public enum NCPersistenceWipeScope : byte
{
    None = 0,

    /// <summary>The stored city: the next round loads the mapper baseline.</summary>
    Map = 1 << 0,

    /// <summary>Every character and all it carried; players make new characters.</summary>
    Players = 1 << 1,

    All = Map | Players,
}

/// <summary>
/// Admin wipes of the persistent store. In the lobby a wipe happens at once; during a round it waits for the round to
/// end and runs after the round's snapshot is committed, before the next round starts.
/// </summary>
public sealed partial class NCPersistenceWipeSystem : EntitySystem
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IServerPreferencesManager _preferences = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private ITaskManager _tasks = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private NCPersistenceModeSystem _mode = default!;

    /// <summary>A wipe waiting for the running round to end.</summary>
    public NCPersistenceWipeScope Pending { get; private set; }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        if (Pending == NCPersistenceWipeScope.None)
            return;

        var scope = Pending;
        Pending = NCPersistenceWipeScope.None;
        Execute(scope);
    }

    /// <summary>
    /// Wipes <paramref name="scope"/> now when no round is running, else at the end of the running round.
    /// </summary>
    /// <returns>True when the wipe ran now, false when it was scheduled.</returns>
    public bool Wipe(NCPersistenceWipeScope scope)
    {
        if (_ticker.RunLevel == GameRunLevel.PreRoundLobby)
        {
            Execute(scope);
            return true;
        }

        Pending |= scope;
        return false;
    }

    /// <summary>Drops a scheduled wipe.</summary>
    public void Cancel()
    {
        Pending = NCPersistenceWipeScope.None;
    }

    private void Execute(NCPersistenceWipeScope scope)
    {
        // Between rounds nothing else waits on the store, and the next round must not start before it is clean.
        var task = WipeAsync(scope);
        _tasks.BlockWaitOnTask(task);
        task.GetAwaiter().GetResult();
        Log.Info($"Wiped the persistent store: {scope}.");

        _mode.RaiseReset();
        if ((scope & NCPersistenceWipeScope.Players) == 0)
            return;

        // Connected players get their new default character right away.
        foreach (var session in _players.Sessions)
        {
            _ = ReloadAsync(session.UserId);
        }
    }

    private async Task WipeAsync(NCPersistenceWipeScope scope)
    {
        if ((scope & NCPersistenceWipeScope.Map) != 0)
            await _db.WipeNCMapAsync();

        if ((scope & NCPersistenceWipeScope.Players) != 0)
            await _db.WipeNCPlayersAsync();
    }

    private async Task ReloadAsync(Robust.Shared.Network.NetUserId user)
    {
        try
        {
            await _preferences.ReloadNCPersistentCharactersAsync(user);
        }
        catch (Exception exception)
        {
            Log.Error($"Could not reload the characters of {user} after a wipe: {exception}");
        }
    }
}

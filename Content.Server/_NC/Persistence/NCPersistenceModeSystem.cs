// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Server._NC.Persistence.RoundSnapshot;
using Content.Server.GameTicking.Events;
using Content.Shared._NC.Configuration;
using Robust.Shared.Configuration;

namespace Content.Server._NC.Persistence;

/// <summary>
/// Whether this round carries characters and the city over from earlier rounds. The
/// <see cref="NCCVars.PersistenceEnabled"/> value is taken when the server starts and again as each round starts, before
/// anything is restored or anyone spawns, so a round never changes mode halfway and the round before it still saves in
/// its own mode. Off, systems neither read nor write their stored state: each round starts as if
/// nobody had played before, and the stored data stays as it was for when persistence is turned back on.
/// </summary>
public sealed partial class NCPersistenceModeSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;

    /// <summary>Whether this round reads and writes persistent state.</summary>
    public bool Enabled { get; private set; } = true;

    public override void Initialize()
    {
        base.Initialize();
        Enabled = _cfg.GetCVar(NCCVars.PersistenceEnabled);
        SubscribeLocalEvent<RoundStartingEvent>(OnRoundStarting, before: [typeof(NCRoundRestoreContextSystem)]);
    }

    private void OnRoundStarting(RoundStartingEvent args)
    {
        var was = Enabled;
        Enabled = _cfg.GetCVar(NCCVars.PersistenceEnabled);

        // Without persistence every round starts clean, so the caches kept between rounds go too; a switch either way
        // also drops whatever the other mode had cached.
        if (!Enabled || was != Enabled)
            RaiseReset();
    }

    /// <summary>Tells every system that keeps state between rounds to drop it and start over.</summary>
    public void RaiseReset()
    {
        RaiseLocalEvent(new NCPersistenceResetEvent(Enabled));
    }
}

/// <summary>
/// Raised when cached persistent state must be dropped: as a round starts with persistence off or switched on, and after
/// the stored data was wiped. Systems clear their caches and, when <see cref="Enabled"/>, load again from the store.
/// </summary>
public sealed class NCPersistenceResetEvent(bool enabled) : EntityEventArgs
{
    public readonly bool Enabled = enabled;
}

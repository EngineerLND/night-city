// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._NC.Vehicle.AV.Components;

/// <summary>
/// A portable anti-AV EMP emitter. Bolted down and switched on, it watches the sky on its own: an AV flying within
/// range is locked, the emitter charges and the pulse burns out every piece of electronics aboard, so the AV loses
/// its lift and falls. Each pulse spends the massive battery in its slot, which has to be swapped for a fresh one.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NCAVEmpEmitterComponent : Component
{
    /// <summary>Whether the emitter has been switched on and watches for AVs.</summary>
    [DataField, AutoNetworkedField]
    public bool Enabled;

    /// <summary>Whether a lock is charging the pulse right now.</summary>
    [DataField, AutoNetworkedField]
    public bool Charging;

    /// <summary>When the charging pulse goes off.</summary>
    [DataField, AutoNetworkedField]
    public TimeSpan ChargeEnd;

    /// <summary>Horizontal reach of the lock and the pulse, in tiles.</summary>
    [DataField]
    public float Range = 50f;

    /// <summary>How many Z-levels above its own the emitter reaches.</summary>
    [DataField]
    public int LevelsAbove = 4;

    /// <summary>Time from the lock to the pulse.</summary>
    [DataField]
    public TimeSpan ChargeTime = TimeSpan.FromSeconds(2.5);

    /// <summary>How often an armed emitter looks for an AV.</summary>
    [DataField]
    public TimeSpan ScanInterval = TimeSpan.FromSeconds(0.5);

    /// <summary>The item slot holding the massive battery.</summary>
    [DataField]
    public string BatterySlot = "battery";

    /// <summary>What the battery becomes once a pulse has drained it; it is thrown out of the slot.</summary>
    [DataField]
    public EntProtoId SpentBattery = "NCAVEmpBatterySpent";

    /// <summary>The expanding wave drawn at the emitter when it fires.</summary>
    [DataField]
    public EntProtoId Wave = "NCAVEmpWave";

    [DataField]
    public SoundSpecifier ToggleSound = new SoundPathSpecifier("/Audio/Machines/button.ogg");

    [DataField]
    public SoundSpecifier LockSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_emp_charge.ogg",
        AudioParams.Default.WithMaxDistance(20f));

    [DataField]
    public SoundSpecifier PulseSound = new SoundPathSpecifier("/Audio/_NC/Vehicle/AV/av_emp_pulse.ogg",
        AudioParams.Default.WithVolume(4f).WithMaxDistance(40f));

    [DataField]
    public SoundSpecifier EjectSound = new SoundPathSpecifier("/Audio/Weapons/Guns/MagOut/smg_magout.ogg");

    /// <summary>Server only: when an armed emitter next looks for an AV.</summary>
    [ViewVariables]
    public TimeSpan NextScan;
}

/// <summary>What the emitter's status lights show.</summary>
[Serializable, NetSerializable]
public enum NCAVEmpEmitterState : byte
{
    Off,
    NoBattery,
    Armed,
    Charging,
}

[Serializable, NetSerializable]
public enum NCAVEmpEmitterVisuals : byte
{
    State,
    Battery,
}

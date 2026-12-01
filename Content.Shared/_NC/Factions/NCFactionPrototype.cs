// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Shared._NC.Fixers;
using Content.Shared.Access;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._NC.Factions;

/// <summary>
/// A corporation or gang a character has a standing with. Its people on the street are the NPCs of
/// <see cref="NpcFactions"/>; who they fight among themselves comes from those NPC factions' hostile lists.
/// </summary>
[Prototype("ncFaction")]
public sealed partial class NCFactionPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>Order in the character window, lowest first.</summary>
    [DataField]
    public int Order;

    /// <summary>NPC factions whose members are this faction's people.</summary>
    [DataField(required: true)]
    public List<ProtoId<NpcFactionPrototype>> NpcFactions = new();

    /// <summary>Whoever carries an ID with one of these accesses is one of ours to the faction's guards.</summary>
    [DataField]
    public List<ProtoId<AccessLevelPrototype>> MemberAccess = new();

    /// <summary>Mission owners whose places belong to this faction: jobs against them cost standing.</summary>
    [DataField]
    public List<ProtoId<NCMissionOwnerPrototype>> Owners = new();

    /// <summary>Starting standing for everyone.</summary>
    [DataField]
    public int Default;

    /// <summary>Starting standing by the department of the character's job, instead of <see cref="Default"/>.</summary>
    [DataField]
    public Dictionary<ProtoId<DepartmentPrototype>, int> Departments = new();
}

/// <summary>How a faction's people treat someone, from their standing with it.</summary>
public enum NCFactionAttitude : byte
{
    Hostile,
    Wary,
    Neutral,
    Friendly,
    Ally,
}

public static class NCFactionStandingRules
{
    public const int Minimum = -100;
    public const int Maximum = 100;
    public const int AllyThreshold = 60;
    public const int FriendlyThreshold = 25;
    public const int WaryThreshold = -25;
    public const int HostileThreshold = -60;

    public static NCFactionAttitude Attitude(int standing)
    {
        return standing switch
        {
            >= AllyThreshold => NCFactionAttitude.Ally,
            >= FriendlyThreshold => NCFactionAttitude.Friendly,
            > WaryThreshold => NCFactionAttitude.Neutral,
            > HostileThreshold => NCFactionAttitude.Wary,
            _ => NCFactionAttitude.Hostile,
        };
    }

    public static string AttitudeLocId(NCFactionAttitude attitude)
    {
        return attitude switch
        {
            NCFactionAttitude.Ally => "nc-faction-attitude-ally",
            NCFactionAttitude.Friendly => "nc-faction-attitude-friendly",
            NCFactionAttitude.Neutral => "nc-faction-attitude-neutral",
            NCFactionAttitude.Wary => "nc-faction-attitude-wary",
            _ => "nc-faction-attitude-hostile",
        };
    }
}

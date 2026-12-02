// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using Content.Server._NC.Fixers;
using Content.Server._NC.LivingCity.Time;
using Content.Server._NC.Persistence;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Shared._NC.Factions;
using Content.Shared.Access.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._NC.Factions;

/// <summary>
/// Standings of characters with corporations and gangs. A standing is the starting value for the character's
/// department plus what they did to the faction; that part is saved per character after every change and fades
/// back toward zero as active world time passes. Carrying a member's ID makes the faction's guards treat anyone as
/// one of their own until their standing sinks to hostile.
/// </summary>
public sealed partial class NCFactionStandingSystem : EntitySystem
{
    /// <summary>How fast the change from the starting standing fades, in points per active world hour.</summary>
    public const float DecayPerHour = 4f;

    /// <summary>Share of a change that also lands on the faction's enemies (reversed) and friends.</summary>
    public const float RippleShare = 0.5f;

    private static readonly TimeSpan MirrorInterval = TimeSpan.FromSeconds(30);

    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private NCPersistenceModeSystem _persistence = default!;
    [Dependency] private IServerPreferencesManager _preferences = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private NCStreetReputationSystem _reputation = default!;
    [Dependency] private NCActiveWorldTimeSystem _worldTime = default!;
    [Dependency] private NpcFactionSystem _npcFactions = default!;
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMindSystem _minds = default!;

    private readonly Dictionary<string, NCFactionPrototype> _byNpcFaction = new();
    private readonly Dictionary<string, NCFactionPrototype> _byOwner = new();
    private readonly List<NCFactionPrototype> _factions = new();

    /// <summary>
    /// Changes per standing holder: a character profile id, or a negative entity id for a body without a character
    /// (kept for the round only).
    /// </summary>
    private readonly Dictionary<long, Dictionary<string, Change>> _changes = new();

    private TimeSpan _nextMirror;

    private struct Change
    {
        public float Value;
        public long Ticks;
    }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _changes.Clear());
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        InitializeActs();
        RebuildIndex();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_timing.CurTime < _nextMirror)
            return;

        // Fading and job changes move standings slowly; refresh the character windows now and then.
        _nextMirror = _timing.CurTime + MirrorInterval;
        var query = EntityQueryEnumerator<NCFactionStandingComponent>();
        while (query.MoveNext(out var uid, out _))
            Mirror(uid);
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<NCFactionPrototype>())
            RebuildIndex();
    }

    private void RebuildIndex()
    {
        _byNpcFaction.Clear();
        _byOwner.Clear();
        _factions.Clear();
        foreach (var faction in _prototypes.EnumeratePrototypes<NCFactionPrototype>().OrderBy(f => f.Order).ThenBy(f => f.ID))
        {
            _factions.Add(faction);
            foreach (var npc in faction.NpcFactions)
                _byNpcFaction.TryAdd(npc, faction);
            foreach (var owner in faction.Owners)
                _byOwner.TryAdd(owner, faction);
        }
    }

    private async void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        if (!_preferences.TryGetSelectedNCCharacterId(args.Player.UserId, out var characterId) || !characterId.IsValid)
            return;

        List<NCFactionStandingRecord> rows;
        try
        {
            // Without persistence the character starts from the default standings.
            rows = _persistence.Enabled ? await _db.GetNCFactionStandingsAsync(characterId.Value) : [];
        }
        catch (Exception exception)
        {
            Log.Error($"Unable to load the faction standings of profile {characterId.Value}: {exception}");
            return;
        }

        if (!_changes.ContainsKey(characterId.Value))
        {
            var changes = new Dictionary<string, Change>();
            foreach (var row in rows)
                changes[row.Faction] = new Change { Value = row.Value, Ticks = row.UpdatedTicks };
            _changes[characterId.Value] = changes;
        }

        if (!TerminatingOrDeleted(args.Mob))
        {
            EnsureComp<NCFactionStandingComponent>(args.Mob);
            Mirror(args.Mob);
        }
    }

    public IReadOnlyList<NCFactionPrototype> Factions => _factions;

    /// <summary>The faction an NPC works for, from its NPC factions.</summary>
    public bool TryGetFaction(EntityUid npc, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out NCFactionPrototype? faction)
    {
        faction = null;
        if (!TryComp<NpcFactionMemberComponent>(npc, out var member))
            return false;

        foreach (var npcFaction in member.Factions)
        {
            if (_byNpcFaction.TryGetValue(npcFaction, out faction))
                return true;
        }

        return false;
    }

    /// <summary>The faction that holds a mission owner's places.</summary>
    public bool TryGetOwnerFaction(string owner, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out NCFactionPrototype? faction)
    {
        return _byOwner.TryGetValue(owner, out faction);
    }

    /// <summary>Standing of someone with a faction, from -100 to 100.</summary>
    public int GetStanding(EntityUid user, ProtoId<NCFactionPrototype> faction)
    {
        if (!_prototypes.TryIndex(faction, out var proto))
            return 0;

        var change = TryGetHolder(user, out var holder) ? GetChange(holder, faction) : 0f;
        return Math.Clamp((int) MathF.Round(GetBaseline(user, proto) + change),
            NCFactionStandingRules.Minimum, NCFactionStandingRules.Maximum);
    }

    /// <summary>Whether someone carries an ID that makes them one of the faction's people.</summary>
    public bool IsMember(EntityUid user, NCFactionPrototype faction)
    {
        if (faction.MemberAccess.Count == 0)
            return false;

        var tags = _access.FindAccessTags(user);
        return faction.MemberAccess.Any(tags.Contains);
    }

    /// <summary>How the faction's people treat someone: their standing, and the faction's ID unless they are hostile.</summary>
    public NCFactionAttitude GetAttitude(EntityUid user, ProtoId<NCFactionPrototype> faction)
    {
        if (!_prototypes.TryIndex(faction, out var proto))
            return NCFactionAttitude.Neutral;

        var attitude = NCFactionStandingRules.Attitude(GetStanding(user, faction));
        if (attitude != NCFactionAttitude.Hostile && IsMember(user, proto))
            return NCFactionAttitude.Ally;

        return attitude;
    }

    /// <summary>
    /// Changes someone's standing with a faction. Part of the change lands on the faction's enemies, reversed, and
    /// on its friends.
    /// </summary>
    public void ChangeStanding(EntityUid user, ProtoId<NCFactionPrototype> faction, int amount, bool ripple = true)
    {
        if (amount == 0 || !TryGetHolder(user, out var holder))
            return;

        ChangeStanding(holder, faction, amount, ripple);
        Mirror(user);
    }

    /// <summary>Changes the standing of a character who may not be in the round.</summary>
    public void ChangeProfileStanding(int profileId, ProtoId<NCFactionPrototype> faction, int amount, bool ripple = true)
    {
        if (amount == 0)
            return;

        ChangeStanding(profileId, faction, amount, ripple);
        var minds = EntityQueryEnumerator<MindComponent>();
        while (minds.MoveNext(out var mindId, out var mind))
        {
            if (mind.OwnedEntity is { } body && _reputation.TryGetProfile(body, out var profile) && profile == profileId)
                Mirror(body);
        }
    }

    private void ChangeStanding(long holder, ProtoId<NCFactionPrototype> faction, int amount, bool ripple)
    {
        if (!_prototypes.TryIndex(faction, out var proto))
            return;

        Apply(holder, proto.ID, amount);
        if (!ripple)
            return;

        foreach (var other in _factions)
        {
            if (other.ID == proto.ID)
                continue;

            if (AreHostile(proto, other))
                Apply(holder, other.ID, -amount * RippleShare);
            else if (AreFriendly(proto, other))
                Apply(holder, other.ID, amount * RippleShare);
        }
    }

    public bool AreHostile(NCFactionPrototype a, NCFactionPrototype b)
    {
        return a.NpcFactions.Any(x => b.NpcFactions.Any(y => _npcFactions.IsFactionHostile(x, y)));
    }

    private bool AreFriendly(NCFactionPrototype a, NCFactionPrototype b)
    {
        return a.NpcFactions.Any(x => b.NpcFactions.Any(y => x != y && _npcFactions.IsFactionFriendly(x, y)));
    }

    private void Apply(long holder, string faction, float amount)
    {
        var now = Now();
        if (!_changes.TryGetValue(holder, out var changes))
            _changes[holder] = changes = new Dictionary<string, Change>();
        var value = Math.Clamp(GetChange(holder, faction) + amount,
            NCFactionStandingRules.Minimum * 2f, NCFactionStandingRules.Maximum * 2f);
        changes[faction] = new Change { Value = value, Ticks = now };
        if (holder > 0)
            Persist((int) holder, faction, (int) MathF.Round(value), now);
    }

    private float GetChange(long holder, string faction)
    {
        if (!_changes.TryGetValue(holder, out var changes) || !changes.TryGetValue(faction, out var change))
            return 0f;

        var hours = (float) TimeSpan.FromTicks(Math.Max(0, Now() - change.Ticks)).TotalHours;
        var faded = Math.Max(0f, Math.Abs(change.Value) - DecayPerHour * hours);
        return MathF.CopySign(faded, change.Value);
    }

    private long Now()
    {
        return _worldTime.TryGetCurrentTime(out _, out var time) ? time.Ticks : 0;
    }

    private int GetBaseline(EntityUid user, NCFactionPrototype faction)
    {
        if (faction.Departments.Count > 0 && _minds.TryGetMind(user, out var mindId, out _) &&
            _jobs.MindTryGetJobId(mindId, out var job) && job != null)
        {
            foreach (var (department, value) in faction.Departments)
            {
                if (_prototypes.TryIndex(department, out var proto) && proto.Roles.Contains(job.Value))
                    return value;
            }
        }

        return faction.Default;
    }

    private bool TryGetHolder(EntityUid user, out long holder)
    {
        if (_reputation.TryGetProfile(user, out var profile))
        {
            holder = profile;
            return true;
        }

        holder = -(long) user.Id;
        return HasComp<NpcFactionMemberComponent>(user) || HasComp<NCFactionStandingComponent>(user);
    }

    /// <summary>Shows the standings in the owner's character window.</summary>
    private void Mirror(EntityUid body)
    {
        if (TerminatingOrDeleted(body))
            return;

        var mirror = EnsureComp<NCFactionStandingComponent>(body);
        var changed = false;
        foreach (var faction in _factions)
        {
            var value = GetStanding(body, faction.ID);
            if (mirror.Standings.TryGetValue(faction.ID, out var old) && old == value)
                continue;

            mirror.Standings[faction.ID] = value;
            changed = true;
        }

        if (changed)
            Dirty(body, mirror);
    }

    private async void Persist(int profileId, string faction, int value, long ticks)
    {
        if (!_persistence.Enabled)
            return;

        try
        {
            await _db.SetNCFactionStandingAsync(profileId, faction, value, ticks);
        }
        catch (Exception exception)
        {
            Log.Error($"Unable to save the {faction} standing of profile {profileId}: {exception}");
        }
    }
}

// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using System.Diagnostics.CodeAnalysis;
using Content.Server._NC.Combat.Guns;
using Content.Shared.GameTicking;
using Content.Shared.Roles.Jobs;
using Content.Shared.Mind;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Containers;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._NC.Forensics;

/// <summary>
/// Ballistics for detectives. Every gun gets a serial number, every casing it ejects carries the marks of that gun,
/// and a forensic scanner reads both: scan a casing at a scene, scan a gun later, and the scanner says whether
/// they match. Guns bought legally or issued with a job are registered to their owner, so a serial found at a scene
/// can be looked up in the NCPD records.
/// </summary>
public sealed partial class NCBallisticsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private SharedJobSystem _jobs = default!;

    private const string SerialLetters = "ABCDEFGHJKLMNPRSTUVWXYZ";

    /// <summary>
    /// The round's weapon register by normalised serial. It outlives the guns: a serial read off a casing still
    /// names the holder after the gun itself is gone.
    /// </summary>
    private readonly Dictionary<string, NCWeaponRegistration> _register = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NCGunFiredEvent>(OnGunFired);
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<NCSpentCasingComponent, NCForensicFindingsEvent>(OnCasingScanned);
        SubscribeLocalEvent<GunComponent, NCForensicFindingsEvent>(OnGunScanned);
        SubscribeLocalEvent<NCPresetBallisticsComponent, MapInitEvent>(OnPresetMapInit);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _register.Clear());
    }

    /// <summary>The gun's serial number, given now if it has none.</summary>
    public Entity<NCWeaponSerialComponent> EnsureSerial(EntityUid gun)
    {
        var serial = EnsureComp<NCWeaponSerialComponent>(gun);
        if (string.IsNullOrEmpty(serial.Serial))
            serial.Serial = NewSerial();
        return (gun, serial);
    }

    /// <summary>Registers a gun to a person. False when the thing is not a gun.</summary>
    public bool TryRegister(EntityUid gun, string holder, string issuer)
    {
        if (!HasComp<GunComponent>(gun))
            return false;

        var serial = EnsureSerial(gun);
        serial.Comp.RegisteredTo = holder;
        serial.Comp.RegisteredBy = issuer;
        Record(serial.Comp.Serial, Name(gun), holder, issuer);
        return true;
    }

    /// <summary>The register entry for a serial, ignoring case and spaces; kept even after the gun is gone.</summary>
    public bool TryGetRegistration(string query, [NotNullWhen(true)] out NCWeaponRegistration? registration)
    {
        return _register.TryGetValue(Normalize(query), out registration);
    }

    private void Record(string serial, string weapon, string holder, string issuer)
    {
        _register[Normalize(serial)] = new NCWeaponRegistration(serial, weapon, holder, issuer);
    }

    /// <summary>
    /// Story evidence: a gun or a casing with a set serial, and the register entry the serial leads to even
    /// though no such gun is anywhere in the city.
    /// </summary>
    private void OnPresetMapInit(Entity<NCPresetBallisticsComponent> ent, ref MapInitEvent args)
    {
        var preset = ent.Comp;
        if (HasComp<GunComponent>(ent))
            EnsureComp<NCWeaponSerialComponent>(ent).Serial = preset.Serial;
        else if (HasComp<CartridgeAmmoComponent>(ent))
        {
            var casing = EnsureComp<NCSpentCasingComponent>(ent);
            casing.Serial = preset.Serial;
            casing.FiredAt = _timing.CurTime - preset.FiredAgo;
        }

        if (preset.Holder is not { } holder)
            return;

        var weapon = preset.Weapon is { } weaponName ? Loc.GetString(weaponName) : Name(ent);
        var issuer = preset.Issuer is { } issuerName ? Loc.GetString(issuerName) : string.Empty;
        if (TryComp<NCWeaponSerialComponent>(ent, out var serial))
        {
            serial.RegisteredTo = Loc.GetString(holder);
            serial.RegisteredBy = issuer;
        }

        Record(preset.Serial, weapon, Loc.GetString(holder), issuer);
    }

    /// <summary>Finds the gun with this serial number, ignoring case and spaces.</summary>
    public bool TryFindBySerial(string query, [NotNullWhen(true)] out Entity<NCWeaponSerialComponent>? gun)
    {
        gun = null;
        var wanted = Normalize(query);
        if (wanted.Length < 4)
            return false;

        var guns = EntityQueryEnumerator<NCWeaponSerialComponent>();
        while (guns.MoveNext(out var uid, out var serial))
        {
            if (Normalize(serial.Serial) == wanted)
            {
                gun = (uid, serial);
                return true;
            }
        }

        return false;
    }

    private static string Normalize(string value) =>
        value.Replace(" ", string.Empty).Replace("-", string.Empty).ToUpperInvariant();

    private string NewSerial()
    {
        var letters = new string(new[]
        {
            SerialLetters[_random.Next(SerialLetters.Length)],
            SerialLetters[_random.Next(SerialLetters.Length)],
        });
        return $"{letters}-{_random.Next(1000, 10000)}-{SerialLetters[_random.Next(SerialLetters.Length)]}";
    }

    private void OnGunFired(NCGunFiredEvent args)
    {
        var serial = EnsureSerial(args.Gun).Comp.Serial;
        foreach (var (uid, _) in args.Ammo)
        {
            // Only a cartridge leaves a casing behind; hitscan and caseless rounds take their marks with them.
            if (uid is not { } round || !HasComp<CartridgeAmmoComponent>(round) || HasComp<NCSpentCasingComponent>(round))
                continue;

            var casing = AddComp<NCSpentCasingComponent>(round);
            casing.Serial = serial;
            casing.FiredAt = _timing.CurTime;
        }
    }

    /// <summary>The guns a person enters the round with are issued with the job and registered to them.</summary>
    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        var holder = Name(args.Mob);
        var issuer = args.JobId != null && _minds.TryGetMind(args.Mob, out var mindId, out _) &&
                     _jobs.MindTryGetJobName(mindId, out var jobName)
            ? jobName
            : Loc.GetString("nc-ballistics-issuer-personal");
        RegisterCarried(args.Mob, holder, issuer);
    }

    private void RegisterCarried(EntityUid holder, string name, string issuer)
    {
        if (!TryComp<ContainerManagerComponent>(holder, out var manager))
            return;

        foreach (var container in _containers.GetAllContainers(holder, manager))
        {
            foreach (var item in container.ContainedEntities)
            {
                TryRegister(item, name, issuer);
                RegisterCarried(item, name, issuer);
            }
        }
    }

    private void OnCasingScanned(Entity<NCSpentCasingComponent> ent, ref NCForensicFindingsEvent args)
    {
        if (string.IsNullOrEmpty(ent.Comp.Serial))
            return;

        args.Lines.Add(Loc.GetString("nc-ballistics-casing", ("serial", ent.Comp.Serial),
            ("minutes", MinutesAgo(ent.Comp.FiredAt))));
        EnsureComp<NCBallisticMemoryComponent>(args.Scanner).CasingSerials.Add(ent.Comp.Serial);
    }

    private void OnGunScanned(Entity<GunComponent> ent, ref NCForensicFindingsEvent args)
    {
        var serial = EnsureSerial(ent).Comp;
        args.Lines.Add(Loc.GetString("nc-ballistics-serial", ("serial", serial.Serial)));
        args.Lines.Add(serial.RegisteredTo is { } holder
            ? Loc.GetString("nc-ballistics-registered", ("holder", holder), ("issuer", serial.RegisteredBy ?? string.Empty))
            : Loc.GetString("nc-ballistics-unregistered"));

        if (TryComp<NCBallisticMemoryComponent>(args.Scanner, out var memory) &&
            memory.CasingSerials.Contains(serial.Serial))
        {
            args.Lines.Add(Loc.GetString("nc-ballistics-match"));
        }
    }

    private int MinutesAgo(TimeSpan at) => Math.Max(0, (int) (_timing.CurTime - at).TotalMinutes);
}

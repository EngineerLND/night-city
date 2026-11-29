// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

using Content.Shared.Hands.EntitySystems;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._NC.Medical.Pharmacology;

/// <summary>
/// Applies <see cref="NCDrugEnhancementComponent"/> to movement, melee and guns. Shared so the client predicts the
/// same speed and aim the server uses.
/// </summary>
public sealed partial class NCDrugEnhancementSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedGunSystem _guns = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public const float MinimumSpeed = 0.5f;
    public const float MaximumSpeed = 1.35f;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NCDrugEnhancementComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<NCDrugEnhancementComponent, NCGetUserMeleeDamageMultiplierEvent>(OnMeleeDamage);
        SubscribeLocalEvent<NCDrugEnhancementComponent, NCGetUserMeleeAttackRateMultiplierEvent>(OnMeleeRate);
        SubscribeLocalEvent<NCDrugEnhancementComponent, AfterAutoHandleStateEvent>(OnState);
    }

    private void OnRefreshSpeed(Entity<NCDrugEnhancementComponent> entity, ref RefreshMovementSpeedModifiersEvent args)
    {
        var speed = Math.Clamp(entity.Comp.MovementSpeed, MinimumSpeed, MaximumSpeed);
        if (!MathHelper.CloseTo(speed, 1f))
            args.ModifySpeed(speed, speed);
    }

    private void OnMeleeDamage(Entity<NCDrugEnhancementComponent> entity, ref NCGetUserMeleeDamageMultiplierEvent args)
    {
        args.Multiplier *= Math.Clamp(entity.Comp.MeleeDamage, 0.5f, 1.6f);
    }

    private void OnMeleeRate(Entity<NCDrugEnhancementComponent> entity, ref NCGetUserMeleeAttackRateMultiplierEvent args)
    {
        args.Multiplier *= Math.Clamp(entity.Comp.MeleeAttackRate, 0.5f, 1.5f);
    }

    private void OnState(Entity<NCDrugEnhancementComponent> entity, ref AfterAutoHandleStateEvent args)
    {
        Refresh(entity.Owner);
    }

    /// <summary>Sets the fight effects of a body and refreshes what depends on them. False when nothing changed.</summary>
    public bool TrySet(
        EntityUid body,
        float movementSpeed,
        float meleeDamage,
        float meleeAttackRate,
        float gunSpread,
        float fireRate,
        float staggerResistance,
        float incomingTrauma)
    {
        var neutral = MathHelper.CloseTo(movementSpeed, 1f) && MathHelper.CloseTo(meleeDamage, 1f) &&
                      MathHelper.CloseTo(meleeAttackRate, 1f) && MathHelper.CloseTo(gunSpread, 1f) &&
                      MathHelper.CloseTo(fireRate, 1f) && staggerResistance <= 0.0001f &&
                      MathHelper.CloseTo(incomingTrauma, 1f);
        if (!TryComp<NCDrugEnhancementComponent>(body, out var enhancement))
        {
            if (neutral)
                return false;
            enhancement = AddComp<NCDrugEnhancementComponent>(body);
        }

        if (Same(enhancement.MovementSpeed, movementSpeed) && Same(enhancement.MeleeDamage, meleeDamage) &&
            Same(enhancement.MeleeAttackRate, meleeAttackRate) && Same(enhancement.GunSpread, gunSpread) &&
            Same(enhancement.FireRate, fireRate) && Same(enhancement.StaggerResistance, staggerResistance) &&
            Same(enhancement.IncomingTrauma, incomingTrauma))
        {
            return false;
        }

        enhancement.MovementSpeed = movementSpeed;
        enhancement.MeleeDamage = meleeDamage;
        enhancement.MeleeAttackRate = meleeAttackRate;
        enhancement.GunSpread = gunSpread;
        enhancement.FireRate = fireRate;
        enhancement.StaggerResistance = staggerResistance;
        enhancement.IncomingTrauma = incomingTrauma;
        Dirty(body, enhancement);
        Refresh(body);
        return true;
    }

    public float GetStaggerResistance(EntityUid body) =>
        TryComp<NCDrugEnhancementComponent>(body, out var enhancement)
            ? Math.Clamp(enhancement.StaggerResistance, 0f, 0.9f)
            : 0f;

    public float GetIncomingTraumaMultiplier(EntityUid body) =>
        TryComp<NCDrugEnhancementComponent>(body, out var enhancement)
            ? Math.Clamp(enhancement.IncomingTrauma, 0.5f, 1f)
            : 1f;

    /// <summary>Spread and fire-rate multipliers for a gun held by this body.</summary>
    public (float Spread, float FireRate) GetAim(EntityUid holder) =>
        TryComp<NCDrugEnhancementComponent>(holder, out var enhancement)
            ? (Math.Clamp(enhancement.GunSpread, 0.4f, 2f), Math.Clamp(enhancement.FireRate, 0.5f, 1.5f))
            : (1f, 1f);

    private void Refresh(EntityUid body)
    {
        _movement.RefreshMovementSpeedModifiers(body);
        foreach (var held in _hands.EnumerateHeld(body))
        {
            if (TryComp<GunComponent>(held, out var gun))
                _guns.RefreshModifiers((held, gun));
        }
    }

    private static bool Same(float a, float b) => MathF.Abs(a - b) < 0.0005f;
}

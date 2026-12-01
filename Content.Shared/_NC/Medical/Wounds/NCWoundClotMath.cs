// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

namespace Content.Shared._NC.Medical.Wounds;

/// <summary>Pure natural clotting math shared with content tests.</summary>
public static class NCWoundClotMath
{
    /// <summary>
    /// Moves a clot share toward its maximum: half the remaining gap closes every half-life (scaled by
    /// <paramref name="speed"/>), after <paramref name="loss"/> has been knocked off. Kinds that cannot clot
    /// (no half-life) only lose clot.
    /// </summary>
    public static float Advance(float clot, float maximum, float halfLifeSeconds, float seconds, float speed, float loss)
    {
        maximum = float.IsFinite(maximum) ? Math.Clamp(maximum, 0f, 1f) : 0f;
        clot = float.IsFinite(clot) ? Math.Clamp(clot, 0f, 1f) : 0f;
        if (float.IsFinite(loss) && loss > 0f)
            clot = MathF.Max(0f, clot - loss);

        if (clot < maximum && float.IsFinite(halfLifeSeconds) && halfLifeSeconds > 0f &&
            float.IsFinite(seconds) && seconds > 0f && float.IsFinite(speed) && speed > 0f)
        {
            clot += (maximum - clot) * (1f - MathF.Pow(2f, -seconds * speed / halfLifeSeconds));
        }

        return Math.Clamp(clot, 0f, MathF.Max(maximum, clot));
    }

    /// <summary>Clotting speed from the drugs' bleeding multiplier: a drug that halves bleeding doubles it.</summary>
    public static float Speed(float bleedingMultiplier, float minimum, float maximum)
    {
        if (!float.IsFinite(bleedingMultiplier) || bleedingMultiplier <= 0f)
            return MathF.Max(0f, maximum);
        return Math.Clamp(1f / bleedingMultiplier, MathF.Min(minimum, maximum), maximum);
    }
}

// SPDX-FileCopyrightText: 2026 Astro
// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0
// SPDX-FileComment: Community Funding Additional Permission applies; see COMMUNITY-FUNDING-PERMISSION.md.

namespace Content.Shared._NC.Medical.Physiology;

/// <summary>
/// Heart rate and blood pressure in numbers. The circulation model works in fractions (perfusion, cardiac output);
/// these rules turn them, with pain, shock and what the compounds push, into the beats per minute and mmHg a medic
/// reads on a scanner. A heart pushed too fast fibrillates; one pushed too slow pumps too little.
/// </summary>
public static class NCHeartRateMath
{
    public const float RestingHeartRate = 72f;
    public const float RestingSystolic = 118f;
    public const float DiastolicRatio = 0.64f;
    public const float MinimumHeartRate = 20f;
    public const float MaximumHeartRate = 300f;

    /// <summary>Rhythm instability from compounds, above stability, at which the heart fibrillates.</summary>
    public const float DrugArrestInstability = 0.9f;

    /// <summary>Heart rate from 110 up is tachycardia, from 50 down bradycardia.</summary>
    public const float TachycardiaRate = 110f;
    public const float BradycardiaRate = 50f;

    /// <summary>From 160 mmHg systolic the pressure is high.</summary>
    public const float HypertensiveSystolic = 160f;

    /// <summary>
    /// Share of the cardiac output a compound-slowed heart still delivers. Down to 45 bpm the heart compensates;
    /// below it every lost beat is lost output, until nothing moves at 15 bpm.
    /// </summary>
    public static float BradycardiaOutputFactor(float heartRateDelta)
    {
        var rate = RestingHeartRate + heartRateDelta;
        if (!float.IsFinite(rate) || rate >= 45f)
            return 1f;

        return Math.Clamp((rate - 15f) / 30f, 0f, 1f);
    }

    /// <summary>
    /// Rhythm instability caused by a compound-driven rate. Nothing up to 170 bpm; it reaches the arrest threshold
    /// a little below 270 bpm.
    /// </summary>
    public static float TachycardiaInstability(float heartRateDelta)
    {
        var rate = RestingHeartRate + heartRateDelta;
        if (!float.IsFinite(rate) || rate <= 170f)
            return 0f;

        return Math.Clamp((rate - 170f) / 110f, 0f, 1f);
    }

    /// <summary>
    /// Derives heart rate and blood pressure for a living circulation. A heart in arrest has neither.
    /// </summary>
    /// <param name="perfusion">Tissue perfusion, 0 to 1.</param>
    /// <param name="cardiacOutput">Cardiac output multiplier; above 1 when a compound drives the heart.</param>
    /// <param name="shock">Shock, 0 to 1.</param>
    /// <param name="pain">Pain as a share of the worst pain, 0 to 1.</param>
    /// <param name="heartRateDelta">Beats per minute the compounds add or take away.</param>
    /// <param name="pressureDelta">Systolic mmHg the compounds add or take away.</param>
    public static (float HeartRate, float Systolic, float Diastolic) Resolve(
        bool arrest,
        float perfusion,
        float cardiacOutput,
        float shock,
        float pain,
        float heartRateDelta,
        float pressureDelta)
    {
        if (arrest || !float.IsFinite(perfusion) || perfusion <= 0f)
            return (0f, 0f, 0f);

        perfusion = Math.Clamp(perfusion, 0f, 1f);
        shock = Math.Clamp(float.IsFinite(shock) ? shock : 0f, 0f, 1f);
        pain = Math.Clamp(float.IsFinite(pain) ? pain : 0f, 0f, 1f);
        cardiacOutput = Math.Clamp(float.IsFinite(cardiacOutput) ? cardiacOutput : 1f, 0f, 1.6f);

        // A failing circulation speeds the heart up to keep the pressure, as does pain.
        var heartRate = RestingHeartRate +
                        95f * (1f - perfusion) +
                        25f * pain +
                        20f * shock +
                        (float.IsFinite(heartRateDelta) ? heartRateDelta : 0f);
        heartRate = Math.Clamp(heartRate, MinimumHeartRate, MaximumHeartRate);

        var systolic = RestingSystolic * MathF.Pow(perfusion, 0.7f) * MathF.Pow(MathF.Max(cardiacOutput, 0.05f), 0.35f) -
                       15f * shock +
                       (float.IsFinite(pressureDelta) ? pressureDelta : 0f);
        systolic = Math.Clamp(systolic, 0f, 260f);
        return (heartRate, systolic, systolic * DiastolicRatio);
    }
}

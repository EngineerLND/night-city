// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using Content.Shared._NC.Vehicle.AV.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Components;

namespace Content.Server._NC.Vehicle.AV.Systems;

/// <summary>
/// Engine sound of AVs: the fans spool up on take-off into a hover loop that swells with speed and climbing, and
/// wind down with a touchdown thump on landing.
/// </summary>
public sealed partial class NCAVSystem
{
    private static readonly TimeSpan AudioInterval = TimeSpan.FromSeconds(0.2);

    [Dependency] private SharedAudioSystem _audio = default!;

    private readonly Dictionary<EntityUid, (EntityUid? Loop, bool Airborne)> _engineSound = new();
    private TimeSpan _nextAudio;

    private void UpdateAudio()
    {
        if (_motionTiming.CurTime < _nextAudio)
            return;

        _nextAudio = _motionTiming.CurTime + AudioInterval;
        foreach (var uid in _avs)
        {
            if (!TryComp<NCAVComponent>(uid, out var av))
                continue;

            var state = _engineSound.GetValueOrDefault(uid);
            if (av.Airborne && !state.Airborne)
            {
                _audio.PlayPvs(av.SpoolUpSound, uid);
                state.Loop = _audio.PlayPvs(av.HoverSound, uid)?.Entity;
            }
            else if (!av.Airborne && state.Airborne)
            {
                StopEngineLoop(state.Loop);
                state.Loop = null;
                _audio.PlayPvs(av.SpoolDownSound, uid);
                _audio.PlayPvs(av.TouchdownSound, uid);
            }

            state.Airborne = av.Airborne;
            if (state.Loop is { } loop && !TerminatingOrDeleted(loop))
            {
                var speed = _physicsQuery.TryComp(uid, out PhysicsComponent? body) ? body.LinearVelocity.Length() : 0f;
                var load = Math.Clamp(speed / Math.Max(av.MaxPlanarSpeed, 0.01f), 0f, 1f) * 0.6f +
                           Math.Clamp(Math.Abs(av.VerticalVelocity) / Math.Max(av.MaxVerticalSpeed, 0.01f), 0f, 1f) * 0.4f;
                _audio.SetVolume(loop, av.HoverSound.Params.Volume + load * 5f);
            }

            _engineSound[uid] = state;
        }

        // AVs that left the world take their engine sound with them.
        foreach (var uid in _engineSound.Keys.ToList())
        {
            if (_avs.Contains(uid))
                continue;

            StopEngineLoop(_engineSound[uid].Loop);
            _engineSound.Remove(uid);
        }
    }

    private void StopEngineLoop(EntityUid? loop)
    {
        if (loop is { } audio && !TerminatingOrDeleted(audio))
            _audio.Stop(audio);
    }
}

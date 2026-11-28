using System.Collections.Generic;
using HyperRTS.Presentation.Effects.Rig;
using HyperRTS.Simulation.Cues;
using UnityEngine;

namespace HyperRTS.Presentation.Effects.Streams;

/// <summary>
/// The tracers in flight: each streams its rig from the muzzle to where its round landed at the rig's
/// <see cref="EffectRig.tracerSpeed"/>, then stops. Only a weapon with a tracer rig ever adds one.
/// </summary>
public sealed class TracerFlights(EffectPool pool)
{
    private readonly List<Flight> _flying = [];
    private readonly Stack<StreamState> _idle = new();
    private uint _launched;

    /// <summary>Starts the cue's tracer on the prefab's rig; nothing when there is no rig or the muzzle is out of its range.</summary>
    public void Launch(GameObject prefab, in CueEvent cue)
    {
        var rig = pool.Get(prefab);
        if (rig == null || !pool.InRange(rig, cue.Position))
        {
            return;
        }

        var state = _idle.Count > 0 ? _idle.Pop() : new StreamState();
        state.Key = _launched++;
        state.Use(rig);
        state.From = state.To = cue.Position;
        _flying.Add(new Flight(state, cue.Position, cue.Direction, cue.Radius, rig.tracerSpeed));
    }

    /// <summary>Moves every tracer on by <paramref name="deltaTime"/>, streaming the stretch it flew.</summary>
    public void Advance(float deltaTime)
    {
        for (var i = _flying.Count - 1; i >= 0; i--)
        {
            var flight = _flying[i];
            var done = flight.Advance(deltaTime);
            if (!done)
            {
                _flying[i] = flight;
                continue;
            }

            flight.State.Stop();
            _idle.Push(flight.State);
            _flying.RemoveAt(i);
        }
    }

    /// <summary>Stops every tracer, for when the system stops updating.</summary>
    public void Clear()
    {
        foreach (var flight in _flying)
        {
            flight.State.Stop();
            _idle.Push(flight.State);
        }

        _flying.Clear();
    }

    private struct Flight(StreamState state, Vector3 start, Vector3 direction, float length, float speed)
    {
        public readonly StreamState State = state;
        private float _flown;

        /// <summary>Streams the stretch flown this frame; true once the tracer has reached the end of its shot.</summary>
        public bool Advance(float deltaTime)
        {
            State.From = start + direction * _flown;
            _flown = Mathf.Min(_flown + speed * deltaTime, length);
            State.To = start + direction * _flown;
            State.Emit(EffectPose.Facing(direction), deltaTime, 1f);
            return _flown >= length;
        }
    }
}

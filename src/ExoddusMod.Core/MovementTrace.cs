using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    [Flags]
    public enum MovementEvent { None = 0, Start = 1, Input = 2, State = 4, Takeoff = 8, Landing = 16, Sample = 32, Discontinuity = 64, SlowFrame = 128 }
    public readonly record struct MovementFrame(double Time, Vector3 Position, int State, bool Grounded,
        bool JumpHeld, bool JumpPressed, float GameDelta, float RealDelta);

    /// <summary>Read-only trace decisions. Teleports and pauses must not count as jump travel.</summary>
    public sealed class MovementTrace
    {
        private MovementFrame _last;
        private bool _ready, _airborne;
        private double _lastOutput, _lastSlowFrame, _takeoffAt;
        private Vector3 _takeoff;
        public Vector3 Velocity { get; private set; }
        public float Height { get; private set; }
        public float Distance { get; private set; }
        public double AirSeconds { get; private set; }

        public void Reset() { _ready = false; _airborne = false; Velocity = Vector3.Zero; Height = Distance = 0f; AirSeconds = 0; }
        public MovementEvent Step(MovementFrame frame)
        {
            var flags = MovementEvent.None;
            if (!_ready)
            {
                _ready = true; _last = frame; _lastOutput = frame.Time; _lastSlowFrame = frame.Time;
                _airborne = false;
                return MovementEvent.Start;
            }
            var delta = frame.Position - _last.Position;
            if (frame.Time <= _last.Time || delta.Length() > Math.Max(8f, frame.GameDelta * 80f))
            {
                Reset(); Step(frame);
                return MovementEvent.Discontinuity;
            }
            Velocity = frame.GameDelta > 0.000001f ? delta / frame.GameDelta : Vector3.Zero;
            if (frame.JumpPressed || frame.JumpHeld != _last.JumpHeld) flags |= MovementEvent.Input;
            if (frame.State != _last.State) flags |= MovementEvent.State;
            if (_last.Grounded && !frame.Grounded)
            {
                _airborne = true; _takeoff = _last.Position; _takeoffAt = _last.Time;
                Height = Distance = 0f; AirSeconds = 0;
                flags |= MovementEvent.Takeoff;
            }
            if (_airborne)
            {
                Height = Math.Max(Height, frame.Position.Y - _takeoff.Y);
                var horizontal = frame.Position - _takeoff; horizontal.Y = 0f;
                Distance = horizontal.Length(); AirSeconds = frame.Time - _takeoffAt;
                if (frame.Grounded) { flags |= MovementEvent.Landing; _airborne = false; }
            }
            if (frame.RealDelta >= 0.1f && frame.Time - _lastSlowFrame >= 1.0)
            { flags |= MovementEvent.SlowFrame; _lastSlowFrame = frame.Time; }
            var moving = delta.LengthSquared() > 0.000001f;
            if (frame.Time - _lastOutput >= (frame.Grounded ? 0.5 : 0.15) && (moving || !frame.Grounded))
                flags |= MovementEvent.Sample;
            _last = frame;
            if (flags != MovementEvent.None) _lastOutput = frame.Time;
            return flags;
        }
    }
}

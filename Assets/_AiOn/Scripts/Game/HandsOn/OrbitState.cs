// 손으로 익히기 (hands-on benches): the orbit camera's rules, as in a modelling viewport. The camera sits on a sphere round
// a centre: yaw (degrees round the up axis; 0 looks at the object's front from +z, 90 from +x), pitch (degrees above the
// horizon) and distance (metres). A drag turns it, a release lets it coast and settle (inertia), the wheel zooms towards
// a target distance, and a view button eases to a preset (front, side, back, top) by the shortest way round. Pitch and
// distance are clamped, so the view never goes under the floor, over the top or through the object. With reduce motion
// nothing coasts or eases: every change is a cut. Pure (no UnityEngine): HandsOnStudio turns it into a camera.
using System;

namespace AiOn.Game.HandsOn
{
    /// <summary>A named framing: where the camera sits (degrees, metres).</summary>
    public readonly struct OrbitView
    {
        public readonly string Id;
        public readonly double Yaw, Pitch, Distance;
        public OrbitView(string id, double yaw, double pitch, double distance) { Id = id; Yaw = yaw; Pitch = pitch; Distance = distance; }
    }

    public sealed class OrbitState
    {
        /// <summary>Degrees turned per pixel dragged (at the 1080-high reference; the view scales the pixels).</summary>
        public const double DegPerPixel = 0.28;
        /// <summary>The fling: how fast it dies (1/s), its top speed and the speed under which it stops (deg/s).</summary>
        public const double Friction = 5.5, MaxFling = 420, StopSpeed = 2.5;
        /// <summary>One wheel notch multiplies the distance by this; the distance then approaches its target at ZoomRate (1/s).</summary>
        public const double ZoomStep = 0.86, ZoomRate = 14;
        /// <summary>Pitch of the level views and of the top view (degrees).</summary>
        public const double LevelPitch = 8, TopPitch = 82;

        public const string Front = "front", Side = "side", Back = "back", Top = "top", Free = "free";

        public double Yaw, Pitch, Distance;
        public double CenterX, CenterY, CenterZ;
        public double MinPitch = -8, MaxPitch = 84, MinDistance = 0.3, MaxDistance = 2.6;
        /// <summary>Cuts instead of eases, and no coasting after a drag.</summary>
        public bool ReduceMotion;

        double _yawVel, _pitchVel, _zoomTo;
        bool _dragging, _going;
        double _goT, _goDur, _fromYaw, _fromPitch, _fromDist, _toYaw, _toPitch, _toDist;
        double _fromX, _fromY, _fromZ, _toX, _toY, _toZ;

        public OrbitState(double yaw = 0, double pitch = LevelPitch, double distance = 1.4)
        {
            Yaw = Wrap(yaw); Pitch = pitch; Distance = _zoomTo = distance;
        }

        public bool Dragging => _dragging;
        /// <summary>Easing to a framing asked for with Go.</summary>
        public bool Going => _going;
        /// <summary>Coasting after a drag, zooming or easing: the picture changes without input.</summary>
        public bool Moving => _going || _yawVel != 0 || _pitchVel != 0 || Math.Abs(_zoomTo - Distance) > 1e-4;
        /// <summary>The distance the zoom is heading for.</summary>
        public double ZoomTarget => _zoomTo;

        /// <summary>Degrees into (-180, 180].</summary>
        public static double Wrap(double deg)
        {
            deg %= 360.0;
            if (deg > 180) deg -= 360;
            else if (deg <= -180) deg += 360;
            return deg;
        }

        /// <summary>The four view buttons at a distance.</summary>
        public static OrbitView Preset(string id, double distance) => id switch
        {
            Side => new OrbitView(Side, 90, LevelPitch, distance),
            Back => new OrbitView(Back, 180, LevelPitch, distance),
            Top => new OrbitView(Top, 0, TopPitch, distance),
            _ => new OrbitView(Front, 0, LevelPitch, distance),
        };

        /// <summary>The pointer takes hold: any coasting or easing stops under the hand.</summary>
        public void Grab()
        {
            _dragging = true; _going = false;
            _yawVel = _pitchVel = 0;
        }

        /// <summary>
        /// A drag of (dx, dy) pixels (dx to the right, dy up) over dt seconds: the object follows the hand. Seen from the
        /// camera the world's +x is on the left (Unity's axes: a camera at +z looking back at the centre), so the side
        /// under a hand that moves right comes round when the yaw grows; the pitch falls as the hand goes up. The speed
        /// is remembered for the fling.
        /// </summary>
        public void Drag(double dx, double dy, double dt)
        {
            if (!_dragging) Grab();
            double dYaw = dx * DegPerPixel, dPitch = -dy * DegPerPixel;
            Yaw = Wrap(Yaw + dYaw);
            double before = Pitch;
            Pitch = Clamp(Pitch + dPitch, MinPitch, MaxPitch);
            if (dt > 1e-5)
            {
                // a short running average: one late frame neither kills nor doubles the fling
                _yawVel = _yawVel * 0.4 + dYaw / dt * 0.6;
                _pitchVel = _pitchVel * 0.4 + (Pitch - before) / dt * 0.6;
            }
        }

        /// <summary>The pointer lets go: the view coasts on (unless reduce motion, or it was already still).</summary>
        public void Release()
        {
            _dragging = false;
            if (ReduceMotion) { _yawVel = _pitchVel = 0; return; }
            _yawVel = Clamp(_yawVel, -MaxFling, MaxFling);
            _pitchVel = Clamp(_pitchVel, -MaxFling, MaxFling);
            if (Math.Abs(_yawVel) < StopSpeed * 4) _yawVel = 0; // a careful placement stays where it was put
            if (Math.Abs(_pitchVel) < StopSpeed * 4) _pitchVel = 0;
        }

        /// <summary>Turns by degrees now (the arrow keys); cancels an ease.</summary>
        public void Nudge(double yawDeg, double pitchDeg)
        {
            _going = false; _yawVel = _pitchVel = 0;
            Yaw = Wrap(Yaw + yawDeg);
            Pitch = Clamp(Pitch + pitchDeg, MinPitch, MaxPitch);
        }

        /// <summary>Wheel notches (positive: closer). The distance eases to the new target; a cut with reduce motion.</summary>
        public void Zoom(double notches)
        {
            if (_going) { _toDist = _zoomTo = Clamp(_toDist * Math.Pow(ZoomStep, notches), MinDistance, MaxDistance); return; }
            _zoomTo = Clamp(_zoomTo * Math.Pow(ZoomStep, notches), MinDistance, MaxDistance);
            if (ReduceMotion) Distance = _zoomTo;
        }

        /// <summary>Jumps to a framing (and a centre) now.</summary>
        public void Cut(double yaw, double pitch, double distance, double cx, double cy, double cz)
        {
            _going = false; _yawVel = _pitchVel = 0;
            Yaw = Wrap(yaw);
            Pitch = Clamp(pitch, MinPitch, MaxPitch);
            Distance = _zoomTo = Clamp(distance, MinDistance, MaxDistance);
            CenterX = cx; CenterY = cy; CenterZ = cz;
        }

        public void Cut(OrbitView v) => Cut(v.Yaw, v.Pitch, v.Distance, CenterX, CenterY, CenterZ);

        /// <summary>
        /// Eases to a framing over seconds, turning the short way round; a cut with reduce motion or no time. A drag
        /// takes over at once (Grab).
        /// </summary>
        public void Go(double yaw, double pitch, double distance, double cx, double cy, double cz, double seconds)
        {
            if (ReduceMotion || seconds <= 0) { Cut(yaw, pitch, distance, cx, cy, cz); return; }
            _yawVel = _pitchVel = 0;
            _fromYaw = Yaw; _fromPitch = Pitch; _fromDist = Distance;
            _fromX = CenterX; _fromY = CenterY; _fromZ = CenterZ;
            _toYaw = Yaw + Wrap(yaw - Yaw); // the short way
            _toPitch = Clamp(pitch, MinPitch, MaxPitch);
            _toDist = _zoomTo = Clamp(distance, MinDistance, MaxDistance);
            _toX = cx; _toY = cy; _toZ = cz;
            _goT = 0; _goDur = seconds; _going = true;
        }

        public void Go(OrbitView v, double seconds) => Go(v.Yaw, v.Pitch, v.Distance, CenterX, CenterY, CenterZ, seconds);

        /// <summary>One frame. True while the picture changed without a drag (coasting, zooming, easing).</summary>
        public bool Tick(double dt)
        {
            if (dt <= 0) return false;
            dt = Math.Min(dt, 0.1);
            if (_going)
            {
                _goT += dt;
                double k = Smoother(Math.Min(1, _goT / _goDur));
                Yaw = Wrap(_fromYaw + (_toYaw - _fromYaw) * k);
                Pitch = _fromPitch + (_toPitch - _fromPitch) * k;
                Distance = _fromDist + (_toDist - _fromDist) * k;
                CenterX = _fromX + (_toX - _fromX) * k; CenterY = _fromY + (_toY - _fromY) * k; CenterZ = _fromZ + (_toZ - _fromZ) * k;
                if (_goT >= _goDur) { _going = false; Distance = _zoomTo = _toDist; }
                return true;
            }
            bool moved = false;
            if (!_dragging && (_yawVel != 0 || _pitchVel != 0))
            {
                Yaw = Wrap(Yaw + _yawVel * dt);
                double p = Pitch + _pitchVel * dt;
                if (p <= MinPitch || p >= MaxPitch) _pitchVel = 0; // it stops at the limit, it does not bounce
                Pitch = Clamp(p, MinPitch, MaxPitch);
                double decay = Math.Exp(-Friction * dt);
                _yawVel *= decay; _pitchVel *= decay;
                if (Math.Abs(_yawVel) < StopSpeed) _yawVel = 0;
                if (Math.Abs(_pitchVel) < StopSpeed) _pitchVel = 0;
                moved = true;
            }
            if (Math.Abs(_zoomTo - Distance) > 1e-4)
            {
                Distance += (_zoomTo - Distance) * (1 - Math.Exp(-ZoomRate * dt));
                if (Math.Abs(_zoomTo - Distance) < 5e-4) Distance = _zoomTo;
                moved = true;
            }
            return moved;
        }

        /// <summary>The unit direction from the centre to the camera.</summary>
        public void Direction(out double x, out double y, out double z)
        {
            double yr = Yaw * Math.PI / 180, pr = Pitch * Math.PI / 180, c = Math.Cos(pr);
            x = Math.Sin(yr) * c; y = Math.Sin(pr); z = Math.Cos(yr) * c;
        }

        /// <summary>Where the camera is.</summary>
        public void Eye(out double x, out double y, out double z)
        {
            Direction(out var dx, out var dy, out var dz);
            x = CenterX + dx * Distance; y = CenterY + dy * Distance; z = CenterZ + dz * Distance;
        }

        /// <summary>How squarely a surface with this outward normal faces the camera: 1 straight on, 0 edge on, below 0 turned away.</summary>
        public double Facing(double nx, double ny, double nz)
        {
            double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 1e-9) return 0;
            Direction(out var dx, out var dy, out var dz);
            return (nx * dx + ny * dy + nz * dz) / len;
        }

        /// <summary>The yaw and pitch that look straight at a surface with this outward normal (pitch inside the limits).</summary>
        public void Toward(double nx, double ny, double nz, out double yaw, out double pitch)
        {
            double flat = Math.Sqrt(nx * nx + nz * nz);
            yaw = flat < 1e-6 ? Yaw : Math.Atan2(nx, nz) * 180 / Math.PI;
            pitch = Clamp(Math.Atan2(ny, flat) * 180 / Math.PI, MinPitch, MaxPitch);
        }

        /// <summary>The view button the camera is at now (within tolerance degrees), or Free.</summary>
        public string Nearest(double tolerance = 12)
        {
            if (Pitch > 70) return Top;
            if (Math.Abs(Pitch - LevelPitch) > tolerance * 1.6) return Free;
            double a = Math.Abs(Wrap(Yaw));
            if (a <= tolerance) return Front;
            if (Math.Abs(a - 180) <= tolerance) return Back;
            if (Math.Abs(a - 90) <= tolerance) return Side;
            return Free;
        }

        static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>Smootherstep: no jerk at either end of an ease.</summary>
        public static double Smoother(double x)
        {
            x = Clamp(x, 0, 1);
            return x * x * x * (x * (x * 6 - 15) + 10);
        }
    }
}

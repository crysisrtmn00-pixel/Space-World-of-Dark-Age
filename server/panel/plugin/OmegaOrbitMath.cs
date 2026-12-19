// The geometry of Omega's circle round its target (OmegaOrbit.cs). Plain arithmetic on the client's movement plane, no client or Unity
// types, so an offline test can compile this file on its own (round_20261218 wt_r_omega_circle _scratch: the same numbers as the Python
// model the in-process runs use).
using System;

namespace OpenOrbit;

static class OrbitMath
{
    internal const int DEFAULT_DISTANCE = 350;      // Game Setting omega_orbit's default (server/settings.py)
    internal const double MIN_RADIUS = 100;
    internal const double RANGE_SHARE = 0.85;       // the circle stays inside 85 % of the laser range (the target stays in range)
    internal const double AIM_SHARE = 0.95;         // and the point aimed at inside 95 % of it
    internal const double LAP_SEC = 4;              // a fast ship circles wider: one lap takes at least this long
    internal const float PERIOD = 0.35f;            // a new point at most this often (the client's fight logic runs every 0.2 s: ~0.4 s)
    internal const double TRAVEL_SEC = 0.6;         // the point is this many seconds of the ship's way ahead along the circle
    internal const double MIN_STEP = 0.3, MAX_STEP = 1.2;     // radians ahead of the ship's bearing seen from the target

    // the circle's radius: the setting, at least speed x LAP_SEC / 2 pi, at most RANGE_SHARE of the laser range, never under MIN_RADIUS
    internal static double Radius(double setting, double laserRange, double speed)
    {
        double r = Math.Max(setting, Math.Max(0, speed) * LAP_SEC / (2 * Math.PI));
        if (laserRange > 0)
            r = Math.Min(r, laserRange * RANGE_SHARE);
        return Math.Max(MIN_RADIUS, r);
    }

    // how far round the circle (radians) the point lies ahead of the ship
    internal static double Step(double speed, double radius)
    {
        double arc = Math.Max(150, speed) * TRAVEL_SEC;
        return Math.Min(MAX_STEP, Math.Max(MIN_STEP, arc / Math.Max(1, radius)));
    }

    // the client's own turning sense for a target (UpdateCloseRangeEscapeMovement: an even id one way, an odd id the other)
    internal static int FirstDir(long id) => (id & 1) == 0 ? 1 : -1;

    // the point to fly to: on the ray `step` radians past the ship's bearing seen from the target (in `dir`), at radius / cos(step / 2)
    // so that the chord's middle lies on the circle rather than inside it, but not past AIM_SHARE of the laser range
    internal static (double x, double y) Aim(double hx, double hy, double tx, double ty, double radius, double step, int dir, double laserRange)
    {
        double dx = hx - tx, dy = hy - ty;
        double a = dx * dx + dy * dy < 1e-6 ? 0 : Math.Atan2(dy, dx);
        double b = a + (dir >= 0 ? step : -step);
        double rc = radius / Math.Cos(step / 2);
        if (laserRange > 0)
            rc = Math.Min(rc, Math.Max(radius, laserRange * AIM_SHARE));
        return (tx + Math.Cos(b) * rc, ty + Math.Sin(b) * rc);
    }

    // the ship's bearing seen from the target (radians), for the laps count
    internal static double Bearing(double hx, double hy, double tx, double ty) => Math.Atan2(hy - ty, hx - tx);

    // the change between two bearings, in -pi..pi
    internal static double Turn(double from, double to)
    {
        double d = (to - from) % (2 * Math.PI);
        if (d > Math.PI)
            d -= 2 * Math.PI;
        else if (d < -Math.PI)
            d += 2 * Math.PI;
        return d;
    }
}

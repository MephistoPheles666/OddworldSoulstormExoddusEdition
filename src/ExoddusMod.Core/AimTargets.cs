using System;
using System.Collections.Generic;
using System.Numerics;

namespace ExoddusMod.Core
{
    /// <summary>Something worth shooting: an upright stick from bottom to top, with the thickness around it.</summary>
    public readonly record struct AimBody(Vector3 Bottom, Vector3 Top, float Radius);

    /// <summary>
    /// What the crosshair is on, at whatever depth: an enemy, a friend or a mine on a platform nearer or farther than
    /// Abe's. The scenery says nothing of depth here, so only the targets themselves are looked at.
    /// </summary>
    public static class AimTargets
    {
        /// <summary>The shot is sent at most this share of the thickness off the target's middle line.</summary>
        public const float CoreShare = 0.6f;

        /// <param name="slackPerUnit">Allowed miss for each unit of distance: a constant few pixels on screen.</param>
        /// <returns>The picked body and the point to send the shot to, or null.</returns>
        public static (int Index, Vector3 Point)? Pick(Vector3 rayOrigin, Vector3 rayDirection,
            IReadOnlyList<AimBody> bodies, float slackPerUnit)
        {
            var way = Vector3.Normalize(rayDirection);
            var best = -1;
            var bestDirect = false;
            var bestScore = float.MaxValue;
            var bestPoint = Vector3.Zero;

            for (var i = 0; i < bodies.Count; i++)
            {
                var body = bodies[i];
                var axis = NearestOnAxis(rayOrigin, way, body.Bottom, body.Top);
                var along = Vector3.Dot(axis - rayOrigin, way);
                if (along <= 0f) continue;

                var offset = rayOrigin + way * along - axis;
                var miss = offset.Length();
                var allowed = slackPerUnit * along;
                var direct = miss <= body.Radius;
                if (!direct && miss > body.Radius + allowed) continue;

                // Really on it: the front-most wins. Only close to it: the closest wins.
                var score = direct ? along : (miss - body.Radius) / allowed;
                if (best >= 0 && (bestDirect != direct ? bestDirect : score >= bestScore)) continue;

                var core = body.Radius * CoreShare;
                best = i;
                bestDirect = direct;
                bestScore = score;
                bestPoint = axis + (miss > core ? offset * (core / miss) : offset);
            }

            return best < 0 ? null : (best, bestPoint);
        }

        // The point of the segment closest to the ray's line.
        private static Vector3 NearestOnAxis(Vector3 origin, Vector3 way, Vector3 bottom, Vector3 top)
        {
            var axis = top - bottom;
            var from = bottom - origin;
            var across = axis - way * Vector3.Dot(axis, way);   // the part of the axis seen from along the ray
            var length = across.LengthSquared();
            if (length < 1e-6f) return (bottom + top) * 0.5f;
            var share = -Vector3.Dot(from - way * Vector3.Dot(from, way), across) / length;
            return bottom + axis * Math.Clamp(share, 0f, 1f);
        }
    }
}

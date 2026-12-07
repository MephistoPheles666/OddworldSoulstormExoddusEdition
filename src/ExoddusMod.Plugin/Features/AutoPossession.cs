using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// When every slig on screen is off Abe's lane, chanting possesses the nearest one by itself. The game's
    /// possession ball looks around itself for a character every frame; the mod puts it on the target, and the hit
    /// test, takeover and controls stay the game's own. See <see cref="DistantSlig"/> for what follows.
    /// </summary>
    internal static class AutoPossession
    {
        private const string Feature = "AutoPossession";
        private const int FramesPerTarget = 15;

        private static readonly PossessionAttempt Attempt = new PossessionAttempt(FramesPerTarget);
        private static readonly List<global::PantsSlig> Targets = new List<global::PantsSlig>();
        private static global::PossessionJumpingBall _ball;
        private static Vector3 _startPosition;
        private static int _current = -1;
        private static int _reportedAfter = -1;
        private static int _ballRanFrame;

        /// <summary>A jump to a distant slig is under way.</summary>
        internal static bool Attempting => Attempt.Active;

        internal static int FramesSinceBallRan => Time.frameCount - _ballRanFrame;

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::PossessionJumpingBall), "Reinit"),
                postfix: new HarmonyMethod(typeof(AutoPossession), nameof(AfterBallStarts)));
            harmony.Patch(AccessTools.Method(typeof(global::PossessionJumpingBall), "PlayerExecute"),
                prefix: new HarmonyMethod(typeof(AutoPossession), nameof(BeforeBallLooksAround)),
                postfix: new HarmonyMethod(typeof(AutoPossession), nameof(AfterBallLookedAround)));
            harmony.Patch(AccessTools.Method(typeof(global::PantsSlig), "Possessed"),
                prefix: new HarmonyMethod(typeof(AutoPossession), nameof(BeforeSligPossessed)),
                postfix: new HarmonyMethod(typeof(AutoPossession), nameof(AfterSligPossessed)));
            DistantSlig.Install(harmony);
            DistantSligAim.Install(harmony);
        }

        private static void AfterBallStarts(global::PossessionJumpingBall __instance, global::Character fromCharacter)
        {
            Guard.Run(Feature, () =>
            {
                Reset();
                DistantSlig.Release("the ball restarted");

                if (BrewFart.UsingBall) return;

                // Only a chant starts an attempt. Leaving a slig also restarts the ball (from the slig or from the
                // ball itself), and that one must not grab the next slig.
                if (fromCharacter == null || fromCharacter.TryCast<global::Abe>() == null) return;

                var camera = Camera.main;
                if (camera == null) { Probe.Note("POSSESS no camera: normal ball"); return; }

                var candidates = new List<ScreenPoint>();
                var found = new List<global::PantsSlig>();
                foreach (var slig in Object.FindObjectsOfType<global::PantsSlig>())
                {
                    if (!slig.isActiveAndEnabled) continue;
                    found.Add(slig);
                    candidates.Add(See(camera, Centre(slig)));
                }

                var abe = See(camera, Centre(fromCharacter));
                var visible = TargetChoice.Reachable(abe, candidates, camera.aspect);
                if (TargetChoice.Order(abe, candidates, camera.aspect).Count == 0) NoteWhereTheyStand(found, candidates);
                var names = new List<string>();
                foreach (var index in visible)
                {
                    // Depths and the game's own lane test are logged so that the lane limit can be tuned from facts.
                    names.Add(string.Format(CultureInfo.InvariantCulture, "{0}@({1:F2},{2:F2},depth {3:F1},sameZ={4})",
                        found[index].gameObject.name, candidates[index].X, candidates[index].Y, candidates[index].Depth,
                        fromCharacter.OnSameZPlane(found[index].transform)));
                }
                Probe.Note(string.Format(CultureInfo.InvariantCulture,
                    "POSSESS Abe depth {0:F1}; reachable=[{1}] of {2} sligs loaded", abe.Depth, string.Join(", ", names), found.Count));

                var targets = PossessionMode.AutoTargets(abe.Depth, candidates, visible, HasManualTarget(camera, abe.Depth));
                if (targets.Count == 0)
                {
                    if (visible.Count > 0) Probe.Note("POSSESS manual: an on-screen target can be reached normally");
                    return;
                }

                var ordered = new List<int>();
                foreach (var index in targets)
                {
                    ordered.Add(Targets.Count);
                    Targets.Add(found[index]);
                }

                _ball = __instance;
                _ballRanFrame = Time.frameCount;
                _startPosition = __instance.transform.position;
                Attempt.Start(ordered);
            });
        }

        // Diagnostic: with no slig in the picture, where are the loaded ones relative to it?
        private static void NoteWhereTheyStand(List<global::PantsSlig> found, List<ScreenPoint> points)
        {
            for (var i = 0; i < found.Count; i++)
            {
                var at = found[i].transform.position;
                Probe.Note(string.Format(CultureInfo.InvariantCulture,
                    "POSSESS off screen {0} at ({1:F1},{2:F1},{3:F1}), picture ({4:F2},{5:F2}), depth {6:F1}",
                    found[i].gameObject.name, at.x, at.y, at.z, points[i].X, points[i].Y, points[i].Depth));
            }
        }

        private static bool HasManualTarget(Camera camera, float abeDepth)
        {
            if (BrewFart.ManualCloudVisible(camera)) return true;
            bool InLane(Vector3 position)
            {
                var point = See(camera, position);
                return point.Depth > 0f && point.X >= 0f && point.X <= 1f && point.Y >= 0f && point.Y <= 1f
                    && !PossessionMode.IsOffLane(abeDepth, point.Depth);
            }
            foreach (var slig in Object.FindObjectsOfType<global::FlyingSlig>())
                if (slig.isActiveAndEnabled && InLane(Centre(slig))) return true;
            foreach (var chi in Object.FindObjectsOfType<global::ChiSwitch>())
                if (chi.isActiveAndEnabled && chi.CanActivate() && InLane(chi.Target)) return true;
            foreach (var trigger in Object.FindObjectsOfType<global::TriggerZone>())
                if (trigger.isActiveAndEnabled && trigger.triggeredByPossessionOrb
                    && !(trigger.triggerOnlyOnce && trigger.triggered) && InLane(trigger.Target)) return true;
            return false;
        }

        // Runs just before the ball searches around itself.
        private static void BeforeBallLooksAround(global::PossessionJumpingBall __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (!Attempt.Active || _ball == null || __instance.GetInstanceID() != _ball.GetInstanceID()) return;
                _ballRanFrame = Time.frameCount;

                // A new ball waits half a second before it searches at all; the mod waits with it, and only moves
                // the ball once the game will actually look around.
                var next = Attempt.TargetFor(__instance.activationDelay);
                if (next == null && Attempt.Active) return;
                if (next == null)
                {
                    // Nothing accepted the ball: the player gets it back where it started, as in the unmodded game.
                    foreach (var refused in Targets) Diagnose(refused);
                    MoveBall(__instance, _startPosition);
                    Probe.Note("POSSESS gave up: normal ball");
                    Reset();
                    return;
                }

                var target = Targets[next.Value];
                if (target == null || !target.isActiveAndEnabled) return;   // its frames run out and the next one follows

                var centre = Centre(target);
                if (_current != next.Value)
                {
                    _current = next.Value;
                    var at = __instance.transform.position;
                    Probe.Note(string.Format(CultureInfo.InvariantCulture,
                        "POSSESS try {0} at ({1:F1},{2:F1},{3:F1}), ball was at ({4:F1},{5:F1},{6:F1})",
                        target.gameObject.name, centre.x, centre.y, centre.z, at.x, at.y, at.z));
                }
                MoveBall(__instance, centre);
            });
        }

        // Diagnostic: where is the ball once the game has run its frame and searched around itself?
        private static void AfterBallLookedAround(global::PossessionJumpingBall __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (!Attempt.Active || _current < 0 || _reportedAfter == _current) return;
                var target = Targets[_current];
                if (target == null) return;
                _reportedAfter = _current;
                Probe.Note(string.Format(CultureInfo.InvariantCulture, "POSSESS after search: {0:F1} from {1}",
                    Vector3.Distance(__instance.transform.position, Centre(target)), target.gameObject.name));
            });
        }

        // A prefix, because the game may already ask for the camera while Possessed() is still running.
        private static void BeforeSligPossessed(global::PantsSlig __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (!Attempt.Active || !Targets.Exists(t => t != null && t.GetInstanceID() == __instance.GetInstanceID())) return;
                DistantSlig.Take(__instance);
            });
        }

        private static void AfterSligPossessed(global::PantsSlig __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (!Attempt.Active) return;
                Probe.Note($"POSSESS ok {__instance.gameObject.name}");
                Reset();
            });
        }

        // The game keeps a character's real place on its platform path and rewrites the transform from it every
        // frame, so only the game's own teleport moves the ball; it also looks up the platform at the new place.
        private static void MoveBall(global::PossessionJumpingBall ball, Vector3 position)
        {
            ball.Teleport(position, ball.transform.rotation, true, false, true);
            Physics.SyncTransforms();   // so the game's search this very frame sees the new place
        }

        // Diagnostic: why did the game refuse a slig the ball was sitting on? Only logs.
        private static void Diagnose(global::PantsSlig slig)
        {
            if (slig == null) { Probe.Note("POSSESS refused: target gone"); return; }

            var text = new StringBuilder();
            var centre = Centre(slig);
            text.AppendFormat(CultureInfo.InvariantCulture, "POSSESS refused {0}: state={1}, brain={2}, possessed={3}, active={4}, layer={5};",
                slig.gameObject.name, slig.State, slig.Brain, slig.IsPossessed, slig.isActiveAndEnabled, slig.gameObject.layer);
            // The three things the game's own search refuses a slig for (read from its code).
            text.Append($" bound={slig.m_isBinded}, helmet={slig.equippedHelmetType}, knockedOutForever={slig.m_KnockedOutForever};");
            foreach (var collider in slig.GetComponentsInChildren<Collider>(true))
            {
                text.AppendFormat(CultureInfo.InvariantCulture, " [{0} {1} layer={2} trigger={3} on={4}]",
                    collider.GetIl2CppType().Name, collider.gameObject.name, collider.gameObject.layer, collider.isTrigger,
                    collider.enabled && collider.gameObject.activeInHierarchy);
            }

            var seen = 0;
            foreach (var collider in Physics.OverlapSphere(centre, 0.5f, ~0, QueryTriggerInteraction.Collide))
            {
                var owner = collider.GetComponentInParent<global::PantsSlig>();
                if (owner != null && owner.GetInstanceID() == slig.GetInstanceID()) seen++;
            }
            text.Append($" own search finds {seen} of its colliders");
            Probe.Note(text.ToString());
        }

        // The middle of the slig's solid body; its transform sits at its feet.
        private static Vector3 Centre(global::Character character)
        {
            foreach (var collider in character.GetComponentsInChildren<Collider>())
            {
                if (collider.enabled && !collider.isTrigger) return collider.bounds.center;
            }
            return character.transform.position + Vector3.up;
        }

        private static ScreenPoint See(Camera camera, Vector3 position)
        {
            var point = camera.WorldToViewportPoint(position);
            return new ScreenPoint(point.x, point.y, point.z);
        }

        private static void Reset()
        {
            Attempt.Stop();
            Targets.Clear();
            _ball = null;
            _current = -1;
            _reportedAfter = -1;
        }
    }
}

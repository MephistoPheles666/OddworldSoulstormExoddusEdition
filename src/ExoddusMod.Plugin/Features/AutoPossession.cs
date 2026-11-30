using System.Collections.Generic;
using System.Globalization;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Chanting possesses the nearest slig on screen. The game's possession ball looks around itself for a
    /// character every frame; instead of the player steering it there, the mod puts it on the target. Hit test,
    /// takeover, camera and controls all stay the game's own.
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

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::PossessionJumpingBall), "Reinit"),
                postfix: new HarmonyMethod(typeof(AutoPossession), nameof(AfterBallStarts)));
            harmony.Patch(AccessTools.Method(typeof(global::PossessionJumpingBall), "PlayerExecute"),
                prefix: new HarmonyMethod(typeof(AutoPossession), nameof(BeforeBallLooksAround)),
                postfix: new HarmonyMethod(typeof(AutoPossession), nameof(AfterBallLookedAround)));
            harmony.Patch(AccessTools.Method(typeof(global::PantsSlig), "Possessed"),
                postfix: new HarmonyMethod(typeof(AutoPossession), nameof(AfterSligPossessed)));
        }

        private static void AfterBallStarts(global::PossessionJumpingBall __instance, global::Character fromCharacter)
        {
            Guard.Run(Feature, () =>
            {
                Reset();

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

                var order = TargetChoice.Order(See(camera, Centre(fromCharacter)), candidates, camera.aspect);
                var names = new List<string>();
                var ordered = new List<int>();
                foreach (var index in order)
                {
                    ordered.Add(Targets.Count);
                    Targets.Add(found[index]);
                    names.Add(string.Format(CultureInfo.InvariantCulture, "{0}@({1:F2},{2:F2},{3:F0})",
                        found[index].gameObject.name, candidates[index].X, candidates[index].Y, candidates[index].Depth));
                }

                Probe.Note($"POSSESS candidates=[{string.Join(", ", names)}] of {found.Count} sligs loaded");
                if (Targets.Count == 0) return;

                _ball = __instance;
                _startPosition = __instance.transform.position;
                Attempt.Start(ordered);
            });
        }

        // Runs just before the ball searches around itself.
        private static void BeforeBallLooksAround(global::PossessionJumpingBall __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (!Attempt.Active || _ball == null || __instance.GetInstanceID() != _ball.GetInstanceID()) return;

                var next = Attempt.NextFrame();
                if (next == null)
                {
                    // Nothing accepted the ball: the player gets it back where it started, as in the unmodded game.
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
                else
                {
                    // Where did the game leave the ball since last frame? Tells whether it pulls it back to its lane.
                    var drift = Vector3.Distance(__instance.transform.position, centre);
                    if (drift > 0.5f)
                        Probe.Note(string.Format(CultureInfo.InvariantCulture, "POSSESS drift {0:F1} from {1}", drift, target.gameObject.name));
                }
                MoveBall(__instance, centre);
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

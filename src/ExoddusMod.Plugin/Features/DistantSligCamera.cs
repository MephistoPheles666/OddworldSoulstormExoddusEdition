using BepInEx.Configuration;
using ExoddusMod.Core;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// The game's camera is held on Abe's view while a distant slig is possessed; this turns that held view toward
    /// the slig and zooms in. The camera is not moved, so it cannot end up inside scenery. Holding the crouch key
    /// while aiming (shooting at Abe's platform) brings the wide view back.
    /// </summary>
    internal static class DistantSligCamera
    {
        private static ConfigEntry<bool> _enabled;
        private static Camera _camera;
        private static Quaternion _wideRotation;
        private static float _wideFov, _amount;
        private static int _frame = -1;

        public static void Bind(ConfigFile config)
            => _enabled = config.Bind("BackgroundSligs", "CameraFocus", true,
                "Turn and zoom the camera toward a distant slig while it is possessed.");

        public static void Follow(global::PantsSlig slig)
        {
            if (_enabled == null || !_enabled.Value || slig == null || !slig.IsPossessed) return;
            if (Time.frameCount == _frame) return;
            _frame = Time.frameCount;

            var camera = _camera != null ? _camera : Camera.main;
            if (camera == null) return;
            if (_camera == null)
            {
                _camera = camera;
                _wideRotation = camera.transform.localRotation;
                _wideFov = camera.fieldOfView;
                _amount = 0f;
                Probe.Note($"CAMERA focusing on {slig.gameObject.name}, field of view {_wideFov:F1}");
            }

            var foreground = Input.GetMouseButton(1) && Input.GetKey(KeyCode.S);
            _amount = CameraFocus.Step(_amount, !foreground, Time.unscaledDeltaTime);

            var parent = camera.transform.parent;
            var wide = parent == null ? _wideRotation : parent.rotation * _wideRotation;
            var body = slig.GetComponent<CharacterController>();
            var middle = body != null ? body.bounds.center : slig.transform.position + Vector3.up;
            var toSlig = Quaternion.LookRotation(middle - camera.transform.position, Vector3.up);
            camera.transform.rotation = Quaternion.Slerp(wide, toSlig, CameraFocus.Turn * _amount);
            camera.fieldOfView = CameraFocus.FieldOfView(_wideFov, _amount);
        }

        /// <summary>Puts the view back as it was found, before the game's camera takes over again.</summary>
        public static void Restore()
        {
            if (ReferenceEquals(_camera, null)) return;
            if (_camera != null)
            {
                _camera.transform.localRotation = _wideRotation;
                _camera.fieldOfView = _wideFov;
            }
            _camera = null;
        }
    }
}

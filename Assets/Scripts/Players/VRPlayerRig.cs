using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace ToiletCity
{
    /// <summary>
    /// Lightweight OpenXR room-scale rig. It uses OpenXR device features directly,
    /// so it works with standard controller interaction profiles and does not depend
    /// on a particular hand model or third-party VR integration package.
    /// </summary>
    public sealed class VRPlayerRig : MonoBehaviour
    {
        private const float DeadZone = 0.18f;
        private const float SnapTurnThreshold = 0.72f;

        private NetworkPlayer _player;
        private XROrigin _origin;
        private Camera _camera;
        private Transform _leftController;
        private Transform _rightController;
        private LineRenderer _leftRay;
        private LineRenderer _rightRay;
        private bool _active;
        private bool _turnLatched;
        private bool _leftTriggerLatched;
        private bool _rightTriggerLatched;
        private bool _menuLatched;
        private float _nextStateSend;

        public bool IsActive => _active;

        public void Initialize(NetworkPlayer player)
        {
            _player = player;
            _turnLatched = false;
            _leftTriggerLatched = false;
            _rightTriggerLatched = false;
            _menuLatched = false;
            XRGeneralSettings settings = XRGeneralSettings.Instance;
            if (settings == null || settings.Manager == null)
            {
                FailToStart();
                return;
            }

            if (settings.Manager.activeLoader == null)
            {
                StartCoroutine(InitializeOpenXR(settings));
            }
            else
            {
                StartCoroutine(FinishInitialization());
            }
        }

        private IEnumerator InitializeOpenXR(XRGeneralSettings settings)
        {
            yield return settings.Manager.InitializeLoader();
            yield return FinishInitialization();
        }

        private IEnumerator FinishInitialization()
        {
            if (!TryStartOpenXR())
            {
                FailToStart();
                yield break;
            }

            // Some runtimes activate the display subsystem on the next frame.
            yield return null;
            if (!XRSettings.isDeviceActive)
            {
                FailToStart();
                yield break;
            }

            BuildRig();
            _active = true;
            gameObject.name = "VRPlayerRig";

            if (_player.TryGetComponent(out CharacterController controller))
            {
                controller.enabled = !_player.IsDead;
            }

            DisableDesktopCamera();
            Cursor.lockState = CursorLockMode.None;
            GameEvents.ShowNotice("VR включён: левый стик — движение, правый — поворот, триггеры — атака.");
        }

        private void FailToStart()
        {
            XRGeneralSettings settings = XRGeneralSettings.Instance;
            settings?.Manager?.StopSubsystems();
            GameEvents.ShowNotice("VR недоступен. Включите OpenXR в Project Settings и подключите шлем.");
            Destroy(this);
        }

        public void Shutdown()
        {
            _active = false;
            if (_origin != null)
            {
                Destroy(_origin.gameObject);
                _origin = null;
            }

            XRGeneralSettings settings = XRGeneralSettings.Instance;
            settings?.Manager?.StopSubsystems();
        }

        private bool TryStartOpenXR()
        {
            try
            {
                XRGeneralSettings settings = XRGeneralSettings.Instance;
                if (settings == null || settings.Manager == null)
                {
                    return false;
                }

                if (settings.Manager.activeLoader == null)
                {
                    return false;
                }

                settings.Manager.StartSubsystems();
                return true;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"OpenXR could not be started: {exception.Message}");
                return false;
            }
        }

        private void BuildRig()
        {
            GameObject originObject = new GameObject("XR Origin");
            originObject.transform.SetParent(transform, false);
            _origin = originObject.AddComponent<XROrigin>();
            _origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            GameObject cameraOffset = new GameObject("Camera Offset");
            cameraOffset.transform.SetParent(originObject.transform, false);
            SetMember(_origin, "CameraFloorOffsetObject", cameraOffset);

            GameObject cameraObject = new GameObject("XR Camera");
            cameraObject.transform.SetParent(cameraOffset.transform, false);
            cameraObject.tag = "MainCamera";
            _camera = cameraObject.AddComponent<Camera>();
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 260f;
            _camera.backgroundColor = new Color(0.63f, 0.70f, 0.77f);
            cameraObject.AddComponent<AudioListener>();
            SetMember(_origin, "Camera", _camera);

            ConfigureTrackedPose(cameraObject, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation", "<XRHMD>/trackingState");

            _leftController = CreateController("Left Controller", cameraOffset.transform, "<XRController>{left}/devicePosition", "<XRController>{left}/deviceRotation", "<XRController>{left}/trackingState");
            _rightController = CreateController("Right Controller", cameraOffset.transform, "<XRController>{right}/devicePosition", "<XRController>{right}/deviceRotation", "<XRController>{right}/trackingState");
            _leftRay = CreateControllerRay(_leftController, new Color(0.20f, 0.72f, 1f));
            _rightRay = CreateControllerRay(_rightController, new Color(1f, 0.58f, 0.18f));
        }

        private Transform CreateController(string name, Transform parent, string positionBinding, string rotationBinding, string stateBinding)
        {
            GameObject controllerObject = new GameObject(name);
            controllerObject.transform.SetParent(parent, false);
            ConfigureTrackedPose(controllerObject, positionBinding, rotationBinding, stateBinding);

            Material controllerMaterial = PrimitiveFactory.CreateMaterial(new Color(0.12f, 0.13f, 0.15f), 0.45f);
            PrimitiveFactory.CreateCube(name + "Grip", Vector3.zero, new Vector3(0.065f, 0.13f, 0.075f), controllerMaterial, controllerObject.transform);
            PrimitiveFactory.CreateSphere(name + "Button", new Vector3(0f, 0.065f, 0.015f), 0.018f, PrimitiveFactory.CreateMaterial(new Color(0.95f, 0.32f, 0.08f), 0.25f), controllerObject.transform);
            return controllerObject.transform;
        }

        private static LineRenderer CreateControllerRay(Transform controller, Color color)
        {
            GameObject rayObject = new GameObject("AimRay");
            rayObject.transform.SetParent(controller, false);
            LineRenderer line = rayObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.SetPosition(0, Vector3.zero);
            line.SetPosition(1, new Vector3(0f, 0f, 9f));
            line.startWidth = 0.008f;
            line.endWidth = 0.003f;
            line.startColor = color;
            line.endColor = new Color(color.r, color.g, color.b, 0.08f);
            Material material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"));
            material.color = color;
            line.sharedMaterial = material;
            return line;
        }

        private static void ConfigureTrackedPose(GameObject target, string positionBinding, string rotationBinding, string stateBinding)
        {
            TrackedPoseDriver driver = target.AddComponent<TrackedPoseDriver>();
            InputAction position = CreateAction("XR Position", positionBinding, "Vector3");
            InputAction rotation = CreateAction("XR Rotation", rotationBinding, "Quaternion");
            InputAction state = CreateAction("XR Tracking State", stateBinding, "Integer");

            SetMember(driver, "positionInput", new InputActionProperty(position));
            SetMember(driver, "rotationInput", new InputActionProperty(rotation));
            SetMember(driver, "trackingStateInput", new InputActionProperty(state));

            position.Enable();
            rotation.Enable();
            state.Enable();
        }

        private static InputAction CreateAction(string name, string binding, string expectedControlType)
        {
            InputAction action = new InputAction(name, InputActionType.Value, expectedControlType: expectedControlType);
            action.AddBinding(binding);
            return action;
        }

        private void Update()
        {
            if (!_active || _player == null || _player.IsDead)
            {
                return;
            }

            InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftController);
            InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightController);

            Vector2 leftAxis = ReadAxis(left, CommonUsages.primary2DAxis);
            Vector2 rightAxis = ReadAxis(right, CommonUsages.primary2DAxis);
            bool sprint = ReadButton(left, CommonUsages.gripButton) || ReadButton(right, CommonUsages.gripButton);

            if (Mathf.Abs(rightAxis.x) > SnapTurnThreshold)
            {
                if (!_turnLatched)
                {
                    float angle = Mathf.Sign(rightAxis.x) * 45f;
                    _origin.transform.Rotate(0f, angle, Space.World);
                    _turnLatched = true;
                }
            }
            else if (Mathf.Abs(rightAxis.x) < SnapTurnThreshold * 0.55f)
            {
                _turnLatched = false;
            }

            Vector3 forward = _camera.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 rightVector = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 movement = forward * leftAxis.y + rightVector * leftAxis.x;
            if (movement.sqrMagnitude > 1f)
            {
                movement.Normalize();
            }

            float yaw = _origin.transform.eulerAngles.y;
            _player.MoveFromVR(new Vector2(movement.x, movement.z), yaw, sprint);

            bool leftTrigger = ReadButton(left, CommonUsages.triggerButton);
            bool rightTrigger = ReadButton(right, CommonUsages.triggerButton);
            if (leftTrigger && !_leftTriggerLatched)
            {
                _player.RequestMelee();
            }

            if (rightTrigger && !_rightTriggerLatched)
            {
                _player.RequestRanged();
            }

            _leftTriggerLatched = leftTrigger;
            _rightTriggerLatched = rightTrigger;

            bool menuButton = ReadButton(left, CommonUsages.menuButton) || ReadButton(right, CommonUsages.menuButton);
            if (menuButton && !_menuLatched)
            {
                _player.ToggleVR();
                return;
            }

            _menuLatched = menuButton;

            if (_origin != null)
            {
                _origin.transform.position = _player.transform.position;
            }

            if (Time.time >= _nextStateSend)
            {
                _nextStateSend = Time.time + 1f / GameRules.MovementPacketRate;
                // NetworkPlayer.Update sends the normal validated movement packet.
            }

            UpdateRay(_leftRay, leftTrigger);
            UpdateRay(_rightRay, rightTrigger);
        }

        private static void UpdateRay(LineRenderer ray, bool pressed)
        {
            if (ray == null)
            {
                return;
            }

            ray.startWidth = pressed ? 0.018f : 0.008f;
            ray.endWidth = pressed ? 0.006f : 0.003f;
        }

        public void GetAim(out Vector3 origin, out Vector3 direction)
        {
            if (_rightController != null)
            {
                origin = _rightController.position;
                direction = _rightController.forward;
            }
            else
            {
                origin = _camera.transform.position;
                direction = _camera.transform.forward;
            }
        }

        private static Vector2 ReadAxis(InputDevice device, InputFeatureUsage<Vector2> usage)
        {
            return device.TryGetFeatureValue(usage, out Vector2 value) ? value : Vector2.zero;
        }

        private static bool ReadButton(InputDevice device, InputFeatureUsage<bool> usage)
        {
            return device.TryGetFeatureValue(usage, out bool value) && value;
        }

        private void DisableDesktopCamera()
        {
            foreach (Camera camera in GetComponentsInChildren<Camera>(true))
            {
                if (camera != _camera)
                {
                    camera.enabled = false;
                }
            }

            foreach (AudioListener listener in GetComponentsInChildren<AudioListener>(true))
            {
                if (listener.gameObject != _camera.gameObject)
                {
                    listener.enabled = false;
                }
            }
        }

        private static void SetMember(object target, string memberName, object value)
        {
            if (target == null)
            {
                return;
            }

            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic;

            System.Reflection.PropertyInfo property = target.GetType().GetProperty(memberName, flags);
            if (property != null && property.CanWrite)
            {
                property.SetValue(target, value);
                return;
            }

            System.Reflection.FieldInfo field = target.GetType().GetField(memberName, flags);
            field?.SetValue(target, value);
        }
    }
}

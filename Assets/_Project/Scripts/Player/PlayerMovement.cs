using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Player
{
    /// <summary>
    /// Fast, grounded DUSK-style first-person movement controller using CharacterController
    /// and Unity PlayerInput (supporting both Keyboard+Mouse and Gamepad/Controller).
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(PlayerInput))]
    public class PlayerMovement : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraRoot;
        [SerializeField] private Camera playerCamera;

        [Header("Movement (Grounded FPP)")]
        [SerializeField] private float moveSpeed = 11f;
        [SerializeField] private float groundAcceleration = 90f;
        [SerializeField] private float airAcceleration = 30f;
        [SerializeField] private float gravity = -30f;
        [SerializeField] private float groundedStickVelocity = -2f;

        [Header("Look Sensitivity")]
        [SerializeField] private float mouseSensitivity = 0.15f;
        [SerializeField] private float gamepadLookSensitivity = 160f;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        [Header("Dash")]
        [SerializeField] private float dashSpeed = 24f;
        [SerializeField] private float dashDuration = 0.16f;
        [SerializeField] private float dashCooldown = 2f;
        [SerializeField] private float dashFovBoost = 8f;
        [SerializeField] private float fovLerpSpeed = 14f;

        [Header("Knockback")]
        [SerializeField] private float knockbackDamping = 8f;

        public event Action OnDashStarted;

        public bool IsGrounded => _controller != null && _controller.isGrounded;
        public bool IsDashing { get; private set; }
        public float DashCooldownRemaining => Mathf.Max(0f, _nextDashTime - Time.time);
        public float DashCooldownNormalized => dashCooldown > 0f ? 1f - Mathf.Clamp01(DashCooldownRemaining / dashCooldown) : 1f;

        private CharacterController _controller;
        private PlayerInput _playerInput;

        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _dashAction;

        private Vector2 _moveInput;
        private Vector3 _horizontalVelocity;
        private Vector3 _impactVelocity;
        private float _verticalVelocity;
        private float _pitch;

        private float _dashEndTime;
        private float _nextDashTime;
        private Vector3 _dashDirection;
        private float _baseFov = 60f;

        private void Reset()
        {
            ConfigureController();
            AutoAssignReferences();
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _playerInput = GetComponent<PlayerInput>();

            ConfigureController();
            AutoAssignReferences();
            ResolveInputActions();

            if (playerCamera != null)
            {
                _baseFov = playerCamera.fieldOfView;
            }
        }

        private void OnEnable()
        {
            if (_dashAction != null)
            {
                _dashAction.performed += HandleDashPerformed;
            }

            LockCursor(true);
        }

        private void OnDisable()
        {
            if (_dashAction != null)
            {
                _dashAction.performed -= HandleDashPerformed;
            }

            LockCursor(false);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                LockCursor(Cursor.lockState != CursorLockMode.Locked);
            }

            _moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;

            if (Cursor.lockState == CursorLockMode.Locked || IsUsingGamepad())
            {
                HandleLook();
            }

            UpdateMovement();
            UpdateCameraFov();
        }

        /// <summary>
        /// Applies an external knockback velocity (e.g., from Suicide Bomber explosion or Boss hit).
        /// </summary>
        public void AddKnockback(Vector3 impulse)
        {
            IsDashing = false;
            _impactVelocity += new Vector3(impulse.x, 0f, impulse.z);
            if (impulse.y > 0f)
            {
                _verticalVelocity = Mathf.Max(_verticalVelocity, impulse.y);
            }
        }

        private void HandleLook()
        {
            if (_lookAction == null)
            {
                return;
            }

            Vector2 rawLook = _lookAction.ReadValue<Vector2>();
            bool isGamepad = _lookAction.activeControl?.device is Gamepad;

            Vector2 lookDelta = isGamepad
                ? rawLook * (gamepadLookSensitivity * Time.deltaTime)
                : rawLook * mouseSensitivity;

            transform.Rotate(Vector3.up, lookDelta.x, Space.World);

            _pitch = Mathf.Clamp(_pitch - lookDelta.y, minPitch, maxPitch);
            if (cameraRoot != null)
            {
                cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void HandleDashPerformed(InputAction.CallbackContext _)
        {
            if (IsDashing || Time.time < _nextDashTime)
            {
                return;
            }

            Vector3 inputDir = transform.right * _moveInput.x + transform.forward * _moveInput.y;
            _dashDirection = inputDir.sqrMagnitude > 0.01f ? inputDir.normalized : transform.forward;

            IsDashing = true;
            _dashEndTime = Time.time + dashDuration;
            _nextDashTime = Time.time + dashCooldown;

            OnDashStarted?.Invoke();
        }

        private void UpdateMovement()
        {
            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = groundedStickVelocity;
            }
            else
            {
                _verticalVelocity += gravity * Time.deltaTime;
            }

            if (IsDashing)
            {
                if (Time.time >= _dashEndTime)
                {
                    IsDashing = false;
                }
                else
                {
                    Vector3 dashMotion = _dashDirection * dashSpeed;
                    dashMotion.y = _verticalVelocity;
                    _controller.Move(dashMotion * Time.deltaTime);
                    return;
                }
            }

            Vector3 inputDir = transform.right * _moveInput.x + transform.forward * _moveInput.y;
            if (inputDir.sqrMagnitude > 1f)
            {
                inputDir.Normalize();
            }

            float accel = _controller.isGrounded ? groundAcceleration : airAcceleration;
            Vector3 targetHorizontal = inputDir * moveSpeed;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetHorizontal, accel * Time.deltaTime);

            Vector3 finalVelocity = _horizontalVelocity + _impactVelocity;
            finalVelocity.y = _verticalVelocity;

            _controller.Move(finalVelocity * Time.deltaTime);

            if (_impactVelocity.sqrMagnitude > 0.001f)
            {
                _impactVelocity = Vector3.Lerp(_impactVelocity, Vector3.zero, knockbackDamping * Time.deltaTime);
            }
            else
            {
                _impactVelocity = Vector3.zero;
            }
        }

        private void UpdateCameraFov()
        {
            if (playerCamera == null)
            {
                return;
            }

            float targetFov = IsDashing ? _baseFov + dashFovBoost : _baseFov;
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, fovLerpSpeed * Time.deltaTime);
        }

        private void ResolveInputActions()
        {
            if (_playerInput == null || _playerInput.actions == null)
            {
                Debug.LogError("[PlayerMovement] PlayerInput or its Actions asset is missing. Assign Assets/InputSystem_Actions on PlayerInput.", this);
                return;
            }

            _moveAction = _playerInput.actions.FindAction("Move");
            _lookAction = _playerInput.actions.FindAction("Look");
            // Prefer "Dash" if added to InputSystem_Actions, otherwise reuse "Sprint" (Left Shift / Left Stick Press).
            _dashAction = _playerInput.actions.FindAction("Dash") ?? _playerInput.actions.FindAction("Sprint");
        }

        private bool IsUsingGamepad()
        {
            return _playerInput != null && _playerInput.currentControlScheme == "Gamepad";
        }

        private void ConfigureController()
        {
            if (_controller == null) _controller = GetComponent<CharacterController>();
            if (_controller == null) return;

            _controller.center = new Vector3(0f, 1f, 0f);
            _controller.radius = 0.4f;
            _controller.height = 2f;
            _controller.stepOffset = 0.35f;
            _controller.slopeLimit = 45f;
        }

        private void AutoAssignReferences()
        {
            if (cameraRoot == null)
            {
                Transform found = transform.Find("CameraRoot");
                if (found != null) cameraRoot = found;
            }

            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
            }
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}

using System.Collections.Generic;
using Colosseum.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Connects PlayerInput (Attack, Secondary, WeaponScroll) and 1-5 number keys to WeaponInventory,
    /// drives DUSK/DOOM-style viewmodel sway/bob/recoil, and draws a crisp retro crosshair + hitmarker.
    /// </summary>
    [RequireComponent(typeof(PlayerInput), typeof(WeaponInventory))]
    public class WeaponController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform weaponHolder;
        [SerializeField] private Transform attackOrigin;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Switching")]
        [SerializeField] private float scrollSwitchCooldown = 0.12f;

        [Header("DUSK / DOOM Weapon Feel")]
        [SerializeField] private float swayAmount = 0.018f;
        [SerializeField] private float maxSway = 0.05f;
        [SerializeField] private float swaySmooth = 12f;
        [SerializeField] private float bobFrequency = 11f;
        [SerializeField] private float bobAmplitude = 0.028f;
        [SerializeField] private float strafeTiltDegrees = 2.5f;
        [SerializeField] private float cameraPunchReturnSpeed = 14f;

        [Header("Retro Crosshair & Hitmarker")]
        [SerializeField] private bool showRetroCrosshair = true;
        [SerializeField] private float hitmarkerDuration = 0.14f;

        public Transform AttackOrigin => attackOrigin;
        public LayerMask HitMask => hitMask;
        public WeaponBase ActiveWeaponBehaviour => _activeBehaviour;

        private PlayerInput _playerInput;
        private WeaponInventory _inventory;
        private PlayerHealth _playerHealth;

        private InputAction _attackAction;
        private InputAction _secondaryAction;
        private InputAction _scrollAction;
        private InputAction _moveAction;
        private InputAction _lookAction;

        private readonly Dictionary<WeaponDataSO, WeaponBase> _spawnedWeapons = new();
        private WeaponBase _unarmedFallback;
        private WeaponBase _activeBehaviour;
        private float _nextScrollTime;

        private Vector3 _holderBasePos;
        private Quaternion _holderBaseRot;
        private bool _hasHolderBase;
        private float _bobTimer;

        private Vector2 _currentPunch;
        private float _hitmarkerUntil;
        private Texture2D _pixelTex;

        private void Reset()
        {
            AutoAssignReferences();
        }

        private void Awake()
        {
            _playerInput = GetComponent<PlayerInput>();
            _inventory = GetComponent<WeaponInventory>();
            _playerHealth = GetComponent<PlayerHealth>();

            AutoAssignReferences();
            ResolveInputActions();

            if (weaponHolder != null)
            {
                _holderBasePos = weaponHolder.localPosition;
                _holderBaseRot = weaponHolder.localRotation;
                _hasHolderBase = true;
            }
        }

        private void OnEnable()
        {
            _inventory.OnInventoryReset += HandleInventoryReset;
            _inventory.OnActiveWeaponChanged += HandleActiveWeaponChanged;

            if (_attackAction != null)
            {
                _attackAction.started += HandleAttackStarted;
                _attackAction.canceled += HandleAttackCanceled;
            }

            if (_secondaryAction != null)
            {
                _secondaryAction.started += HandleSecondaryStarted;
                _secondaryAction.canceled += HandleSecondaryCanceled;
            }

            if (_inventory.ActiveWeapon != null)
            {
                EquipWeapon(_inventory.ActiveWeapon);
            }
            else
            {
                EquipUnarmedFallback();
            }
        }

        private void OnDisable()
        {
            _inventory.OnInventoryReset -= HandleInventoryReset;
            _inventory.OnActiveWeaponChanged -= HandleActiveWeaponChanged;

            if (_attackAction != null)
            {
                _attackAction.started -= HandleAttackStarted;
                _attackAction.canceled -= HandleAttackCanceled;
            }

            if (_secondaryAction != null)
            {
                _secondaryAction.started -= HandleSecondaryStarted;
                _secondaryAction.canceled -= HandleSecondaryCanceled;
            }
        }

        private void Update()
        {
            HandleScrollSwitch();
            HandleNumberKeySwitch();
            UpdateWeaponHolderJuice();
            UpdateCameraPunch();
        }

        public void ApplyViewPunch(Vector2 punch)
        {
            _currentPunch += punch;
        }

        public void NotifyWeaponHit(float intensity, int swingDir)
        {
            _hitmarkerUntil = Time.time + hitmarkerDuration;
            ApplyViewPunch(new Vector2(-2.2f * intensity, 1.4f * swingDir * intensity));
        }

        private void OnGUI()
        {
            if (!showRetroCrosshair || Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            if (_pixelTex == null)
            {
                _pixelTex = Texture2D.whiteTexture;
            }

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            // Crisp 4px retro center dot
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.DrawTexture(new Rect(cx - 2f, cy - 2f, 4f, 4f), _pixelTex);

            // Flash red-orange hitmarker cross on impact
            if (Time.time <= _hitmarkerUntil)
            {
                GUI.color = new Color(1f, 0.35f, 0.15f, 0.95f);
                const float gap = 6f;
                const float len = 7f;
                const float thick = 2f;

                GUI.DrawTexture(new Rect(cx - gap - len, cy - thick * 0.5f, len, thick), _pixelTex);
                GUI.DrawTexture(new Rect(cx + gap, cy - thick * 0.5f, len, thick), _pixelTex);
                GUI.DrawTexture(new Rect(cx - thick * 0.5f, cy - gap - len, thick, len), _pixelTex);
                GUI.DrawTexture(new Rect(cx - thick * 0.5f, cy + gap, thick, len), _pixelTex);
            }

            GUI.color = Color.white;
        }

        private void UpdateWeaponHolderJuice()
        {
            if (!_hasHolderBase || weaponHolder == null)
            {
                return;
            }

            Vector2 look = _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
            Vector2 move = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;

            // Mouse/Stick sway
            float swayX = Mathf.Clamp(-look.x * swayAmount * 0.1f, -maxSway, maxSway);
            float swayY = Mathf.Clamp(-look.y * swayAmount * 0.1f, -maxSway, maxSway);

            // Run bob
            Vector3 bobOffset = Vector3.zero;
            if (move.sqrMagnitude > 0.05f)
            {
                _bobTimer += Time.deltaTime * bobFrequency;
                bobOffset.x = Mathf.Cos(_bobTimer * 0.5f) * bobAmplitude;
                bobOffset.y = Mathf.Abs(Mathf.Sin(_bobTimer)) * -bobAmplitude;
            }
            else
            {
                _bobTimer = 0f;
            }

            Vector3 targetPos = _holderBasePos + new Vector3(swayX, swayY, 0f) + bobOffset;
            weaponHolder.localPosition = Vector3.Lerp(weaponHolder.localPosition, targetPos, swaySmooth * Time.deltaTime);

            Quaternion targetRot = _holderBaseRot * Quaternion.Euler(0f, 0f, -move.x * strafeTiltDegrees);
            weaponHolder.localRotation = Quaternion.Slerp(weaponHolder.localRotation, targetRot, swaySmooth * Time.deltaTime);
        }

        private void UpdateCameraPunch()
        {
            if (attackOrigin == null) return;

            _currentPunch = Vector2.Lerp(_currentPunch, Vector2.zero, cameraPunchReturnSpeed * Time.deltaTime);
            attackOrigin.localRotation = Quaternion.Euler(_currentPunch.x, _currentPunch.y, 0f);
        }

        private void HandleAttackStarted(InputAction.CallbackContext _) => _activeBehaviour?.OnPrimaryPressed();
        private void HandleAttackCanceled(InputAction.CallbackContext _) => _activeBehaviour?.OnPrimaryReleased();
        private void HandleSecondaryStarted(InputAction.CallbackContext _) => _activeBehaviour?.OnSecondaryPressed();
        private void HandleSecondaryCanceled(InputAction.CallbackContext _) => _activeBehaviour?.OnSecondaryReleased();

        private void HandleScrollSwitch()
        {
            if (_scrollAction == null || Time.time < _nextScrollTime) return;

            float scroll = _scrollAction.ReadValue<float>();
            if (Mathf.Abs(scroll) < 0.1f) return;

            _nextScrollTime = Time.time + scrollSwitchCooldown;
            if (scroll > 0f) _inventory.SelectNext();
            else _inventory.SelectPrevious();
        }

        private void HandleNumberKeySwitch()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.digit1Key.wasPressedThisFrame) _inventory.SelectIndex(0);
            else if (kb.digit2Key.wasPressedThisFrame) _inventory.SelectIndex(1);
            else if (kb.digit3Key.wasPressedThisFrame) _inventory.SelectIndex(2);
            else if (kb.digit4Key.wasPressedThisFrame) _inventory.SelectIndex(3);
            else if (kb.digit5Key.wasPressedThisFrame) _inventory.SelectIndex(4);
        }

        private void HandleActiveWeaponChanged(int _, WeaponDataSO data) => EquipWeapon(data);

        private void HandleInventoryReset()
        {
            foreach (WeaponBase weapon in _spawnedWeapons.Values)
            {
                if (weapon != null)
                {
                    weapon.ResetWeaponState();
                }
            }

            _unarmedFallback?.ResetWeaponState();
        }

        private void EquipWeapon(WeaponDataSO data)
        {
            if (_activeBehaviour != null)
            {
                _activeBehaviour.OnUnequip();
                _activeBehaviour = null;
            }

            if (data == null)
            {
                EquipUnarmedFallback();
                return;
            }

            if (!_spawnedWeapons.TryGetValue(data, out WeaponBase behaviour) || behaviour == null)
            {
                behaviour = CreateWeaponInstance(data);
                _spawnedWeapons[data] = behaviour;
            }

            _activeBehaviour = behaviour;
            _activeBehaviour.OnEquip();
        }

        private void EquipUnarmedFallback()
        {
            if (_unarmedFallback == null)
            {
                Transform parent = weaponHolder != null ? weaponHolder : transform;
                GameObject root = new GameObject("Placeholder_Unarmed");
                root.transform.SetParent(parent, false);
                root.transform.localPosition = new Vector3(0.28f, -0.28f, 0.45f);

                GameObject fist = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fist.transform.SetParent(root.transform, false);
                fist.transform.localScale = new Vector3(0.11f, 0.11f, 0.18f);
                Destroy(fist.GetComponent<Collider>());

                if (fist.TryGetComponent(out Renderer rend))
                {
                    rend.material.color = new Color(0.92f, 0.75f, 0.62f);
                }

                _unarmedFallback = root.AddComponent<UnarmedWeapon>();
                _unarmedFallback.Initialize(null, this, _playerHealth, _inventory);
            }

            _activeBehaviour = _unarmedFallback;
            _activeBehaviour.OnEquip();
        }

        private WeaponBase CreateWeaponInstance(WeaponDataSO data)
        {
            Transform parent = weaponHolder != null ? weaponHolder : transform;
            GameObject instance = data.ViewmodelPrefab != null
                ? Instantiate(data.ViewmodelPrefab, parent)
                : CreatePlaceholderViewmodel(data, parent);

            instance.name = $"Wep_{data.WeaponType}";

            foreach (Renderer rend in instance.GetComponentsInChildren<Renderer>(true))
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            WeaponBase behaviour = instance.GetComponent<WeaponBase>();
            if (behaviour == null)
            {
                behaviour = AttachBehaviourByType(instance, data.WeaponType);
            }

            behaviour.Initialize(data, this, _playerHealth, _inventory);
            return behaviour;
        }

        private static WeaponBase AttachBehaviourByType(GameObject target, WeaponType type)
        {
            return type switch
            {
                WeaponType.Longsword => target.AddComponent<LongswordWeapon>(),
                WeaponType.Shortsword => target.AddComponent<ShortswordWeapon>(),
                WeaponType.Dagger => target.AddComponent<DaggerWeapon>(),
                WeaponType.Axe => target.AddComponent<AxeWeapon>(),
                WeaponType.Bow => target.AddComponent<BowWeapon>(),
                _ => target.AddComponent<LongswordWeapon>()
            };
        }

        private static GameObject CreatePlaceholderViewmodel(WeaponDataSO data, Transform parent)
        {
            GameObject root = new GameObject($"Placeholder_{data.WeaponType}");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0.32f, -0.26f, 0.55f);

            GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.transform.SetParent(root.transform, false);
            Destroy(mesh.GetComponent<Collider>());

            mesh.transform.localScale = data.WeaponType switch
            {
                WeaponType.Longsword => new Vector3(0.06f, 0.08f, 0.95f),
                WeaponType.Shortsword => new Vector3(0.05f, 0.07f, 0.6f),
                WeaponType.Dagger => new Vector3(0.035f, 0.05f, 0.38f),
                WeaponType.Axe => new Vector3(0.12f, 0.25f, 0.65f),
                WeaponType.Bow => new Vector3(0.06f, 0.7f, 0.08f),
                _ => new Vector3(0.06f, 0.08f, 0.7f)
            };

            if (mesh.TryGetComponent(out Renderer rend))
            {
                rend.material.color = data.PlaceholderColor;
            }

            return root;
        }

        private void ResolveInputActions()
        {
            if (_playerInput == null || _playerInput.actions == null) return;

            _attackAction = _playerInput.actions.FindAction("Attack");
            _secondaryAction = _playerInput.actions.FindAction("Secondary");
            _scrollAction = _playerInput.actions.FindAction("WeaponScroll");
            _moveAction = _playerInput.actions.FindAction("Move");
            _lookAction = _playerInput.actions.FindAction("Look");
        }

        private void AutoAssignReferences()
        {
            if (attackOrigin == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) attackOrigin = cam.transform;
            }

            if (weaponHolder == null && attackOrigin != null)
            {
                Transform found = attackOrigin.Find("WeaponHolder");
                if (found != null) weaponHolder = found;
            }
        }
    }
}

using System.Collections.Generic;
using Colosseum.Core.Run;
using Colosseum.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Bottom-left weapon list displaying only owned weapons packed tightly (no empty gaps),
    /// ordered: Shortsword -> Longsword -> Dagger -> Axe -> Bow.
    /// Active weapon is bright/opaque; inactive weapons are dimmed.
    /// </summary>
    public class WeaponBarUI : MonoBehaviour
    {
        private sealed class SlotWidget
        {
            public GameObject Root;
            public CanvasGroup Group;
            public Image Background;
            public Image Accent;
            public Image Icon;
            public Text Label;
        }

        [Header("Scene References")]
        [SerializeField] private WeaponInventory weaponInventory;

        [Header("Hierarchy TMP Text Slots (Bottom-to-Top: weapon 1 .. weapon 5)")]
        [SerializeField] private List<TMP_Text> weaponTextSlots = new();
        [SerializeField] private bool showKeyNumber = false;
        [SerializeField] private Color activeTextColor = Color.white;
        [SerializeField] private Color inactiveTextColor = new Color(1f, 1f, 1f, 0.42f);

        [Header("Optional Legacy Container (Used only if weaponTextSlots is empty)")]
        [SerializeField] private Transform _container;

        private readonly List<SlotWidget> _slots = new();
        private readonly List<WeaponDataSO> _sortedOwned = new();
        private Font _font;
        private bool _isGameOver;
        private bool _isPaused;

        private void Awake()
        {
            if (weaponInventory == null)
            {
                weaponInventory = FindAnyObjectByType<WeaponInventory>();
            }

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (weaponTextSlots.Count == 0 && _container == null)
            {
                BuildRuntimeUI();
            }
        }

        private void OnEnable()
        {
            if (weaponInventory == null)
            {
                weaponInventory = FindAnyObjectByType<WeaponInventory>();
            }

            if (weaponInventory != null)
            {
                weaponInventory.OnInventoryChanged += RebuildSlots;
                weaponInventory.OnActiveWeaponChanged += HandleActiveWeaponChanged;
            }

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunEnded += HandleRunEnded;
                RunManager.Instance.OnRunReset += HandleRunReset;
            }

            PauseMenuUI.OnPauseStateChanged += HandlePauseChanged;
            RebuildSlots();
        }

        private void OnDisable()
        {
            if (weaponInventory != null)
            {
                weaponInventory.OnInventoryChanged -= RebuildSlots;
                weaponInventory.OnActiveWeaponChanged -= HandleActiveWeaponChanged;
            }

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunEnded -= HandleRunEnded;
                RunManager.Instance.OnRunReset -= HandleRunReset;
            }

            PauseMenuUI.OnPauseStateChanged -= HandlePauseChanged;
        }

        private void HandlePauseChanged(bool paused)
        {
            _isPaused = paused;
            if (paused || _isGameOver)
            {
                HideAllSlots();
            }
            else
            {
                RebuildSlots();
            }
        }

        private void HandleRunEnded(RunManager.RunSummary _)
        {
            _isGameOver = true;
            HideAllSlots();
        }

        private void HandleRunReset()
        {
            _isGameOver = false;
            if (!_isPaused)
            {
                RebuildSlots();
            }
        }

        private void HandleActiveWeaponChanged(int activeIndex, WeaponDataSO _)
        {
            if (weaponTextSlots.Count > 0)
            {
                UpdateTextSlotVisuals();
                return;
            }

            UpdateSelectionVisuals(activeIndex);
        }

        private void HideAllSlots()
        {
            for (int i = 0; i < weaponTextSlots.Count; i++)
            {
                if (weaponTextSlots[i] != null)
                {
                    weaponTextSlots[i].gameObject.SetActive(false);
                }
            }

            if (_container != null)
            {
                _container.gameObject.SetActive(false);
            }
        }

        private void RebuildSlots()
        {
            if (weaponInventory == null) return;

            BuildSortedOwnedList();

            if (weaponTextSlots.Count > 0)
            {
                for (int i = 0; i < weaponTextSlots.Count; i++)
                {
                    TMP_Text slot = weaponTextSlots[i];
                    if (slot == null) continue;

                    if (i < _sortedOwned.Count)
                    {
                        WeaponDataSO wep = _sortedOwned[i];
                        int invIndex = GetInventoryIndex(wep);
                        slot.gameObject.SetActive(true);
                        slot.text = showKeyNumber && invIndex >= 0
                            ? $"[{invIndex + 1}] {wep.DisplayName}"
                            : wep.DisplayName;
                    }
                    else
                    {
                        slot.gameObject.SetActive(false);
                    }
                }

                UpdateTextSlotVisuals();
                return;
            }

            if (_container == null) return;

            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Root != null)
                {
                    Destroy(_slots[i].Root);
                }
            }
            _slots.Clear();

            _container.gameObject.SetActive(_sortedOwned.Count > 0);
            if (_sortedOwned.Count == 0) return;

            for (int i = 0; i < _sortedOwned.Count; i++)
            {
                _slots.Add(CreateSlot(i, _sortedOwned[i]));
            }

            UpdateSelectionVisuals(weaponInventory.ActiveIndex);
        }

        private void UpdateTextSlotVisuals()
        {
            WeaponDataSO activeWeapon = weaponInventory != null ? weaponInventory.ActiveWeapon : null;

            for (int i = 0; i < weaponTextSlots.Count; i++)
            {
                TMP_Text slot = weaponTextSlots[i];
                if (slot == null || !slot.gameObject.activeSelf || i >= _sortedOwned.Count) continue;

                bool isActive = _sortedOwned[i] == activeWeapon;
                slot.color = isActive ? activeTextColor : inactiveTextColor;
            }
        }

        private void BuildSortedOwnedList()
        {
            _sortedOwned.Clear();
            IReadOnlyList<WeaponDataSO> owned = weaponInventory.OwnedWeapons;
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i] != null)
                {
                    _sortedOwned.Add(owned[i]);
                }
            }

            _sortedOwned.Sort((a, b) => GetCanonicalOrder(a.WeaponType).CompareTo(GetCanonicalOrder(b.WeaponType)));
        }

        private static int GetCanonicalOrder(WeaponType type)
        {
            return type switch
            {
                WeaponType.Shortsword => 0, // ดาบปกติ
                WeaponType.Longsword => 1,  // ดาบใหญ่
                WeaponType.Dagger => 2,     // ดาบสั้น/มีด
                WeaponType.Axe => 3,        // ขวาน
                WeaponType.Bow => 4,        // ธนู
                _ => 99
            };
        }

        private int GetInventoryIndex(WeaponDataSO weapon)
        {
            IReadOnlyList<WeaponDataSO> owned = weaponInventory.OwnedWeapons;
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i] == weapon) return i;
            }
            return -1;
        }

        private void UpdateSelectionVisuals(int activeIndex)
        {
            WeaponDataSO activeWeapon = weaponInventory != null ? weaponInventory.ActiveWeapon : null;
            for (int i = 0; i < _slots.Count; i++)
            {
                SlotWidget slot = _slots[i];
                bool isActive = i < _sortedOwned.Count ? _sortedOwned[i] == activeWeapon : i == activeIndex;
                slot.Group.alpha = isActive ? 1f : 0.42f;
                slot.Background.color = isActive
                    ? new Color(0.18f, 0.14f, 0.12f, 0.95f)
                    : new Color(0.08f, 0.08f, 0.1f, 0.75f);
                slot.Accent.gameObject.SetActive(isActive);
            }
        }

        private SlotWidget CreateSlot(int index, WeaponDataSO weapon)
        {
            GameObject root = new GameObject($"WeaponSlot_{index + 1}", typeof(RectTransform));
            root.transform.SetParent(_container, false);

            LayoutElement le = root.AddComponent<LayoutElement>();
            le.preferredWidth = 76f;
            le.preferredHeight = 76f;

            CanvasGroup group = root.AddComponent<CanvasGroup>();
            Image bg = root.AddComponent<Image>();
            bg.raycastTarget = false;

            GameObject accentObj = new GameObject("ActiveBar", typeof(RectTransform));
            accentObj.transform.SetParent(root.transform, false);
            RectTransform accentRt = accentObj.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 1f);
            accentRt.anchorMax = new Vector2(1f, 1f);
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.sizeDelta = new Vector2(0f, 4f);
            Image accent = accentObj.AddComponent<Image>();
            accent.color = new Color(0.95f, 0.72f, 0.24f);
            accent.raycastTarget = false;

            Image iconImg = null;
            if (weapon.Icon != null)
            {
                GameObject iconObj = new GameObject("Icon", typeof(RectTransform));
                iconObj.transform.SetParent(root.transform, false);
                RectTransform iconRt = iconObj.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 0.55f);
                iconRt.anchorMax = new Vector2(0.5f, 0.55f);
                iconRt.sizeDelta = new Vector2(32f, 32f);
                iconImg = iconObj.AddComponent<Image>();
                iconImg.sprite = weapon.Icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
            }

            GameObject textObj = new GameObject("Label", typeof(RectTransform));
            textObj.transform.SetParent(root.transform, false);
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(6f, 4f);
            textRt.offsetMax = new Vector2(-6f, weapon.Icon != null ? -28f : -4f);

            Text label = textObj.AddComponent<Text>();
            label.font = _font;
            label.text = $"[{index + 1}] {weapon.DisplayName}";
            label.fontSize = 15;
            label.fontStyle = FontStyle.Bold;
            label.alignment = weapon.Icon != null ? TextAnchor.LowerCenter : TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;

            return new SlotWidget
            {
                Root = root,
                Group = group,
                Background = bg,
                Accent = accent,
                Icon = iconImg,
                Label = label
            };
        }

        private void BuildRuntimeUI()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 55;

            if (GetComponent<CanvasScaler>() == null)
            {
                CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
            }

            GameObject bar = new GameObject("WeaponBarContainer", typeof(RectTransform));
            bar.transform.SetParent(transform, false);
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(28f, 24f);
            rt.sizeDelta = new Vector2(900f, 68f);

            HorizontalLayoutGroup layout = bar.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.LowerLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            _container = bar.transform;
        }
    }
}

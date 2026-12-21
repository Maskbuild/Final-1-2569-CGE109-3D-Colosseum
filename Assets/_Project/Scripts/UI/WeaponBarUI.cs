using System.Collections.Generic;
using Colosseum.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Bottom-left dynamic weapon bar displaying all owned weapons in WeaponInventory.
    /// Active weapon is bright/opaque; inactive weapons are dimmed (DEC-010).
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

        [SerializeField] private WeaponInventory weaponInventory;
        [SerializeField] private Transform _container;

        private readonly List<SlotWidget> _slots = new();
        private Font _font;

        private void Awake()
        {
            if (weaponInventory == null)
            {
                weaponInventory = FindAnyObjectByType<WeaponInventory>();
            }

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_container == null)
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

            RebuildSlots();
        }

        private void OnDisable()
        {
            if (weaponInventory != null)
            {
                weaponInventory.OnInventoryChanged -= RebuildSlots;
                weaponInventory.OnActiveWeaponChanged -= HandleActiveWeaponChanged;
            }
        }

        private void HandleActiveWeaponChanged(int activeIndex, WeaponDataSO _)
        {
            UpdateSelectionVisuals(activeIndex);
        }

        private void RebuildSlots()
        {
            if (_container == null || weaponInventory == null) return;

            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Root != null)
                {
                    Destroy(_slots[i].Root);
                }
            }
            _slots.Clear();

            IReadOnlyList<WeaponDataSO> owned = weaponInventory.OwnedWeapons;
            _container.gameObject.SetActive(owned.Count > 0);
            if (owned.Count == 0)
            {
                return;
            }

            for (int i = 0; i < owned.Count; i++)
            {
                WeaponDataSO wep = owned[i];
                if (wep == null) continue;
                _slots.Add(CreateSlot(i, wep));
            }

            UpdateSelectionVisuals(weaponInventory.ActiveIndex);
        }

        private void UpdateSelectionVisuals(int activeIndex)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                SlotWidget slot = _slots[i];
                bool isActive = i == activeIndex;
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
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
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

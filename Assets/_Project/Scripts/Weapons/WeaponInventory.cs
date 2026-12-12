using System;
using System.Collections.Generic;
using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Holds all weapons owned during the current Roguelike run, active selection index,
    /// and enemy-drop-only arrow ammo.
    /// </summary>
    public class WeaponInventory : MonoBehaviour
    {
        [Header("Starter Loadout")]
        [SerializeField] private List<WeaponDataSO> starterWeapons = new();
        [SerializeField] private int startingArrows = 0;

        [Header("Debug")]
        [SerializeField] private bool debugLogs = true;

        public event Action OnInventoryChanged;
        public event Action OnInventoryReset;
        public event Action<int, WeaponDataSO> OnActiveWeaponChanged;
        public event Action<int> OnArrowsChanged;

        public IReadOnlyList<WeaponDataSO> OwnedWeapons => _ownedWeapons;
        public int ActiveIndex { get; private set; } = -1;
        public WeaponDataSO ActiveWeapon =>
            ActiveIndex >= 0 && ActiveIndex < _ownedWeapons.Count ? _ownedWeapons[ActiveIndex] : null;
        public int Arrows { get; private set; }

        private readonly List<WeaponDataSO> _ownedWeapons = new();

        private void Awake()
        {
            ResetInventory();
        }

        /// <summary>
        /// Wipes all purchased/looted weapons & arrows and restores starter loadout (Roguelike reset).
        /// </summary>
        public void ResetInventory()
        {
            _ownedWeapons.Clear();
            ActiveIndex = -1;
            Arrows = Mathf.Max(0, startingArrows);

            foreach (WeaponDataSO weapon in starterWeapons)
            {
                if (weapon != null && !_ownedWeapons.Contains(weapon))
                {
                    _ownedWeapons.Add(weapon);
                }
            }

            if (_ownedWeapons.Count > 0)
            {
                ActiveIndex = 0;
            }

            OnInventoryReset?.Invoke();
            OnInventoryChanged?.Invoke();
            OnActiveWeaponChanged?.Invoke(ActiveIndex, ActiveWeapon);
            OnArrowsChanged?.Invoke(Arrows);
        }

        public bool HasWeapon(WeaponDataSO weapon)
        {
            return weapon != null && _ownedWeapons.Contains(weapon);
        }

        public bool HasWeapon(WeaponType type)
        {
            foreach (WeaponDataSO weapon in _ownedWeapons)
            {
                if (weapon != null && weapon.WeaponType == type)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Grants a weapon immediately (e.g. from Shop purchase).
        /// </summary>
        public bool AddWeapon(WeaponDataSO weapon, bool autoEquip = true)
        {
            if (weapon == null || _ownedWeapons.Contains(weapon))
            {
                return false;
            }

            _ownedWeapons.Add(weapon);
            OnInventoryChanged?.Invoke();

            if (debugLogs)
            {
                Debug.Log($"[WeaponInventory] Acquired: {weapon.DisplayName}", this);
            }

            if (autoEquip || ActiveIndex < 0)
            {
                SelectIndex(_ownedWeapons.Count - 1);
            }

            return true;
        }

        public void SelectIndex(int index)
        {
            if (_ownedWeapons.Count == 0 || index < 0 || index >= _ownedWeapons.Count)
            {
                return;
            }

            if (ActiveIndex == index)
            {
                return;
            }

            ActiveIndex = index;
            WeaponDataSO selected = ActiveWeapon;

            if (debugLogs && selected != null)
            {
                Debug.Log($"[WeaponInventory] Equipped [{index + 1}]: {selected.DisplayName}", this);
            }

            OnActiveWeaponChanged?.Invoke(ActiveIndex, selected);
        }

        public void SelectNext()
        {
            if (_ownedWeapons.Count <= 1) return;
            SelectIndex((ActiveIndex + 1) % _ownedWeapons.Count);
        }

        public void SelectPrevious()
        {
            if (_ownedWeapons.Count <= 1) return;
            int prev = (ActiveIndex - 1 + _ownedWeapons.Count) % _ownedWeapons.Count;
            SelectIndex(prev);
        }

        public void AddArrows(int amount)
        {
            if (amount <= 0) return;

            Arrows += amount;
            OnArrowsChanged?.Invoke(Arrows);

            if (debugLogs)
            {
                Debug.Log($"[WeaponInventory] +{amount} Arrow(s) | Total: {Arrows}", this);
            }
        }

        public bool TryConsumeArrow()
        {
            if (Arrows <= 0) return false;

            Arrows--;
            OnArrowsChanged?.Invoke(Arrows);
            return true;
        }
    }
}

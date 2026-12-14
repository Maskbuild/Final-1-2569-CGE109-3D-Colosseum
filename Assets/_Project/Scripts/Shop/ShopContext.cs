using Colosseum.Core.Wave;
using Colosseum.Player;
using Colosseum.Weapons;
using UnityEngine;

namespace Colosseum.Shop
{
    /// <summary>
    /// Runtime player and world references passed to ShopItemSO implementations
    /// so new item types can validate and apply effects without scene lookups.
    /// </summary>
    public sealed class ShopContext
    {
        public GameObject Player { get; }
        public PlayerWallet Wallet { get; }
        public PlayerHealth Health { get; }
        public WeaponInventory WeaponInventory { get; }
        public WaveManager WaveManager { get; }
        public ShopManager ShopManager { get; }

        public int CurrentWave => WaveManager != null ? WaveManager.CurrentWaveNumber : 0;

        public ShopContext(
            GameObject player,
            PlayerWallet wallet,
            PlayerHealth health,
            WeaponInventory weaponInventory,
            WaveManager waveManager,
            ShopManager shopManager)
        {
            Player = player;
            Wallet = wallet;
            Health = health;
            WeaponInventory = weaponInventory;
            WaveManager = waveManager;
            ShopManager = shopManager;
        }
    }
}

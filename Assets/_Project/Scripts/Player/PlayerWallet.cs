using System;
using UnityEngine;

namespace Colosseum.Player
{
    /// <summary>
    /// Tracks the player's current Gold during a run and notifies HUD/Shop listeners.
    /// </summary>
    public class PlayerWallet : MonoBehaviour
    {
        [SerializeField] private int startingGold = 0;
        [SerializeField] private bool debugLogs = true;

        public int Gold { get; private set; }

        public event Action<int> OnGoldChanged;

        private void Awake()
        {
            Gold = Mathf.Max(0, startingGold);
        }

        private void Start()
        {
            OnGoldChanged?.Invoke(Gold);
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            OnGoldChanged?.Invoke(Gold);

            if (debugLogs)
            {
                Debug.Log($"[PlayerWallet] +{amount} Gold (Total: {Gold})", this);
            }
        }

        public bool TrySpendGold(int amount)
        {
            if (amount <= 0) return true;
            if (Gold < amount) return false;

            Gold -= amount;
            OnGoldChanged?.Invoke(Gold);

            if (debugLogs)
            {
                Debug.Log($"[PlayerWallet] -{amount} Gold (Remaining: {Gold})", this);
            }
            return true;
        }

        public void ResetGold()
        {
            Gold = Mathf.Max(0, startingGold);
            OnGoldChanged?.Invoke(Gold);
        }
    }
}

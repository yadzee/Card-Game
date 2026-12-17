using System;
using Gameplay.Combat;
using UnityEngine;

namespace Gameplay.Characters
{
    public class Player : MonoBehaviour
    {
        private int _maxHealth;
        public int MaxHealth
        {
            get => _maxHealth;
            private set
            {
                _maxHealth = value >= 0 ? value : 0;
            }
        }
        private int _currentHealth;
        
        public int CurrentHealth
        {
            get => _currentHealth;
            private set
            {
                _currentHealth = value >= 0 ? value : 0;
                OnHealthChanged?.Invoke(_currentHealth);
            }
        }
        private bool _isDead;
        private bool _isEnergyExhausted;
        private const int EnergyMax = 3;

        private int _currentEnergy;

        [Header("Defeat Sequence Test")]
        [Tooltip("Temporary Play Mode shortcut for testing the defeat sequence. Disable it after verification.")]
        [SerializeField] private bool enableDefeatSequenceTestKey = true;
        [SerializeField] private KeyCode defeatSequenceTestKey = KeyCode.F10;

        public int CurrentEnergy
        {
            get => _currentEnergy;
            private set
            {
                _currentEnergy = value >= 0 ? value : 0;
                OnEnergyChanged?.Invoke(_currentEnergy);
            }
        }

        private int _block;

        public int Block
        {
            get => _block;
            private set
            {
                int newBlock = Mathf.Max(0, value);

                if (_block == newBlock)
                    return;

                _block = newBlock;
                OnBlockChanged?.Invoke(_block);
            }
        }
        
        public event Action<int> OnEnergyChanged;
        public event Action<int> OnHealthChanged;
        public event Action OnDeath;
        public event Action<int> OnBlockChanged;
        public event Action<int> OnBlockGained;
        public event Action<int> OnHealthDamageTaken;
        public event Action<DamageResult> OnDamageReceived;
        


        private void Awake()
        {
            MaxHealth = 30;
            CurrentHealth = MaxHealth;
            CurrentEnergy = EnergyMax;
            _isDead = false;
            _isEnergyExhausted = false;

            Debug.Log("Player is alive");
        }

        private void Update()
        {
            if (enableDefeatSequenceTestKey &&
                Input.GetKeyDown(defeatSequenceTestKey) &&
                !_isDead)
            {
                Debug.Log("Defeat sequence test key pressed: applying lethal damage.", this);
                TakeDamage(CurrentHealth + Block);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (!_isDead)
                {
                    TakeDamage(4);
                    Debug.Log("damage has taken");
                }
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                if (!_isEnergyExhausted)
                {
                    Debug.Log("SpendEnergy ");
                    SpendEnergy(1);
                }
            }

            if (Input.GetKeyDown(KeyCode.T))
            {
                RestoreEnergy(1);
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetBlock();
            }
        }

        public DamageResult TakeDamage(int damage, Transform attacker = null)
        {
            if (_isDead)
                return default;

            damage = Mathf.Max(0, damage);

            int healthBeforeDamage = CurrentHealth;
            int blockBeforeDamage = Block;

            int blockedDamage = Mathf.Min(Block, damage);
            Block -= blockedDamage;

            int currentDamage = damage - blockedDamage;
            CurrentHealth -= currentDamage;

            int actualBlockDamage = blockBeforeDamage - Block;
            int actualHealthDamage = healthBeforeDamage - CurrentHealth;

            if (actualHealthDamage > 0)
            {
                OnHealthDamageTaken?.Invoke(actualHealthDamage);
                Debug.Log("Player HP: " + CurrentHealth);
            }
            else
            {
                Debug.Log("Blocked");
            }

            DamageResult result = new DamageResult(
                actualBlockDamage,
                actualHealthDamage,
                attacker
            );
            
            Debug.Log(
                $"[DAMAGE TEST] Player | Block: {result.BlockDamage} | HP: {result.HealthDamage}"
            );

            if (actualBlockDamage > 0 || actualHealthDamage > 0)
                OnDamageReceived?.Invoke(result);

            CheckHealth();

            return result;
        }
        
        private void CheckHealth()
        {
            if (CurrentHealth <= 0 && !_isDead)
            {
                _isDead = true;
                OnDeath?.Invoke();
                Debug.Log("Player is dead");
            }
        }

        public void ResetBlock()
        {
            Block = 0;
            Debug.Log("ResetBlock. Current Block: " + Block);
        }

        public void GainBlock(int amount)
        {
            int blockBeforeGain = Block;
            Block += amount;

            int actualBlockGained = Block - blockBeforeGain;
            if (actualBlockGained > 0)
                OnBlockGained?.Invoke(actualBlockGained);

            Debug.Log($"Gain {amount} Block. Current Block: {Block}");
        }

        public void SpendEnergy(int amount)
        {
            if (CurrentEnergy > 0 && amount <= CurrentEnergy)
            {
                CurrentEnergy -= amount;
            }

            if (CurrentEnergy == 0)
            {
                _isEnergyExhausted = true;
                Debug.Log("Energy Exhausted");
            }
        }

        private void RestoreEnergy(int amount)
        {
            CurrentEnergy += amount;
            if (CurrentEnergy > 0)
            {
                _isEnergyExhausted = false;
            }

            Debug.Log("RestoreEnergy " + CurrentEnergy);
        }

        public void ResetEnergy()
        {
            CurrentEnergy = EnergyMax;
            _isEnergyExhausted = false;
            Debug.Log("Energy reset: " + CurrentEnergy);
        }
    }
}

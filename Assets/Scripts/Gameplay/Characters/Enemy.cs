using UnityEngine;
using Gameplay.Combat;
using System;

namespace Gameplay.Characters
{
    public abstract class Enemy : MonoBehaviour
    {
        protected readonly int DefaultDamage = 5;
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

        private int _maxHealth;
        public int MaxHealth => _maxHealth;
        private bool _isDead;
        

        [SerializeField] private int block;
        [SerializeField] private int blockAmount;

        public int Block
        {
            get => block;
            set
            {
                int newBlock = Mathf.Max(0, value);

                if (block == newBlock)
                    return;

                block = newBlock;
                OnBlockChanged?.Invoke(block);
            }
        }
        
        private int _vulnerable;
        public int Vulnerable
        {
            get => _vulnerable;
            private set
            {
                _vulnerable = value >= 0 ? value : 0;
                OnVulnerableChanged?.Invoke(_vulnerable);
            }
        }

        [SerializeField] private EnemyIntent currentIntent;
        public EnemyIntent CurrentIntent => currentIntent;

        public int IntentValue => GetIntentValue();

        private int GetIntentValue()
        {
            return currentIntent switch
            {
                EnemyIntent.Attack => CalculateAttackDamage(),
                EnemyIntent.Block => blockAmount,
                _ => 0
            };
        }
        public event Action<int> OnHealthChanged;
        public event Action OnDeath;
        public event Action<EnemyIntent, int> OnIntentChanged;
        public event Action<int> OnVulnerableChanged;
        public event Action<int> OnBlockChanged;
        public event Action<int> OnBlockGained;
        public event Action<DamageResult> OnDamageReceived;

        public abstract int CalculateAttackDamage();


        private void Awake()
        {
            _maxHealth = 30;
            CurrentHealth = _maxHealth;
            NotifyIntentChanged();
        }


        public DamageResult TakeDamage(int damage, Transform attacker = null)
        {
            Debug.Log($"Enemy TakeDamage: damage={damage}, block={Block}, health={CurrentHealth}");

            damage = Mathf.Max(0, damage);

            if (Vulnerable > 0)
                damage = Mathf.FloorToInt(damage * 1.5f);

            int healthBeforeDamage = CurrentHealth;
            int blockBeforeDamage = Block;

            int blockedDamage = Mathf.Min(Block, damage);
            Block -= blockedDamage;

            int currentDamage = damage - blockedDamage;
            CurrentHealth -= currentDamage;

            int actualBlockDamage = blockBeforeDamage - Block;
            int actualHealthDamage = healthBeforeDamage - CurrentHealth;

            Debug.Log($"Enemy HP: {CurrentHealth}");
            Debug.Log($"Enemy has taken {actualHealthDamage} damage");

            DamageResult result = new DamageResult(
                actualBlockDamage,
                actualHealthDamage,
                attacker
            );
            
            Debug.Log(
                $"[DAMAGE TEST] Enemy | Block: {result.BlockDamage} | HP: {result.HealthDamage}"
            );

            if (actualBlockDamage > 0 || actualHealthDamage > 0)
                OnDamageReceived?.Invoke(result);

            CheckHealth();

            return result;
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
        }
        
        private void CheckHealth()
        {
            if (CurrentHealth <= 0 && !_isDead)
            {
                _isDead = true;
                OnDeath?.Invoke();
                Debug.Log("Enemy is dead");
            }
        }

        public void Heal(int heal)

        {
            CurrentHealth += heal;
            if (CurrentHealth > _maxHealth)
                CurrentHealth = _maxHealth;
            Debug.Log($"Enemy has restored {heal} heal points");
        }

        public void ApplyVulnerable(int amount)
        {
            Vulnerable += amount;
            Debug.Log($"Enemy gained {amount} Vulnerable. Current Vulnerable: {Vulnerable}");
        }

        public void ReduceVulnerable()
        {
            Vulnerable -= 1;
            Debug.Log($"Current reduced Vulnerable: {Vulnerable}");
        }

        public void ChooseNextIntent()
        {
            currentIntent = (EnemyIntent)UnityEngine.Random.Range(0, 2);
            NotifyIntentChanged();
        }

        public EnemyAction ExecuteIntent()
        {
            switch (currentIntent)
            {
                case EnemyIntent.Attack:
                    return new EnemyAction(EnemyIntent.Attack, CalculateAttackDamage());

                case EnemyIntent.Block:
                    return new EnemyAction(EnemyIntent.Block, blockAmount);

                default:
                    return null;
            }
        }
        
        private void NotifyIntentChanged()
        {
            OnIntentChanged?.Invoke(CurrentIntent, IntentValue);
            Debug.Log($"New enemy intent: {CurrentIntent}, Value: {IntentValue}");
        }
        
    }
}

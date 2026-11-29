using UnityEngine;

namespace Gameplay.Combat
{
    public readonly struct DamageResult
    {
        public int BlockDamage { get; }
        public int HealthDamage { get; }
        public Transform Attacker { get; }

        public DamageResult(int blockDamage, int healthDamage, Transform attacker)
        {
            BlockDamage = blockDamage;
            HealthDamage = healthDamage;
            Attacker = attacker;
        }
    }
}
using Gameplay.Characters;
using UnityEngine;

namespace Gameplay.Cards.Effects
{
    [CreateAssetMenu(fileName = "DamageEffect", menuName = "Scriptable Objects/DamageEffect")]
    public class DamageEffect : CardEffect
    {
        [SerializeField] private int damage;
        public int Amount(float multiplier = 1f) => Mathf.FloorToInt(damage * multiplier);

        public override void Execute(Player player, Enemy enemy)
        {
            enemy.TakeDamage(damage, player.transform);
        }

        public void ExecuteMultiplier(Player player, Enemy enemy, float multiplier)
        {
            enemy.TakeDamage(
                Amount(multiplier),
                player.transform
            );
        }
    }
}

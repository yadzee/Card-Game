using Gameplay.Characters;
using UnityEngine;

namespace Gameplay.Cards.Effects
{
    [CreateAssetMenu(fileName = "BlockEffect", menuName = "Scriptable Objects/BlockEffect")]
    public class BlockEffect : CardEffect
    {
        [SerializeField] private int block;
        public int Amount(float multiplier = 1f) => Mathf.FloorToInt(block * multiplier);

        public override void Execute(Player player, Enemy enemy)
        {
            player.GainBlock(block);
        }

        public void ExecuteMultiplier(Player player, Enemy enemy, float multiplier)
        {
            player.GainBlock(Amount(multiplier));
        }
    }
}

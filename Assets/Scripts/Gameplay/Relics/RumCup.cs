using Gameplay.Cards;
using Gameplay.Cards.Effects;
using UnityEngine;

namespace Gameplay.Relics
{
    public class RumCup : MonoBehaviour
    {
        [SerializeField, Min(1)] private int triggerThreshold = 6;
        public enum Change { Charged, Activated, Spent, Expired }
        public event System.Action<Change> Changed;
        public int Threshold => triggerThreshold;
        public int Charges => IsActive ? triggerThreshold : _playedCards;
        private int _playedCards;
        private RumCupState _currentRumCupState;
        private CardEffect _chosenEffect;
        public const float EffectMultiplier = 2f;

        public bool IsActive => _currentRumCupState == RumCupState.WaitingForCard;

        public void RegisterCardPlayed()
        {
            if (IsActive)
                return;

            bool spent = _currentRumCupState == RumCupState.Spending;
            _currentRumCupState = RumCupState.Inactive;
            _playedCards++;

            if (_playedCards >= triggerThreshold)
                ActivateRumCupRelic();
            else
                Changed?.Invoke(spent ? Change.Spent : Change.Charged);
        }

        private void ActivateRumCupRelic()
        {
            _playedCards = 0;
            _currentRumCupState = RumCupState.WaitingForCard;

            Changed?.Invoke(Change.Activated);
        }

        public static bool IsEffectSuitable(CardEffect effect)
        {
            return effect is DamageEffect || effect is BlockEffect;
        }

        public static CardEffect FirstSuitableEffect(Card card)
        {
            if (card == null)
                return null;

            foreach (var effect in card.CardEffects)
                if (IsEffectSuitable(effect))
                    return effect;
            return null;
        }

        public CardEffect ChooseCard(Card card)
        {
            if (!IsActive) return null;
            var effect = FirstSuitableEffect(card);
            if (effect != null)
            {
                _chosenEffect = effect;
                _currentRumCupState = RumCupState.Spending;
            }
            return effect;
        }

        public float GetEffectMultiplier(CardEffect effect)
        {
            if (effect == _chosenEffect)
                return EffectMultiplier;

            return 1f;
        }

        public void ConsumeBonus()
        {
            _chosenEffect = null;
        }

        public void ResetAfterTurn()
        {
            if (!IsActive) return;
            _currentRumCupState = RumCupState.Inactive;
            Changed?.Invoke(Change.Expired);
        }

        private enum RumCupState
        {
            Inactive,
            WaitingForCard,
            Spending
        }
    }
}

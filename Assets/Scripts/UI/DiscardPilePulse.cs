using System.Collections;
using DG.Tweening;
using Tools.UI.Card;
using UnityEngine;

namespace UI
{
    [RequireComponent(typeof(UiCardGraveyard))]
    public sealed class DiscardPilePulse : MonoBehaviour
    {
        [SerializeField] private Transform pulseTarget;
        [Min(1f)]
        [Tooltip("Shared scale multiplier for the discard pile and its count.")]
        [SerializeField] private float pulseScaleMultiplier = 1.18f;
        [Min(0.01f)]
        [Tooltip("Duration of each grow and return phase, shared by the pile and count.")]
        [SerializeField] private float pulsePhaseDuration = 0.12f;
        [SerializeField] private Ease pulseEase = Ease.OutCubic;

        private UiCardGraveyard _graveyard;
        private Vector3 _baseScale;
        private int _lastCardCount;
        private Tween _activeTween;
        private DeckPileCounter _pileCounter;

        private void Start()
        {
            _graveyard = GetComponent<UiCardGraveyard>();
            if (_graveyard == null)
            {
                Debug.LogError("DiscardPilePulse requires a UiCardGraveyard component.", this);
                enabled = false;
                return;
            }

            if (pulseTarget == null)
            {
                Debug.LogError("DiscardPilePulse needs its visual pulse target assigned.", this);
                enabled = false;
                return;
            }

            _baseScale = pulseTarget.localScale;
            _lastCardCount = _graveyard.Cards?.Count ?? 0;
            _pileCounter = GetComponentInChildren<DeckPileCounter>(true);
            _graveyard.OnPileChanged += HandlePileChanged;
        }

        private void HandlePileChanged(IUiCard[] cards)
        {
            int cardCount = cards?.Length ?? 0;
            int newlyAddedCards = cardCount - _lastCardCount;
            _lastCardCount = cardCount;

            if (newlyAddedCards < 0)
            {
                _activeTween?.Kill();
                _activeTween = null;
                if (pulseTarget != null)
                    pulseTarget.localScale = _baseScale;
            }

            if (newlyAddedCards <= 0)
                return;

            int firstAddedCardIndex = cardCount - newlyAddedCards;
            for (int i = firstAddedCardIndex; i < cardCount; i++)
            {
                IUiCard card = cards[i];
                if (card != null)
                    StartCoroutine(PulseWhenCardArrives(card));
            }
        }

        private IEnumerator PulseWhenCardArrives(IUiCard card)
        {
            while (card != null && card.MonoBehavior != null && card.Movement.IsOperating)
                yield return null;

            if (card == null || card.MonoBehavior == null)
                yield break;

            PlayPulse();
        }

        private void PlayPulse()
        {
            if (pulseTarget == null)
                return;

            _pileCounter?.HandleDiscardCardArrived(
                pulseScaleMultiplier,
                pulsePhaseDuration,
                pulseEase
            );

            _activeTween?.Kill();
            pulseTarget.localScale = _baseScale;
            _activeTween = pulseTarget
                .DOScale(_baseScale * pulseScaleMultiplier, pulsePhaseDuration)
                .SetEase(pulseEase)
                .SetLoops(2, LoopType.Yoyo)
                .OnComplete(() =>
                {
                    if (pulseTarget != null)
                        pulseTarget.localScale = _baseScale;
                    _activeTween = null;
                });
        }

        private void OnDestroy()
        {
            if (_graveyard != null)
                _graveyard.OnPileChanged -= HandlePileChanged;

            _activeTween?.Kill();
        }
    }
}

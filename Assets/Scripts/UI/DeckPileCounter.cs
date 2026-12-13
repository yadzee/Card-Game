using DG.Tweening;
using Gameplay.Deck;
using TMPro;
using UnityEngine;

namespace UI
{
    public sealed class DeckPileCounter : MonoBehaviour
    {
        public enum PileType
        {
            Draw,
            Discard
        }

        [SerializeField] private Deck deck;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private PileType pileType;
        [Header("Draw pile receive pulse")]
        [Min(1f)]
        [Tooltip("Used when cards are added to the draw pile. The discard counter reuses DiscardPilePulse settings.")]
        [SerializeField] private float pulseScaleMultiplier = 1.2f;
        [Min(0.01f)]
        [Tooltip("Duration of each pulse phase, in seconds.")]
        [SerializeField] private float pulsePhaseDuration = 0.1f;
        [SerializeField] private Ease pulseEase = Ease.OutCubic;

        private Transform _pulseTarget;
        private Vector3 _baseScale;
        private Tween _activeTween;
        private PlayerHandUI _playerHandUI;
        private int _displayedCount;

        private void Start()
        {
            if (deck == null || countText == null)
            {
                Debug.LogError("DeckPileCounter needs a Deck and a TextMeshPro reference.", this);
                enabled = false;
                return;
            }

            _pulseTarget = countText.transform;
            _baseScale = _pulseTarget.localScale;
            _displayedCount = GetCurrentCount();
            UpdateText();

            _playerHandUI = FindFirstObjectByType<PlayerHandUI>();
            if (pileType == PileType.Draw)
            {
                if (_playerHandUI != null)
                {
                    _playerHandUI.OnCardDrawStarted += HandleCardDrawStarted;
                    _playerHandUI.OnDiscardShuffleCardArrived += HandleDiscardShuffleCardArrived;
                }

                deck.OnDrawPileReceivedCards += HandleDrawPileReceivedCards;
            }
            else
            {
                if (_playerHandUI != null)
                    _playerHandUI.OnDiscardShuffleCardDeparted += HandleDiscardShuffleCardDeparted;
            }
        }

        private int GetCurrentCount()
        {
            return pileType == PileType.Draw
                ? deck.DrawPile.Count
                : deck.DiscardPile.Count;
        }

        private void HandleCardDrawStarted()
        {
            SetCount(Mathf.Max(0, _displayedCount - 1));
        }

        private void HandleDrawPileReceivedCards()
        {
            SetCount(GetCurrentCount());
            PlayPulse();
        }

        private void HandleDiscardShuffleCardArrived()
        {
            if (pileType != PileType.Draw)
                return;

            SetCount(_displayedCount + 1);
            PlayPulse();
        }

        private void HandleDiscardShuffleCardDeparted()
        {
            if (pileType != PileType.Discard)
                return;

            SetCount(Mathf.Max(0, _displayedCount - 1));
        }

        public void HandleDiscardCardArrived(float scaleMultiplier, float phaseDuration, Ease ease)
        {
            if (pileType != PileType.Discard)
                return;

            SetCount(Mathf.Min(_displayedCount + 1, deck.DiscardPile.Count));
            PlayPulse(scaleMultiplier, phaseDuration, ease);
        }

        private void SetCount(int count)
        {
            _displayedCount = count;
            UpdateText();
        }

        private void UpdateText()
        {
            if (countText != null)
                countText.text = _displayedCount.ToString();
        }

        private void PlayPulse()
        {
            PlayPulse(pulseScaleMultiplier, pulsePhaseDuration, pulseEase);
        }

        private void PlayPulse(float scaleMultiplier, float phaseDuration, Ease ease)
        {
            if (_pulseTarget == null)
                return;

            _activeTween?.Kill();
            _pulseTarget.localScale = _baseScale;
            _activeTween = _pulseTarget
                .DOScale(_baseScale * scaleMultiplier, phaseDuration)
                .SetEase(ease)
                .SetLoops(2, LoopType.Yoyo)
                .OnComplete(() =>
                {
                    if (_pulseTarget != null)
                        _pulseTarget.localScale = _baseScale;
                    _activeTween = null;
                });
        }

        private void OnDestroy()
        {
            if (deck != null)
                deck.OnDrawPileReceivedCards -= HandleDrawPileReceivedCards;

            if (_playerHandUI != null)
            {
                _playerHandUI.OnCardDrawStarted -= HandleCardDrawStarted;
                _playerHandUI.OnDiscardShuffleCardArrived -= HandleDiscardShuffleCardArrived;
                _playerHandUI.OnDiscardShuffleCardDeparted -= HandleDiscardShuffleCardDeparted;
            }

            _activeTween?.Kill();
        }
    }
}

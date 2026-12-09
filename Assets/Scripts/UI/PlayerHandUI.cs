using Gameplay.Cards;
using Gameplay.Deck;
using DG.Tweening;
using UnityEngine;
using Tools.UI.Card;
using System.Collections;
using System.Collections.Generic;
using Gameplay.Combat;

namespace UI
{
    public class PlayerHandUI : MonoBehaviour
    {
        [SerializeField] private Deck deck;
        [SerializeField] private UiPlayerHand playerHand;
        [SerializeField] private GameObject cardPrefab;
        [SerializeField] private Transform deckPosition;
        [SerializeField] private Transform gameView;
        [SerializeField] private float cardDrawDelay = 0.2f;
        [SerializeField] private CombatController combatController;

        [Header("Card Play Presentation")]
        [Min(0f)]
        [Tooltip("How far upward the successfully played card lifts, in world units.")]
        [SerializeField] private float cardPlayLiftHeight = 0.55f;
        [Min(0f)]
        [Tooltip("How long the lift and scale-up take, in seconds.")]
        [SerializeField] private float cardPlayLiftDuration = 0.2f;
        [Range(0f, 1f)]
        [Tooltip("Normalized lift height at which the gameplay effect is resolved. 1 = peak; lower values trigger earlier.")]
        [SerializeField] private float cardPlayEffectTriggerProgress = 0.95f;
        [Min(0f)]
        [Tooltip("How long the card stays raised before the existing discard-pile animation starts.")]
        [SerializeField] private float cardPlayHoldDuration = 0.12f;
        [Min(1f)]
        [Tooltip("Scale multiplier reached while the card lifts.")]
        [SerializeField] private float cardPlayScaleMultiplier = 1.12f;
        [SerializeField] private Ease cardPlayLiftEase = Ease.OutCubic;

        [Header("Card Play Echo")]
        [Range(2, 3)]
        [SerializeField] private int cardPlayEchoCount = 3;
        [Min(0.01f)]
        [Tooltip("World-space distance between echo copies along their trail.")]
        [SerializeField] private float cardPlayEchoSpacing = 0.65f;
        [Range(-75f, 75f)]
        [Tooltip("Angle of the trail behind the played card. Negative angles fan down-left.")]
        [SerializeField] private float cardPlayEchoTrailAngle = -45f;
        [Range(-15f, 15f)]
        [Tooltip("Extra rotation per echo copy, in degrees.")]
        [SerializeField] private float cardPlayEchoRotationStep = 3f;
        [Min(0.01f)]
        [SerializeField] private float cardPlayEchoFadeDuration = 0.28f;
        [Range(0f, 1f)]
        [SerializeField] private float cardPlayEchoAlpha = 0.38f;
        [Min(0f)]
        [Tooltip("Delay between each echo copy appearing, in seconds.")]
        [SerializeField] private float cardPlayEchoDelay = 0.07f;

        [Header("Victory Hand Exit")]
        [Min(0f)]
        [SerializeField] private float victoryExitDelay;
        [Min(0f)]
        [SerializeField] private float victoryLiftHeight = 0.45f;
        [Min(0.1f)]
        [SerializeField] private float victoryLiftSpeed = 6.5f;
        [Min(0.1f)]
        [Tooltip("Constant exit speed in world units per second.")]
        [SerializeField] private float victoryExitSpeed = 6.5f;
        [Min(0f)]
        [Tooltip("Extra distance below the screen after the whole card has left, as a fraction of viewport height.")]
        [SerializeField] private float victoryExitPadding = 0.05f;
        
        private IUiPlayerHand _playerHand;
        private UiPlayerHandBender _handBender;
        
        private void Awake()
        {
            _playerHand = playerHand;
            _handBender = playerHand.GetComponent<UiPlayerHandBender>();
            _playerHand.OnCardSelected += HandleCardSelected;

            if (combatController == null)
                combatController = FindFirstObjectByType<CombatController>();

            if (combatController != null)
                combatController.OnCombatEnded += HandleCombatEnded;
            else
                Debug.LogError("PlayerHandUI: CombatController is not assigned and none exists in the scene.", this);
        }

        public IEnumerator PlayVictoryExitAnimation()
        {
            var cards = new List<IUiCard>(playerHand.Cards);

            _handBender.SuspendBending();
            playerHand.DisableCards();

            foreach (var card in cards)
                card.Movement.StopMotion();

            if (victoryExitDelay > 0f)
                yield return new WaitForSeconds(victoryExitDelay);

            foreach (var card in cards)
                card.MoveTo(
                    card.transform.position + Vector3.up * victoryLiftHeight,
                    Mathf.Max(0.1f, victoryLiftSpeed)
                );

            while (cards.Exists(card => card.Movement.IsOperating))
                yield return null;

            var targets = new Vector3[cards.Count];
            for (var i = 0; i < cards.Count; i++)
                targets[i] = GetVictoryExitTarget(cards[i]);

            var arrived = new bool[cards.Count];
            var cardsRemaining = cards.Count;
            var exitSpeed = Mathf.Max(0.1f, victoryExitSpeed);

            while (cardsRemaining > 0)
            {
                for (var i = 0; i < cards.Count; i++)
                {
                    if (arrived[i])
                        continue;

                    var card = cards[i];
                    card.transform.position = Vector3.MoveTowards(
                        card.transform.position,
                        targets[i],
                        exitSpeed * Time.deltaTime
                    );

                    if (card.transform.position == targets[i])
                    {
                        arrived[i] = true;
                        cardsRemaining--;
                    }
                }

                yield return null;
            }
        }

        private Vector3 GetVictoryExitTarget(IUiCard card)
        {
            var camera = card.MainCamera;
            var viewportPosition = camera.WorldToViewportPoint(card.transform.position);
            var topViewportY = viewportPosition.y;

            foreach (var cardRenderer in card.Renderers)
            {
                if (cardRenderer == null)
                    continue;

                var bounds = cardRenderer.bounds;
                for (var cornerIndex = 0; cornerIndex < 8; cornerIndex++)
                {
                    var corner = new Vector3(
                        (cornerIndex & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (cornerIndex & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (cornerIndex & 4) == 0 ? bounds.min.z : bounds.max.z
                    );

                    topViewportY = Mathf.Max(
                        topViewportY,
                        camera.WorldToViewportPoint(corner).y
                    );
                }
            }

            viewportPosition.y = -victoryExitPadding - (topViewportY - viewportPosition.y);
            return camera.ViewportToWorldPoint(viewportPosition);
        }

        public void AddCardToHand(Card card)
        {
            var cardObject = Instantiate(cardPrefab, gameView);
            cardObject.transform.position = deckPosition.position;

            UiCardLink cardLink = cardObject.GetComponent<UiCardLink>();
            cardLink.Initialize(card);
            cardObject.AddComponent<CardSelectionEcho>();
            Debug.Log($"UI card linked to: {cardLink.Card.Name}");

            IUiCard uiCard = cardObject.GetComponent<IUiCard>();
            playerHand.AddCard(uiCard);
        }
        
        public void AddCardsToHand(IReadOnlyList<Card> cards)
        {
            List<Card> cardsCopy = new List<Card>(cards);
            StartCoroutine(AddCardsToHandRoutine(cardsCopy));
        }

        public IEnumerator AddCardsToHandAndWait(IReadOnlyList<Card> cards)
        {
            List<Card> cardsCopy = new List<Card>(cards);
            yield return StartCoroutine(AddCardsToHandRoutine(cardsCopy));
        }

        private IEnumerator AddCardsToHandRoutine(IReadOnlyList<Card> cards)
        {
            for (var i = 0; i < cards.Count; i++)
            {
                AddCardToHand(cards[i]);

                if (i < cards.Count - 1 && cardDrawDelay > 0f)
                    yield return new WaitForSeconds(cardDrawDelay);
            }
        }
        
        private void HandleCardSelected(IUiCard uiCard)
        {
            if (uiCard == null || uiCard.MonoBehavior == null)
                return;

            // Capture the hand pose before UiCardDrag starts snapping the card root to the cursor.
            Vector3 cardPositionBeforeDrag = uiCard.transform.position;
            var cardLink = uiCard.MonoBehavior.GetComponent<UiCardLink>();
            if (cardLink == null || cardLink.Card == null)
            {
                Debug.LogError("PlayerHandUI: selected UI card has no gameplay Card link.", uiCard.MonoBehavior);
                _playerHand.UnselectCard(uiCard);
                return;
            }

            Debug.Log($"Selected gameplay card: {cardLink.Card.Name}");

            if (combatController == null)
                combatController = FindFirstObjectByType<CombatController>();

            if (combatController == null)
            {
                Debug.LogError("PlayerHandUI: cannot play the selected card because CombatController is missing.", this);
                _playerHand.UnselectCard(uiCard);
                return;
            }

            if (combatController.CanPlayCard(cardLink.Card))
            {
                // Selection dims the entire hand. Restore its appearance as soon as the play is
                // accepted, then lock the remaining cards' colliders until this card leaves.
                if (_playerHand is not UiPlayerHand activeHand)
                {
                    Debug.LogError("PlayerHandUI: selected-hand component is no longer available.", this);
                    _playerHand.UnselectCard(uiCard);
                    return;
                }

                activeHand.EnableCards();
                SetOtherHandCardColliders(uiCard, false);
                StartCoroutine(PlayCardPresentation(uiCard, cardLink.Card, cardPositionBeforeDrag));
            }
            else
            {
                _playerHand.UnselectCard(uiCard);
            }
        }

        private IEnumerator PlayCardPresentation(IUiCard uiCard, Card card, Vector3 cardPositionBeforeDrag)
        {
            // Let the pointer-down callback finish selecting the card before freezing its input state.
            yield return null;

            if (uiCard == null || uiCard.MonoBehavior == null)
                yield break;

            MonoBehaviour cardBehaviour = uiCard.MonoBehavior;
            Collider cardCollider = uiCard.Collider;

            if (cardCollider != null)
                cardCollider.enabled = false;

            cardBehaviour.enabled = false;
            uiCard.transform.position = cardPositionBeforeDrag;

            CardSelectionEcho echo = cardBehaviour.GetComponent<CardSelectionEcho>();
            echo?.Play(
                cardPlayEchoCount,
                cardPlayEchoSpacing,
                cardPlayEchoTrailAngle,
                cardPlayEchoRotationStep,
                cardPlayEchoFadeDuration,
                cardPlayEchoAlpha,
                cardPlayEchoDelay
            );

            Transform cardTransform = uiCard.transform;
            Vector3 startPosition = cardPositionBeforeDrag;
            Vector3 startScale = cardTransform.localScale;
            Vector3 liftedPosition = startPosition + Vector3.up * cardPlayLiftHeight;
            Vector3 liftedScale = startScale * cardPlayScaleMultiplier;
            float liftDuration = Mathf.Max(0f, cardPlayLiftDuration);
            float effectTriggerProgress = Mathf.Clamp01(cardPlayEffectTriggerProgress);
            float elapsed = 0f;
            bool effectTriggered = false;

            while (elapsed < liftDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / liftDuration);
                float easedProgress = DOVirtual.EasedValue(0f, 1f, progress, cardPlayLiftEase);
                cardTransform.position = Vector3.LerpUnclamped(startPosition, liftedPosition, easedProgress);
                cardTransform.localScale = Vector3.LerpUnclamped(startScale, liftedScale, easedProgress);

                if (!effectTriggered && easedProgress >= effectTriggerProgress)
                {
                    effectTriggered = true;
                    if (!combatController.PlayCard(card))
                    {
                        RestoreCardAfterFailedPlay(uiCard, cardBehaviour, cardCollider);
                        yield break;
                    }
                }

                yield return null;
            }

            cardTransform.position = liftedPosition;
            cardTransform.localScale = liftedScale;

            // A zero-duration lift skips the loop, so resolve at the peak as a fallback.
            if (!effectTriggered && !combatController.PlayCard(card))
            {
                RestoreCardAfterFailedPlay(uiCard, cardBehaviour, cardCollider);
                yield break;
            }

            if (cardPlayHoldDuration > 0f)
                yield return new WaitForSeconds(cardPlayHoldDuration);

            cardBehaviour.enabled = true;
            if (cardCollider != null)
                cardCollider.enabled = true;

            _playerHand.PlayCard(uiCard);
        }

        private void RestoreCardAfterFailedPlay(IUiCard uiCard, MonoBehaviour cardBehaviour, Collider cardCollider)
        {
            cardBehaviour.enabled = true;
            if (cardCollider != null)
                cardCollider.enabled = true;

            SetOtherHandCardColliders(uiCard, true);
            _playerHand.UnselectCard(uiCard);
        }

        private void SetOtherHandCardColliders(IUiCard excludedCard, bool enabled)
        {
            foreach (IUiCard card in _playerHand.Cards)
            {
                if (card == excludedCard || card.Collider == null)
                    continue;

                card.Collider.enabled = enabled;
            }
        }
        
        private void HandleCombatEnded(CombatState state)
        {
            _playerHand.ClearHand();
            _handBender.ResumeBending();
        }
        
        public void DiscardHand()
        {
            _playerHand.DiscardHand();
        }
        
        private void OnDestroy()
        {
            if (_playerHand is UnityEngine.Object handObject && handObject != null)
                _playerHand.OnCardSelected -= HandleCardSelected;

            if (combatController != null)
                combatController.OnCombatEnded -= HandleCombatEnded;
        }
        
    }
}

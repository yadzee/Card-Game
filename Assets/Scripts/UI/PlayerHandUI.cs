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
        public event System.Action OnCardDrawStarted;
        public event System.Action OnDiscardShuffleCardDeparted;
        public event System.Action OnDiscardShuffleCardArrived;

        [SerializeField] private Deck deck;
        [SerializeField] private UiPlayerHand playerHand;
        [SerializeField] private GameObject cardPrefab;
        [SerializeField] private Transform deckPosition;
        [SerializeField] private Transform gameView;
        [SerializeField] private float cardDrawDelay = 0.2f;
        [SerializeField] private CombatController combatController;

        [Header("Draw Pile Receive Pulse")]
        [SerializeField] private Transform drawPilePulseTarget;
        [Min(1f)]
        [SerializeField] private float drawPilePulseScaleMultiplier = 1.18f;
        [Min(0.01f)]
        [SerializeField] private float drawPilePulsePhaseDuration = 0.12f;
        [SerializeField] private Ease drawPilePulseEase = Ease.OutCubic;

        [Header("Discard Shuffle Presentation")]
        [Min(0.01f)]
        [SerializeField] private float discardShuffleFlightDuration = 0.45f;
        [Min(0f)]
        [SerializeField] private float discardShuffleLaunchInterval = 0.16f;
        [Min(0f)]
        [SerializeField] private float discardShuffleArcHeight = 0.9f;
        [Min(0f)]
        [SerializeField] private float discardShuffleArcSpread = 0.5f;
        [SerializeField] private Vector3 discardShuffleCardScale = new Vector3(6.6f, 8.8f, 0.198f);
        [SerializeField] private float discardShuffleRotationZ = -90f;

        public Vector3 DiscardShuffleCardScale => discardShuffleCardScale;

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
        private UiCardGraveyard _graveyard;
        private SpriteRenderer _drawPileCoverRenderer;
        private Coroutine _discardShuffleRoutine;
        private Vector3 _drawPilePulseBaseScale;
        private Tween _drawPilePulseTween;

        private sealed class DiscardShuffleFlight
        {
            public IUiCard Card;
            public float LaunchTime;
            public float ArcHeight;
            public Vector3 StartPosition;
            public Vector3 StartScale;
            public Quaternion StartRotation;
            public SpriteRenderer CardbackRenderer;
            public bool Started;
            public bool Arrived;
            public bool PileArrivalNotified;
        }
        
        private void Awake()
        {
            _playerHand = playerHand;
            _handBender = playerHand.GetComponent<UiPlayerHandBender>();
            _playerHand.OnCardSelected += HandleCardSelected;

            _graveyard = gameView != null
                ? gameView.GetComponentInChildren<UiCardGraveyard>(true)
                : null;
            if (_graveyard == null)
                Debug.LogError("PlayerHandUI: Graveyard is not found under GameView.", this);

            if (drawPilePulseTarget == null && deckPosition != null)
                drawPilePulseTarget = deckPosition.Find("Content");

            if (drawPilePulseTarget != null)
            {
                _drawPilePulseBaseScale = drawPilePulseTarget.localScale;
                _drawPileCoverRenderer = drawPilePulseTarget.GetComponentInChildren<SpriteRenderer>(true);
            }
            else
                Debug.LogWarning("PlayerHandUI: Draw pile pulse target was not found.", this);

            if (_drawPileCoverRenderer == null)
                Debug.LogWarning("PlayerHandUI: Draw pile cover renderer was not found; arrival will be counted at the center.", this);

            if (deck != null)
            {
                deck.OnDiscardPileShuffled += HandleDiscardPileShuffled;
                deck.OnDrawPileReceivedCards += HandleDrawPileReceivedCards;
            }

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

        public void DisableCardInput()
        {
            _handBender?.SuspendBending();
            playerHand?.DisableCards();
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
            OnCardDrawStarted?.Invoke();
        }
        
        public void AddCardsToHand(IReadOnlyList<Card> cards)
        {
            List<Card> cardsCopy = new List<Card>(cards);
            StartCoroutine(AddCardsAfterShuffleRoutine(cardsCopy));
        }

        public IEnumerator AddCardsToHandAndWait(IReadOnlyList<Card> cards)
        {
            List<Card> cardsCopy = new List<Card>(cards);
            yield return StartCoroutine(AddCardsAfterShuffleRoutine(cardsCopy));
        }

        private IEnumerator AddCardsAfterShuffleRoutine(IReadOnlyList<Card> cards)
        {
            while (_discardShuffleRoutine != null)
                yield return null;

            yield return StartCoroutine(AddCardsToHandRoutine(cards));
        }

        private IEnumerator AddCardsToHandRoutine(IReadOnlyList<Card> cards)
        {
            for (var i = 0; i < cards.Count; i++)
            {
                AddCardToHand(cards[i]);

                if (i < cards.Count - 1)
                {
                    if (cardDrawDelay > 0f)
                        yield return new WaitForSeconds(cardDrawDelay);
                    else
                        yield return null;
                }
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

        private void HandleDiscardPileShuffled()
        {
            if (_graveyard == null || _graveyard.Cards.Count == 0)
            {
                _graveyard?.ClearCards();
                return;
            }

            if (_discardShuffleRoutine != null)
                StopCoroutine(_discardShuffleRoutine);

            _discardShuffleRoutine = StartCoroutine(AnimateDiscardPileIntoDrawPile());
        }

        private void HandleDrawPileReceivedCards()
        {
            PlayDrawPilePulse();
        }

        private void PlayDrawPilePulse()
        {
            if (drawPilePulseTarget == null)
                return;

            _drawPilePulseTween?.Kill();
            drawPilePulseTarget.localScale = _drawPilePulseBaseScale;
            _drawPilePulseTween = drawPilePulseTarget
                .DOScale(_drawPilePulseBaseScale * drawPilePulseScaleMultiplier, drawPilePulsePhaseDuration)
                .SetEase(drawPilePulseEase)
                .SetLoops(2, LoopType.Yoyo)
                .OnComplete(() =>
                {
                    if (drawPilePulseTarget != null)
                        drawPilePulseTarget.localScale = _drawPilePulseBaseScale;
                    _drawPilePulseTween = null;
                });
        }

        private IEnumerator AnimateDiscardPileIntoDrawPile()
        {
            yield return null;

            var cards = new List<IUiCard>(_graveyard.Cards);
            var flights = new List<DiscardShuffleFlight>(cards.Count);
            var centerIndex = (cards.Count - 1) * 0.5f;

            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card == null || card.MonoBehavior == null)
                    continue;

                var fanOffset = cards.Count <= 1 ? 0f : (i - centerIndex) / centerIndex;
                flights.Add(new DiscardShuffleFlight
                {
                    Card = card,
                    LaunchTime = i * discardShuffleLaunchInterval,
                    ArcHeight = Mathf.Max(0f, discardShuffleArcHeight + fanOffset * discardShuffleArcSpread),
                    Started = false,
                    Arrived = false
                });
            }

            if (flights.Count == 0)
            {
                _graveyard.ClearCards();
                _discardShuffleRoutine = null;
                yield break;
            }

            var targetPosition = deckPosition.position;
            var targetRotation = Quaternion.Euler(0f, 0f, discardShuffleRotationZ);
            var elapsed = 0f;
            var remaining = flights.Count;

            while (remaining > 0)
            {
                foreach (var flight in flights)
                {
                    if (flight.Arrived)
                        continue;

                    if (flight.Card == null || flight.Card.MonoBehavior == null)
                    {
                        if (!flight.Started)
                            OnDiscardShuffleCardDeparted?.Invoke();

                        flight.Started = true;
                        flight.Arrived = true;
                        remaining--;
                        NotifyDrawPileArrival(flight);
                        continue;
                    }

                    if (!flight.Started)
                    {
                        if (elapsed < flight.LaunchTime)
                            continue;

                        var card = flight.Card;
                        card.Movement.StopMotion();
                        card.Rotation.StopMotion();
                        card.Scale.StopMotion();
                        if (card.Collider != null)
                            card.Collider.enabled = false;

                        flight.CardbackRenderer = ShowCardbackOnly(card.gameObject);

                        flight.StartPosition = card.transform.position;
                        flight.StartScale = card.transform.localScale;
                        flight.StartRotation = card.transform.rotation;
                        flight.Started = true;
                        OnDiscardShuffleCardDeparted?.Invoke();
                    }

                    var progress = Mathf.Clamp01((elapsed - flight.LaunchTime) /
                                                 Mathf.Max(0.01f, discardShuffleFlightDuration));
                    var easedProgress = Mathf.SmoothStep(0f, 1f, progress);
                    var arc = 4f * easedProgress * (1f - easedProgress);

                    flight.Card.transform.position = Vector3.Lerp(flight.StartPosition, targetPosition, easedProgress)
                                                     + Vector3.up * (flight.ArcHeight * arc);
                    flight.Card.transform.localScale = Vector3.Lerp(
                        flight.StartScale,
                        discardShuffleCardScale,
                        easedProgress
                    );
                    flight.Card.transform.rotation = Quaternion.Slerp(
                        flight.StartRotation,
                        targetRotation,
                        easedProgress
                    );

                    if (IsCardFullyCovered(flight.CardbackRenderer))
                        NotifyDrawPileArrival(flight);

                    if (progress < 1f)
                        continue;

                    flight.Card.transform.position = targetPosition;
                    flight.Card.transform.localScale = discardShuffleCardScale;
                    flight.Card.transform.rotation = targetRotation;

                    flight.Arrived = true;
                    remaining--;
                    NotifyDrawPileArrival(flight);
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            _graveyard.ClearCards();
            _discardShuffleRoutine = null;
        }

        private bool IsCardFullyCovered(SpriteRenderer cardbackRenderer)
        {
            if (cardbackRenderer == null || _drawPileCoverRenderer == null)
                return false;

            Bounds cardBounds = cardbackRenderer.bounds;
            Bounds pileBounds = _drawPileCoverRenderer.bounds;
            return cardBounds.min.x >= pileBounds.min.x &&
                   cardBounds.max.x <= pileBounds.max.x &&
                   cardBounds.min.y >= pileBounds.min.y &&
                   cardBounds.max.y <= pileBounds.max.y;
        }

        private void NotifyDrawPileArrival(DiscardShuffleFlight flight)
        {
            if (flight.PileArrivalNotified)
                return;

            flight.PileArrivalNotified = true;
            OnDiscardShuffleCardArrived?.Invoke();
            PlayDrawPilePulse();
        }

        private static SpriteRenderer ShowCardbackOnly(GameObject cardRoot)
        {
            var root = cardRoot.transform;
            Transform cardback = null;

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child != root && child.name == "Cardback")
                {
                    cardback = child;
                    break;
                }
            }

            if (cardback == null)
            {
                Debug.LogWarning($"PlayerHandUI: Cardback child was not found on '{cardRoot.name}'.", cardRoot);
                return null;
            }

            SpriteRenderer cardbackRenderer = cardback.GetComponent<SpriteRenderer>();
            if (cardbackRenderer == null)
            {
                Debug.LogWarning($"PlayerHandUI: Cardback on '{cardRoot.name}' has no SpriteRenderer.", cardRoot);
                return null;
            }

            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root || child == cardback || child.IsChildOf(cardback) || cardback.IsChildOf(child))
                    continue;

                child.gameObject.SetActive(false);
            }

            return cardbackRenderer;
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

            if (deck != null)
            {
                deck.OnDiscardPileShuffled -= HandleDiscardPileShuffled;
                deck.OnDrawPileReceivedCards -= HandleDrawPileReceivedCards;
            }

            _drawPilePulseTween?.Kill();
        }
        
    }
}

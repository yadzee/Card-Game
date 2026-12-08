using Gameplay.Cards;
using Gameplay.Deck;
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
            combatController.OnCombatEnded += HandleCombatEnded;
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
            var cardLink = uiCard.MonoBehavior.GetComponent<UiCardLink>();
            Debug.Log($"Selected gameplay card: {cardLink.Card.Name}");
            bool cardPlayed = combatController.PlayCard(cardLink.Card);
            if (cardPlayed)
            {
                _playerHand.PlayCard(uiCard);
            }
            else
            {
                _playerHand.UnselectCard(uiCard);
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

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
        
        private IUiPlayerHand _playerHand;
        
        private void Awake()
        {
            _playerHand = playerHand;
            _playerHand.OnCardSelected += HandleCardSelected;
            combatController.OnCombatEnded += HandleCombatEnded;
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

        private IEnumerator AddCardsToHandRoutine(IReadOnlyList<Card> cards)
        {
            foreach (var card in cards)
            {
                AddCardToHand(card);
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

using System.Collections.Generic;
using Gameplay.Cards;
using UnityEngine;

namespace Gameplay.Deck
{
    public class Deck : MonoBehaviour
    {
        private List<Card> _drawPile;
        private List<Card> _discardPile;
        private List<Card> _handDeck;

        private const int HandMaxCapacity = 10;
        public IReadOnlyList<Card> Hand => _handDeck;

        public event System.Action OnDiscardPileShuffled;
        public event System.Action OnDrawPileReceivedCards;

        public CardData strikeCardData;
        public CardData defenceCardData;
        public CardData bashCardData;
#if UNITY_EDITOR
        [Header("Play Mode testing")]
        [SerializeField, Tooltip("В редакторе заменить один Удар на Пилу при запуске боя. На сборку не влияет.")]
        private bool includeBashInTestHand;
#endif
        
        public IReadOnlyList<Card> DrawPile => _drawPile;
        public IReadOnlyList<Card> DiscardPile => _discardPile;
        

        private void Awake()
        {
            _drawPile = new List<Card>();
            _discardPile = new List<Card>();
            _handDeck = new List<Card>();

            for (int i = 0; i < 3; i++)
            {
                _drawPile.Add(new Card(strikeCardData));
            }

            for (int i = 0; i < 2; i++)
            {
                _drawPile.Add(new Card(defenceCardData));
            }

#if UNITY_EDITOR
            if (includeBashInTestHand && bashCardData != null)
                _drawPile[0] = new Card(bashCardData);
#endif
            Shuffle(_drawPile);
        }

        private Card DrawUpperCard()
        {
            if (_handDeck.Count >= HandMaxCapacity)
            {
                Debug.Log("Reached maximum hand capacity");
                return null;
            }
            // AddCardToHand() тоже проверяет вместимость руки.
            // Позже решим, нужна ли эта проверка в обоих местах

            if (_drawPile.Count == 0)
            {
                if (_discardPile.Count == 0)
                {
                    Debug.Log("No cards available to draw.");
                    return null;
                }

                ShuffleDiscardIntoDrawPile();
            }

            Card upperCard = _drawPile[_drawPile.Count - 1];
            _drawPile.RemoveAt(_drawPile.Count - 1);
            AddCardToHand(upperCard);
            return upperCard;
        }

        public void DrawCards(int amount)
        {
            for (int i = 0; i < amount; i++)
            {
                DrawUpperCard();
            }

            Debug.Log($"Draw {amount} cards");
            Debug.Log($"In drawPile remain {_drawPile.Count} cards");
        }

        public void DiscardHand()
        {
            if (_handDeck.Count == 0)
                return;

            _discardPile.AddRange(_handDeck);
            _handDeck.Clear();
            Debug.Log($"In discardPile remain  {_discardPile.Count} cards");
        }

        public void DiscardCard(Card card)
        {
            if (!_handDeck.Remove(card))
            {
                Debug.Log("Card is not in hand!");
                return;
            }

            _discardPile.Add(card);
        }

        private bool AddCardToHand(Card card)
        {
            if (_handDeck.Count >= HandMaxCapacity)
            {
                Debug.Log("Hand is full!");
                return false;
            }

            _handDeck.Add(card);
            return true;
        }

        private void ShuffleDiscardIntoDrawPile()
        {
            Shuffle(_discardPile);

            _drawPile.AddRange(_discardPile);
            _discardPile.Clear();

            Debug.Log("Shuffling discard into draw pile");
            OnDiscardPileShuffled?.Invoke();
        }
        
        private void Shuffle(List<Card> cards)
        {
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int randomIndex = Random.Range(0, i + 1);

                var temp = cards[i];
                cards[i] = cards[randomIndex];
                cards[randomIndex] = temp;
            }
        }
        
        public void AddRewardCard(CardData cardData)
        {
            _drawPile.Add(new Card(cardData));
            OnDrawPileReceivedCards?.Invoke();

            Debug.Log($"Reward added to draw pile: {cardData.Name}");
            Debug.Log($"Current draw pile size: {_drawPile.Count}");
        }
    }
}

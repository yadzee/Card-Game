using System;
using UnityEngine;

namespace Tools.UI.Card
{
    [RequireComponent(typeof(UiCardGraveyard))]
    public class UiCardGraveyardSorter : MonoBehaviour
    {
        [SerializeField] [Tooltip("World point where the graveyard is positioned")]
        Transform graveyardPosition;

        [SerializeField] UiCardParameters parameters;

        [SerializeField] [Min(0.01f)] private float discardAnimationDuration = 0.35f;
        [SerializeField] private AnimationCurve discardMovementCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(1f, 1f, 3f, 3f));
        [SerializeField] private AnimationCurve discardScaleCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(1f, 1f, 3f, 3f));
        [SerializeField] [Range(0.5f, 1f)] private float cardScaleWithinCover = 0.85f;

        IUiCardPile CardGraveyard { get; set; }

        //--------------------------------------------------------------------------------------------------------------

        void Awake()
        {
            CardGraveyard = GetComponent<UiCardGraveyard>();
            CardGraveyard.OnPileChanged += Sort;
        }

        void OnDestroy()
        {
            if (CardGraveyard is UnityEngine.Object graveyardObject &&
                graveyardObject != null)
            {
                CardGraveyard.OnPileChanged -= Sort;
            }
        }

        //--------------------------------------------------------------------------------------------------------------

        public void Sort(IUiCard[] cards)
        {
            if (cards == null)
                throw new ArgumentException("Can't sort a card list null");

            if (cards.Length == 0)
                return;

            var lastPos = cards.Length - 1;
            var lastCard = cards[lastPos];
            var backGravPos = graveyardPosition.position;
            backGravPos.z = 0f;

            MoveCardWithCurve(lastCard, backGravPos);
            ScaleDiscardingCard(lastCard);

            //move others
            for (var i = 0; i < cards.Length - 1; i++)
            {
                var card = cards[i];
                MoveCardWithCurve(card, backGravPos);
            }
        }

        private void MoveCardWithCurve(IUiCard card, Vector3 targetPosition)
        {
            if (card.Movement is UiMotionMovementCard movement)
                movement.ExecuteWithCurve(targetPosition, discardAnimationDuration, discardMovementCurve, true);
            else
                card.MoveToWithZ(targetPosition, parameters.MovementSpeed);
        }

        private void ScaleDiscardingCard(IUiCard card)
        {
            var targetScale = GetDiscardScale(card);
            if (card.Scale is UiMotionScaleCard scale)
                scale.ExecuteWithCurve(targetScale, discardAnimationDuration, discardScaleCurve);
            else
                card.ScaleTo(targetScale, parameters.ScaleSpeed);
        }

        private Vector3 GetDiscardScale(IUiCard card)
        {
            var originalScale = card.transform.localScale;
            var graveyard = GetComponent<UiCardGraveyard>();
            var coverRenderer = graveyard != null ? graveyard.CoverRenderer : null;
            if (coverRenderer == null)
                return originalScale * parameters.DiscardedSize;

            var hasCardBounds = false;
            var cardBounds = default(Bounds);
            foreach (var renderer in card.Renderers)
            {
                if (renderer == null)
                    continue;

                if (!hasCardBounds)
                {
                    cardBounds = renderer.bounds;
                    hasCardBounds = true;
                }
                else
                {
                    cardBounds.Encapsulate(renderer.bounds);
                }
            }

            var coverSize = coverRenderer.bounds.size;
            if (!hasCardBounds || cardBounds.size.x <= 0f || cardBounds.size.y <= 0f ||
                coverSize.x <= 0f || coverSize.y <= 0f)
            {
                return originalScale * parameters.DiscardedSize;
            }

            var fitScale = Mathf.Min(coverSize.x / cardBounds.size.x, coverSize.y / cardBounds.size.y);
            var scaleFactor = Mathf.Min(1f, fitScale) * cardScaleWithinCover;
            return originalScale * scaleFactor;
        }

        //--------------------------------------------------------------------------------------------------------------
    }
}

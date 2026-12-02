using System.Collections;
using UnityEngine;

namespace UI
{
    public class DeckPilesVictoryExitAnimation : MonoBehaviour
    {
        [Header("Deck Objects")]
        [SerializeField] private Transform drawPile;
        [SerializeField] private Transform discardPile;

        [Header("Victory Exit Timing")]
        [Min(0f)]
        [SerializeField] private float victoryExitDelay;
        [Min(0f)]
        [SerializeField] private float pauseAfterApproach = 0.08f;

        [Header("Approach")]
        [Min(0.01f)]
        [Tooltip("Viewport widths per second.")]
        [SerializeField] private float approachSpeed = 0.18f;
        [Range(0f, 0.1f)]
        [Tooltip("How far each pile moves toward the other, as a fraction of the screen width.")]
        [SerializeField] private float approachAmplitude = 0.035f;

        [Header("Exit")]
        [Min(0.01f)]
        [Tooltip("Viewport widths per second.")]
        [SerializeField] private float exitSpeed = 0.8f;
        [Min(0f)]
        [Tooltip("Extra distance beyond the screen edge, as a fraction of the screen width.")]
        [SerializeField] private float offscreenPadding = 0.2f;

        public IEnumerator PlayVictoryExitAnimation()
        {
            if (drawPile == null || discardPile == null)
            {
                Debug.LogError("Assign both pile transforms before playing the victory exit animation.", this);
                yield break;
            }

            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("A Main Camera is required for the pile exit animation.", this);
                yield break;
            }

            if (victoryExitDelay > 0f)
                yield return new WaitForSeconds(victoryExitDelay);

            var drawViewport = camera.WorldToViewportPoint(drawPile.position);
            var discardViewport = camera.WorldToViewportPoint(discardPile.position);
            var direction = Mathf.Sign(discardViewport.x - drawViewport.x);
            var approachDistance = Mathf.Min(
                approachAmplitude,
                Mathf.Abs(discardViewport.x - drawViewport.x) * 0.45f
            );

            var drawApproach = StartCoroutine(MoveToViewportX(
                drawPile,
                drawViewport.x + direction * approachDistance,
                approachSpeed,
                camera
            ));
            var discardApproach = StartCoroutine(MoveToViewportX(
                discardPile,
                discardViewport.x - direction * approachDistance,
                approachSpeed,
                camera
            ));

            yield return drawApproach;
            yield return discardApproach;

            if (pauseAfterApproach > 0f)
                yield return new WaitForSeconds(pauseAfterApproach);

            var drawExit = StartCoroutine(MoveToViewportX(
                drawPile,
                -offscreenPadding,
                exitSpeed,
                camera
            ));
            var discardExit = StartCoroutine(MoveToViewportX(
                discardPile,
                1f + offscreenPadding,
                exitSpeed,
                camera
            ));

            yield return drawExit;
            yield return discardExit;
        }

        private IEnumerator MoveToViewportX(
            Transform target,
            float targetX,
            float speed,
            Camera camera)
        {
            var startPosition = target.position;
            var startViewport = camera.WorldToViewportPoint(startPosition);
            var targetPosition = camera.ViewportToWorldPoint(
                new Vector3(targetX, startViewport.y, startViewport.z)
            );
            var distance = Mathf.Abs(targetX - startViewport.x);
            var duration = distance / Mathf.Max(0.01f, speed);
            var elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var progress = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                var easedProgress = progress * progress * (3f - 2f * progress);
                target.position = Vector3.LerpUnclamped(
                    startPosition,
                    targetPosition,
                    easedProgress
                );
                yield return null;
            }

            target.position = targetPosition;
        }
    }
}

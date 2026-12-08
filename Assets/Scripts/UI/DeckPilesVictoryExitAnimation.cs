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

        [Header("Combat Intro Entrance")]
        [Range(0f, 0.5f)]
        [Tooltip("Extra distance beyond the screen edge, as a fraction of viewport width.")]
        [SerializeField] private float introOffscreenPadding = 0.2f;
        [Min(0f)]
        [Tooltip("Delay after the black screen fades out, before both piles start entering.")]
        [SerializeField] private float introEntranceDelay;
        [Min(0f)]
        [SerializeField] private float introEntranceDuration = 1f;
        [SerializeField] private AnimationCurve introEntranceEase = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2f),
            new Keyframe(1f, 1f, 0f, 0f)
        );

        private Vector3 _drawIntroStartPosition;
        private Vector3 _discardIntroStartPosition;
        private Vector3 _drawIntroTargetPosition;
        private Vector3 _discardIntroTargetPosition;
        private Collider _drawPileCollider;
        private Collider _discardPileCollider;
        private bool _drawColliderWasEnabled;
        private bool _discardColliderWasEnabled;

        private void Awake()
        {
            if (drawPile != null)
            {
                _drawPileCollider = drawPile.GetComponent<Collider>();
                _drawColliderWasEnabled = _drawPileCollider != null && _drawPileCollider.enabled;
            }

            if (discardPile != null)
            {
                _discardPileCollider = discardPile.GetComponent<Collider>();
                _discardColliderWasEnabled = _discardPileCollider != null && _discardPileCollider.enabled;
            }
        }

        public void PrepareForCombatIntro()
        {
            if (drawPile == null || discardPile == null)
                return;

            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("A Main Camera is required for the pile intro animation.", this);
                return;
            }

            _drawIntroTargetPosition = drawPile.position;
            _discardIntroTargetPosition = discardPile.position;
            _drawIntroStartPosition = GetOffscreenStartPosition(
                camera,
                _drawIntroTargetPosition,
                -introOffscreenPadding
            );
            _discardIntroStartPosition = GetOffscreenStartPosition(
                camera,
                _discardIntroTargetPosition,
                1f + introOffscreenPadding
            );

            drawPile.position = _drawIntroStartPosition;
            discardPile.position = _discardIntroStartPosition;
            SetCombatInteractable(false);
        }

        public IEnumerator PlayCombatIntroEntrance()
        {
            if (drawPile == null || discardPile == null)
                yield break;

            if (introEntranceDelay > 0f)
                yield return new WaitForSeconds(introEntranceDelay);

            if (introEntranceDuration <= 0f)
            {
                drawPile.position = _drawIntroTargetPosition;
                discardPile.position = _discardIntroTargetPosition;
                yield break;
            }

            var elapsed = 0f;
            while (elapsed < introEntranceDuration)
            {
                elapsed += Time.deltaTime;
                var progress = Mathf.Clamp01(elapsed / introEntranceDuration);
                var easedProgress = introEntranceEase == null
                    ? Mathf.SmoothStep(0f, 1f, progress)
                    : introEntranceEase.Evaluate(progress);

                drawPile.position = Vector3.LerpUnclamped(
                    _drawIntroStartPosition,
                    _drawIntroTargetPosition,
                    easedProgress
                );
                discardPile.position = Vector3.LerpUnclamped(
                    _discardIntroStartPosition,
                    _discardIntroTargetPosition,
                    easedProgress
                );
                yield return null;
            }

            drawPile.position = _drawIntroTargetPosition;
            discardPile.position = _discardIntroTargetPosition;
        }

        public void SetCombatInteractable(bool interactable)
        {
            if (_drawPileCollider != null)
                _drawPileCollider.enabled = interactable && _drawColliderWasEnabled;

            if (_discardPileCollider != null)
                _discardPileCollider.enabled = interactable && _discardColliderWasEnabled;
        }

        private static Vector3 GetOffscreenStartPosition(
            Camera camera,
            Vector3 targetPosition,
            float viewportX)
        {
            var viewportPosition = camera.WorldToViewportPoint(targetPosition);
            viewportPosition.x = viewportX;
            return camera.ViewportToWorldPoint(viewportPosition);
        }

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

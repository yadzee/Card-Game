using System;
using System.Collections;
using UnityEngine;

namespace Gameplay.Animation
{
    public class EnemyAnimationController : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        
        [Header("Attack Animation")]
        [SerializeField] private float forwardDuration = 0.3f;
        [SerializeField] private float impactPauseDuration = 0.15f;
        [SerializeField] private float returnDuration = 0.2f;
        [SerializeField] private float attackDistance = 1f;
        
        [Header("Movement Curves")]
        [SerializeField] private AnimationCurve forwardCurve =
            AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [SerializeField] private AnimationCurve returnCurve =
            AnimationCurve.EaseInOut(1f, 1f, 0f, 0f);
        
        [Header("Hit Reaction")]
        [SerializeField] private float hitShakeDuration = 0.2f;
        [SerializeField] private float hitShakeMagnitude = 0.08f;
        [SerializeField] private int hitShakeCycles = 3;
        
        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public IEnumerator PlayAttackAnimation(
            Transform target,
            Action onImpact)
        {
            Vector3 startPosition = transform.localPosition;

            Vector3 worldDirection =
                (target.position - transform.position).normalized;

            Vector3 localDirection =
                transform.parent.InverseTransformDirection(worldDirection);

            Vector3 attackPosition =
                startPosition + localDirection * attackDistance;

            yield return MoveTo(
                    startPosition,
                    attackPosition,
                    forwardDuration,
                    forwardCurve
            );

            // Враг достиг точки удара.
            onImpact?.Invoke();

            yield return new WaitForSeconds(impactPauseDuration);

            yield return MoveTo(
                    attackPosition,
                    startPosition,
                    returnDuration,
                    returnCurve
            );
        }


        private IEnumerator MoveTo(
            Vector3 startPosition,
            Vector3 targetPosition,
            float duration,
            AnimationCurve curve)
        {
            if (duration <= 0f)
            {
                transform.localPosition = targetPosition;
                yield break;
            }

            float elapsedTime = 0f;

            while (elapsedTime < duration)
            {
                elapsedTime += Time.deltaTime;

                float progress = Mathf.Clamp01(elapsedTime / duration);
                float curveValue = curve.Evaluate(progress);

                transform.localPosition = Vector3.Lerp(
                    startPosition,
                    targetPosition,
                    curveValue
                );

                yield return null;
            }

            transform.localPosition = targetPosition;
        }
        
        public IEnumerator FadeOut(float duration)
        {
            Color startColor = spriteRenderer.color;

            if (duration <= 0f)
            {
                startColor.a = 0f;
                spriteRenderer.color = startColor;
                yield break;
            }

            float elapsedTime = 0f;

            while (elapsedTime < duration)
            {
                elapsedTime += Time.deltaTime;

                float progress = Mathf.Clamp01(elapsedTime / duration);
                Color currentColor = startColor;
                currentColor.a = Mathf.Lerp(startColor.a, 0f, progress);

                spriteRenderer.color = currentColor;

                yield return null;
            }

            Color finalColor = spriteRenderer.color;
            finalColor.a = 0f;
            spriteRenderer.color = finalColor;
        }
        
        public void PlayHitReaction(float intensity = 1f)
        {
            StartCoroutine(HitReaction(intensity));
        }

        private IEnumerator HitReaction(float intensity)
        {
            Vector3 startPosition = transform.localPosition;
            float elapsedTime = 0f;

            float duration = hitShakeDuration * intensity;
            float magnitude = hitShakeMagnitude * intensity;
            int cycles = Mathf.RoundToInt(hitShakeCycles * intensity);

            while (elapsedTime < duration)
            {
                elapsedTime += Time.deltaTime;

                float progress = Mathf.Clamp01(elapsedTime / duration);

                float shake = Mathf.Sin(
                    progress * cycles * Mathf.PI * 2f
                );

                float strength = magnitude * (1f - progress);

                transform.localPosition = startPosition +
                                          Vector3.right * shake * strength;

                yield return null;
            }

            transform.localPosition = startPosition;
        }
        
    }
}

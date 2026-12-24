using System.Collections;
using TMPro;
using UnityEngine;

namespace UI
{
    public enum DamageNumberType
    {
        Health,
        Block
    }

    public class DamageNumber : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TMP_Text damageText;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform rectTransform;

        [Header("Colors")]
        [SerializeField] private Color healthDamageColor = Color.red;
        [SerializeField] private Color blockDamageColor = Color.cyan;

        [Header("Health Damage Animation")]
        [SerializeField] private float healthDuration = 0.8f;
        [SerializeField] private float healthDistance = 100f;
        [SerializeField] private float arcHeight = 80f;
        [SerializeField] private float healthRandomAngle = 25f;

        [Header("Block Damage Animation")]
        [SerializeField] private float blockDuration = 0.65f;
        [SerializeField] private float blockDistance = 80f;
        [SerializeField] private float blockRandomAngle = 15f;
        
        [Header("Fade Curves")]
        [SerializeField] private AnimationCurve healthFadeCurve =
            AnimationCurve.Linear(0f, 1f, 1f, 0f);

        [SerializeField] private AnimationCurve blockFadeCurve =
            AnimationCurve.Linear(0f, 1f, 1f, 0f);

        [Header("Movement")]
        [SerializeField] private AnimationCurve movementCurve =
            AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private Coroutine _animationCoroutine;

        public Color GetColor(DamageNumberType type) =>
            type == DamageNumberType.Health ? healthDamageColor : blockDamageColor;

        public void Play(int amount, DamageNumberType type, Vector2 direction)
        {
            if (_animationCoroutine != null)
                StopCoroutine(_animationCoroutine);

            damageText.text = amount.ToString();

            bool isHealthDamage = type == DamageNumberType.Health;

            damageText.color = GetColor(type);

            canvasGroup.alpha = 1f;

            float duration = isHealthDamage
                ? healthDuration
                : blockDuration;

            float distance = isHealthDamage
                ? healthDistance
                : blockDistance;

            float randomAngle = isHealthDamage
                ? healthRandomAngle
                : blockRandomAngle;

            // Случайно отклоняем направление движения.
            float angle = Random.Range(-randomAngle, randomAngle);

            Vector2 movementDirection = (
                Quaternion.Euler(0f, 0f, angle) * direction
            ).normalized;

            if (movementDirection.sqrMagnitude < 0.001f)
                movementDirection = Vector2.up;

            _animationCoroutine = StartCoroutine(
                Animate(isHealthDamage, movementDirection, duration, distance)
            );
        }



        private IEnumerator Animate(
            bool isHealthDamage,
            Vector2 direction,
            float duration,
            float distance)
        {
            Vector2 startPosition = rectTransform.anchoredPosition;
            float elapsedTime = 0f;

            while (elapsedTime < duration)
            {
                elapsedTime += Time.deltaTime;

                float normalizedTime = Mathf.Clamp01(elapsedTime / duration);
                float progress = movementCurve.Evaluate(normalizedTime);

                Vector2 position = startPosition +
                                   direction * (distance * progress);

                // Для урона по HP добавляем параболическую дугу.
                if (isHealthDamage)
                {
                    float arc = 4f * progress * (1f - progress) * arcHeight;
                    position += Vector2.up * arc;
                }

                rectTransform.anchoredPosition = position;

                // Прозрачность управляется отдельной кривой.
                canvasGroup.alpha = isHealthDamage
                    ? healthFadeCurve.Evaluate(normalizedTime)
                    : blockFadeCurve.Evaluate(normalizedTime);

                yield return null;
            }

            canvasGroup.alpha = 0f;
            Destroy(gameObject);
        }
    }
}

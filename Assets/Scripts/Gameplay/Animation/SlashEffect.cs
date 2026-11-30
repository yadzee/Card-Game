using System.Collections;
using UnityEngine;

namespace Gameplay.Animation
{
    [RequireComponent(typeof(SpriteRenderer))]
    public class SlashEffect : MonoBehaviour
    {
        [Header("Appearance")]
        [SerializeField] private float displayDuration = 0.35f;
        [SerializeField] private float fadeDuration = 0.15f;

        private SpriteRenderer _spriteRenderer;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void Start()
        {
            StartCoroutine(FadeAndDestroy());
        }

        private IEnumerator FadeAndDestroy()
        {
            float holdDuration = Mathf.Max(
                0f,
                displayDuration - fadeDuration
            );

            yield return new WaitForSeconds(holdDuration);

            if (fadeDuration <= 0f)
            {
                Destroy(gameObject);
                yield break;
            }

            Color startColor = _spriteRenderer.color;
            float elapsedTime = 0f;

            while (elapsedTime < fadeDuration)
            {
                elapsedTime += Time.deltaTime;

                float progress = Mathf.Clamp01(
                    elapsedTime / fadeDuration
                );

                Color currentColor = _spriteRenderer.color;
                currentColor.a = Mathf.Lerp(
                    startColor.a,
                    0f,
                    progress
                );

                _spriteRenderer.color = currentColor;

                yield return null;
            }

            Destroy(gameObject);
        }
    }
}
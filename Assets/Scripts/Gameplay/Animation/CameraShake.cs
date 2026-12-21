using System.Collections;
using UnityEngine;

namespace Gameplay.Animation
{
    public class CameraShake : MonoBehaviour
    {
        public enum ShakePreset
        {
            Light,
            Medium,
            Heavy
        }

        [System.Serializable]
        private class ShakeSettings
        {
            [Min(0f)]
            public float magnitude = 0.06f;

            [Min(0f)]
            public float duration = 0.12f;
        }

        [Header("Shake Presets")]
        [SerializeField] private ShakeSettings light =
            new ShakeSettings { magnitude = 0.06f, duration = 0.12f };

        [SerializeField] private ShakeSettings medium =
            new ShakeSettings { magnitude = 0.10f, duration = 0.16f };

        [SerializeField] private ShakeSettings heavy =
            new ShakeSettings { magnitude = 0.18f, duration = 0.24f };

        private Vector3 _initialPosition;
        private Coroutine _shakeCoroutine;
        public bool IsShaking => _shakeCoroutine != null;

        private void Awake()
        {
            _initialPosition = transform.localPosition;
        }

        public void Shake(ShakePreset preset)
        {
            ShakeSettings settings = preset switch
            {
                ShakePreset.Light => light,
                ShakePreset.Medium => medium,
                ShakePreset.Heavy => heavy,
                _ => light
            };

            if (_shakeCoroutine != null)
            {
                StopCoroutine(_shakeCoroutine);
                transform.localPosition = _initialPosition;
            }

            _shakeCoroutine = StartCoroutine(
                ShakeRoutine(settings.magnitude, settings.duration)
            );
        }

        private IEnumerator ShakeRoutine(float shakeMagnitude, float shakeDuration)
        {
            float elapsedTime = 0f;

            while (elapsedTime < shakeDuration)
            {
                elapsedTime += Time.deltaTime;

                float strength = shakeMagnitude *
                    (1f - Mathf.Clamp01(elapsedTime / shakeDuration));

                Vector2 offset = Random.insideUnitCircle * strength;

                transform.localPosition = _initialPosition +
                    new Vector3(offset.x, offset.y, 0f);

                yield return null;
            }

            transform.localPosition = _initialPosition;
            _shakeCoroutine = null;
        }
    }
}

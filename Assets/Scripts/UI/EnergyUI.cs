using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Gameplay.Characters;

namespace UI
{
    public class EnergyUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TMP_Text energyText;
        [SerializeField] private Image energyIcon;
        [SerializeField] private Player player;

        [Header("Spend Animation")]
        [SerializeField] private float animationDuration = 0.3f;
        [SerializeField] private float scaleMultiplier = 1.12f;
        [SerializeField] private Color flashColor = Color.white;

        [Header("Turn Start Restore")]
        [SerializeField] private float restoreExpandDuration = 0.3f;
        [SerializeField] private float restoreReturnDuration = 0.4f;
        [SerializeField] private float restoreScaleMultiplier = 1.2f;
        [SerializeField] private float glowPeakPower = 1f;
        [SerializeField] private float glowFadeDuration = 0.5f;
        
        [Header("Insufficient Energy")]
        [SerializeField] private float insufficientEnergyDuration = 0.35f;
        [SerializeField] private float wiggleDistance = 8f;
        [SerializeField] private int wiggleCycles = 3;
        [SerializeField] private Color insufficientEnergyColor = Color.red;

        [Header("Victory Exit")]
        [Min(0f)]
        [SerializeField] private float victoryExitDelay;
        [Min(1f)]
        [SerializeField] private float victoryExitSpeed = 900f;
        [Min(0f)]
        [Tooltip("Extra distance beyond the left edge, in Canvas units.")]
        [SerializeField] private float victoryExitPadding = 40f;

        private Vector3 _initialScale;
        private Color _initialTextColor;
        private Vector3 _initialIconPosition;

        private Material _energyMaterial;
        private static readonly int GlowPowerProperty =
            Shader.PropertyToID("_GlowPower");

        private float _initialGlowPower;
        private bool _hasGlowProperty;

        private Coroutine _animationCoroutine;
        private int _previousEnergy;

        private void Awake()
        {
            if (energyIcon == null || energyText == null || player == null)
            {
                Debug.LogError(
                    "EnergyUI is missing its icon, text, or player reference.",
                    this
                );

                enabled = false;
                return;
            }

            _initialScale = energyIcon.transform.localScale;
            _initialIconPosition = energyIcon.transform.localPosition;
            _initialTextColor = energyText.color;

            // Получаем отдельный runtime-материал этого текста.
            _energyMaterial = energyText.fontMaterial;

            if (_energyMaterial != null &&
                _energyMaterial.HasProperty(GlowPowerProperty))
            {
                _hasGlowProperty = true;
                _initialGlowPower =
                    _energyMaterial.GetFloat(GlowPowerProperty);
            }
            else
            {
                Debug.LogWarning(
                    "Energy material does not contain Glow Power property.",
                    this
                );
            }
        }

        private void OnEnable()
        {
            if (player != null)
                player.OnEnergyChanged += HandleEnergyChanged;
        }

        private void Start()
        {
            if (player == null || energyText == null)
                return;

            _previousEnergy = player.CurrentEnergy;
            energyText.text = _previousEnergy.ToString();
        }

        private void HandleEnergyChanged(int currentEnergy)
        {
            if (energyText == null)
                return;

            energyText.text = currentEnergy.ToString();

            if (currentEnergy < _previousEnergy)
            {
                PlayEnergyAnimation();
            }

            _previousEnergy = currentEnergy;
        }

        private void PlayEnergyAnimation()
        {
            if (energyIcon == null || energyText == null)
                return;

            StopCurrentAnimation();

            _animationCoroutine = StartCoroutine(EnergyAnimation());
        }

        private IEnumerator EnergyAnimation()
        {
            if (animationDuration <= 0f)
            {
                ResetVisuals();
                _animationCoroutine = null;
                yield break;
            }

            float elapsedTime = 0f;

            while (elapsedTime < animationDuration)
            {
                if (energyIcon == null || energyText == null)
                {
                    _animationCoroutine = null;
                    yield break;
                }

                elapsedTime += Time.deltaTime;

                float progress = Mathf.Clamp01(
                    elapsedTime / animationDuration
                );

                float pulse = Mathf.Sin(progress * Mathf.PI);

                energyIcon.transform.localScale = Vector3.Lerp(
                    _initialScale,
                    _initialScale * (2f - scaleMultiplier),
                    pulse
                );

                energyText.color = Color.Lerp(
                    _initialTextColor,
                    flashColor,
                    pulse
                );

                yield return null;
            }

            ResetVisuals();
            _animationCoroutine = null;
        }

        public void PlayTurnStartAnimation()
        {
            if (energyIcon == null)
                return;

            StopCurrentAnimation();

            _animationCoroutine =
                StartCoroutine(TurnStartAnimation());
        }

        public IEnumerator PlayVictoryExitAnimation()
        {
            if (energyIcon == null)
                yield break;

            StopCurrentAnimation();

            if (victoryExitDelay > 0f)
                yield return new WaitForSeconds(victoryExitDelay);

            var energyGroup = energyIcon.rectTransform;
            var parentRect = energyGroup.parent as RectTransform;
            if (parentRect == null)
                yield break;

            var startPosition = energyGroup.anchoredPosition;
            var targetPosition = startPosition + Vector2.left *
                (parentRect.rect.width + energyGroup.rect.width + victoryExitPadding);

            while ((energyGroup.anchoredPosition - targetPosition).sqrMagnitude > 0.01f)
            {
                energyGroup.anchoredPosition = Vector2.MoveTowards(
                    energyGroup.anchoredPosition,
                    targetPosition,
                    Mathf.Max(1f, victoryExitSpeed) * Time.deltaTime
                );
                yield return null;
            }

            energyGroup.anchoredPosition = targetPosition;
        }

        private IEnumerator TurnStartAnimation()
        {
            float elapsedTime = 0f;

            // Расширение сферы и усиление Glow.
            while (elapsedTime < restoreExpandDuration)
            {
                elapsedTime += Time.deltaTime;

                float progress = restoreExpandDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsedTime / restoreExpandDuration
                    );

                energyIcon.transform.localScale = Vector3.Lerp(
                    _initialScale,
                    _initialScale * restoreScaleMultiplier,
                    progress
                );

                SetGlowPower(Mathf.Lerp(
                    _initialGlowPower,
                    glowPeakPower,
                    progress
                ));

                yield return null;
            }

            energyIcon.transform.localScale =
                _initialScale * restoreScaleMultiplier;

            SetGlowPower(glowPeakPower);

            // Возвращение сферы и затухание Glow.
            elapsedTime = 0f;

            float returnTime = Mathf.Max(
                restoreReturnDuration,
                glowFadeDuration
            );

            while (elapsedTime < returnTime)
            {
                elapsedTime += Time.deltaTime;

                float scaleProgress = restoreReturnDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsedTime / restoreReturnDuration
                    );

                float glowProgress = glowFadeDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsedTime / glowFadeDuration
                    );

                energyIcon.transform.localScale = Vector3.Lerp(
                    _initialScale * restoreScaleMultiplier,
                    _initialScale,
                    scaleProgress
                );

                SetGlowPower(Mathf.Lerp(
                    glowPeakPower,
                    _initialGlowPower,
                    glowProgress
                ));

                yield return null;
            }

            ResetVisuals();
            _animationCoroutine = null;
        }

        private void SetGlowPower(float value)
        {
            if (_hasGlowProperty && _energyMaterial != null)
            {
                _energyMaterial.SetFloat(GlowPowerProperty, value);
            }
        }

        private void StopCurrentAnimation()
        {
            if (_animationCoroutine != null)
            {
                StopCoroutine(_animationCoroutine);
                _animationCoroutine = null;
            }

            ResetVisuals();
        }

        private void ResetVisuals()
        {
            if (energyIcon != null)
            {
                energyIcon.transform.localScale = _initialScale;
                energyIcon.transform.localPosition = _initialIconPosition;
            }

            if (energyText != null)
                energyText.color = _initialTextColor;

            SetGlowPower(_initialGlowPower);
        }

        private void OnDisable()
        {
            if (player != null)
                player.OnEnergyChanged -= HandleEnergyChanged;

            if (_animationCoroutine != null)
            {
                StopCoroutine(_animationCoroutine);
                _animationCoroutine = null;
            }

            ResetVisuals();
        }
        
        public void PlayInsufficientEnergyFeedback()
        {
            if (energyIcon == null || energyText == null)
                return;

            StopCurrentAnimation();

            _animationCoroutine =
                StartCoroutine(InsufficientEnergyAnimation());
        }

        private IEnumerator InsufficientEnergyAnimation()
        {
            if (insufficientEnergyDuration <= 0f)
            {
                ResetVisuals();
                _animationCoroutine = null;
                yield break;
            }

            float elapsedTime = 0f;

            while (elapsedTime < insufficientEnergyDuration)
            {
                elapsedTime += Time.deltaTime;

                float progress = Mathf.Clamp01(
                    elapsedTime / insufficientEnergyDuration
                );

                float oscillation = Mathf.Sin(
                    progress * Mathf.PI * 2f * wiggleCycles
                );

                float intensity = 1f - progress;

                energyIcon.transform.localPosition =
                    _initialIconPosition +
                    Vector3.right * oscillation * wiggleDistance * intensity;

                float colorProgress = Mathf.InverseLerp(0.65f, 1f, progress);

                energyText.color = Color.Lerp(
                    insufficientEnergyColor,
                    _initialTextColor,
                    colorProgress
                );

                yield return null;
            }

            ResetVisuals();
            _animationCoroutine = null;
        }
    }
}

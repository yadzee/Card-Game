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

        [Header("Combat Intro Entrance")]
        [Min(0f)]
        [Tooltip("Delay after the black screen fades out, before the energy starts entering.")]
        [SerializeField] private float introEntranceDelay;
        [Min(0f)]
        [SerializeField] private float introEntranceDuration = 0.9f;
        [Min(0f)]
        [Tooltip("Extra distance beyond the left edge, in Canvas units.")]
        [SerializeField] private float introOffscreenPadding = 80f;
        [SerializeField] private AnimationCurve introPositionEase = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2.5f),
            new Keyframe(0.82f, 1.035f, 0f, 0f),
            new Keyframe(1f, 1f, 0f, 0f)
        );
        [SerializeField] private AnimationCurve introAlphaEase = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.28f, 1f),
            new Keyframe(1f, 1f)
        );
        [SerializeField] private AnimationCurve introScaleMultiplier = new AnimationCurve(
            new Keyframe(0f, 0.94f),
            new Keyframe(0.8f, 1.035f),
            new Keyframe(1f, 1f)
        );

        private Vector3 _initialScale;
        private Color _initialTextColor;
        private Vector3 _initialIconPosition;
        private Vector2 _initialAnchoredIconPosition;
        private CanvasGroup _introCanvasGroup;
        private Vector2 _introTargetPosition;
        private Vector2 _introStartPosition;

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
            _initialAnchoredIconPosition = energyIcon.rectTransform.anchoredPosition;
            _initialTextColor = energyText.color;
            _introCanvasGroup = energyIcon.GetComponent<CanvasGroup>();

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

        public void PrepareCombatIntroEntrance()
        {
            if (energyIcon == null || _introCanvasGroup == null)
                return;

            var energyRect = energyIcon.rectTransform;
            var parentRect = energyRect.parent as RectTransform;
            if (parentRect == null)
                return;

            _introTargetPosition = _initialAnchoredIconPosition;
            _introStartPosition = _introTargetPosition + Vector2.left *
                (parentRect.rect.width + energyRect.rect.width + introOffscreenPadding);

            energyRect.anchoredPosition = _introStartPosition;
            energyRect.localScale = _initialScale * introScaleMultiplier.Evaluate(0f);
            _introCanvasGroup.alpha = 0f;
            _introCanvasGroup.interactable = false;
            _introCanvasGroup.blocksRaycasts = false;
        }

        public IEnumerator PlayCombatIntroEntrance()
        {
            if (energyIcon == null || _introCanvasGroup == null)
                yield break;

            if (introEntranceDelay > 0f)
                yield return new WaitForSeconds(introEntranceDelay);

            var energyRect = energyIcon.rectTransform;
            var elapsed = 0f;

            if (introEntranceDuration <= 0f)
            {
                energyRect.anchoredPosition = _introTargetPosition;
                _introCanvasGroup.alpha = 1f;
                energyRect.localScale = _initialScale;
                yield break;
            }

            while (elapsed < introEntranceDuration)
            {
                elapsed += Time.deltaTime;
                var progress = Mathf.Clamp01(elapsed / introEntranceDuration);
                var easedProgress = introPositionEase == null
                    ? Mathf.SmoothStep(0f, 1f, progress)
                    : introPositionEase.Evaluate(progress);

                energyRect.anchoredPosition = Vector2.LerpUnclamped(
                    _introStartPosition,
                    _introTargetPosition,
                    easedProgress
                );
                _introCanvasGroup.alpha = introAlphaEase == null
                    ? progress
                    : Mathf.Clamp01(introAlphaEase.Evaluate(progress));
                energyRect.localScale = _initialScale * (introScaleMultiplier == null
                    ? 1f
                    : introScaleMultiplier.Evaluate(progress));
                yield return null;
            }

            energyRect.anchoredPosition = _introTargetPosition;
            _introCanvasGroup.alpha = 1f;
            energyRect.localScale = _initialScale;
        }

        public IEnumerator PlayDefeatExitAnimation(float duration)
        {
            if (energyIcon == null)
                yield break;

            StopCurrentAnimation();

            var energyGroup = energyIcon.rectTransform;
            var parentRect = energyGroup.parent as RectTransform;
            if (parentRect == null)
                yield break;

            Vector2 startPosition = energyGroup.anchoredPosition;
            if (!TryGetOffscreenAnchoredPosition(energyGroup, parentRect, out Vector2 targetPosition))
            {
                targetPosition = startPosition + Vector2.left *
                    (parentRect.rect.width + energyGroup.rect.width + victoryExitPadding);
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
                energyGroup.anchoredPosition = Vector2.LerpUnclamped(startPosition, targetPosition, easedProgress);
                yield return null;
            }

            energyGroup.anchoredPosition = targetPosition;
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

            Vector2 targetPosition;
            if (!TryGetOffscreenAnchoredPosition(energyGroup, parentRect, out targetPosition))
            {
                Vector2 start = energyGroup.anchoredPosition;
                targetPosition = start + Vector2.left *
                    (parentRect.rect.width + energyGroup.rect.width + victoryExitPadding);
            }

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

        private bool TryGetOffscreenAnchoredPosition(RectTransform item, RectTransform parent, out Vector2 anchoredPosition)
        {
            anchoredPosition = item.anchoredPosition;
            Canvas canvas = energyIcon != null && energyIcon.canvas != null
                ? energyIcon.canvas.rootCanvas
                : GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null)
                return false;

            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Rect screenRect = canvas.pixelRect;
            if (screenRect.width <= 0f || screenRect.height <= 0f)
                return false;

            Vector3[] corners = new Vector3[4];
            item.GetWorldCorners(corners);
            float left = float.PositiveInfinity;
            float right = float.NegativeInfinity;
            for (int i = 0; i < corners.Length; i++)
            {
                float x = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[i]).x;
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
            }

            Vector2 pivotScreenPosition = RectTransformUtility.WorldToScreenPoint(uiCamera, item.position);
            float paddingPixels = victoryExitPadding * Mathf.Max(0.01f, canvas.scaleFactor);
            Vector2 targetScreenPosition = new Vector2(
                screenRect.xMin - (right - left) * 0.5f - paddingPixels,
                pivotScreenPosition.y
            );

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    parent,
                    targetScreenPosition,
                    uiCamera,
                    out Vector2 targetLocalPosition))
                return false;

            Vector2 anchorMinPosition = parent.rect.min + Vector2.Scale(parent.rect.size, item.anchorMin);
            Vector2 anchorMaxPosition = parent.rect.min + Vector2.Scale(parent.rect.size, item.anchorMax);
            Vector2 anchorReferencePosition = anchorMinPosition +
                Vector2.Scale(anchorMaxPosition - anchorMinPosition, item.pivot);
            anchoredPosition = targetLocalPosition - anchorReferencePosition;
            return true;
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

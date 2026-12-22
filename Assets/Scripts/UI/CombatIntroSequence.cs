using System.Collections;
using UnityEngine;

namespace UI
{
    public class CombatIntroSequence : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CanvasGroup blackOverlay;
        [SerializeField] private CanvasGroup playerHudGroup;
        [SerializeField] private CanvasGroup enemyHudGroup;
        [SerializeField] private CanvasGroup endTurnButtonGroup;
        [SerializeField] private RectTransform endTurnButtonRect;
        [SerializeField] private EnergyUI energyUI;
        [SerializeField] private DeckPilesVictoryExitAnimation deckPiles;
        [SerializeField] private TurnNotificationUI turnNotificationUI;

        [Header("Black Screen")]
        [Min(0f)]
        [SerializeField] private float blackFadeOutDuration = 0.8f;

        [Header("HUD Fade")]
        [Min(0f)]
        [SerializeField] private float hudFadeInDuration = 0.8f;
        [SerializeField] private AnimationCurve hudFadeEase =
            AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("End-Turn Button Entrance")]
        [Min(0f)]
        [Tooltip("Delay after the black screen fades out, before the button starts entering.")]
        [SerializeField] private float endTurnEntranceDelay = 0.12f;
        [Min(0f)]
        [SerializeField] private float endTurnEntranceDuration = 0.7f;
        [Min(0f)]
        [Tooltip("Extra distance beyond the edge, in Canvas units.")]
        [SerializeField] private float offscreenPadding = 80f;
        [SerializeField] private AnimationCurve endTurnPositionEase = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2f),
            new Keyframe(0.88f, 1.025f, 0f, 0f),
            new Keyframe(1f, 1f, 0f, 0f)
        );
        [SerializeField] private AnimationCurve entranceAlphaEase = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.3f, 1f),
            new Keyframe(1f, 1f)
        );

        [Header("Defeat End-Turn Exit")]
        [Min(0f)]
        [SerializeField] private float defeatExitDuration = 0.45f;
        [Min(0f)]
        [SerializeField] private float defeatExitPadding = 80f;

        public float DefeatExitDuration => defeatExitDuration;

        private Vector2 _endTurnTargetPosition;
        private Vector2 _endTurnStartPosition;
        private int _activeAnimations;

        private void Awake()
        {
            if (endTurnButtonRect != null)
                _endTurnTargetPosition = endTurnButtonRect.anchoredPosition;
        }

        public IEnumerator Play()
        {
            if (!HasRequiredReferences())
                yield break;

            blackOverlay.gameObject.SetActive(true);
            blackOverlay.alpha = 1f;
            blackOverlay.interactable = false;
            blackOverlay.blocksRaycasts = true;

            playerHudGroup.alpha = 0f;
            playerHudGroup.interactable = false;
            playerHudGroup.blocksRaycasts = false;

            enemyHudGroup.alpha = 0f;
            enemyHudGroup.interactable = false;
            enemyHudGroup.blocksRaycasts = false;

            energyUI.PrepareCombatIntroEntrance();
            deckPiles.PrepareForCombatIntro();

            endTurnButtonGroup.alpha = 0f;
            endTurnButtonGroup.interactable = false;
            endTurnButtonGroup.blocksRaycasts = false;

            var parentRect = endTurnButtonRect.parent as RectTransform;
            if (parentRect != null)
            {
                _endTurnStartPosition = _endTurnTargetPosition + Vector2.right *
                    (parentRect.rect.width + endTurnButtonRect.rect.width + offscreenPadding);
                endTurnButtonRect.anchoredPosition = _endTurnStartPosition;
            }

            yield return FadeCanvasGroup(
                blackOverlay,
                0f,
                blackFadeOutDuration,
                hudFadeEase
            );

            blackOverlay.blocksRaycasts = false;
            blackOverlay.gameObject.SetActive(false);

            _activeAnimations = 0;
            StartTracked(turnNotificationUI.ShowCombatStartSequence());
            StartTracked(FadeCanvasGroup(
                playerHudGroup,
                1f,
                hudFadeInDuration,
                hudFadeEase
            ));
            StartTracked(FadeCanvasGroup(
                enemyHudGroup,
                1f,
                hudFadeInDuration,
                hudFadeEase
            ));
            StartTracked(energyUI.PlayCombatIntroEntrance());
            StartTracked(deckPiles.PlayCombatIntroEntrance());
            StartTracked(PlayEndTurnButtonEntrance());

            while (_activeAnimations > 0)
                yield return null;
        }

        public void SetCombatControlsReady(bool ready)
        {
            if (endTurnButtonGroup != null)
            {
                endTurnButtonGroup.interactable = ready;
                endTurnButtonGroup.blocksRaycasts = ready;
            }

            if (deckPiles != null)
                deckPiles.SetCombatInteractable(ready);
        }

        public IEnumerator PlayDefeatEndTurnExit()
        {
            if (endTurnButtonGroup == null || endTurnButtonRect == null)
                yield break;

            endTurnButtonGroup.interactable = false;
            endTurnButtonGroup.blocksRaycasts = false;

            var parentRect = endTurnButtonRect.parent as RectTransform;
            if (parentRect == null || defeatExitDuration <= 0f)
            {
                endTurnButtonGroup.alpha = 0f;
                yield break;
            }

            Vector2 startPosition = endTurnButtonRect.anchoredPosition;
            Vector2 targetPosition = startPosition + Vector2.right *
                (parentRect.rect.width + endTurnButtonRect.rect.width + defeatExitPadding);
            float startAlpha = endTurnButtonGroup.alpha;
            float elapsed = 0f;

            while (elapsed < defeatExitDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / defeatExitDuration);
                float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
                endTurnButtonRect.anchoredPosition = Vector2.LerpUnclamped(
                    startPosition,
                    targetPosition,
                    easedProgress
                );
                endTurnButtonGroup.alpha = Mathf.Lerp(startAlpha, 0f, easedProgress);
                yield return null;
            }

            endTurnButtonRect.anchoredPosition = targetPosition;
            endTurnButtonGroup.alpha = 0f;
        }

        private bool HasRequiredReferences()
        {
            if (blackOverlay == null || playerHudGroup == null || enemyHudGroup == null ||
                endTurnButtonGroup == null || endTurnButtonRect == null || energyUI == null ||
                deckPiles == null || turnNotificationUI == null)
            {
                Debug.LogError(
                    "CombatIntroSequence needs the black overlay, both HUD groups, end-turn UI, energy, piles, and turn notification references.",
                    this
                );
                return false;
            }

            return true;
        }

        private void StartTracked(IEnumerator animation)
        {
            StartCoroutine(Track(animation));
        }

        private IEnumerator Track(IEnumerator animation)
        {
            _activeAnimations++;
            yield return StartCoroutine(animation);
            _activeAnimations--;
        }

        private IEnumerator PlayEndTurnButtonEntrance()
        {
            if (endTurnEntranceDelay > 0f)
                yield return new WaitForSeconds(endTurnEntranceDelay);

            var parentRect = endTurnButtonRect.parent as RectTransform;
            if (parentRect == null || endTurnEntranceDuration <= 0f)
            {
                endTurnButtonRect.anchoredPosition = _endTurnTargetPosition;
                endTurnButtonGroup.alpha = 1f;
                yield break;
            }

            var elapsed = 0f;
            while (elapsed < endTurnEntranceDuration)
            {
                elapsed += Time.deltaTime;
                var progress = Mathf.Clamp01(elapsed / endTurnEntranceDuration);
                var easedProgress = endTurnPositionEase == null
                    ? Mathf.SmoothStep(0f, 1f, progress)
                    : endTurnPositionEase.Evaluate(progress);

                endTurnButtonRect.anchoredPosition = Vector2.LerpUnclamped(
                    _endTurnStartPosition,
                    _endTurnTargetPosition,
                    easedProgress
                );
                endTurnButtonGroup.alpha = entranceAlphaEase == null
                    ? progress
                    : Mathf.Clamp01(entranceAlphaEase.Evaluate(progress));
                yield return null;
            }

            endTurnButtonRect.anchoredPosition = _endTurnTargetPosition;
            endTurnButtonGroup.alpha = 1f;
        }

        private static IEnumerator FadeCanvasGroup(
            CanvasGroup group,
            float targetAlpha,
            float duration,
            AnimationCurve ease)
        {
            if (group == null)
                yield break;

            var startAlpha = group.alpha;
            if (duration <= 0f)
            {
                group.alpha = targetAlpha;
                yield break;
            }

            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var progress = Mathf.Clamp01(elapsed / duration);
                var easedProgress = ease == null
                    ? Mathf.SmoothStep(0f, 1f, progress)
                    : ease.Evaluate(progress);
                group.alpha = Mathf.LerpUnclamped(startAlpha, targetAlpha, easedProgress);
                yield return null;
            }

            group.alpha = targetAlpha;
        }
    }
}

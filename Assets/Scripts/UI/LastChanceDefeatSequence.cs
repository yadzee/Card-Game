using System.Collections;
using System.Collections.Generic;
using Gameplay.Animation;
using Gameplay.Combat;
using TMPro;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace UI
{
    /// <summary>Runs the player-defeat presentation using the authored LastChanceCardDisplay prefab.</summary>
    public sealed class LastChanceDefeatSequence : MonoBehaviour
    {
        [System.Serializable]
        private class CardFlightKeyframe
        {
            [Range(0f, 1f)]
            [Tooltip("Normalized time in the flight, from 0 to 1.")]
            public float time;

            [Range(0f, 1f)]
            public float alpha = 1f;
        }

        private struct CardFlightState
        {
            public float alpha;
        }

        [Header("Scene References")]
        [SerializeField] private GameObject cardPrefab;
        [SerializeField] private PlayerHandUI playerHandUI;
        [SerializeField] private EnergyUI energyUI;
        [SerializeField] private DeckPilesVictoryExitAnimation deckPiles;
        [SerializeField] private CombatIntroSequence combatIntro;
        [SerializeField] private HealthUI playerHealthUI;
        [SerializeField] private CanvasGroup enemyStatusGroup;
        [SerializeField] private EnemyIntentUI enemyIntentUI;
        [SerializeField] private Transform playerAnchor;
        [SerializeField] private SpriteRenderer playerSprite;
        [SerializeField] private Transform enemyTarget;
        [SerializeField] private Canvas foregroundCanvas;
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private SpriteRenderer arenaBackground;

        [Header("Defeat Background Darkening")]
        [Min(0.01f)]
        [SerializeField] private float backgroundDarkenDuration = 0.35f;
        [Range(0f, 1f)]
        [SerializeField] private float backgroundDarkness = 1f;
        [SerializeField] private AnimationCurve backgroundDarkenEase =
            AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Player Health Exit")]
        [SerializeField, InspectorName("Player Health Fade Start Time"),
         Tooltip("Seconds from the start of the defeat sequence. Zero starts immediately.")]
        private float playerHealthFadeDelay;
        [Min(0f)]
        [SerializeField] private float playerHealthFadeDuration = 2f;

        [Header("Combat UI Exit")]
        [Min(0.01f)]
        [SerializeField] private float enemyCombatUiFadeDuration = 0.4f;
        [Min(0f)]
        [SerializeField] private float handExitDelay = 1f;
        [Min(0f)]
        [SerializeField] private float postHandExitPause = 1f;

        [Header("Last Chance Card")]
        [SerializeField] private string cardTitle = "ПОСЛЕДНИЙ ШАНС";
        [TextArea(1, 3)]
        [SerializeField] private string cardDescription = "Путь героя завершён";
        [Min(0)]
        [SerializeField] private int cardEnergy = 3;
        [Header("Card Capture Movement")]
        [SerializeField] private bool shakeOnCardCapture;
        [Min(0.01f)]
        [SerializeField] private float cardScreenEntryDuration = 0.24f;
        [Tooltip("Viewport position where the oversized card appears. Values may be outside 0-1 to start offscreen.")]
        [SerializeField] private Vector2 cardScreenEntryViewportPosition = new Vector2(0.5f, 0.53f);
        [Min(1f)]
        [SerializeField] private float cardScreenEntryScaleMultiplier = 6f;
        [Tooltip("Initial rotation in degrees. The card straightens as it hits the hero.")]
        [SerializeField] private Vector3 cardScreenEntryRotation = new Vector3(0f, 0f, 14f);
        [Tooltip("Capture position offset from the hero in camera-right and camera-up world units.")]
        [SerializeField] private Vector2 cardHeroCaptureOffset;
        [Min(0f)]
        [SerializeField, InspectorName("Post Impact Depth Distance"), Tooltip("Distance into the scene along the camera's forward direction.")]
        private float postImpactOvershootDistance = 1.1f;
        [Min(0.01f)]
        [SerializeField, InspectorName("Post Impact Overshoot Duration")]
        private float postImpactOvershootDuration = 0.25f;
        [Range(0.1f, 1f)]
        [SerializeField, InspectorName("Scale At Depth")]
        private float postImpactDepthScale = 0.7f;
        [Min(0f)]
        [SerializeField, InspectorName("Rotation At Depth"), Tooltip("Additional Z rotation after impact, continuing the entry turn.")]
        private float postImpactRotationDegrees = 45f;
        [Min(0f)]
        [SerializeField, InspectorName("Pause After Overshoot")]
        private float postImpactStopDuration = 0.12f;
        [Min(0.1f)]
        [SerializeField] private float cardCaptureScaleMultiplier = 1f;
        [Header("Card Motion Curves")]
        [Tooltip("Time (0–1) to movement progress (0–1). A steeper slope moves the card faster.")]
        [SerializeField] private AnimationCurve cardEntryMotionCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));
        [Tooltip("Movement progress after impact, into the scene.")]
        [SerializeField] private AnimationCurve cardDepthMotionCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 3f, 3f), new Keyframe(1f, 1f, 0f, 0f));
        [Tooltip("Movement progress from the deepest point to the final card position.")]
        [SerializeField] private AnimationCurve cardFinalMotionCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.5f, 0.5f, 3f, 3f),
            new Keyframe(1f, 1f, 0f, 0f));
        [Header("Card Details Reveal")]
        [Min(0f)]
        [SerializeField] private float cardDetailsRevealDuration = 0.3f;
        [Header("Card Growth After Main Reveal")]
        [Min(0f)]
        [SerializeField, InspectorName("Growth Delay")] private float cardApproachDelay;
        [Min(0.01f)]
        [SerializeField, InspectorName("Growth Duration")] private float cardGrowDuration = 1.4f;
        [Min(1f)]
        [SerializeField] private float cardPeakScale = 1.12f;
        [Header("Shrink to Shuffle Size")]
        [Min(0.01f)]
        [SerializeField, InspectorName("Spring Shrink Duration")]
        private float cardShrinkToFlightScaleDuration = 0.22f;
        [Min(0f)]
        [Tooltip("How far the spring briefly overshoots the target size before settling.")]
        [SerializeField, InspectorName("Spring Overshoot")]
        private float cardShrinkSpringOvershoot = 1.5f;
        [Range(0f, 1f)]
        [SerializeField] private float cardCenterViewportY = 0.5f;
        [Range(0f, 1f)]
        [SerializeField] private float cardSuctionDarkness = 0.52f;
        [Min(0.01f)]
        [SerializeField] private float cardRevealFlashDuration = 0.22f;
        [Range(0f, 1f)]
        [SerializeField] private float cardRevealFlashPeak = 0.95f;
        [Min(0.01f)]
        [SerializeField] private float characterRevealDuration = 0.16f;
        [Header("Center Text Reveal")]
        [Min(0.01f)]
        [SerializeField] private float cardEntryDuration = 1.4f;
        [Min(0f)]
        [SerializeField] private float titleRevealDelay = 0.4f;
        [Min(0.01f)]
        [SerializeField] private float titleRevealDuration = 0.18f;
        [SerializeField, InspectorName("Description Delay After Arrival"),
         Tooltip("Seconds relative to final card arrival. Negative values start typing during the approach.")]
        private float descriptionRevealDelay;
        [Min(1f)]
        [SerializeField] private float descriptionCharactersPerSecond = 42f;

        [Header("Card Pause and Flight")]
        [Min(0f)]
        [SerializeField, InspectorName("Pause Before Flight")] private float cardPauseAtCenter;
        [Min(0.01f)]
        [SerializeField] private float cardFlightDuration = 0.72f;
        [Min(0f)]
        [SerializeField] private float cardFlightArcHeight = 2.09f;
        [SerializeField] private float cardFlightRotationZ = -110f;
        [Min(0)]
        [SerializeField] private int cardFlightExtraTurns = 1;
        [Tooltip("Key points control opacity during flight. Use a point at 0 for the start and a point at 1 for the end.")]
        [SerializeField] private List<CardFlightKeyframe> cardFlightKeyframes = new List<CardFlightKeyframe>
        {
            new CardFlightKeyframe { time = 0f, alpha = 1f },
            new CardFlightKeyframe { time = 0.5f, alpha = 1f },
            new CardFlightKeyframe { time = 0.72f, alpha = 1f },
            new CardFlightKeyframe { time = 1f, alpha = 0f }
        };
        [Min(0f)]
        [SerializeField] private float cardImpactOffset = 0.1f;

        [Header("Memorial Card")]
        [Tooltip("Viewport position where the completed hero card remains on the defeat screen.")]
        [SerializeField] private Vector2 memorialCardViewportPosition = new Vector2(0.29f, 0.51f);
        [Min(0.01f)]
        [SerializeField] private float memorialCardSettleDuration = 0.55f;
        [Min(0.1f)]
        [Tooltip("Scale relative to the compressed shuffle size. Allows the card to remain readable on the final screen.")]
        [SerializeField] private float memorialCardScaleMultiplier = 6f;
        [SerializeField] private float memorialCardRotationZ = -5f;
        [SerializeField, InspectorName("Arrival Shake Offset"), Tooltip("Seconds relative to card arrival. Negative starts before arrival, positive starts after.")]
        private float arrivalShakeOffset;

        [Header("Game Over Screen")]
        [SerializeField] private string resultMessage = "ЗАБЕГ ОКОНЧЕН";
        [SerializeField, InspectorName("Result Message Delay After Arrival"), Tooltip("Seconds relative to arrival. Negative values reveal the message during the final flight.")]
        private float resultMessageDelayAfterArrival;
        [Min(0f)]
        [SerializeField] private float resultFadeDuration = 0.45f;
        [SerializeField, InspectorName("Restart Button Delay After Arrival"),
         Tooltip("Seconds relative to final card arrival. Negative values start the button during the approach.")]
        private float controlsRevealDelay = 1.5f;
        [Min(0f)]
        [SerializeField, InspectorName("Restart Button Fade Duration")]
        private float controlsFadeDuration = 0.45f;
        [SerializeField, Tooltip("Seconds relative to final card arrival. Negative values start the button during the approach.")]
        private float exitButtonRevealDelay = 1.5f;
        [Min(0f)]
        [SerializeField] private float exitButtonFadeDuration = 0.45f;
        [SerializeField] private string disabledExitLabel = "Выйти";
        [SerializeField] private string restartLabel = "Начать бой заново";
        [SerializeField] private Color gameOverBackdropColor = new Color(0f, 0f, 0f, 0.72f);
        [SerializeField] private Color restartButtonColor = new Color(0.72f, 0.47f, 0.25f, 1f);
        [SerializeField] private Color disabledButtonColor = new Color(0.35f, 0.35f, 0.35f, 0.7f);
        [Header("Game Over Button Hover")]
        [SerializeField] private ButtonFlickerSettings restartButtonFlicker = new ButtonFlickerSettings();
        [SerializeField] private ButtonFlickerSettings exitButtonFlicker = new ButtonFlickerSettings();
        [Min(12f)]
        [SerializeField] private float resultFontSize = 46f;
        [SerializeField] private TMP_FontAsset gameOverFont;
        [SerializeField] private Color gameOverTextColor = new Color(0.98f, 0.88f, 0.72f, 1f);
        [SerializeField] private Vector2 resultMessageAnchorMin = new Vector2(0.48f, 0.59f);
        [SerializeField] private Vector2 resultMessageAnchorMax = new Vector2(0.98f, 0.77f);
        [SerializeField] private Vector2 gameOverButtonsAnchor = new Vector2(0.5f, 0.08f);
        [SerializeField] private Vector2 gameOverButtonSize = new Vector2(270f, 64f);
        [SerializeField] private Vector2 exitButtonOffset = new Vector2(-145f, 0f);
        [SerializeField] private Vector2 restartButtonOffset = new Vector2(145f, 0f);
        [Min(12f)]
        [SerializeField] private float gameOverButtonFontSize = 23f;

        private bool _isPlaying;
        private GameObject _gameOverScreenRoot;
        private GameObject _memorialCard;
        private Button _gameOverExitButton;
        private Button _gameOverRestartButton;
        private CanvasGroup _resultMessageGroup;
        private Coroutine _gameOverScreenFade;
        private Coroutine _resultMessageReveal;
        private Coroutine _descriptionReveal;
        private Coroutine _exitButtonReveal;
        private Coroutine _restartButtonReveal;

#if UNITY_EDITOR
        private enum CardPreviewMode
        {
            FlightOnly,
            GrowthSpringAndMemorial,
            SpringShrinkOnly
        }

        private Coroutine _flightPreviewCoroutine;
        private Coroutine _debugCardSequenceCoroutine;
        private GameObject _flightPreviewCard;

        public void PreviewCardFlightOnly()
        {
            StartCardPreview(CardPreviewMode.FlightOnly);
        }

        public void PreviewCardGrowthAndMemorial()
        {
            StartCardPreview(CardPreviewMode.GrowthSpringAndMemorial);
        }

        public void PreviewCardShrinkOnly()
        {
            StartCardPreview(CardPreviewMode.SpringShrinkOnly);
        }

        private void StartCardPreview(CardPreviewMode mode)
        {
            if (!Application.isPlaying)
                return;

            if (_isPlaying || _debugCardSequenceCoroutine != null)
            {
                Debug.LogWarning("Wait for the current defeat or card preview to finish first.", this);
                return;
            }

            CancelFlightPreview();
            SetGameOverScreenVisible(false);
            _flightPreviewCoroutine = StartCoroutine(PreviewCardRoutine(mode));
        }

        public void ReplayLastChanceCardSequence()
        {
            if (!Application.isPlaying)
                return;

            if (_isPlaying || _debugCardSequenceCoroutine != null)
            {
                Debug.LogWarning("Wait for the current defeat or card preview to finish first.", this);
                return;
            }

            CancelFlightPreview();
            DestroyMemorialCard();
            SetGameOverScreenVisible(false);
            SetSpriteAlpha(playerSprite, 1f);
            _debugCardSequenceCoroutine = StartCoroutine(ReplayLastChanceCardRoutine());
        }

        private IEnumerator ReplayLastChanceCardRoutine()
        {
            yield return StartCoroutine(PlayLastChanceCard());
            _debugCardSequenceCoroutine = null;
            SetGameOverScreenVisible(true);
        }

        public void DebugRestartScene()
        {
            if (Application.isPlaying)
                SceneManager.LoadScene(SceneManager.GetActiveScene().path);
        }

        private void CancelFlightPreview()
        {
            if (_flightPreviewCoroutine != null)
                StopCoroutine(_flightPreviewCoroutine);
            if (_flightPreviewCard != null)
                Destroy(_flightPreviewCard);

            _flightPreviewCoroutine = null;
            _flightPreviewCard = null;
        }

        private void SetGameOverScreenVisible(bool visible)
        {
            if (_gameOverScreenRoot != null)
                _gameOverScreenRoot.SetActive(visible);
        }

        private IEnumerator PreviewCardRoutine(CardPreviewMode mode)
        {
            if (cardPrefab == null || playerSprite == null || enemyTarget == null)
            {
                Debug.LogError("Flight preview needs the card prefab, player sprite, and enemy target.", this);
                _flightPreviewCoroutine = null;
                SetGameOverScreenVisible(true);
                yield break;
            }

            Camera cameraToUse = sceneCamera != null ? sceneCamera : Camera.main;
            if (cameraToUse == null)
            {
                Debug.LogError("Flight preview requires a camera.", this);
                _flightPreviewCoroutine = null;
                SetGameOverScreenVisible(true);
                yield break;
            }

            float cameraDepth = Mathf.Abs(playerSprite.transform.position.z - cameraToUse.transform.position.z);
            Vector3 startPosition = cameraToUse.ScreenToWorldPoint(new Vector3(
                Screen.width * 0.5f,
                Screen.height * cardCenterViewportY,
                cameraDepth
            ));
            startPosition.z = playerSprite.transform.position.z;

            GameObject card = Instantiate(cardPrefab, startPosition, Quaternion.identity);
            _flightPreviewCard = card;
            card.name = "LastChanceCardFlightPreview";

            PrepareCard(
                card,
                out TMP_Text title,
                out TMP_Text description,
                out GameObject characterRoot,
                out SpriteRenderer characterRenderer,
                out SpriteRenderer backgroundRenderer,
                out GameObject energyRoot,
                out SpriteRenderer energyRenderer,
                out TMP_Text energyText
            );

            if (characterRenderer != null)
            {
                characterRenderer.sprite = playerSprite.sprite;
                characterRenderer.enabled = true;
                SetSpriteAlpha(characterRenderer, 1f);
            }
            if (characterRoot != null)
                characterRoot.SetActive(true);
            if (backgroundRenderer != null)
                backgroundRenderer.enabled = true;
            if (energyRoot != null)
                energyRoot.SetActive(true);
            if (energyRenderer != null)
                energyRenderer.enabled = true;
            if (energyText != null)
            {
                energyText.text = cardEnergy.ToString();
                SetTextAlpha(energyText, 1f);
                energyText.gameObject.SetActive(true);
            }
            if (title != null)
            {
                title.text = cardTitle;
                SetTextAlpha(title, 1f);
            }
            if (description != null)
            {
                description.text = cardDescription;
                description.maxVisibleCharacters = description.text.Length;
                SetTextAlpha(description, 1f);
            }

            SortingGroup sortingGroup = card.GetComponent<SortingGroup>();
            if (sortingGroup != null)
            {
                sortingGroup.sortingLayerID = playerSprite.sortingLayerID;
                sortingGroup.sortingOrder = playerSprite.sortingOrder + 100;
            }

            Vector3 baseScale = card.transform.localScale;
            Vector3 peakScale = baseScale * cardPeakScale;
            Vector3 flightScale = playerHandUI != null
                ? playerHandUI.DiscardShuffleCardScale
                : baseScale;

            if (mode == CardPreviewMode.GrowthSpringAndMemorial)
            {
                float elapsed = 0f;
                while (elapsed < cardGrowDuration)
                {
                    elapsed += Time.deltaTime;
                    float progress = Mathf.Clamp01(elapsed / cardGrowDuration);
                    card.transform.localScale = Vector3.LerpUnclamped(
                        baseScale,
                        peakScale,
                        Mathf.SmoothStep(0f, 1f, progress)
                    );
                    yield return null;
                }

                card.transform.localScale = peakScale;
                yield return card.transform
                    .DOScale(flightScale, cardShrinkToFlightScaleDuration)
                    .SetEase(Ease.OutBack, cardShrinkSpringOvershoot)
                    .WaitForCompletion();

                yield return StartCoroutine(SettleMemorialCard(card.transform, cameraToUse, flightScale));
                _flightPreviewCard = null;
                _flightPreviewCoroutine = null;
                SetGameOverScreenVisible(true);
                yield break;
            }
            else if (mode == CardPreviewMode.SpringShrinkOnly)
            {
                card.transform.localScale = peakScale;
                yield return card.transform
                    .DOScale(flightScale, cardShrinkToFlightScaleDuration)
                    .SetEase(Ease.OutBack, cardShrinkSpringOvershoot)
                    .WaitForCompletion();

                _flightPreviewCoroutine = null;
                SetGameOverScreenVisible(true);
                yield break;
            }
            else
            {
                card.transform.localScale = flightScale;
            }

            yield return StartCoroutine(PlayCardFlight(
                card,
                card.GetComponentsInChildren<SpriteRenderer>(true),
                card.GetComponentsInChildren<TMP_Text>(true)
            ));

            _flightPreviewCard = null;
            _flightPreviewCoroutine = null;
            SetGameOverScreenVisible(true);
        }
#endif

        public IEnumerator Play()
        {
            if (_isPlaying)
                yield break;

            _isPlaying = true;
            var controller = GetComponent<CombatController>();

            if (playerHandUI != null)
                playerHandUI.DisableCardInput();
            if (playerHealthUI != null)
            {
                playerHealthUI.ShowDeadHealth();
                StartCoroutine(FadePlayerHealthAfterDelay(Mathf.Max(0f, playerHealthFadeDelay)));
            }
            if (enemyStatusGroup != null)
            {
                enemyStatusGroup.interactable = false;
                enemyStatusGroup.blocksRaycasts = false;
            }

            Coroutine statusFade = enemyStatusGroup != null
                ? StartCoroutine(FadeCanvasGroup(enemyStatusGroup, 0f, enemyCombatUiFadeDuration))
                : null;
            Coroutine intentFade = enemyIntentUI != null
                ? StartCoroutine(enemyIntentUI.FadeOut(enemyCombatUiFadeDuration))
                : null;
            Coroutine endTurnExit = StartCoroutine(ExitEndTurn());
            Coroutine energyExit = StartCoroutine(ExitEnergy());
            Coroutine pilesExit = StartCoroutine(ExitPiles());

            if (handExitDelay > 0f)
                yield return new WaitForSeconds(handExitDelay);
            Coroutine handExitAndPause = StartCoroutine(ExitHandAndPause());

            yield return endTurnExit;
            yield return energyExit;
            yield return pilesExit;
            yield return handExitAndPause;
            if (statusFade != null)
                yield return statusFade;
            if (intentFade != null)
                yield return intentFade;

            // The hand may now be cleared by its normal combat-end listener.
            if (controller != null)
                controller.CompleteDefeatSequence();

            Coroutine backgroundDarken = StartCoroutine(DarkenArenaBackground());
            yield return backgroundDarken;
            yield return StartCoroutine(PlayLastChanceCard());
            _isPlaying = false;
        }

        private IEnumerator FadePlayerHealthAfterDelay(float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            if (playerHealthUI != null)
                yield return playerHealthUI.FadeOutHealthDisplay(playerHealthFadeDuration);
        }

        private IEnumerator DarkenArenaBackground()
        {
            if (arenaBackground == null)
                yield break;

            Color startColor = arenaBackground.color;
            Color blackTarget = new Color(0f, 0f, 0f, startColor.a);
            Color targetColor = Color.Lerp(startColor, blackTarget, backgroundDarkness);

            if (backgroundDarkenDuration <= 0f)
            {
                arenaBackground.color = targetColor;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < backgroundDarkenDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / backgroundDarkenDuration);
                float easedProgress = backgroundDarkenEase == null
                    ? Mathf.SmoothStep(0f, 1f, progress)
                    : backgroundDarkenEase.Evaluate(progress);
                arenaBackground.color = Color.LerpUnclamped(startColor, targetColor, easedProgress);
                yield return null;
            }

            arenaBackground.color = targetColor;
        }

        private static IEnumerator FadeCanvasGroup(CanvasGroup group, float targetAlpha, float duration)
        {
            float startAlpha = group.alpha;
            if (duration <= 0f)
            {
                group.alpha = targetAlpha;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                group.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            group.alpha = targetAlpha;
        }

        private IEnumerator ExitEndTurn()
        {
            if (combatIntro != null)
                yield return StartCoroutine(combatIntro.PlayDefeatEndTurnExit());
        }

        private IEnumerator ExitEnergy()
        {
            if (energyUI != null)
                yield return StartCoroutine(energyUI.PlayDefeatExitAnimation(
                    combatIntro != null ? combatIntro.DefeatExitDuration : 0.45f));
        }

        private IEnumerator ExitPiles()
        {
            if (deckPiles != null)
                yield return StartCoroutine(deckPiles.PlayVictoryExitAnimation());
        }

        private IEnumerator ExitHand()
        {
            if (playerHandUI != null)
                yield return StartCoroutine(playerHandUI.PlayVictoryExitAnimation());
        }

        private IEnumerator ExitHandAndPause()
        {
            yield return StartCoroutine(ExitHand());
            if (postHandExitPause > 0f)
                yield return new WaitForSeconds(postHandExitPause);
        }

        private IEnumerator PlayLastChanceCard()
        {
            if (cardPrefab == null || playerAnchor == null || playerSprite == null || enemyTarget == null)
            {
                Debug.LogError("LastChanceDefeatSequence is missing its card, hero, or enemy reference.", this);
                yield break;
            }

            Camera cameraToUse = sceneCamera != null ? sceneCamera : Camera.main;
            if (cameraToUse == null)
            {
                Debug.LogError("LastChanceDefeatSequence requires a camera.", this);
                yield break;
            }

            Vector3 heroStartPosition = playerSprite.transform.position;
            float cameraDepth = Mathf.Abs(heroStartPosition.z - cameraToUse.transform.position.z);
            Vector3 cardSpawnPosition = cameraToUse.ViewportToWorldPoint(new Vector3(
                cardScreenEntryViewportPosition.x,
                cardScreenEntryViewportPosition.y,
                cameraDepth
            ));
            cardSpawnPosition.z = heroStartPosition.z;
            Vector3 cameraRight = cameraToUse.transform.right;
            Vector3 cameraUp = cameraToUse.transform.up;
            Vector3 heroCapturePosition = heroStartPosition
                + cameraRight * cardHeroCaptureOffset.x
                + cameraUp * cardHeroCaptureOffset.y;
            heroCapturePosition.z = heroStartPosition.z;

            DestroyMemorialCard();
            GameObject card = Instantiate(cardPrefab, cardSpawnPosition, Quaternion.identity);
            card.name = "LastChanceCardSequenceCard";
            _memorialCard = card;
            PrepareCard(
                card,
                out var cardName,
                out var cardDescriptionText,
                out var characterRoot,
                out var characterRenderer,
                out var backgroundRenderer,
                out var energyRoot,
                out var energyRenderer,
                out var energyText
            );

            SpriteRenderer[] cardSprites = card.GetComponentsInChildren<SpriteRenderer>(true);
            TMP_Text[] cardTexts = card.GetComponentsInChildren<TMP_Text>(true);
            Color heroColor = playerSprite.color;
            heroColor.a = 1f;

            Color[] cardBaseColors = new Color[cardSprites.Length];
            Color[] cardTextBaseColors = new Color[cardTexts.Length];
            bool[] preserveCardFrameBrightness = new bool[cardSprites.Length];
            SpriteRenderer cardFrameRenderer = null;
            float cardFrameBaseAlpha = 1f;
            for (int i = 0; i < cardSprites.Length; i++)
            {
                cardBaseColors[i] = cardSprites[i] != null ? cardSprites[i].color : Color.white;
                preserveCardFrameBrightness[i] = cardSprites[i] != null
                    && cardSprites[i].gameObject.name == "CardFrame";
                if (preserveCardFrameBrightness[i])
                {
                    cardFrameRenderer = cardSprites[i];
                    cardFrameBaseAlpha = cardBaseColors[i].a;
                }
            }
            for (int i = 0; i < cardTexts.Length; i++)
                cardTextBaseColors[i] = cardTexts[i] != null ? cardTexts[i].color : Color.white;

            SortingGroup sortingGroup = card.GetComponent<SortingGroup>();
            if (sortingGroup != null)
            {
                sortingGroup.sortingLayerID = playerSprite.sortingLayerID;
                sortingGroup.sortingOrder = playerSprite.sortingOrder + 100;
            }
            Vector3 baseScale = card.transform.localScale;
            Vector3 captureScale = baseScale * cardCaptureScaleMultiplier;
            Vector3 entryScale = baseScale * cardScreenEntryScaleMultiplier;
            Quaternion entryRotation = Quaternion.Euler(cardScreenEntryRotation);
            card.transform.localScale = entryScale;
            card.transform.rotation = entryRotation;

            if (cardName != null)
            {
                cardName.text = string.Empty;
                SetTextAlpha(cardName, 0f);
            }
            if (cardDescriptionText != null)
            {
                cardDescriptionText.text = string.Empty;
                cardDescriptionText.maxVisibleCharacters = 0;
                SetTextAlpha(cardDescriptionText, 0f);
            }

            SetAlpha(cardSprites, cardTexts, 0f);

            float arrivalElapsed = 0f;
            bool heroHiddenByCoveringCard = false;
            while (arrivalElapsed < cardScreenEntryDuration)
            {
                arrivalElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(arrivalElapsed / cardScreenEntryDuration);
                float eased = progress * progress;
                float motionProgress = EvaluateMotionCurve(cardEntryMotionCurve, progress, eased);
                card.transform.position = Vector3.LerpUnclamped(
                    cardSpawnPosition,
                    heroCapturePosition,
                    motionProgress
                );
                card.transform.localScale = Vector3.LerpUnclamped(entryScale, captureScale, motionProgress);
                card.transform.rotation = Quaternion.Slerp(entryRotation, Quaternion.identity, motionProgress);
                for (int i = 0; i < cardSprites.Length; i++)
                {
                    if (cardSprites[i] != null)
                        SetSpriteAlpha(cardSprites[i], cardBaseColors[i].a * eased);
                }
                for (int i = 0; i < cardTexts.Length; i++)
                    if (cardTexts[i] != null)
                        SetTextAlpha(cardTexts[i], cardTextBaseColors[i].a * eased);

                if (!heroHiddenByCoveringCard
                    && cardFrameRenderer != null
                    && cardFrameRenderer.color.a >= cardFrameBaseAlpha * 0.65f
                    && FullyCoversSprite(cardFrameRenderer, playerSprite))
                {
                    SetSpriteAlpha(playerSprite, 0f);
                    heroHiddenByCoveringCard = true;
                }

                yield return null;
            }

            card.transform.position = heroCapturePosition;
            card.transform.localScale = captureScale;
            card.transform.rotation = Quaternion.identity;

            // Resolve the destination before the camera shake changes its position.
            Vector3 memorialPosition = GetMemorialCardPosition(card.transform, cameraToUse);
            if (shakeOnCardCapture)
            {
                CameraShake impactCameraShake = cameraToUse.GetComponent<CameraShake>();
                if (impactCameraShake != null)
                    impactCameraShake.Shake(CameraShake.ShakePreset.Light);
            }

            for (int i = 0; i < cardSprites.Length; i++)
            {
                if (cardSprites[i] != null)
                    cardSprites[i].color = cardBaseColors[i];
            }
            for (int i = 0; i < cardTexts.Length; i++)
                if (cardTexts[i] != null)
                    cardTexts[i].color = cardTextBaseColors[i];

            SetSpriteAlpha(playerSprite, 0f);
            if (characterRoot != null)
                characterRoot.SetActive(true);
            if (characterRenderer != null)
            {
                characterRenderer.enabled = true;
                if (characterRenderer.gameObject.activeInHierarchy)
                {
                    Color silhouetteColor = characterRenderer.color;
                    silhouetteColor.a = 1f;
                    characterRenderer.color = silhouetteColor;
                }
            }

            if (characterRenderer != null)
            {
                characterRenderer.sprite = playerSprite.sprite;
                characterRenderer.color = heroColor;
                SetSpriteAlpha(characterRenderer, 0f);
                for (int i = 0; i < cardSprites.Length; i++)
                    if (cardSprites[i] == characterRenderer)
                        cardBaseColors[i] = heroColor;
            }

            if (cardName != null)
            {
                cardName.text = cardTitle;
                SetTextAlpha(cardName, 0f);
            }
            if (cardDescriptionText != null)
            {
                cardDescriptionText.text = cardDescription;
                cardDescriptionText.maxVisibleCharacters = 0;
                SetTextAlpha(cardDescriptionText, 1f);
            }

            Coroutine cardReveal = StartCoroutine(RevealCardAfterImpact(
                cardSprites,
                cardBaseColors,
                preserveCardFrameBrightness,
                characterRoot,
                characterRenderer,
                sortingGroup,
                cardName
            ));
            Coroutine cardDetailsReveal = StartCoroutine(ShowCardEnergyAndBackground(
                backgroundRenderer,
                energyRoot,
                energyRenderer,
                energyText
            ));

            Vector3 flightScale = playerHandUI != null
                ? playerHandUI.DiscardShuffleCardScale
                : captureScale;

            Vector3 targetMemorialScale = flightScale * memorialCardScaleMultiplier;
            Vector3 impactPosition = card.transform.position;
            Vector3 overshootPosition = impactPosition + cameraToUse.transform.forward * postImpactOvershootDistance;
            Vector3 overshootScale = captureScale * postImpactDepthScale;
            float entryTurn = Mathf.DeltaAngle(0f, cardScreenEntryRotation.z);
            float depthRotation = -Mathf.Sign(entryTurn == 0f ? 1f : entryTurn) * postImpactRotationDegrees;
            yield return StartCoroutine(TravelPastImpactAndSettle(
                card.transform,
                impactPosition,
                captureScale,
                overshootPosition,
                overshootScale,
                depthRotation,
                memorialPosition,
                targetMemorialScale,
                new Vector3(0f, 0f, memorialCardRotationZ),
                cameraToUse.GetComponent<CameraShake>(),
                cardDescriptionText
            ));

            yield return cardReveal;
            yield return cardDetailsReveal;
            if (_gameOverScreenFade != null)
                yield return _gameOverScreenFade;

            if (_descriptionReveal != null)
                yield return _descriptionReveal;
            if (_resultMessageReveal != null)
                yield return _resultMessageReveal;
            if (_exitButtonReveal != null)
                yield return _exitButtonReveal;
            if (_restartButtonReveal != null)
                yield return _restartButtonReveal;
        }

        private IEnumerator TravelPastImpactAndSettle(
            Transform cardTransform,
            Vector3 impactPosition,
            Vector3 impactScale,
            Vector3 overshootPosition,
            Vector3 overshootScale,
            float depthRotation,
            Vector3 memorialPosition,
            Vector3 memorialScale,
            Vector3 memorialRotation,
            CameraShake arrivalShake,
            TMP_Text cardDescriptionText)
        {
            if (cardTransform == null)
                yield break;

            cardTransform.DOKill();
            float elapsed = 0f;
            while (elapsed < postImpactOvershootDuration)
            {
                if (cardTransform == null)
                    yield break;

                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / postImpactOvershootDuration);
                float easedProgress = EvaluateMotionCurve(
                    cardDepthMotionCurve, progress, 1f - Mathf.Pow(1f - progress, 3f));
                cardTransform.position = Vector3.Lerp(impactPosition, overshootPosition, easedProgress);
                cardTransform.localScale = Vector3.Lerp(impactScale, overshootScale, easedProgress);
                cardTransform.rotation = Quaternion.Euler(0f, 0f, depthRotation * easedProgress);
                yield return null;
            }

            cardTransform.position = overshootPosition;
            cardTransform.localScale = overshootScale;
            cardTransform.rotation = Quaternion.Euler(0f, 0f, depthRotation);
            if (postImpactStopDuration > 0f)
                yield return new WaitForSeconds(postImpactStopDuration);

            if (arrivalShake != null)
                StartCoroutine(ShakeAtArrival(cardTransform, arrivalShake));

            _gameOverScreenFade = StartCoroutine(ShowGameOverScreen(memorialCardSettleDuration));
            _resultMessageReveal = StartCoroutine(RevealResultMessage(
                Mathf.Max(0f, memorialCardSettleDuration + resultMessageDelayAfterArrival)
            ));
            _descriptionReveal = StartCoroutine(RevealCardDescriptionAfterDelay(
                cardDescriptionText, Mathf.Max(0f, memorialCardSettleDuration + descriptionRevealDelay)));
            _exitButtonReveal = StartCoroutine(RevealGameOverButton(_gameOverExitButton,
                Mathf.Max(0f, memorialCardSettleDuration + exitButtonRevealDelay), exitButtonFadeDuration));
            _restartButtonReveal = StartCoroutine(RevealGameOverButton(_gameOverRestartButton,
                Mathf.Max(0f, memorialCardSettleDuration + controlsRevealDelay), controlsFadeDuration));

            elapsed = 0f;
            Quaternion startRotation = cardTransform.rotation;
            while (elapsed < memorialCardSettleDuration)
            {
                if (cardTransform == null)
                    yield break;

                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / memorialCardSettleDuration);
                float defaultProgress = progress < 0.5f
                    ? 4f * progress * progress * progress
                    : 1f - Mathf.Pow(-2f * progress + 2f, 3f) * 0.5f;
                float easedProgress = EvaluateMotionCurve(cardFinalMotionCurve, progress, defaultProgress);
                cardTransform.position = Vector3.Lerp(overshootPosition, memorialPosition, easedProgress);
                cardTransform.localScale = Vector3.Lerp(overshootScale, memorialScale, easedProgress);
                cardTransform.rotation = Quaternion.Slerp(startRotation, Quaternion.Euler(memorialRotation), easedProgress);
                yield return null;
            }

            cardTransform.position = memorialPosition;
            cardTransform.localScale = memorialScale;
            cardTransform.rotation = Quaternion.Euler(memorialRotation);
        }

        private static float EvaluateMotionCurve(AnimationCurve curve, float time, float fallback)
        {
            if (time <= 0f) return 0f;
            if (time >= 1f) return 1f;
            return curve == null || curve.length == 0 ? fallback : Mathf.Clamp01(curve.Evaluate(time));
        }

        private IEnumerator ShakeAtArrival(Transform cardTransform, CameraShake cameraShake)
        {
            float delay = Mathf.Max(0f, memorialCardSettleDuration + arrivalShakeOffset);
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            if (cardTransform != null && cameraShake != null)
                cameraShake.Shake(CameraShake.ShakePreset.Medium);
        }

        private IEnumerator RevealCardDescriptionAfterDelay(TMP_Text description, float delay)
        {
            if (description == null)
                yield break;

            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            description.maxVisibleCharacters = 0;
            float elapsed = 0f;
            while (description.maxVisibleCharacters < description.text.Length)
            {
                elapsed += Time.deltaTime;
                description.maxVisibleCharacters = Mathf.Min(
                    description.text.Length,
                    Mathf.FloorToInt(elapsed * descriptionCharactersPerSecond)
                );
                yield return null;
            }
        }

        private IEnumerator RevealResultMessage(float delay)
        {
            if (_resultMessageGroup == null)
                yield break;

            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            float elapsed = 0f;
            while (elapsed < resultFadeDuration)
            {
                elapsed += Time.deltaTime;
                _resultMessageGroup.alpha = Mathf.Clamp01(
                    elapsed / Mathf.Max(0.01f, resultFadeDuration)
                );
                yield return null;
            }

            _resultMessageGroup.alpha = 1f;
        }

        private IEnumerator SettleMemorialCard(Transform cardTransform, Camera cameraToUse, Vector3 compressedScale)
        {
            if (cardTransform == null || cameraToUse == null)
                yield break;

            Vector3 memorialPosition = GetMemorialCardPosition(cardTransform, cameraToUse);
            Vector3 memorialScale = compressedScale * memorialCardScaleMultiplier;
            Vector3 memorialRotation = new Vector3(0f, 0f, memorialCardRotationZ);

            Sequence settle = DOTween.Sequence();
            settle.Join(cardTransform.DOMove(memorialPosition, memorialCardSettleDuration).SetEase(Ease.OutCubic));
            settle.Join(cardTransform.DOScale(memorialScale, memorialCardSettleDuration).SetEase(Ease.OutBack, 1.1f));
            settle.Join(cardTransform.DORotate(memorialRotation, memorialCardSettleDuration).SetEase(Ease.OutCubic));
            yield return settle.WaitForCompletion();
        }

        private Vector3 GetMemorialCardPosition(Transform cardTransform, Camera cameraToUse)
        {
            Ray memorialRay = cameraToUse.ViewportPointToRay(new Vector3(
                memorialCardViewportPosition.x,
                memorialCardViewportPosition.y,
                0f
            ));
            Plane cardPlane = new Plane(cameraToUse.transform.forward, cardTransform.position);
            if (cardPlane.Raycast(memorialRay, out float distance))
                return memorialRay.GetPoint(distance);

            Debug.LogWarning("Could not project the memorial card position onto the card plane; using camera depth fallback.", this);
            float cameraDepth = Mathf.Abs(cardTransform.position.z - cameraToUse.transform.position.z);
            Vector3 fallbackPosition = cameraToUse.ViewportToWorldPoint(new Vector3(
                memorialCardViewportPosition.x,
                memorialCardViewportPosition.y,
                cameraDepth
            ));
            fallbackPosition.z = cardTransform.position.z;
            return fallbackPosition;
        }

        private void DestroyMemorialCard()
        {
            if (_memorialCard != null)
                Destroy(_memorialCard);
            _memorialCard = null;
        }

        private IEnumerator PlayCardFlight(
            GameObject card,
            SpriteRenderer[] cardSprites,
            TMP_Text[] cardTexts)
        {
            Vector3 flightStart = card.transform.position;
            Vector3 flightScale = card.transform.localScale;
            Vector3 flightEnd = enemyTarget.position + Vector3.left * cardImpactOffset;
            List<CardFlightKeyframe> flightKeyframes = GetOrderedFlightKeyframes();
            SortingGroup cardSortingGroup = card.GetComponent<SortingGroup>();
            SpriteRenderer enemyRenderer = enemyTarget.GetComponent<SpriteRenderer>();
            bool cardHasPassedBehindEnemy = false;
            Vector3 flightStartEuler = card.transform.eulerAngles;
            Quaternion flightTargetRotation = Quaternion.Euler(
                flightStartEuler.x,
                flightStartEuler.y,
                cardFlightRotationZ
            );
            float finalZDelta = Mathf.DeltaAngle(flightStartEuler.z, cardFlightRotationZ);
            float spinDirection = Mathf.Approximately(finalZDelta, 0f)
                ? -1f
                : Mathf.Sign(finalZDelta);
            float totalZRotation = finalZDelta + spinDirection * 360f * cardFlightExtraTurns;
            float flightElapsed = 0f;
            while (flightElapsed < cardFlightDuration)
            {
                flightElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(flightElapsed / cardFlightDuration);
                float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
                float arc = 4f * easedProgress * (1f - easedProgress);
                CardFlightState opacityState = EvaluateFlightKeyframes(flightKeyframes, progress);

                card.transform.position = Vector3.Lerp(flightStart, flightEnd, easedProgress)
                    + Vector3.up * (cardFlightArcHeight * arc);
                card.transform.localScale = flightScale;
                card.transform.rotation = Quaternion.Euler(
                    flightStartEuler.x,
                    flightStartEuler.y,
                    flightStartEuler.z + totalZRotation * easedProgress
                );
                SetAlpha(cardSprites, cardTexts, Mathf.Clamp01(opacityState.alpha));

                if (!cardHasPassedBehindEnemy
                    && cardSortingGroup != null
                    && enemyRenderer != null
                    && IsCardOverlappingEnemy(cardSprites, enemyRenderer))
                {
                    cardSortingGroup.sortingLayerID = enemyRenderer.sortingLayerID;
                    cardSortingGroup.sortingOrder = enemyRenderer.sortingOrder - 1;
                    cardHasPassedBehindEnemy = true;
                }

                yield return null;
            }

            card.transform.position = flightEnd;
            card.transform.rotation = flightTargetRotation;
            SetAlpha(cardSprites, cardTexts, 0f);
            Destroy(card);
        }

        private static bool IsCardOverlappingEnemy(
            SpriteRenderer[] cardSprites,
            SpriteRenderer enemyRenderer)
        {
            foreach (SpriteRenderer cardRenderer in cardSprites)
            {
                if (cardRenderer != null
                    && cardRenderer.enabled
                    && cardRenderer.gameObject.activeInHierarchy
                    && cardRenderer.bounds.Intersects(enemyRenderer.bounds))
                    return true;
            }

            return false;
        }

        private static bool FullyCoversSprite(SpriteRenderer covering, SpriteRenderer covered)
        {
            Bounds coveringBounds = covering.bounds;
            Bounds coveredBounds = covered.bounds;
            return coveringBounds.min.x <= coveredBounds.min.x
                && coveringBounds.max.x >= coveredBounds.max.x
                && coveringBounds.min.y <= coveredBounds.min.y
                && coveringBounds.max.y >= coveredBounds.max.y;
        }

        private List<CardFlightKeyframe> GetOrderedFlightKeyframes()
        {
            var keyframes = new List<CardFlightKeyframe>();
            if (cardFlightKeyframes != null)
            {
                foreach (CardFlightKeyframe keyframe in cardFlightKeyframes)
                    if (keyframe != null)
                        keyframes.Add(keyframe);
            }

            keyframes.Sort((left, right) => left.time.CompareTo(right.time));
            return keyframes;
        }

        private static CardFlightState EvaluateFlightKeyframes(
            List<CardFlightKeyframe> keyframes,
            float time)
        {
            if (keyframes == null || keyframes.Count == 0)
                return new CardFlightState { alpha = 1f };

            time = Mathf.Clamp01(time);
            if (keyframes.Count == 1 || time <= keyframes[0].time)
                return ToFlightState(keyframes[0]);
            if (time >= keyframes[keyframes.Count - 1].time)
                return ToFlightState(keyframes[keyframes.Count - 1]);

            int nextIndex = 1;
            while (nextIndex < keyframes.Count && time > keyframes[nextIndex].time)
                nextIndex++;

            int previousIndex = nextIndex - 1;
            CardFlightKeyframe from = keyframes[previousIndex];
            CardFlightKeyframe to = keyframes[nextIndex];
            float segmentDuration = Mathf.Max(0.0001f, to.time - from.time);
            float segmentProgress = Mathf.Clamp01((time - from.time) / segmentDuration);

            return new CardFlightState
            {
                alpha = Mathf.LerpUnclamped(from.alpha, to.alpha, segmentProgress)
            };
        }

        private static CardFlightState ToFlightState(CardFlightKeyframe keyframe)
        {
            return new CardFlightState
            {
                alpha = keyframe.alpha
            };
        }

        private IEnumerator RevealCardAfterImpact(
            SpriteRenderer[] cardSprites,
            Color[] cardBaseColors,
            bool[] preserveCardFrameBrightness,
            GameObject characterRoot,
            SpriteRenderer characterRenderer,
            SortingGroup sortingGroup,
            TMP_Text cardTitleText)
        {
            if (characterRoot != null)
                characterRoot.SetActive(true);
            if (characterRenderer != null)
                SetSpriteAlpha(characterRenderer, 0f);
            if (cardTitleText != null)
                SetTextAlpha(cardTitleText, 0f);
            if (sortingGroup != null)
                sortingGroup.sortingOrder = playerSprite.sortingOrder + 100;

            float elapsed = 0f;
            float revealDuration = Mathf.Max(cardRevealFlashDuration, characterRevealDuration);
            while (elapsed < revealDuration)
            {
                elapsed += Time.deltaTime;
                float flashProgress = Mathf.Clamp01(elapsed / cardRevealFlashDuration);
                float characterProgress = Mathf.Clamp01(elapsed / characterRevealDuration);
                float titleProgress = Mathf.Clamp01(
                    (elapsed - titleRevealDelay) / Mathf.Max(0.01f, titleRevealDuration)
                );
                float whiten = Mathf.Sin(flashProgress * Mathf.PI) * cardRevealFlashPeak;
                for (int i = 0; i < cardSprites.Length; i++)
                {
                    if (preserveCardFrameBrightness[i])
                    {
                        if (cardSprites[i] != null)
                            cardSprites[i].color = cardBaseColors[i];
                        continue;
                    }

                    bool isCharacter = cardSprites[i] == characterRenderer;
                    Color dimColor = Color.Lerp(cardBaseColors[i], Color.black, cardSuctionDarkness);
                    Color color = Color.Lerp(dimColor, cardBaseColors[i], flashProgress);
                    color = Color.Lerp(color, Color.white, whiten);
                    color.a = cardBaseColors[i].a * (isCharacter ? characterProgress : 1f);
                    if (cardSprites[i] != null)
                        cardSprites[i].color = color;
                }
                if (cardTitleText != null)
                    SetTextAlpha(cardTitleText, titleProgress);
                yield return null;
            }

            for (int i = 0; i < cardSprites.Length; i++)
                if (cardSprites[i] != null)
                    cardSprites[i].color = cardBaseColors[i];
            if (characterRenderer != null)
                SetSpriteAlpha(characterRenderer, 1f);
            if (cardTitleText != null)
                SetTextAlpha(cardTitleText, 1f);
        }

        private void PrepareCard(
            GameObject card,
            out TMP_Text title,
            out TMP_Text description,
            out GameObject characterRoot,
            out SpriteRenderer characterRenderer,
            out SpriteRenderer backgroundRenderer,
            out GameObject energyRoot,
            out SpriteRenderer energyRenderer,
            out TMP_Text energyText)
        {
            title = null;
            description = null;
            characterRoot = null;
            characterRenderer = null;
            backgroundRenderer = null;
            energyRoot = null;
            energyRenderer = null;
            energyText = null;

            foreach (Transform child in card.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Background_gray")
                {
                    // This object also owns the SpriteMask used by Character. Hide only its image,
                    // otherwise the masked character sprite cannot render.
                    backgroundRenderer = child.GetComponent<SpriteRenderer>();
                    if (backgroundRenderer != null)
                        backgroundRenderer.enabled = false;
                    else
                        child.gameObject.SetActive(false);
                }
                else if (child.name == "Energy")
                {
                    energyRoot = child.gameObject;
                    energyRenderer = child.GetComponent<SpriteRenderer>();
                    child.gameObject.SetActive(false);
                }
                else if (child.name == "EnergyText")
                {
                    energyText = child.GetComponent<TMP_Text>();
                    child.gameObject.SetActive(false);
                }
                else if (child.name == "Character")
                {
                    characterRoot = child.gameObject;
                    child.gameObject.SetActive(false);
                    characterRenderer = child.GetComponentInChildren<SpriteRenderer>(true);
                }
                else if (child.name == "CardName")
                    title = child.GetComponent<TMP_Text>();
                else if (child.name == "CardDescription")
                    description = child.GetComponent<TMP_Text>();
            }

            foreach (MonoBehaviour component in card.GetComponents<MonoBehaviour>())
                component.enabled = false;
            foreach (Collider cardCollider in card.GetComponents<Collider>())
                cardCollider.enabled = false;
        }

        private IEnumerator ShowCardEnergyAndBackground(
            SpriteRenderer backgroundRenderer,
            GameObject energyRoot,
            SpriteRenderer energyRenderer,
            TMP_Text energyText)
        {
            Color backgroundColor = backgroundRenderer != null
                ? backgroundRenderer.color
                : Color.white;
            Color energyColor = energyRenderer != null
                ? energyRenderer.color
                : Color.white;
            float energyTextAlpha = energyText != null
                ? energyText.color.a
                : 1f;

            if (backgroundRenderer != null)
            {
                SetSpriteAlpha(backgroundRenderer, 0f);
                backgroundRenderer.enabled = true;
            }

            if (energyRoot != null)
                energyRoot.SetActive(true);
            if (energyRenderer != null)
            {
                SetSpriteAlpha(energyRenderer, 0f);
                energyRenderer.enabled = true;
            }

            if (energyText != null)
            {
                energyText.text = cardEnergy.ToString();
                SetTextAlpha(energyText, 0f);
                energyText.gameObject.SetActive(true);
            }

            if (cardDetailsRevealDuration <= 0f)
            {
                if (backgroundRenderer != null)
                    SetSpriteAlpha(backgroundRenderer, backgroundColor.a);
                if (energyRenderer != null)
                    SetSpriteAlpha(energyRenderer, energyColor.a);
                if (energyText != null)
                    SetTextAlpha(energyText, energyTextAlpha);
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < cardDetailsRevealDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01(elapsed / cardDetailsRevealDuration)
                );

                if (backgroundRenderer != null)
                    SetSpriteAlpha(backgroundRenderer, backgroundColor.a * progress);
                if (energyRenderer != null)
                    SetSpriteAlpha(energyRenderer, energyColor.a * progress);
                if (energyText != null)
                    SetTextAlpha(energyText, energyTextAlpha * progress);

                yield return null;
            }

            if (backgroundRenderer != null)
                SetSpriteAlpha(backgroundRenderer, backgroundColor.a);
            if (energyRenderer != null)
                SetSpriteAlpha(energyRenderer, energyColor.a);
            if (energyText != null)
                SetTextAlpha(energyText, energyTextAlpha);
        }

        private IEnumerator ShowGameOverScreen(float backdropDelay)
        {
            if (foregroundCanvas == null)
            {
                Debug.LogError("LastChanceDefeatSequence needs the foreground Canvas for the game-over screen.", this);
                yield break;
            }

            Camera cameraToUse = sceneCamera != null ? sceneCamera : Camera.main;
            if (cameraToUse == null)
            {
                Debug.LogError("LastChanceDefeatSequence needs a camera for the game-over screen.", this);
                yield break;
            }

            GameObject root = new GameObject(
                "GameOverScreen",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster),
                typeof(CanvasGroup),
                typeof(Image)
            );
            _gameOverScreenRoot = root;
            Canvas gameOverCanvas = root.GetComponent<Canvas>();
            gameOverCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            gameOverCanvas.worldCamera = cameraToUse;
            gameOverCanvas.planeDistance = Mathf.Max(cameraToUse.nearClipPlane + 0.1f, 1f);
            gameOverCanvas.overrideSorting = true;
            gameOverCanvas.sortingLayerID = playerSprite != null
                ? playerSprite.sortingLayerID
                : foregroundCanvas.sortingLayerID;
            gameOverCanvas.sortingOrder = playerSprite != null
                ? playerSprite.sortingOrder + 50
                : foregroundCanvas.sortingOrder;

            CanvasScaler targetScaler = root.GetComponent<CanvasScaler>();
            CanvasScaler sourceScaler = foregroundCanvas.GetComponent<CanvasScaler>();
            if (sourceScaler != null)
            {
                targetScaler.uiScaleMode = sourceScaler.uiScaleMode;
                targetScaler.referenceResolution = sourceScaler.referenceResolution;
                targetScaler.screenMatchMode = sourceScaler.screenMatchMode;
                targetScaler.matchWidthOrHeight = sourceScaler.matchWidthOrHeight;
                targetScaler.scaleFactor = sourceScaler.scaleFactor;
                targetScaler.referencePixelsPerUnit = sourceScaler.referencePixelsPerUnit;
            }

            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            Image backdrop = root.GetComponent<Image>();
            Color backdropColor = gameOverBackdropColor;
            backdrop.color = new Color(backdropColor.r, backdropColor.g, backdropColor.b, 0f);
            backdrop.raycastTarget = false;
            CanvasGroup group = root.GetComponent<CanvasGroup>();
            group.alpha = 1f;

            TMP_Text message = CreateLabel(
                root.transform,
                "ResultMessage",
                resultMessage,
                resultFontSize,
                gameOverFont,
                gameOverTextColor
            );
            RectTransform messageRect = message.rectTransform;
            messageRect.anchorMin = resultMessageAnchorMin;
            messageRect.anchorMax = resultMessageAnchorMax;
            messageRect.offsetMin = Vector2.zero;
            messageRect.offsetMax = Vector2.zero;
            _resultMessageGroup = message.gameObject.AddComponent<CanvasGroup>();
            _resultMessageGroup.alpha = 0f;

            _gameOverExitButton = CreateButton(
                root.transform,
                disabledExitLabel,
                disabledButtonColor,
                false,
                gameOverFont,
                gameOverTextColor,
                gameOverButtonFontSize
            );
            _gameOverRestartButton = CreateButton(
                root.transform,
                restartLabel,
                restartButtonColor,
                true,
                gameOverFont,
                gameOverTextColor,
                gameOverButtonFontSize
            );
            AttachButtonFlicker(_gameOverExitButton, exitButtonFlicker);
            AttachButtonFlicker(_gameOverRestartButton, restartButtonFlicker);
            PositionButton(
                _gameOverExitButton.GetComponent<RectTransform>(),
                gameOverButtonsAnchor,
                exitButtonOffset,
                gameOverButtonSize
            );
            PositionButton(
                _gameOverRestartButton.GetComponent<RectTransform>(),
                gameOverButtonsAnchor,
                restartButtonOffset,
                gameOverButtonSize
            );
            _gameOverExitButton.gameObject.SetActive(false);
            _gameOverRestartButton.gameObject.SetActive(false);
            _gameOverRestartButton.onClick.AddListener(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));

            if (backdropDelay > 0f)
                yield return new WaitForSeconds(backdropDelay);

            backdrop.raycastTarget = true;
            float elapsed = 0f;
            while (elapsed < resultFadeDuration)
            {
                elapsed += Time.deltaTime;
                backdropColor.a = gameOverBackdropColor.a * Mathf.Clamp01(elapsed / Mathf.Max(0.01f, resultFadeDuration));
                backdrop.color = backdropColor;
                yield return null;
            }
            backdrop.color = gameOverBackdropColor;

        }

        private IEnumerator RevealGameOverButton(Button button, float delay, float fadeDuration)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            CanvasGroup group = PrepareButtonFade(button);
            if (group == null)
                yield break;

            yield return FadeCanvasGroup(group, 1f, fadeDuration);
            if (group != null)
            {
                group.interactable = true;
                group.blocksRaycasts = true;
            }
        }

        private static CanvasGroup PrepareButtonFade(Button button)
        {
            if (button == null)
                return null;

            CanvasGroup group = button.GetComponent<CanvasGroup>();
            if (group == null)
                group = button.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            button.gameObject.SetActive(true);
            return group;
        }

        private static TMP_Text CreateLabel(
            Transform parent,
            string objectName,
            string value,
            float fontSize,
            TMP_FontAsset font = null,
            Color? textColor = null)
        {
            GameObject labelObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(parent, false);
            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.text = value;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            if (font != null)
                label.font = font;
            label.color = textColor ?? Color.white;
            label.raycastTarget = false;
            return label;
        }

        private static Button CreateButton(
            Transform parent,
            string label,
            Color color,
            bool interactable,
            TMP_FontAsset font,
            Color textColor,
            float fontSize)
        {
            GameObject buttonObject = new GameObject(label + "Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            Image image = buttonObject.GetComponent<Image>();
            image.color = color;
            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.interactable = interactable;

            TMP_Text buttonLabel = CreateLabel(buttonObject.transform, "Label", label, fontSize, font, textColor);
            RectTransform labelRect = buttonLabel.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(12f, 4f);
            labelRect.offsetMax = new Vector2(-12f, -4f);
            return button;
        }

        private static void AttachButtonFlicker(Button button, ButtonFlickerSettings settings)
        {
            if (button == null)
                return;

            button.gameObject.AddComponent<ButtonColorFlicker>()
                .Initialize(button.targetGraphic as Image, settings);
        }

        private static void PositionButton(
            RectTransform rect,
            Vector2 anchor,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;
        }

        private static void SetAlpha(SpriteRenderer[] sprites, TMP_Text[] texts, float alpha)
        {
            foreach (SpriteRenderer sprite in sprites)
                SetSpriteAlpha(sprite, alpha);
            foreach (TMP_Text text in texts)
                SetTextAlpha(text, alpha);
        }

        private static void SetSpriteAlpha(SpriteRenderer renderer, float alpha)
        {
            if (renderer == null)
                return;
            Color color = renderer.color;
            color.a = alpha;
            renderer.color = color;
        }

        private static void SetTextAlpha(TMP_Text text, float alpha)
        {
            if (text == null)
                return;
            Color color = text.color;
            color.a = alpha;
            text.color = color;
        }
    }
}

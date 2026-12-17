using System.Collections;
using System.Collections.Generic;
using Gameplay.Combat;
using TMPro;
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

            [Tooltip("Offset from the direct path, in camera-right and camera-up world units.")]
            public Vector2 pathOffset;

            [Min(0f)]
            [Tooltip("Scale relative to the card's scale at the start of flight.")]
            public float scaleMultiplier = 1f;

            [Tooltip("Rotation offset from the card's rotation at the start of flight.")]
            public Vector3 rotationOffset;

            [Range(0f, 1f)]
            public float alpha = 1f;
        }

        private struct CardFlightState
        {
            public Vector2 pathOffset;
            public float scaleMultiplier;
            public Vector3 rotationOffset;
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

        [Header("Combat UI Exit")]
        [Min(0.01f)]
        [SerializeField] private float enemyCombatUiFadeDuration = 0.4f;
        [Min(0f)]
        [SerializeField] private float handExitDelay = 1f;
        [Min(0f)]
        [SerializeField] private float postHandExitPause = 1f;

        [Header("Center Card and Hero Suction")]
        [SerializeField] private string cardTitle = "ПОСЛЕДНИЙ ШАНС";
        [TextArea(1, 3)]
        [SerializeField] private string cardDescription = "Путь героя завершён";
        [Min(0)]
        [SerializeField] private int cardEnergy = 3;
        [Header("Card Details Reveal")]
        [Min(0f)]
        [SerializeField] private float cardDetailsRevealDuration = 0.3f;
        [Header("Card Approach After Suction")]
        [Min(0f)]
        [SerializeField] private float cardApproachDelay;
        [Min(0.01f)]
        [SerializeField, InspectorName("Approach Duration")] private float cardGrowDuration = 1.4f;
        [Min(1f)]
        [SerializeField] private float cardPeakScale = 1.12f;
        [Range(0f, 1f)]
        [SerializeField] private float cardCenterViewportY = 0.5f;
        [Min(0.01f)]
        [SerializeField] private float cardAppearDuration = 0.2f;
        [Min(0.01f)]
        [SerializeField] private float heroResistanceDuration = 1f;
        [Min(0f)]
        [SerializeField] private float heroResistanceVibrationAmplitude = 0.06f;
        [Min(0.1f)]
        [SerializeField] private float heroResistanceVibrationFrequency = 10f;
        [Range(0f, 0.2f)]
        [SerializeField] private float heroResistanceDriftFraction = 0.025f;
        [Min(0.01f)]
        [SerializeField] private float heroSuctionDuration = 0.2f;
        [SerializeField] private Vector3 cardSuctionTargetOffset;
        [Tooltip("Start nearly still for resistance, then accelerate toward the card.")]
        [SerializeField] private AnimationCurve heroSuctionEase = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0.25f),
            new Keyframe(0.25f, 0.12f, 0.7f, 1.2f),
            new Keyframe(1f, 1f, 2f, 0f)
        );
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
        [Min(0f)]
        [SerializeField] private float descriptionRevealDelay = 0.62f;
        [Min(1f)]
        [SerializeField] private float descriptionCharactersPerSecond = 42f;

        [Header("Card Pause and Flight")]
        [Min(0f)]
        [SerializeField] private float cardPauseAtCenter;
        [Min(0.01f)]
        [SerializeField] private float cardFlightDuration = 0.72f;
        [Tooltip("Key points are ordered by Time. Use a point at 0 to define the start and a point at 1 for the target.")]
        [SerializeField] private List<CardFlightKeyframe> cardFlightKeyframes = new List<CardFlightKeyframe>
        {
            new CardFlightKeyframe { time = 0f, pathOffset = Vector2.zero, scaleMultiplier = 1f, alpha = 1f },
            new CardFlightKeyframe { time = 0.5f, pathOffset = new Vector2(0f, 1.5f), scaleMultiplier = 0.5f, alpha = 1f },
            new CardFlightKeyframe { time = 0.72f, pathOffset = new Vector2(0f, 1.2096f), scaleMultiplier = 0.28f, alpha = 1f },
            new CardFlightKeyframe { time = 1f, pathOffset = Vector2.zero, scaleMultiplier = 0f, alpha = 0f }
        };
        [SerializeField] private AnimationCurve cardFlightEase = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(1f, 1f, 3f, 0f)
        );
        [SerializeField] private AnimationCurve cardFlightRotationEase = new AnimationCurve(
            new Keyframe(0f, 0f, 1f, 1f),
            new Keyframe(1f, 1f, 1f, 1f)
        );
        [Min(0f)]
        [SerializeField] private float cardImpactOffset = 0.1f;

        [Header("Game Over Screen")]
        [SerializeField] private string resultMessage = "ЗАБЕГ ОКОНЧЕН";
        [Min(0f)]
        [SerializeField] private float resultFadeDuration = 0.45f;
        [Min(0f)]
        [SerializeField] private float controlsRevealDelay = 1.5f;
        [SerializeField] private string disabledExitLabel = "Выйти";
        [SerializeField] private string restartLabel = "Начать бой заново";
        [SerializeField] private Color gameOverBackdropColor = new Color(0f, 0f, 0f, 0.82f);
        [SerializeField] private Color restartButtonColor = new Color(0.72f, 0.47f, 0.25f, 1f);
        [SerializeField] private Color disabledButtonColor = new Color(0.35f, 0.35f, 0.35f, 0.7f);
        [Min(12f)]
        [SerializeField] private float resultFontSize = 46f;

        private bool _isPlaying;

#if UNITY_EDITOR
        private Coroutine _flightPreviewCoroutine;
        private GameObject _flightPreviewCard;

        public void PreviewCardFlightOnly()
        {
            if (!Application.isPlaying)
                return;

            if (_isPlaying)
            {
                Debug.LogWarning("Finish the defeat sequence before starting a flight preview.", this);
                return;
            }

            if (_flightPreviewCoroutine != null)
                StopCoroutine(_flightPreviewCoroutine);
            if (_flightPreviewCard != null)
                Destroy(_flightPreviewCard);

            _flightPreviewCard = null;
            _flightPreviewCoroutine = StartCoroutine(PreviewCardFlightRoutine());
        }

        private IEnumerator PreviewCardFlightRoutine()
        {
            if (cardPrefab == null || playerSprite == null || enemyTarget == null)
            {
                Debug.LogError("Flight preview needs the card prefab, player sprite, and enemy target.", this);
                _flightPreviewCoroutine = null;
                yield break;
            }

            Camera cameraToUse = sceneCamera != null ? sceneCamera : Camera.main;
            if (cameraToUse == null)
            {
                Debug.LogError("Flight preview requires a camera.", this);
                _flightPreviewCoroutine = null;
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

            Vector3 peakScale = card.transform.localScale * cardPeakScale;
            card.transform.localScale = peakScale;
            yield return StartCoroutine(PlayCardFlight(
                card,
                peakScale,
                cameraToUse,
                card.GetComponentsInChildren<SpriteRenderer>(true),
                card.GetComponentsInChildren<TMP_Text>(true)
            ));

            _flightPreviewCard = null;
            _flightPreviewCoroutine = null;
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
                playerHealthUI.ShowDeadHealth();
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

            Coroutine healthFade = playerHealthUI != null
                ? StartCoroutine(playerHealthUI.FadeOutHealthDisplay(backgroundDarkenDuration))
                : null;
            Coroutine backgroundDarken = StartCoroutine(DarkenArenaBackground());
            yield return backgroundDarken;
            if (healthFade != null)
                yield return healthFade;
            yield return StartCoroutine(PlayLastChanceCard());
            yield return StartCoroutine(ShowGameOverScreen());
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
                yield return StartCoroutine(energyUI.PlayVictoryExitAnimation());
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
            Vector3 centerPosition = cameraToUse.ScreenToWorldPoint(new Vector3(
                Screen.width * 0.5f,
                Screen.height * cardCenterViewportY,
                cameraDepth
            ));
            centerPosition.z = heroStartPosition.z;

            GameObject card = Instantiate(cardPrefab, centerPosition, Quaternion.identity);
            card.name = "LastChanceCardSequenceCard";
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
            playerSprite.color = heroColor;

            if (characterRenderer != null)
            {
                characterRenderer.sprite = playerSprite.sprite;
                characterRenderer.enabled = true;
                Color characterColor = heroColor;
                characterColor.a = 0f;
                characterRenderer.color = characterColor;
            }

            Color[] cardBaseColors = new Color[cardSprites.Length];
            Color[] cardSuctionColors = new Color[cardSprites.Length];
            bool[] preserveCardFrameBrightness = new bool[cardSprites.Length];
            for (int i = 0; i < cardSprites.Length; i++)
            {
                cardBaseColors[i] = cardSprites[i] != null ? cardSprites[i].color : Color.white;
                if (cardSprites[i] == characterRenderer)
                    cardBaseColors[i] = heroColor;
                preserveCardFrameBrightness[i] = cardSprites[i] != null
                    && cardSprites[i].gameObject.name == "CardFrame";
                cardSuctionColors[i] = preserveCardFrameBrightness[i]
                    ? cardBaseColors[i]
                    : Color.Lerp(cardBaseColors[i], Color.black, cardSuctionDarkness);
                cardSuctionColors[i].a = 0f;
                if (cardSprites[i] != null)
                    cardSprites[i].color = cardSuctionColors[i];
            }

            SortingGroup sortingGroup = card.GetComponent<SortingGroup>();
            if (sortingGroup != null)
            {
                sortingGroup.sortingLayerID = playerSprite.sortingLayerID;
                sortingGroup.sortingOrder = playerSprite.sortingOrder - 1;
            }
            Vector3 baseScale = card.transform.localScale;
            card.transform.localScale = baseScale * 0.94f;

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

            float appearElapsed = 0f;
            while (appearElapsed < cardAppearDuration)
            {
                appearElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(appearElapsed / cardAppearDuration);
                float eased = Mathf.SmoothStep(0f, 1f, progress);
                card.transform.localScale = Vector3.LerpUnclamped(baseScale * 0.94f, baseScale, eased);
                for (int i = 0; i < cardSprites.Length; i++)
                {
                    Color color = cardSuctionColors[i];
                    color.a = cardBaseColors[i].a * eased;
                    if (cardSprites[i] != null)
                        cardSprites[i].color = color;
                }
                yield return null;
            }

            card.transform.localScale = baseScale;
            Vector3 suctionTarget = card.transform.TransformPoint(cardSuctionTargetOffset);
            Vector3 resistanceOrigin = playerSprite.transform.position;
            Vector3 towardCard = suctionTarget - resistanceOrigin;
            float resistanceElapsed = 0f;
            while (resistanceElapsed < heroResistanceDuration)
            {
                resistanceElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(resistanceElapsed / heroResistanceDuration);
                float drift = Mathf.SmoothStep(0f, 1f, progress) * heroResistanceDriftFraction;
                float vibration = Mathf.Sin(resistanceElapsed * heroResistanceVibrationFrequency * Mathf.PI * 2f)
                    * heroResistanceVibrationAmplitude;
                playerSprite.transform.position = resistanceOrigin
                    + towardCard * drift
                    + cameraToUse.transform.right * vibration;
                yield return null;
            }

            Vector3 burstOrigin = playerSprite.transform.position;
            float suctionElapsed = 0f;
            while (suctionElapsed < heroSuctionDuration)
            {
                suctionElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(suctionElapsed / heroSuctionDuration);
                float eased = heroSuctionEase != null
                    ? heroSuctionEase.Evaluate(progress)
                    : progress * progress * (3f - 2f * progress);
                playerSprite.transform.position = Vector3.LerpUnclamped(burstOrigin, suctionTarget, eased);

                float heroFadeProgress = Mathf.InverseLerp(0.7f, 1f, progress);
                SetSpriteAlpha(playerSprite, 1f - heroFadeProgress);
                yield return null;
            }

            playerSprite.transform.position = suctionTarget;
            SetSpriteAlpha(playerSprite, 0f);

            yield return StartCoroutine(RevealCardAfterSuction(
                cardSprites,
                cardBaseColors,
                preserveCardFrameBrightness,
                characterRoot,
                characterRenderer,
                sortingGroup
            ));
            StartCoroutine(ShowCardEnergyAndBackground(
                backgroundRenderer,
                energyRoot,
                energyRenderer,
                energyText
            ));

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

            float entryElapsed = 0f;
            Vector3 peakScale = baseScale * cardPeakScale;
            float approachDuration = Mathf.Max(0f, cardApproachDelay) + cardGrowDuration;
            float presentationDuration = Mathf.Max(cardEntryDuration, approachDuration);
            while (entryElapsed < presentationDuration)
            {
                entryElapsed += Time.deltaTime;
                float growProgress = cardGrowDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01((entryElapsed - cardApproachDelay) / cardGrowDuration);
                card.transform.localScale = Vector3.LerpUnclamped(
                    baseScale,
                    peakScale,
                    Mathf.SmoothStep(0f, 1f, growProgress)
                );

                float titleProgress = Mathf.Clamp01((entryElapsed - titleRevealDelay) / Mathf.Max(0.01f, titleRevealDuration));
                if (cardName != null)
                    SetTextAlpha(cardName, titleProgress);

                if (entryElapsed >= descriptionRevealDelay && cardDescriptionText != null)
                {
                    float typingTime = entryElapsed - descriptionRevealDelay;
                    cardDescriptionText.maxVisibleCharacters = Mathf.Min(
                        cardDescriptionText.text.Length,
                        Mathf.FloorToInt(typingTime * descriptionCharactersPerSecond)
                    );
                }

                yield return null;
            }

            card.transform.position = centerPosition;
            card.transform.rotation = Quaternion.identity;
            if (cardName != null)
                SetTextAlpha(cardName, 1f);
            if (cardDescriptionText != null)
                cardDescriptionText.maxVisibleCharacters = cardDescriptionText.text.Length;
            card.transform.localScale = peakScale;
            if (cardPauseAtCenter > 0f)
                yield return new WaitForSeconds(cardPauseAtCenter);

            yield return StartCoroutine(PlayCardFlight(
                card,
                peakScale,
                cameraToUse,
                cardSprites,
                cardTexts
            ));
        }

        private IEnumerator PlayCardFlight(
            GameObject card,
            Vector3 peakScale,
            Camera cameraToUse,
            SpriteRenderer[] cardSprites,
            TMP_Text[] cardTexts)
        {
            Vector3 flightStart = card.transform.position;
            Vector3 flightEnd = enemyTarget.position + Vector3.left * cardImpactOffset;
            List<CardFlightKeyframe> flightKeyframes = GetOrderedFlightKeyframes();
            Vector3 flightEulerStart = card.transform.eulerAngles;
            float flightElapsed = 0f;
            while (flightElapsed < cardFlightDuration)
            {
                flightElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(flightElapsed / cardFlightDuration);
                float eased = cardFlightEase != null
                    ? Mathf.Clamp01(cardFlightEase.Evaluate(progress))
                    : progress * progress;
                float rotationProgress = cardFlightRotationEase != null
                    ? Mathf.Clamp01(cardFlightRotationEase.Evaluate(progress))
                    : 1f - Mathf.Pow(1f - progress, 3f);
                CardFlightState movementState = EvaluateFlightKeyframes(flightKeyframes, eased);
                CardFlightState rotationState = EvaluateFlightKeyframes(flightKeyframes, rotationProgress);
                CardFlightState opacityState = EvaluateFlightKeyframes(flightKeyframes, progress);

                Vector3 cameraOffset = cameraToUse.transform.right * movementState.pathOffset.x
                    + cameraToUse.transform.up * movementState.pathOffset.y;
                card.transform.position = Vector3.LerpUnclamped(flightStart, flightEnd, eased)
                    + cameraOffset;
                card.transform.localScale = peakScale * Mathf.Max(0f, movementState.scaleMultiplier);
                card.transform.rotation = Quaternion.Euler(flightEulerStart + rotationState.rotationOffset);
                SetAlpha(cardSprites, cardTexts, Mathf.Clamp01(opacityState.alpha));
                yield return null;
            }

            card.transform.position = flightEnd;
            card.transform.localScale = Vector3.zero;
            SetAlpha(cardSprites, cardTexts, 0f);
            Destroy(card);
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
                return new CardFlightState { scaleMultiplier = 1f, alpha = 1f };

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

            Vector2 pathOffset = EvaluateSmoothPathOffset(
                keyframes,
                previousIndex,
                nextIndex,
                segmentProgress,
                segmentDuration
            );

            return new CardFlightState
            {
                pathOffset = pathOffset,
                scaleMultiplier = Mathf.LerpUnclamped(from.scaleMultiplier, to.scaleMultiplier, segmentProgress),
                rotationOffset = Vector3.LerpUnclamped(from.rotationOffset, to.rotationOffset, segmentProgress),
                alpha = Mathf.LerpUnclamped(from.alpha, to.alpha, segmentProgress)
            };
        }

        private static CardFlightState ToFlightState(CardFlightKeyframe keyframe)
        {
            return new CardFlightState
            {
                pathOffset = keyframe.pathOffset,
                scaleMultiplier = keyframe.scaleMultiplier,
                rotationOffset = keyframe.rotationOffset,
                alpha = keyframe.alpha
            };
        }

        private static Vector2 EvaluateSmoothPathOffset(
            List<CardFlightKeyframe> keyframes,
            int fromIndex,
            int toIndex,
            float progress,
            float segmentDuration)
        {
            Vector2 from = keyframes[fromIndex].pathOffset;
            Vector2 to = keyframes[toIndex].pathOffset;
            Vector2 fromTangent = GetPathTangent(keyframes, fromIndex);
            Vector2 toTangent = GetPathTangent(keyframes, toIndex);

            float squared = progress * progress;
            float cubed = squared * progress;
            float fromWeight = 2f * cubed - 3f * squared + 1f;
            float fromTangentWeight = cubed - 2f * squared + progress;
            float toWeight = -2f * cubed + 3f * squared;
            float toTangentWeight = cubed - squared;

            return fromWeight * from
                + fromTangentWeight * segmentDuration * fromTangent
                + toWeight * to
                + toTangentWeight * segmentDuration * toTangent;
        }

        private static Vector2 GetPathTangent(List<CardFlightKeyframe> keyframes, int index)
        {
            if (index <= 0)
            {
                CardFlightKeyframe first = keyframes[0];
                CardFlightKeyframe next = keyframes[1];
                float duration = Mathf.Max(0.0001f, next.time - first.time);
                return (next.pathOffset - first.pathOffset) / duration;
            }

            if (index >= keyframes.Count - 1)
            {
                CardFlightKeyframe previous = keyframes[index - 1];
                CardFlightKeyframe last = keyframes[index];
                float duration = Mathf.Max(0.0001f, last.time - previous.time);
                return (last.pathOffset - previous.pathOffset) / duration;
            }

            CardFlightKeyframe before = keyframes[index - 1];
            CardFlightKeyframe current = keyframes[index];
            CardFlightKeyframe after = keyframes[index + 1];
            float previousDuration = Mathf.Max(0.0001f, current.time - before.time);
            float nextDuration = Mathf.Max(0.0001f, after.time - current.time);
            Vector2 previousSlope = (current.pathOffset - before.pathOffset) / previousDuration;
            Vector2 nextSlope = (after.pathOffset - current.pathOffset) / nextDuration;

            return (previousSlope * nextDuration + nextSlope * previousDuration)
                / (previousDuration + nextDuration);
        }

        private IEnumerator RevealCardAfterSuction(
            SpriteRenderer[] cardSprites,
            Color[] cardBaseColors,
            bool[] preserveCardFrameBrightness,
            GameObject characterRoot,
            SpriteRenderer characterRenderer,
            SortingGroup sortingGroup)
        {
            if (characterRoot != null)
                characterRoot.SetActive(true);
            if (characterRenderer != null)
                SetSpriteAlpha(characterRenderer, 0f);
            if (sortingGroup != null)
                sortingGroup.sortingOrder = playerSprite.sortingOrder + 100;

            float elapsed = 0f;
            float revealDuration = Mathf.Max(cardRevealFlashDuration, characterRevealDuration);
            while (elapsed < revealDuration)
            {
                elapsed += Time.deltaTime;
                float flashProgress = Mathf.Clamp01(elapsed / cardRevealFlashDuration);
                float characterProgress = Mathf.Clamp01(elapsed / characterRevealDuration);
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
                yield return null;
            }

            for (int i = 0; i < cardSprites.Length; i++)
                if (cardSprites[i] != null)
                    cardSprites[i].color = cardBaseColors[i];
            if (characterRenderer != null)
                SetSpriteAlpha(characterRenderer, 1f);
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

        private IEnumerator ShowGameOverScreen()
        {
            if (foregroundCanvas == null)
            {
                Debug.LogError("LastChanceDefeatSequence needs the foreground Canvas for the game-over screen.", this);
                yield break;
            }

            GameObject root = new GameObject("GameOverScreen", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            root.transform.SetParent(foregroundCanvas.transform, false);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            Image backdrop = root.GetComponent<Image>();
            backdrop.color = gameOverBackdropColor;
            backdrop.raycastTarget = true;
            CanvasGroup group = root.GetComponent<CanvasGroup>();
            group.alpha = 0f;

            TMP_Text message = CreateLabel(root.transform, "ResultMessage", resultMessage, resultFontSize);
            RectTransform messageRect = message.rectTransform;
            messageRect.anchorMin = new Vector2(0.08f, 0.54f);
            messageRect.anchorMax = new Vector2(0.92f, 0.72f);
            messageRect.offsetMin = Vector2.zero;
            messageRect.offsetMax = Vector2.zero;

            Button exitButton = CreateButton(root.transform, disabledExitLabel, disabledButtonColor, false);
            Button restartButton = CreateButton(root.transform, restartLabel, restartButtonColor, true);
            PositionButton(exitButton.GetComponent<RectTransform>(), new Vector2(-145f, 70f));
            PositionButton(restartButton.GetComponent<RectTransform>(), new Vector2(145f, 70f));
            exitButton.gameObject.SetActive(false);
            restartButton.gameObject.SetActive(false);
            restartButton.onClick.AddListener(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));

            float elapsed = 0f;
            while (elapsed < resultFadeDuration)
            {
                elapsed += Time.deltaTime;
                group.alpha = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, resultFadeDuration));
                yield return null;
            }
            group.alpha = 1f;

            if (controlsRevealDelay > 0f)
                yield return new WaitForSeconds(controlsRevealDelay);
            exitButton.gameObject.SetActive(true);
            restartButton.gameObject.SetActive(true);
        }

        private static TMP_Text CreateLabel(Transform parent, string objectName, string value, float fontSize)
        {
            GameObject labelObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(parent, false);
            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.text = value;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }

        private static Button CreateButton(Transform parent, string label, Color color, bool interactable)
        {
            GameObject buttonObject = new GameObject(label + "Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            Image image = buttonObject.GetComponent<Image>();
            image.color = color;
            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.interactable = interactable;

            TMP_Text buttonLabel = CreateLabel(buttonObject.transform, "Label", label, 22f);
            RectTransform labelRect = buttonLabel.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(12f, 4f);
            labelRect.offsetMax = new Vector2(-12f, -4f);
            return button;
        }

        private static void PositionButton(RectTransform rect, Vector2 anchoredPosition)
        {
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(250f, 64f);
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

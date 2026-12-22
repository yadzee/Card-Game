using System;
using System.Collections;
using Gameplay.Animation;
using UnityEngine;

namespace UI
{
    /// <summary>Coordinates the combat UI exit, hero capture and result screen.</summary>
    public sealed class GameOverSequence : MonoBehaviour
    {
        [Serializable]
        private sealed class SceneReferences
        {
            public PlayerHandUI playerHandUI;
            public EnergyUI energyUI;
            public DeckPilesVictoryExitAnimation deckPiles;
            public CombatIntroSequence combatIntro;
            public HealthUI playerHealthUI;
            public CanvasGroup enemyStatusGroup;
            public EnemyIntentUI enemyIntentUI;
            public SpriteRenderer playerSprite;
            public SpriteRenderer arenaBackground;
            public Canvas foregroundCanvas;
            public Camera sceneCamera;
            public GameOverCardView cardPrefab;
        }

        [Serializable]
        private sealed class CombatExitSettings
        {
            [Min(0f), Tooltip("Seconds from lethal damage.")] public float playerHealthFadeStart;
            [Min(0f)] public float playerHealthFadeDuration = 2f;
            [Min(0f)] public float enemyStatusAndIntentFade = 0.4f;
            [Min(0f), Tooltip("Seconds from lethal damage.")] public float handExitDelay = 1f;
            [Min(0f)] public float postHandExitPause = 1f;
        }

        [Serializable]
        private sealed class ArenaFadeSettings
        {
            [Min(0f)] public float duration = 0.35f;
            [Range(0f, 1f)] public float darkness = 1f;
            public AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        }

        [Serializable]
        private sealed class EntrySettings
        {
            [Min(0.01f)] public float duration = 0.24f;
            public Vector2 startViewportPosition = new Vector2(0.5f, 0.53f);
            [Min(1f)] public float startScaleMultiplier = 6f;
            public Vector3 startRotation = new Vector3(0f, 0f, 14f);
            public AnimationCurve motionCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));

            [Header("Impact")]
            [Tooltip("Offset from the hero along the camera's right and up axes.")]
            public Vector2 captureOffset;
            [Min(0.1f)] public float captureScaleMultiplier = 1f;
            public bool shakeOnCapture = true;
            [Min(0f), Tooltip("Seconds at the hero before the flight to the result screen.")]
            public float impactHoldDuration = 0.37f;
        }

        [Serializable]
        private sealed class FlightSettings
        {
            [Min(0.01f)] public float duration = 0.55f;
            public Vector2 endViewportPosition = new Vector2(0.29f, 0.51f);
            [Min(0.1f), Tooltip("Relative to PlayerHandUI's discard shuffle card scale.")]
            public float endScaleMultiplier = 6f;
            public float endRotationZ = -5f;
            public AnimationCurve motionCurve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.5f, 0.5f, 3f, 3f),
                new Keyframe(1f, 1f, 0f, 0f));
            [Tooltip("Seconds relative to arrival. Negative starts during the flight.")]
            public float arrivalShakeOffset;
        }

        [SerializeField] private SceneReferences sceneReferences = new SceneReferences();
        [SerializeField] private CombatExitSettings combatExit = new CombatExitSettings();
        [SerializeField] private ArenaFadeSettings arenaFade = new ArenaFadeSettings();
        [SerializeField] private EntrySettings cardEntry = new EntrySettings();
        [SerializeField] private GameOverCardView.RevealSettings cardReveal = new GameOverCardView.RevealSettings();
        [SerializeField] private FlightSettings finalFlight = new FlightSettings();
        [SerializeField] private GameOverScreen resultScreen = new GameOverScreen();

        public IEnumerator Play(Action onCombatUiHidden)
        {
            var scene = sceneReferences;
            scene.playerHandUI?.DisableCardInput();
            if (scene.playerHealthUI != null)
            {
                scene.playerHealthUI.ShowDeadHealth();
                StartCoroutine(FadePlayerHealth());
            }

            float fadeDuration = combatExit.enemyStatusAndIntentFade;
            if (scene.enemyStatusGroup != null)
            {
                scene.enemyStatusGroup.interactable = false;
                scene.enemyStatusGroup.blocksRaycasts = false;
            }

            // Start the exits on the damage frame. The hand owns its separate delay.
            Coroutine status = scene.enemyStatusGroup != null
                ? StartCoroutine(Fade(scene.enemyStatusGroup, 0f, fadeDuration)) : null;
            Coroutine intent = scene.enemyIntentUI != null
                ? StartCoroutine(scene.enemyIntentUI.FadeOut(fadeDuration)) : null;
            Coroutine endTurn = scene.combatIntro != null
                ? StartCoroutine(scene.combatIntro.PlayDefeatEndTurnExit()) : null;
            Coroutine energy = scene.energyUI != null
                ? StartCoroutine(scene.energyUI.PlayDefeatExitAnimation(
                    scene.combatIntro != null ? scene.combatIntro.DefeatExitDuration : 0.45f)) : null;
            Coroutine piles = scene.deckPiles != null
                ? StartCoroutine(scene.deckPiles.PlayVictoryExitAnimation()) : null;

            if (combatExit.handExitDelay > 0f)
                yield return new WaitForSeconds(combatExit.handExitDelay);
            if (scene.playerHandUI != null)
                yield return StartCoroutine(scene.playerHandUI.PlayVictoryExitAnimation());
            if (combatExit.postHandExitPause > 0f)
                yield return new WaitForSeconds(combatExit.postHandExitPause);

            if (endTurn != null) yield return endTurn;
            if (energy != null) yield return energy;
            if (piles != null) yield return piles;
            if (status != null) yield return status;
            if (intent != null) yield return intent;

            // OnCombatEnded clears the hand, so it must follow the hand animation.
            onCombatUiHidden?.Invoke();
            yield return StartCoroutine(DarkenArena());
            yield return StartCoroutine(PlayCard());
        }

        private IEnumerator FadePlayerHealth()
        {
            if (combatExit.playerHealthFadeStart > 0f)
                yield return new WaitForSeconds(combatExit.playerHealthFadeStart);

            if (sceneReferences.playerHealthUI != null)
                yield return sceneReferences.playerHealthUI.FadeOutHealthDisplay(combatExit.playerHealthFadeDuration);
        }

        private IEnumerator DarkenArena()
        {
            var background = sceneReferences.arenaBackground;
            if (background == null)
                yield break;

            Color start = background.color;
            Color target = Color.Lerp(start, new Color(0f, 0f, 0f, start.a), arenaFade.darkness);
            float elapsed = 0f;
            while (elapsed < arenaFade.duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / arenaFade.duration);
                float amount = arenaFade.ease != null ? arenaFade.ease.Evaluate(t) : Mathf.SmoothStep(0f, 1f, t);
                background.color = Color.LerpUnclamped(start, target, amount);
                yield return null;
            }
            background.color = target;
        }

        private IEnumerator PlayCard()
        {
            var scene = sceneReferences;
            Camera camera = scene.sceneCamera != null ? scene.sceneCamera : Camera.main;
            var hero = scene.playerSprite;
            if (camera == null || hero == null || scene.cardPrefab == null || scene.foregroundCanvas == null)
            {
                Debug.LogError("GameOverSequence requires the camera, player sprite, card prefab and foreground canvas.", this);
                yield break;
            }

            Vector3 impact = hero.transform.position;
            float depth = Mathf.Abs(impact.z - camera.transform.position.z);
            Vector2 viewport = cardEntry.startViewportPosition;
            Vector3 start = camera.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, depth));
            start.z = impact.z;
            impact += camera.transform.right * cardEntry.captureOffset.x + camera.transform.up * cardEntry.captureOffset.y;
            impact.z = start.z;

            var card = Instantiate(scene.cardPrefab, start, Quaternion.Euler(cardEntry.startRotation));
            card.name = "LastChanceCardSequenceCard";
            card.Prepare(hero);
            Vector3 baseScale = card.transform.localScale;
            Vector3 impactScale = baseScale * cardEntry.captureScaleMultiplier;
            card.transform.localScale = baseScale * cardEntry.startScaleMultiplier;
            yield return StartCoroutine(MoveCard(card, impact, impactScale, Quaternion.identity,
                cardEntry.duration, cardEntry.motionCurve, hero));

            // Project once before the impact shake moves the camera.
            Vector3 destination = ProjectDestination(camera, impact);
            var shake = camera.GetComponent<CameraShake>();
            if (cardEntry.shakeOnCapture && shake != null)
                shake.Shake(CameraShake.ShakePreset.Light);

            Coroutine reveal = StartCoroutine(card.Capture(hero, cardReveal));
            if (cardEntry.impactHoldDuration > 0f)
                yield return new WaitForSeconds(cardEntry.impactHoldDuration);

            Vector3 shuffleScale = scene.playerHandUI != null ? scene.playerHandUI.DiscardShuffleCardScale : impactScale;
            float duration = finalFlight.duration;
            if (shake != null)
                StartCoroutine(ShakeAtArrival(shake, duration + finalFlight.arrivalShakeOffset));
            Coroutine screen = StartCoroutine(resultScreen.Show(this, scene.foregroundCanvas, camera, hero, duration));
            Coroutine description = StartCoroutine(card.TypeDescription(cardReveal, duration));
            yield return StartCoroutine(MoveCard(card, destination, shuffleScale * finalFlight.endScaleMultiplier,
                Quaternion.Euler(0f, 0f, finalFlight.endRotationZ), duration, finalFlight.motionCurve));

            yield return reveal;
            yield return description;
            yield return screen;
        }

        private Vector3 ProjectDestination(Camera camera, Vector3 impact)
        {
            Vector2 viewport = finalFlight.endViewportPosition;
            Ray ray = camera.ViewportPointToRay(viewport);
            var plane = new Plane(camera.transform.forward, impact);
            if (plane.Raycast(ray, out float distance))
                return ray.GetPoint(distance);

            float depth = Mathf.Abs(impact.z - camera.transform.position.z);
            Vector3 point = camera.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, depth));
            point.z = impact.z;
            return point;
        }

        private static IEnumerator MoveCard(GameOverCardView card, Vector3 target, Vector3 scale,
            Quaternion rotation, float duration, AnimationCurve curve, SpriteRenderer hero = null)
        {
            Transform root = card.transform;
            Vector3 start = root.position;
            Vector3 startScale = root.localScale;
            Quaternion startRotation = root.rotation;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float progress = MotionProgress(curve, t, hero != null);
                root.position = Vector3.Lerp(start, target, progress);
                root.localScale = Vector3.Lerp(startScale, scale, progress);
                root.rotation = Quaternion.Slerp(startRotation, rotation, progress);
                if (hero != null)
                    card.FadeInOverHero(t * t, hero);
                yield return null;
            }

            root.SetPositionAndRotation(target, rotation);
            root.localScale = scale;
        }

        private static float MotionProgress(AnimationCurve curve, float t, bool entering)
        {
            if (t <= 0f || t >= 1f) return t;
            if (curve != null && curve.length > 0) return Mathf.Clamp01(curve.Evaluate(t));
            if (entering) return t * t;
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(2f - 2f * t, 3f) * 0.5f;
        }

        private static IEnumerator ShakeAtArrival(CameraShake shake, float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);
            if (shake != null)
                shake.Shake(CameraShake.ShakePreset.Medium);
        }

        internal static IEnumerator Fade(CanvasGroup group, float target, float duration)
        {
            float start = group.alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                group.alpha = Mathf.Lerp(start, target, elapsed / duration);
                yield return null;
            }
            group.alpha = target;
        }
    }
}

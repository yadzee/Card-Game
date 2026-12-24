using System.Collections.Generic;
using DG.Tweening;
using Gameplay.Cards;
using TMPro;
using Tools.UI.Card;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace UI
{
    /// <summary>
    /// Plays render-only echoes using a shared pool that expands in batches of three copies per card type.
    /// </summary>
    public sealed class CardSelectionEcho : MonoBehaviour
    {
        private static readonly Dictionary<CardType, List<Echo>> Pools = new();
        private static Transform _poolRoot;
        private static bool _sceneUnloadHooked;

        private sealed class Echo
        {
            public GameObject Root;
            public SortingGroup SortingGroup;
            public UiCardLink CardLink;
            public List<SpriteRenderer> Sprites;
            public List<Transform> Transforms;
            public Color[] SpriteColors;
            public TMP_Text[] Texts;
            public Color[] TextColors;
            public Tween FadeTween;
        }

        private void Awake()
        {
            if (_sceneUnloadHooked)
                return;

            SceneManager.sceneUnloaded += HandleSceneUnloaded;
            _sceneUnloadHooked = true;
        }

        public void Play(
            int echoCount,
            float echoSpacing,
            float echoTrailAngle,
            float echoRotationStep,
            float fadeDuration,
            float echoAlpha,
            float echoDelay)
        {
            UiCardLink sourceLink = GetComponent<UiCardLink>();
            if (sourceLink == null || sourceLink.Card == null)
                return;

            int activeEchoCount = Mathf.Clamp(echoCount, 2, 3);
            List<Echo> pool = GetOrCreatePool(sourceLink.Card.CardType);
            if (pool == null)
                return;

            List<Echo> echoes = GetAvailableEchoes(pool, activeEchoCount);
            if (echoes.Count < activeEchoCount)
            {
                pool.AddRange(CreatePool(sourceLink, sourceLink.Card.CardType, pool.Count / 3));
                echoes = GetAvailableEchoes(pool, activeEchoCount);
            }

            SortingGroup sourceSortingGroup = GetComponent<SortingGroup>();
            Vector3 trailDirection = Quaternion.Euler(0f, 0f, echoTrailAngle) * Vector3.down;
            var sprites = CardVisuals<SpriteRenderer>(sourceLink);
            var transforms = CardVisuals<Transform>(sourceLink);

            for (int i = 0; i < echoes.Count; i++)
            {
                Echo echo = echoes[i];
                echo.FadeTween?.Kill();

                if (!SyncVisuals(gameObject, sourceLink.Card, echo, sprites, transforms))
                    continue;

                int distanceRank = activeEchoCount - i;
                echo.Root.transform.position = transform.position + trailDirection * echoSpacing * distanceRank;
                echo.Root.transform.rotation = transform.rotation *
                    Quaternion.Euler(0f, 0f, echoRotationStep * distanceRank);
                echo.Root.transform.localScale = transform.localScale;

                if (sourceSortingGroup != null && echo.SortingGroup != null)
                {
                    echo.SortingGroup.sortingLayerID = sourceSortingGroup.sortingLayerID;
                    echo.SortingGroup.sortingOrder = sourceSortingGroup.sortingOrder - distanceRank;
                }

                echo.Root.SetActive(true);
                float nearFactor = activeEchoCount <= 1 ? 1f : (float)i / (activeEchoCount - 1);
                float startAlpha = echoAlpha * Mathf.Lerp(0.65f, 1f, nearFactor);
                SetOpacity(echo, startAlpha);

                echo.FadeTween = DOTween.To(
                        () => startAlpha,
                        alpha => SetOpacity(echo, alpha),
                        0f,
                        fadeDuration
                    )
                    .SetDelay(echoDelay * i)
                    .SetEase(Ease.OutQuad)
                    .OnComplete(() => echo.Root.SetActive(false));
            }
        }

        private List<Echo> GetOrCreatePool(CardType cardType)
        {
            if (_poolRoot == null)
                ClearPools();

            if (Pools.TryGetValue(cardType, out List<Echo> existingPool) &&
                existingPool != null && existingPool.Exists(echo => echo.Root != null))
            {
                return existingPool;
            }

            UiCardLink sourceLink = GetComponent<UiCardLink>();
            if (sourceLink == null)
                return null;

            Transform parent = transform.parent != null ? transform.parent : transform;
            if (_poolRoot == null)
            {
                var poolObject = new GameObject("CardSelectionEchoPool");
                _poolRoot = poolObject.transform;
                _poolRoot.SetParent(parent, false);
            }

            var pool = CreatePool(sourceLink, cardType, 0);
            Pools[cardType] = pool;
            return pool;
        }

        private List<Echo> CreatePool(UiCardLink sourceLink, CardType cardType, int batchIndex)
        {
            const int count = 3;
            var echoes = new List<Echo>(count);

            var staging = new GameObject("CardSelectionEchoStaging");
            staging.SetActive(false);

            var typePool = new GameObject($"{cardType}_Echoes_{batchIndex + 1}");
            typePool.transform.SetParent(_poolRoot, false);
            typePool.SetActive(false);

            for (int i = 0; i < count; i++)
            {
                GameObject echoRoot = Instantiate(gameObject, staging.transform, false);
                echoRoot.name = $"{cardType}_Echo_{i + 1}";
                echoRoot.SetActive(false);

                DisableGameplayBehaviours(echoRoot);
                DisableColliders(echoRoot);

                Rigidbody body = echoRoot.GetComponent<Rigidbody>();
                if (body != null)
                {
                    body.isKinematic = true;
                    body.detectCollisions = false;
                }

                echoRoot.transform.SetParent(typePool.transform, false);
                echoRoot.transform.localPosition = Vector3.zero;
                echoRoot.transform.localRotation = Quaternion.identity;
                echoRoot.transform.localScale = sourceLink.transform.localScale;

                var link = echoRoot.GetComponent<UiCardLink>();
                var echo = new Echo
                {
                    Root = echoRoot,
                    SortingGroup = echoRoot.GetComponent<SortingGroup>(),
                    CardLink = link,
                    Sprites = CardVisuals<SpriteRenderer>(link),
                    Transforms = CardVisuals<Transform>(link),
                    Texts = echoRoot.GetComponentsInChildren<TMP_Text>(true)
                };

                echo.SpriteColors = new Color[echo.Sprites.Count];
                echo.TextColors = new Color[echo.Texts.Length];
                echoes.Add(echo);
            }

            typePool.SetActive(true);
            Destroy(staging);
            return echoes;
        }

        private static List<Echo> GetAvailableEchoes(List<Echo> pool, int count)
        {
            var available = new List<Echo>(count);
            foreach (Echo echo in pool)
            {
                if (echo.Root == null || echo.Root.activeSelf)
                    continue;

                available.Add(echo);
                if (available.Count == count)
                    break;
            }

            return available;
        }

        private static void DisableGameplayBehaviours(GameObject root)
        {
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || IsVisualBehaviour(behaviour))
                    continue;

                behaviour.enabled = false;
            }
        }

        private static bool IsVisualBehaviour(MonoBehaviour behaviour)
        {
            return behaviour is TMP_Text ||
                   behaviour is UiCardLink ||
                   behaviour is UiTexturePicker ||
                   behaviour.GetType().Namespace == "TMPro";
        }

        private static void DisableColliders(GameObject root)
        {
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;

            foreach (Collider2D collider in root.GetComponentsInChildren<Collider2D>(true))
                collider.enabled = false;
        }

        // The number of hand-only icons can differ between a card and a pooled echo.
        private static List<T> CardVisuals<T>(UiCardLink link) where T : Component
        {
            var parts = new List<T>();
            link.GetComponentsInChildren(true, parts);
            if (link.RelicIcons != null)
                parts.RemoveAll(part => part.transform.IsChildOf(link.RelicIcons));
            return parts;
        }

        private static bool SyncVisuals(GameObject source, Card card, Echo echo,
            List<SpriteRenderer> sourceSprites, List<Transform> sourceTransforms)
        {
            if (echo.Root == null || echo.CardLink == null)
                return false;

            echo.CardLink.Initialize(card);

            if (sourceSprites.Count != echo.Sprites.Count)
                return false;

            for (int i = 0; i < sourceSprites.Count; i++)
            {
                SpriteRenderer from = sourceSprites[i];
                SpriteRenderer to = echo.Sprites[i];
                if (from == null || to == null)
                    continue;

                to.sprite = from.sprite;
                to.color = from.color;
                to.flipX = from.flipX;
                to.flipY = from.flipY;
                to.drawMode = from.drawMode;
                to.size = from.size;
                to.tileMode = from.tileMode;
                to.maskInteraction = from.maskInteraction;
                to.sharedMaterial = from.sharedMaterial;
                to.sortingLayerID = from.sortingLayerID;
                to.sortingOrder = from.sortingOrder;
                echo.SpriteColors[i] = from.color;
            }

            TMP_Text[] sourceTexts = source.GetComponentsInChildren<TMP_Text>(true);
            if (sourceTexts.Length != echo.Texts.Length)
                return false;

            for (int i = 0; i < sourceTexts.Length; i++)
            {
                if (sourceTexts[i] == null || echo.Texts[i] == null)
                    continue;

                // Initialize already supplied the base description, without hand-only bonuses.
                if (echo.Texts[i] != echo.CardLink.DescriptionText)
                    echo.Texts[i].text = sourceTexts[i].text;
                echo.Texts[i].color = sourceTexts[i].color;
                echo.Texts[i].font = sourceTexts[i].font;
                echo.Texts[i].fontSharedMaterial = sourceTexts[i].fontSharedMaterial;
                echo.Texts[i].fontSize = sourceTexts[i].fontSize;
                echo.Texts[i].fontStyle = sourceTexts[i].fontStyle;
                echo.Texts[i].alignment = sourceTexts[i].alignment;
                echo.Texts[i].ForceMeshUpdate();
                echo.TextColors[i] = sourceTexts[i].color;
            }

            var echoTransforms = echo.Transforms;
            if (sourceTransforms.Count == echoTransforms.Count)
            {
                for (int i = 1; i < sourceTransforms.Count; i++)
                {
                    echoTransforms[i].localPosition = sourceTransforms[i].localPosition;
                    echoTransforms[i].localRotation = sourceTransforms[i].localRotation;
                    echoTransforms[i].localScale = sourceTransforms[i].localScale;
                }
            }

            echo.Root.transform.localRotation = source.transform.localRotation;
            echo.Root.transform.localScale = source.transform.localScale;
            return true;
        }

        private static void SetOpacity(Echo echo, float opacity)
        {
            for (int i = 0; i < echo.Sprites.Count; i++)
            {
                if (echo.Sprites[i] == null)
                    continue;

                Color color = echo.SpriteColors[i];
                color.a *= opacity;
                echo.Sprites[i].color = color;
            }

            for (int i = 0; i < echo.Texts.Length; i++)
            {
                if (echo.Texts[i] == null)
                    continue;

                Color color = echo.TextColors[i];
                color.a *= opacity;
                echo.Texts[i].color = color;
            }
        }

        private static void HandleSceneUnloaded(Scene scene)
        {
            ClearPools();
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            _sceneUnloadHooked = false;
        }

        private static void ClearPools()
        {
            foreach (List<Echo> pool in Pools.Values)
            {
                foreach (Echo echo in pool)
                {
                    echo.FadeTween?.Kill();
                    if (echo.Root != null)
                        Destroy(echo.Root);
                }
            }

            Pools.Clear();
            if (_poolRoot != null)
                Destroy(_poolRoot.gameObject);
            _poolRoot = null;
        }

        private void OnDestroy()
        {
            if (Pools.Count == 0)
            {
                SceneManager.sceneUnloaded -= HandleSceneUnloaded;
                _sceneUnloadHooked = false;
            }
        }
    }
}

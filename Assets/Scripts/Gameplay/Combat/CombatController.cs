using System;
using System.Linq;
using System.Collections;
using Gameplay.Cards;
using Gameplay.Cards.Effects;
using Gameplay.Characters;
using Gameplay.Relics;
using UI;
using UnityEngine;
using Gameplay.Rewards;
using Gameplay.Animation;

namespace Gameplay.Combat
{
    public class CombatController : MonoBehaviour
    {
        private Turns _currentTurn;
        [SerializeField] private Player player;
        [SerializeField] private Enemy enemy;
        [Tooltip("Optional scene reference. If empty, CombatController looks for the active object named EndTurnButton at startup.")]
        [SerializeField] private GameObject endTurnButton;
        [SerializeField] private Deck.Deck deck;
        [SerializeField] private RumCup rumCup;
        [SerializeField] private PlayerHandUI playerHandUI;
        [SerializeField] private DeckPilesVictoryExitAnimation deckPilesVictoryExitAnimation;
        [SerializeField] private EnemyIntentUI enemyIntentUI;
        [SerializeField] private EnemyHealthUI enemyHealthUI;
        [SerializeField] private EnergyUI energyUI;
        [SerializeField] private TurnNotificationUI turnNotificationUI;
        [SerializeField] private CombatIntroSequence combatIntroSequence;
        [SerializeField] private RelicBarAnimation relicBarAnimation;
        [UnityEngine.Serialization.FormerlySerializedAs("lastChanceDefeatSequence")]
        [SerializeField] private GameOverSequence gameOverSequence;
        [SerializeField] private RewardController rewardController;
        [SerializeField] private EnemyAnimationController enemyAnimationController;
        [SerializeField] private PlayerAnimationController playerAnimationController;
        [SerializeField] private CameraShake cameraShake;
        
        [Serializable]
        private class DeathFadeSettings
        {
            public bool enabled = true;

            [Min(0f)]
            public float delay = 0f;

            [Min(0f)]
            public float duration = 0.25f;
        }
        
        [Header("Turn Settings")]
        [SerializeField] private float enemyTurnEndDelay = 1f;
        
        [Header("Enemy Death Sequence")]
        [SerializeField] private CanvasGroup enemyStatusGroup;
        [SerializeField] private DeathFadeSettings intentFade =
            new DeathFadeSettings();
        [SerializeField] private DeathFadeSettings healthFade =
            new DeathFadeSettings { duration = 0.3f };
        [SerializeField] private DeathFadeSettings visualFade =
            new DeathFadeSettings { duration = 0.5f };

        [Header("Death Camera Shake")]
        [SerializeField] private bool useDeathCameraShake = true;
        [SerializeField] private CameraShake.ShakePreset deathShakePreset =
            CameraShake.ShakePreset.Heavy;

        [Header("Player Death Camera Shake")]
        [SerializeField] private bool usePlayerDeathCameraShake = true;
        [SerializeField] private CameraShake.ShakePreset playerDeathShakePreset =
            CameraShake.ShakePreset.Heavy;

        private CombatState _combatState;
        private bool _combatEndNotified;
        public event Action<CombatState> OnCombatEnded;

        private void Awake()
        {
            if (endTurnButton == null)
                endTurnButton = GameObject.Find("EndTurnButton");

            player.OnDeath += HandlePlayerDeath;
            enemy.OnDeath += HandleEnemyDeath;
            player.OnHealthDamageTaken += HandlePlayerHealthDamageTaken;
            enemy.OnDamageReceived += HandleEnemyDamageReceived;
            player.OnDamageReceived += HandlePlayerDamageReceived;

        }

        private void OnDestroy()
        {
            if (player != null)
            {
                player.OnDeath -= HandlePlayerDeath;
                player.OnHealthDamageTaken -= HandlePlayerHealthDamageTaken;
                player.OnDamageReceived -= HandlePlayerDamageReceived;
            }

            if (enemy != null)
            {
                enemy.OnDeath -= HandleEnemyDeath;
                enemy.OnDamageReceived -= HandleEnemyDamageReceived;
            }
        }

        private void Start()
        {
            _combatState = CombatState.InProgress;
            _currentTurn = Turns.EnemyTurn;
            StartCoroutine(BeginCombat());
        }

        private IEnumerator BeginCombat()
        {
            relicBarAnimation?.BeginIntro(playerHandUI);
            if (combatIntroSequence != null)
            {
                Coroutine introSequence = StartCoroutine(combatIntroSequence.Play());
                yield return introSequence;

                if (_combatState != CombatState.InProgress)
                    yield break;
            }

            yield return StartCoroutine(PlayerTurn(combatIntroSequence == null));
        }
        
        private void Update()
        {
            if (_combatState != CombatState.InProgress)
                return;
            
            if (Input.GetKeyDown(KeyCode.B))
            {
                foreach (var card in deck.Hand)
                {
                    if (card.Name == "Bash")
                    {
                        PlayCard(card);
                        break;
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.G))
            {
                foreach (var card in deck.Hand)
                {
                    if (card.Name == "Strike")
                    {
                        PlayCard(card);
                        break;
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.D))
            {
                foreach (var card in deck.Hand)
                {
                    if (card.Name == "Defend")
                    {
                        PlayCard(card);
                        break;
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.C))
            {
                EndPlayerTurn();
            }
            
            if (Input.GetKeyDown(KeyCode.F8))
            {
                enemy.TakeDamage(enemy.CurrentHealth);
            }

            if (Input.GetKeyDown(KeyCode.S))
            {
                foreach (var card in deck.Hand)
                {
                    Debug.Log($"Hand card: {card.Name}");
                }

                foreach (var card in deck.Hand)
                {
                    if (card.Name == "Strike")
                    {
                        PlayCard(card);
                        break;
                    }
                }
            }
            
            // Тест: полный блок — атака 8 полностью поглощается
            if (Input.GetKeyDown(KeyCode.F2))
            {
                player.ResetBlock();
                player.GainBlock(8);
                Debug.Log("[DAMAGE TEST] Player block set to 8");
            }

// Тест: смешанный урон — 5 блока и 3 HP
            if (Input.GetKeyDown(KeyCode.F3))
            {
                player.ResetBlock();
                player.GainBlock(5);
                Debug.Log("[DAMAGE TEST] Player block set to 5");
            }

// Тест: чистый урон по HP
            if (Input.GetKeyDown(KeyCode.F4))
            {
                player.ResetBlock();
                Debug.Log("[DAMAGE TEST] Player block set to 0");
            }
            
            if (Input.GetKeyDown(KeyCode.F5))
            {
                enemy.ResetBlock();
                enemy.GainBlock(5);
                enemy.TakeDamage(5, player.transform);
            }

            if (Input.GetKeyDown(KeyCode.F6))
            {
                enemy.ResetBlock();
                enemy.TakeDamage(5, player.transform);
            }

            if (Input.GetKeyDown(KeyCode.F7))
            {
                enemy.ResetBlock();
                enemy.GainBlock(5);
                enemy.TakeDamage(8, player.transform);
            }
        }


        private void EndPlayerTurn()
        {
            if (_combatState != CombatState.InProgress)
                return;

            if (_currentTurn == Turns.PlayerTurn)
            {
                deck.DiscardHand();
                playerHandUI.DiscardHand();
                rumCup.ResetAfterTurn();

                StartCoroutine(EnemyTurn());
            }
        }
        
        public void HandleEndTurnButtonClicked()
        {
            EndPlayerTurn();
        }

        private IEnumerator PlayerTurn(bool showTurnNotification = true)
        {
            if (_combatState != CombatState.InProgress)
                yield break;

            // Блокируем действия игрока на время уведомления.
            _currentTurn = Turns.EnemyTurn;

            // Показываем намерение параллельно уведомлению и раздаче карт.
            Coroutine intentFade = enemyIntentUI != null
                ? StartCoroutine(enemyIntentUI.FadeIn())
                : null;

            if (showTurnNotification)
            {
                yield return StartCoroutine(
                    turnNotificationUI.ShowTurnNotification("ХОД ИГРОКА")
                );
            }

            if (_combatState != CombatState.InProgress)
                yield break;

            player.ResetEnergy();
            energyUI.PlayTurnStartAnimation();
            
            player.ResetBlock();

            deck.DrawCards(5);

            Debug.Log($"Cards in hand: {deck.Hand.Count}");

            yield return StartCoroutine(
                playerHandUI.AddCardsToHandAndWait(deck.Hand)
            );

            if (intentFade != null)
                yield return intentFade;

            // Только теперь разрешаем игроку действовать.
            _currentTurn = Turns.PlayerTurn;
            combatIntroSequence?.SetCombatControlsReady(true);

            Debug.Log("Player turn " + _currentTurn);
        }
        
        private IEnumerator EnemyTurn()
        {
            if (_combatState != CombatState.InProgress)
                yield break;

            _currentTurn = Turns.EnemyTurn;

            // Сначала уведомление.
            yield return StartCoroutine(
                turnNotificationUI.ShowTurnNotification("ХОД ПРОТИВНИКА")
            );

            if (_combatState != CombatState.InProgress)
                yield break;

            // Затем анимация намерения.
            yield return StartCoroutine(enemyIntentUI.PlayScalePulse());
            yield return StartCoroutine(enemyIntentUI.FadeOut());

            Debug.Log("Enemy turn");
            Debug.Log($"[BLOCK TEST] Enemy Block at turn start: {enemy.Block}");

            enemy.ResetBlock();

            EnemyAction action = enemy.ExecuteIntent();

            switch (action.Intent)
            {
                case EnemyIntent.Attack:
                    Debug.Log($"Enemy attacks player for {action.Value} damage");

                    yield return StartCoroutine(
                        enemyAnimationController.PlayAttackAnimation(
                            player.transform,
                            () => player.TakeDamage(action.Value, enemy.transform)
                        )
                    );

                    break;

                case EnemyIntent.Block:
                    enemy.GainBlock(action.Value);
                    Debug.Log($"Enemy blocked: {enemy.Block}");
                    break;
            }

            if (_combatState != CombatState.InProgress)
                yield break;

            enemy.ReduceVulnerable();
            enemy.ChooseNextIntent();

            Debug.Log("Enemy turn End");

            // Пауза после завершения действий врага.
            yield return new WaitForSeconds(enemyTurnEndDelay);

            // Начинаем ход игрока.
            yield return StartCoroutine(PlayerTurn());
        }
        
        public bool CanPlayCard(Card card)
        {
            if (card == null ||
                _combatState != CombatState.InProgress ||
                _currentTurn != Turns.PlayerTurn ||
                !deck.Hand.Contains(card))
                return false;

            if (card.EnergyCost > player.CurrentEnergy)
            {
                energyUI?.PlayInsufficientEnergyFeedback();
                return false;
            }

            return true;
        }

        public bool PlayCard(Card card)
        {
            if (!CanPlayCard(card))
                return false;

            Debug.Log("PlayCard called");
            Debug.Log("Card is in hand");
            Debug.Log($"Card cost: {card.EnergyCost}, Current energy: {player.CurrentEnergy}");
            Debug.Log("Enough energy");
            CardEffect chosenEffect = rumCup.ChooseCard(card);

            player.SpendEnergy(card.EnergyCost);
            foreach (var effect in card.CardEffects)
            {
                if (effect == chosenEffect)
                {
                    if (effect is DamageEffect)
                        ((DamageEffect)effect).ExecuteMultiplier(player, enemy,
                            rumCup.GetEffectMultiplier(effect));
                    else if (effect is BlockEffect)
                        ((BlockEffect)effect).ExecuteMultiplier(player, enemy,
                            rumCup.GetEffectMultiplier(effect));
                    rumCup.ConsumeBonus();
                }

                else
                {
                    effect.Execute(player, enemy);
                }
            }

            deck.DiscardCard(card);
            rumCup.RegisterCardPlayed();
            return true;
        }
        
        private IEnumerator EnemyDeathSequence()
        {
            // Статусы исчезают мгновенно.
            enemyStatusGroup.alpha = 0f;
            enemyStatusGroup.interactable = false;
            enemyStatusGroup.blocksRaycasts = false;

            // Меняем отображение здоровья.
            enemyHealthUI.ShowDeadHealth();

            // Фаза 1: намерение.
            yield return StartCoroutine(
                PlayDeathFadeStage(
                    intentFade,
                    () => enemyIntentUI.FadeOut(
                        intentFade.enabled ? intentFade.duration : 0f
                    )
                )
            );
            
            enemyAnimationController.PlayHitReaction(1.5f);
            yield return new WaitForSeconds(1.2f);

            // Фаза 2: здоровье и блок.
            yield return StartCoroutine(
                PlayDeathFadeStage(
                    healthFade,
                    () => enemyHealthUI.FadeOut(
                        healthFade.enabled ? healthFade.duration : 0f
                    )
                )
            );

            // Фаза 3: сам противник.
            yield return StartCoroutine(
                PlayDeathFadeStage(
                    visualFade,
                    () => enemyAnimationController.FadeOut(
                        visualFade.enabled ? visualFade.duration : 0f
                    )
                )
            );

            // Интерфейс уходит параллельно; награды ждут завершения всех анимаций.
            var handExit = StartCoroutine(playerHandUI.PlayVictoryExitAnimation());
            var energyExit = StartCoroutine(energyUI.PlayVictoryExitAnimation());
            var deckPilesExit = StartCoroutine(
                deckPilesVictoryExitAnimation.PlayVictoryExitAnimation()
            );

            yield return handExit;
            yield return energyExit;
            yield return deckPilesExit;

            // Только теперь генерируем и показываем награды.
            rewardController.GenerateRewards();
            _combatEndNotified = true;
            OnCombatEnded?.Invoke(CombatState.Victory);
        }
        
        private IEnumerator PlayDeathFadeStage(
            DeathFadeSettings settings,
            Func<IEnumerator> fadeRoutine)
        {
            if (settings.enabled && settings.delay > 0f)
                yield return new WaitForSeconds(settings.delay);

            yield return StartCoroutine(fadeRoutine());
        }
        
        private void HandlePlayerDeath()
        {
            if (_combatState != CombatState.InProgress)
                return;

            _combatState = CombatState.Defeat;
            relicBarAnimation?.BeginDefeat();
            Debug.Log("COMBAT: Player died");

            if (gameOverSequence != null)
                StartCoroutine(gameOverSequence.Play(CompleteDefeatSequence));
            else
                CompleteDefeatSequence();
        }

        private void CompleteDefeatSequence()
        {
            if (_combatEndNotified)
                return;

            _combatEndNotified = true;
            OnCombatEnded?.Invoke(CombatState.Defeat);
        }
        
        private void HandleEnemyDeath()
        {
            if (_combatState != CombatState.InProgress)
                return;

            _combatState = CombatState.Victory;
            if (endTurnButton != null)
                endTurnButton.SetActive(false);

            Debug.Log("COMBAT: Enemy died");
            
            if (useDeathCameraShake)
            {
                cameraShake.Shake(deathShakePreset);
            }

            StartCoroutine(EnemyDeathSequence());
        }
        
        private void HandlePlayerHealthDamageTaken(int damage)
        {
            playerAnimationController.PlayHitReaction(
                enemyAnimationController.transform,
                player.CurrentHealth <= 0
            );
        }
        
        private void HandleEnemyDamageReceived(DamageResult result)
        {
            enemyAnimationController.PlayHitReaction();
            cameraShake.Shake(CameraShake.ShakePreset.Light);
        }

        private void HandlePlayerDamageReceived(DamageResult result)
        {
            if (player.CurrentHealth <= 0)
            {
                if (usePlayerDeathCameraShake)
                    cameraShake.Shake(playerDeathShakePreset);

                return;
            }

            cameraShake.Shake(CameraShake.ShakePreset.Medium);
        }
       
    }
}

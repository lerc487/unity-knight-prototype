using System.Collections.Generic;
using Game.Player;
using UnityEngine;

namespace Game.Combat
{
    public enum EnemyAttackType
    {
        Yellow,
        Red
    }

    public interface IStaggerReceiver
    {
        void AddStagger(float amount);
        void InterruptAttack();
    }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class TrainingBoss : MonoBehaviour, IHitReceiver, IStaggerReceiver
    {
        private enum State
        {
            Waiting,
            Pursuing,
            Telegraph,
            Recovery,
            Staggered,
            Defeated
        }

        [System.Serializable]
        private struct AttackPattern
        {
            [Min(0.01f)] public float windup;
            [Min(0.01f)] public float recovery;
            [Min(0.1f)] public float reach;
            [Range(0f, 180f)] public float arc;
            [Min(1)] public int damage;

            public AttackPattern(float windup, float recovery, float reach, float arc, int damage)
            {
                this.windup = windup;
                this.recovery = recovery;
                this.reach = reach;
                this.arc = arc;
                this.damage = damage;
            }
        }

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");

        [SerializeField] private PlayerHealth player;
        [SerializeField, Min(0.1f)] private float engageRange = 3f;
        [SerializeField, Min(0f)] private float moveSpeed = 2.6f;
        [SerializeField, Min(0f)] private float turnSpeed = 540f;
        [SerializeField, Min(1)] private int maxHealth = 18;

        [Header("Attack Patterns")]
        [SerializeField] private AttackPattern yellowAttack = new(0.85f, 0.65f, 2.15f, 100f, 1);
        [SerializeField] private AttackPattern redAttack = new(1.15f, 0.95f, 2.75f, 120f, 2);
        [SerializeField, Min(0.1f)] private float attackHeightTolerance = 1.5f;
        [SerializeField] private LayerMask attackObstructions = Physics.DefaultRaycastLayers;

        [Header("Stagger")]
        [SerializeField, Min(1f)] private float maxStagger = 100f;
        [SerializeField, Min(0f)] private float staggerPerDamage = 12f;
        [SerializeField, Min(0.01f)] private float staggerDuration = 4.5f;
        [SerializeField, Min(0f)] private float staggerImmunityDuration = 1.5f;

        [Header("Indicators")]
        [SerializeField] private Renderer[] indicatorRenderers;
        [SerializeField] private Color yellowTint = new(1f, 0.76f, 0.05f);
        [SerializeField] private Color redTint = new(1f, 0.10f, 0.07f);
        [SerializeField] private Color staggerTint = new(0.55f, 0.72f, 1f);
        [SerializeField] private Color hitTint = new(1f, 0.90f, 0.75f);
        [SerializeField] private Color defeatedTint = new(0.27f, 0.27f, 0.27f);

        private readonly List<(Renderer renderer, int property, Color original)> indicators = new();
        private MaterialPropertyBlock properties;
        private Color? appliedTint;
        private CharacterController body;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private State state;
        private EnemyAttackType currentAttack;
        private EnemyAttackType nextAttack;
        private Vector3 attackDirection;
        private int health;
        private float stagger;
        private float stateRemaining;
        private float stateDuration;
        private float staggerImmunityRemaining;
        private float hitFlashRemaining;
        private float verticalSpeed;

        public bool IsAlive => health > 0;
        public bool IsStaggered => state == State.Staggered;
        public bool IsFlinching => hitFlashRemaining > 0f;
        public bool IsEngaged => IsAlive && state != State.Waiting;
        public float HealthFraction => Mathf.Clamp01((float)health / maxHealth);
        public float StaggerFraction => Mathf.Clamp01(stagger / maxStagger);
        public EnemyAttackType? Telegraph => state == State.Telegraph ? currentAttack : null;
        public EnemyAttackType CurrentAttack => currentAttack;
        public bool IsRecovering => state == State.Recovery;
        public float PhaseProgress => stateDuration > 0f ? Mathf.Clamp01(1f - stateRemaining / stateDuration) : 0f;
        public string StatePrompt => state switch
        {
            State.Waiting => "靠近首领开始战斗",
            State.Pursuing => "首领接近中",
            State.Telegraph when currentAttack == EnemyAttackType.Yellow => "黄招 · 剑式 3 招架 / 举盾",
            State.Telegraph => "红招 · 盾式 3 盾反 / 闪避",
            State.Recovery => "首领收招 · 反击时机",
            State.Staggered => "首领失衡 · 反击时机",
            State.Defeated => "首领已击败",
            _ => string.Empty
        };

        private AttackPattern PatternFor(EnemyAttackType attack)
        {
            return attack == EnemyAttackType.Yellow ? yellowAttack : redAttack;
        }

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            CacheIndicators();
            ResetEncounter();
        }

        private void Start()
        {
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerHealth>();
            }
        }

        public void ResetEncounter()
        {
            body.enabled = false;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            body.enabled = true;
            health = maxHealth;
            stagger = 0f;
            staggerImmunityRemaining = 0f;
            hitFlashRemaining = 0f;
            verticalSpeed = 0f;
            currentAttack = EnemyAttackType.Yellow;
            nextAttack = EnemyAttackType.Yellow;
            EnterState(State.Waiting);
            SetIndicator(null);
        }

        public void ReceiveHit(int damage, Vector3 sourcePosition)
        {
            if (damage <= 0 || !IsAlive || !isActiveAndEnabled)
            {
                return;
            }

            health = Mathf.Max(0, health - damage);
            if (!IsAlive)
            {
                EnterState(State.Defeated);
                body.enabled = false;
                SetIndicator(defeatedTint);
                return;
            }

            if (state == State.Waiting)
            {
                EnterState(State.Pursuing);
            }

            hitFlashRemaining = 0.13f;
            AddStagger(staggerPerDamage * damage);
            RefreshIndicator();
        }

        public void AddStagger(float amount)
        {
            if (amount <= 0f || !IsAlive || !isActiveAndEnabled || IsStaggered || staggerImmunityRemaining > 0f)
            {
                return;
            }

            stagger = Mathf.Min(maxStagger, stagger + amount);
            if (stagger >= maxStagger)
            {
                EnterState(State.Staggered, staggerDuration);
                RefreshIndicator();
            }
        }

        public void InterruptAttack()
        {
            if (IsAlive && !IsStaggered)
                EnterState(State.Recovery, 1.25f);
        }

        private void Update()
        {
            if (!IsAlive)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            staggerImmunityRemaining = Mathf.Max(0f, staggerImmunityRemaining - deltaTime);
            hitFlashRemaining = Mathf.Max(0f, hitFlashRemaining - deltaTime);
            Vector3 velocity = AdvanceState(deltaTime);
            if (!IsAlive)
            {
                return;
            }

            verticalSpeed = body.isGrounded ? -3f : Mathf.Max(-25f, verticalSpeed - 25f * deltaTime);
            body.Move((velocity + Vector3.up * verticalSpeed) * deltaTime);
            RefreshIndicator();
        }

        private Vector3 AdvanceState(float deltaTime)
        {
            if (IsStaggered)
            {
                stateRemaining -= deltaTime;
                if (stateRemaining <= 0f)
                {
                    stagger = 0f;
                    staggerImmunityRemaining = Mathf.Max(0f, staggerImmunityDuration + stateRemaining);
                    EnterState(State.Pursuing);
                }

                return Vector3.zero;
            }

            if (player == null || !player.IsAlive)
            {
                EnterState(State.Waiting);
                return Vector3.zero;
            }

            if (state == State.Waiting && (player.transform.position - transform.position).sqrMagnitude <= engageRange * engageRange)
            {
                EnterState(State.Pursuing);
            }

            switch (state)
            {
                case State.Pursuing:
                    return PursuePlayer(deltaTime);
                case State.Telegraph:
                    stateRemaining -= deltaTime;
                    if (stateRemaining <= 0f)
                    {
                        AttackPattern pattern = PatternFor(currentAttack);
                        // Set recovery before resolving so a shield counter can interrupt it.
                        EnterState(State.Recovery, pattern.recovery);
                        ResolveAttack(pattern);
                    }
                    break;
                case State.Recovery:
                    stateRemaining -= deltaTime;
                    if (stateRemaining <= 0f)
                    {
                        EnterState(State.Pursuing);
                    }
                    break;
            }

            return Vector3.zero;
        }

        private Vector3 PursuePlayer(float deltaTime)
        {
            Vector3 toPlayer = player.transform.position - transform.position;
            float heightDifference = Mathf.Abs(toPlayer.y);
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            Vector3 direction = distance > 0.001f ? toPlayer / distance : transform.forward;
            Quaternion facing = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * deltaTime);

            AttackPattern pattern = PatternFor(nextAttack);
            float windupRange = pattern.reach * 0.84f;
            if (distance <= windupRange + 0.02f && heightDifference <= attackHeightTolerance && HasClearAttackPath())
            {
                currentAttack = nextAttack;
                nextAttack = currentAttack == EnemyAttackType.Yellow ? EnemyAttackType.Red : EnemyAttackType.Yellow;
                attackDirection = direction;
                transform.rotation = facing;
                EnterState(State.Telegraph, pattern.windup);
                return Vector3.zero;
            }

            float approachSpeed = Mathf.Min(moveSpeed, Mathf.Max(0f, distance - windupRange) / Mathf.Max(deltaTime, 0.001f));
            return direction * approachSpeed;
        }

        private void ResolveAttack(AttackPattern pattern)
        {
            Vector3 toPlayer = player.transform.position - transform.position;
            if (Mathf.Abs(toPlayer.y) > attackHeightTolerance)
            {
                return;
            }

            toPlayer.y = 0f;
            float minimumDot = Mathf.Cos(pattern.arc * 0.5f * Mathf.Deg2Rad);
            bool inArc = toPlayer.sqrMagnitude < 0.000001f || Vector3.Dot(toPlayer.normalized, attackDirection) >= minimumDot;
            if (toPlayer.sqrMagnitude <= pattern.reach * pattern.reach && inArc && HasClearAttackPath())
            {
                player.ReceiveEnemyAttack(pattern.damage, transform.position, currentAttack, this);
            }
        }

        private bool HasClearAttackPath()
        {
            Vector3 probeHeight = Vector3.up * 0.9f;
            Vector3 towardPlayer = player.transform.position - transform.position;
            float distance = towardPlayer.magnitude;
            if (distance < 0.001f)
            {
                return true;
            }

            var hits = Physics.RaycastAll(transform.position + probeHeight, towardPlayer / distance, distance,
                attackObstructions, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(player.transform))
                {
                    return false;
                }
            }

            return true;
        }

        private void EnterState(State next, float duration = 0f)
        {
            state = next;
            stateRemaining = duration;
            stateDuration = duration;
        }

        private void CacheIndicators()
        {
            properties = new MaterialPropertyBlock();
            Renderer[] renderers = indicatorRenderers != null && indicatorRenderers.Length > 0
                ? indicatorRenderers
                : GetComponentsInChildren<Renderer>(true);

            foreach (Renderer renderer in renderers)
            {
                Material material = renderer != null ? renderer.sharedMaterial : null;
                if (material == null)
                {
                    continue;
                }

                int property = material.HasProperty(BaseColor) ? BaseColor : LegacyColor;
                if (material.HasProperty(property))
                {
                    renderer.GetPropertyBlock(properties);
                    Color original = properties.HasColor(property) ? properties.GetColor(property) : material.GetColor(property);
                    indicators.Add((renderer, property, original));
                }
            }
        }

        private void RefreshIndicator()
        {
            if (state == State.Defeated)
            {
                SetIndicator(defeatedTint);
            }
            else if (state == State.Telegraph)
            {
                Color color = currentAttack == EnemyAttackType.Yellow ? yellowTint : redTint;
                float pulse = 0.87f + 0.13f * Mathf.Cos(stateRemaining * 22f);
                color.r *= pulse;
                color.g *= pulse;
                color.b *= pulse;
                SetIndicator(color);
            }
            else if (IsStaggered)
            {
                SetIndicator(staggerTint);
            }
            else
            {
                SetIndicator(hitFlashRemaining > 0f ? hitTint : null);
            }
        }

        private void SetIndicator(Color? tint)
        {
            if (tint == appliedTint)
            {
                return;
            }

            appliedTint = tint;
            foreach (var (renderer, property, original) in indicators)
            {
                if (renderer != null)
                {
                    renderer.GetPropertyBlock(properties);
                    properties.SetColor(property, tint ?? original);
                    renderer.SetPropertyBlock(properties);
                }
            }
        }

        private void OnEnable()
        {
            RefreshIndicator();
        }

        private void OnDisable()
        {
            SetIndicator(null);
        }
    }
}

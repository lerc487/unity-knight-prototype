using System.Collections.Generic;
using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerResources))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        public enum ActionPhase
        {
            Ready,
            AttackStartup,
            AttackActive,
            AttackRecovery,
            Dodge,
            Block,
            DashSlashStartup,
            DashSlashActive,
            DashSlashRecovery,
            SkillStartup,
            SkillActive,
            SkillRecovery
        }

        public enum AttackKind
        {
            Basic,
            DashSlash,
            Skill
        }

        private enum Action
        {
            None,
            Attack,
            Dodge,
            Skill
        }

        [Header("Attack")]
        [SerializeField, Min(0.01f)] private float attackStartup = 0.16f;
        [SerializeField, Min(0.01f)] private float attackActive = 0.12f;
        [SerializeField, Min(0f)] private float attackRecovery = 0.32f;
        [SerializeField, Min(1)] private int attackDamage = 1;
        [SerializeField, Min(0.01f)] private float attackRadius = 0.78f;
        [SerializeField, Min(0f)] private float attackForwardOffset = 0.95f;
        [SerializeField, Min(0f)] private float attackHeight = 0.9f;
        [SerializeField] private LayerMask hitLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask strikeObstructionLayers = Physics.DefaultRaycastLayers;

        [Header("Dodge")]
        [SerializeField, Min(0.01f)] private float dodgeDuration = 0.24f;
        [SerializeField, Min(0f)] private float dodgeSpeed = 8.5f;
        [SerializeField, Min(0f)] private float dodgeCooldown = 0.35f;
        [SerializeField, Min(0f)] private float dodgeStaminaCost = 18f;
        [SerializeField] private Vector2 dodgeInvulnerability = new(0.03f, 0.18f);

        [Header("Shield")]
        [SerializeField, Range(0f, 180f)] private float guardArc = 120f;
        [SerializeField, Min(0f)] private float guardStaminaPerSecond = 12f;

        [Header("Rewards")]
        [SerializeField, Min(0f)] private float basicManaRefund = 8f;
        [SerializeField, Min(0f)] private float swordChargePerHit = 7f;
        [SerializeField, Min(0f)] private float shieldChargePerStaggerHit = 10f;

        private readonly HashSet<IHitReceiver> targetsHit = new();
        private readonly Dictionary<WeaponSkill, float> skillReadyTimes = new();
        private PlayerResources resources;
        private PlayerLoadout loadout;
        private Action currentAction;
        private float actionElapsed;
        private float combatTime;
        private float bonusExpiresAt;
        private float nextHitMultiplier = 1f;
        private Vector3 dodgeDirection;
        private float dodgeCooldownRemaining;
        private Vector3 strikeDirection;
        private Vector3 previousDashPosition;
        private WeaponSkill activeSkill;
        private int strikeIndex;
        private bool guardHeld;

        public event System.Action<AttackKind> StrikeBegan;
        public event System.Action<AttackKind, Vector3, Vector3> HitLanded;

        public bool IsBlocking => guardHeld && currentAction == Action.None && resources.IsAlive;
        public bool BlocksMovement => currentAction != Action.None;
        public bool CanStartAction => !BlocksMovement && !IsBlocking && resources.IsAlive;
        public bool IsDashSlashing => activeSkill != null && activeSkill.Kind == WeaponSkill.Technique.Dash;
        public bool IsDodgeInvulnerable => currentAction == Action.Dodge
            && actionElapsed >= dodgeInvulnerability.x && actionElapsed <= dodgeInvulnerability.y;
        public WeaponSkill ActiveSkill => activeSkill;
        public int CurrentStrikeIndex => strikeIndex;
        public bool HasCounterBonus => combatTime < bonusExpiresAt && nextHitMultiplier > 1f;

        private float Startup => activeSkill != null ? activeSkill.Startup : attackStartup;
        private float Active => activeSkill != null ? activeSkill.Active : attackActive;
        private float Recovery => activeSkill != null ? activeSkill.Recovery : attackRecovery;
        private float Cycle => activeSkill != null ? activeSkill.Cycle : attackStartup + attackActive + attackRecovery;

        public float ActionProgress => currentAction switch
        {
            Action.Attack or Action.Skill => Mathf.Clamp01(actionElapsed / Cycle),
            Action.Dodge => Mathf.Clamp01(actionElapsed / dodgeDuration),
            _ => 0f
        };

        public ActionPhase Phase => currentAction switch
        {
            Action.Attack when actionElapsed < attackStartup => ActionPhase.AttackStartup,
            Action.Attack when actionElapsed < attackStartup + attackActive => ActionPhase.AttackActive,
            Action.Attack => ActionPhase.AttackRecovery,
            Action.Dodge => ActionPhase.Dodge,
            Action.Skill when actionElapsed < Startup => IsDashSlashing ? ActionPhase.DashSlashStartup : ActionPhase.SkillStartup,
            Action.Skill when actionElapsed < Startup + Active => IsDashSlashing ? ActionPhase.DashSlashActive : ActionPhase.SkillActive,
            Action.Skill => IsDashSlashing ? ActionPhase.DashSlashRecovery : ActionPhase.SkillRecovery,
            Action.None when IsBlocking => ActionPhase.Block,
            _ => ActionPhase.Ready
        };

        public float PhaseProgress => Phase switch
        {
            ActionPhase.AttackStartup or ActionPhase.DashSlashStartup or ActionPhase.SkillStartup => ProgressWithin(0f, Startup),
            ActionPhase.AttackActive or ActionPhase.DashSlashActive or ActionPhase.SkillActive => ProgressWithin(Startup, Active),
            ActionPhase.AttackRecovery or ActionPhase.DashSlashRecovery or ActionPhase.SkillRecovery => ProgressWithin(Startup + Active, Recovery),
            _ => 0f
        };

        private float ProgressWithin(float start, float duration) => duration > 0f
            ? Mathf.Clamp01((actionElapsed - start) / duration)
            : 1f;

        public void SetGuardHeld(bool held)
        {
            guardHeld = held;
        }

        private void Awake()
        {
            resources = GetComponent<PlayerResources>();
            loadout = GetComponent<PlayerLoadout>();
        }

        public bool CanMaintainGuard(float deltaTime) => resources.TrySpendStamina(guardStaminaPerSecond * deltaTime);

        public void ResetCombat()
        {
            FinishAction();
            guardHeld = false;
            combatTime = 0f;
            bonusExpiresAt = 0f;
            nextHitMultiplier = 1f;
            dodgeCooldownRemaining = 0f;
            skillReadyTimes.Clear();
        }

        public bool CanBlockFrom(Vector3 sourcePosition)
        {
            if (!IsBlocking)
            {
                return false;
            }

            Vector3 directionToSource = sourcePosition - transform.position;
            directionToSource.y = 0f;
            float minimumDot = Mathf.Cos(guardArc * 0.5f * Mathf.Deg2Rad);
            return directionToSource.sqrMagnitude > 0.0001f
                && Vector3.Dot(transform.forward, directionToSource.normalized) >= minimumDot;
        }

        public bool TryStartAttack()
        {
            if (!CanStartAction)
            {
                return false;
            }

            StartStrike(Action.Attack);
            return true;
        }

        public bool TryStartDashSlash()
        {
            WeaponSkill skill = loadout != null && loadout.CurrentSet != null ? loadout.CurrentSet.GetSkill(0) : null;
            return skill != null && skill.Kind == WeaponSkill.Technique.Dash && TryStartSkill(skill);
        }

        public float GetCooldownRemaining(WeaponSkill skill)
        {
            return skill != null && skillReadyTimes.TryGetValue(skill, out float readyTime)
                ? Mathf.Max(0f, readyTime - combatTime)
                : 0f;
        }

        public bool TryStartSkill(WeaponSkill skill)
        {
            if (skill == null || !CanStartAction || GetCooldownRemaining(skill) > 0f
                || !resources.TrySpendMana(skill.ManaCost))
                return false;

            activeSkill = skill;
            previousDashPosition = transform.position;
            StartStrike(Action.Skill);
            return true;
        }

        public bool TryCounter(EnemyAttackType type, IStaggerReceiver attacker)
        {
            if (!resources.IsAlive || activeSkill == null || activeSkill.Kind != WeaponSkill.Technique.Counter
                || Phase != ActionPhase.SkillActive || type != activeSkill.CounterType)
                return false;

            actionElapsed = Startup + Active;
            attacker?.AddStagger(activeSkill.Stagger);
            attacker?.InterruptAttack();
            resources.RestoreMana(activeSkill.ManaRefund);
            if (loadout == null || loadout.Mode == WeaponMode.Sword)
                resources.AddRedCharge(activeSkill.ChargeReward);
            else
                resources.AddBlueCharge(activeSkill.ChargeReward);

            if (activeSkill.NextHitMultiplier > 1f)
            {
                nextHitMultiplier = activeSkill.NextHitMultiplier;
                bonusExpiresAt = combatTime + activeSkill.BonusDuration;
            }

            loadout?.ShowNotice(type == EnemyAttackType.Yellow ? "招架成功 · 下一击强化" : "盾反成功 · 失衡大幅上升");
            CompleteSkill(0f);
            return true;
        }

        private void StartStrike(Action strike)
        {
            targetsHit.Clear();
            currentAction = strike;
            actionElapsed = 0f;
            strikeIndex = 0;
            strikeDirection = transform.forward;
        }

        public bool TryStartDodge(Vector3 direction)
        {
            if (!CanStartAction || dodgeCooldownRemaining > 0f || !resources.TrySpendStamina(dodgeStaminaCost))
            {
                return false;
            }

            direction.y = 0f;
            dodgeDirection = direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : transform.forward;
            dodgeCooldownRemaining = dodgeDuration + dodgeCooldown;
            currentAction = Action.Dodge;
            actionElapsed = 0f;
            return true;
        }

        public Vector3 GetDodgeVelocity(float deltaTime)
        {
            if (currentAction != Action.Dodge || deltaTime <= 0f)
            {
                return Vector3.zero;
            }

            float activeTime = Mathf.Min(deltaTime, dodgeDuration - actionElapsed);
            return dodgeDirection * (dodgeSpeed * activeTime / deltaTime);
        }

        public Vector3 GetActionVelocity(float deltaTime)
        {
            if (!IsDashSlashing || deltaTime <= 0f)
            {
                return GetDodgeVelocity(deltaTime);
            }

            // Only the part of this frame inside the active window contributes displacement.
            float sampleStart = Mathf.Max(actionElapsed, Startup);
            float sampleEnd = Mathf.Min(actionElapsed + deltaTime, Startup + Active);
            float activeTime = Mathf.Max(0f, sampleEnd - sampleStart);
            return strikeDirection * (activeSkill.DashSpeed * activeTime / deltaTime);
        }

        public void Advance(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            combatTime += deltaTime;
            dodgeCooldownRemaining = Mathf.Max(0f, dodgeCooldownRemaining - deltaTime);
            if (!resources.IsAlive)
            {
                FinishAction();
                return;
            }
            if (currentAction == Action.None)
            {
                return;
            }

            if (currentAction == Action.Dodge)
            {
                actionElapsed += deltaTime;
                if (actionElapsed >= dodgeDuration)
                {
                    currentAction = Action.None;
                }

                return;
            }

            AdvanceStrike(deltaTime);
        }

        private void AdvanceStrike(float deltaTime)
        {
            bool dashing = IsDashSlashing;
            bool counter = activeSkill != null && activeSkill.Kind == WeaponSkill.Technique.Counter;
            AttackKind kind = dashing ? AttackKind.DashSlash : activeSkill == null ? AttackKind.Basic : AttackKind.Skill;
            float startup = Startup;
            float activeEnd = Startup + Active;
            float cycle = Cycle;
            Vector3 endPosition = transform.position;
            float previousElapsed = actionElapsed;
            actionElapsed += deltaTime;
            while (true)
            {
                if (!counter)
                {
                    if ((previousElapsed == 0f || previousElapsed < startup) && actionElapsed >= startup)
                        StrikeBegan?.Invoke(kind);

                    if (previousElapsed < activeEnd && actionElapsed >= startup)
                        ResolveHits(kind, dashing ? previousDashPosition : endPosition, endPosition, strikeDirection);
                }

                previousDashPosition = endPosition;
                if (actionElapsed < cycle)
                    return;

                float overshoot = actionElapsed - cycle;
                if (activeSkill == null || strikeIndex + 1 >= activeSkill.Strikes)
                {
                    CompleteSkill(overshoot);
                    return;
                }

                strikeIndex++;
                actionElapsed = overshoot;
                previousElapsed = 0f;
                targetsHit.Clear();
            }
        }

        private void CompleteSkill(float overshoot)
        {
            if (activeSkill != null)
                skillReadyTimes[activeSkill] = combatTime + Mathf.Max(0f, activeSkill.Cooldown - overshoot);

            FinishAction();
        }

        private void FinishAction()
        {
            currentAction = Action.None;
            activeSkill = null;
            actionElapsed = 0f;
            targetsHit.Clear();
        }

        private Vector3 StrikeOffset(Vector3 direction) => Vector3.up * attackHeight + direction * attackForwardOffset;

        private void ResolveHits(AttackKind kind, Vector3 startPosition, Vector3 endPosition, Vector3 direction)
        {
            float radius = activeSkill != null ? activeSkill.Radius : attackRadius;
            float reach = activeSkill != null ? activeSkill.ForwardOffset : attackForwardOffset;
            Vector3 offset = Vector3.up * attackHeight + direction * reach;
            Vector3 startCenter = startPosition + offset;
            Vector3 endCenter = endPosition + offset;
            Vector3 travel = endCenter - startCenter;
            float travelSquared = travel.sqrMagnitude;
            Collider[] colliders = travelSquared > 0.000001f
                ? Physics.OverlapCapsule(startCenter, endCenter, radius, hitLayers, QueryTriggerInteraction.Collide)
                : Physics.OverlapSphere(endCenter, radius, hitLayers, QueryTriggerInteraction.Collide);

            foreach (Collider candidate in colliders)
            {
                if (candidate.transform.IsChildOf(transform))
                {
                    continue;
                }

                var receiver = candidate.GetComponentInParent<IHitReceiver>();
                if (receiver == null || targetsHit.Contains(receiver))
                {
                    continue;
                }

                float pathProgress = travelSquared > 0.000001f
                    ? Mathf.Clamp01(Vector3.Dot(candidate.bounds.center - startCenter, travel) / travelSquared)
                    : 0f;
                Vector3 strikeCenter = startCenter + travel * pathProgress;
                Vector3 contact = candidate.ClosestPoint(strikeCenter);
                Vector3 normal = strikeCenter - contact;
                if (normal.sqrMagnitude < 0.000001f)
                {
                    // ClosestPoint returns its input for an interior point. Sample from behind to find the surface.
                    Vector3 back = strikeCenter - direction * (candidate.bounds.size.magnitude + radius);
                    contact = candidate.ClosestPoint(back);
                    normal = -direction;
                }

                Vector3 source = strikeCenter - offset;
                if (IsStrikeObstructed(source + Vector3.up * attackHeight, contact, receiver))
                {
                    continue;
                }

                targetsHit.Add(receiver);
                ApplyHit(kind, receiver, source);
                HitLanded?.Invoke(kind, contact, normal.normalized);
            }
        }

        private void ApplyHit(AttackKind kind, IHitReceiver receiver, Vector3 source)
        {
            int damage = activeSkill != null ? activeSkill.Damage : attackDamage;
            if (damage > 0 && HasCounterBonus)
            {
                damage = Mathf.CeilToInt(damage * nextHitMultiplier);
                nextHitMultiplier = 1f;
            }

            receiver.ReceiveHit(damage, source);
            if (kind == AttackKind.Basic)
                resources.RestoreMana(basicManaRefund);

            if (loadout == null || loadout.Mode == WeaponMode.Sword)
                resources.AddRedCharge(swordChargePerHit);

            if (activeSkill != null && activeSkill.Stagger > 0f && receiver is IStaggerReceiver staggerReceiver)
            {
                staggerReceiver.AddStagger(activeSkill.Stagger);
                if (loadout != null && loadout.Mode == WeaponMode.Shield)
                    resources.AddBlueCharge(shieldChargePerStaggerHit);
            }
        }

        private bool IsStrikeObstructed(Vector3 source, Vector3 contact, IHitReceiver receiver)
        {
            Vector3 towardContact = contact - source;
            float distance = towardContact.magnitude;
            if (distance < 0.001f)
            {
                return false;
            }

            var blockers = Physics.RaycastAll(source, towardContact / distance, distance,
                strikeObstructionLayers, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit blocker in blockers)
            {
                if (!blocker.collider.transform.IsChildOf(transform)
                    && blocker.collider.GetComponentInParent<IHitReceiver>() != receiver)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position + StrikeOffset(transform.forward), attackRadius);
        }
    }
}

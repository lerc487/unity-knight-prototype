using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    [CreateAssetMenu(menuName = "Combat/Weapon Skill")]
    public sealed class WeaponSkill : ScriptableObject
    {
        public enum Technique { Melee, Dash, Area, Counter }

        [SerializeField] private string displayName;
        [SerializeField] private Technique technique;
        [SerializeField, Min(0f)] private float manaCost = 15f;
        [SerializeField, Min(0f)] private float cooldown = 1f;

        [Header("Timing")]
        [SerializeField, Min(0f)] private float startup = 0.2f;
        [SerializeField, Min(0.01f)] private float active = 0.2f;
        [SerializeField, Min(0f)] private float recovery = 0.3f;
        [SerializeField, Min(1)] private int strikes = 1;

        [Header("Strike")]
        [SerializeField, Min(0)] private int damage = 1;
        [SerializeField, Min(0.01f)] private float radius = 0.8f;
        [SerializeField, Min(0f)] private float forwardOffset = 0.95f;
        [SerializeField, Min(0f)] private float dashSpeed;
        [SerializeField, Min(0f)] private float stagger;

        [Header("Successful counter")]
        [SerializeField] private EnemyAttackType counterType;
        [SerializeField, Min(1f)] private float nextHitMultiplier = 1f;
        [SerializeField, Min(0f)] private float bonusDuration;
        [SerializeField, Min(0f)] private float manaRefund;
        [SerializeField, Min(0f)] private float chargeReward;

        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public Technique Kind => technique;
        public float ManaCost => manaCost;
        public float Cooldown => cooldown;
        public float Startup => startup;
        public float Active => active;
        public float Recovery => recovery;
        public int Strikes => technique == Technique.Melee ? strikes : 1;
        public float Cycle => startup + active + recovery;
        public int Damage => damage;
        public float Radius => radius;
        public float ForwardOffset => technique == Technique.Area ? 0f : forwardOffset;
        public float DashSpeed => dashSpeed;
        public float Stagger => stagger;
        public EnemyAttackType CounterType => counterType;
        public float NextHitMultiplier => nextHitMultiplier;
        public float BonusDuration => bonusDuration;
        public float ManaRefund => manaRefund;
        public float ChargeReward => chargeReward;
    }
}

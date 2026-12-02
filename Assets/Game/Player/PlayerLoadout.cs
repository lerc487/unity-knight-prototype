using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerCombat), typeof(PlayerResources))]
    public sealed class PlayerLoadout : MonoBehaviour
    {
        [SerializeField] private WeaponSkillSet sword;
        [SerializeField] private WeaponSkillSet shield;
        [SerializeField, Min(0f)] private float switchCooldown = 0.6f;

        private PlayerCombat combat;
        private PlayerResources resources;
        private float switchReadyAt;
        private float noticeExpiresAt;
        private string notice;

        public WeaponMode Mode { get; private set; }
        public WeaponSkillSet CurrentSet => Mode == WeaponMode.Sword ? sword : shield;
        public string LastNotice => Time.time < noticeExpiresAt ? notice : string.Empty;

        private void Awake()
        {
            combat = GetComponent<PlayerCombat>();
            resources = GetComponent<PlayerResources>();
        }

        public bool TrySwitchMode()
        {
            if (Time.time < switchReadyAt || !combat.CanStartAction)
                return false;

            Mode = Mode == WeaponMode.Sword ? WeaponMode.Shield : WeaponMode.Sword;
            switchReadyAt = Time.time + switchCooldown;
            return true;
        }

        public bool TryUseSlot(int index)
        {
            WeaponSkill skill = CurrentSet != null ? CurrentSet.GetSkill(index) : null;
            if (skill == null)
            {
                ShowNotice("这个技能槽暂未开放");
                return false;
            }

            if (combat.GetCooldownRemaining(skill) > 0f)
            {
                ShowNotice($"{skill.DisplayName}冷却中");
                return false;
            }

            if (resources.Mana < skill.ManaCost)
            {
                ShowNotice("法力不足");
                return false;
            }

            return combat.TryStartSkill(skill);
        }

        public float GetCooldownRemaining(int index) => CurrentSet != null
            ? combat.GetCooldownRemaining(CurrentSet.GetSkill(index))
            : 0f;

        public void ShowNotice(string message)
        {
            notice = message;
            noticeExpiresAt = Time.time + 1.8f;
        }

        public void ResetLoadout()
        {
            Mode = WeaponMode.Sword;
            switchReadyAt = 0f;
            noticeExpiresAt = 0f;
        }
    }
}

using Game.Combat;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class PlayerVisualAnimation : MonoBehaviour
    {
        [SerializeField] private AnimationClip idle;
        [SerializeField] private AnimationClip run;
        [SerializeField] private AnimationClip attack;
        [SerializeField] private AnimationClip dodge;
        [SerializeField] private AnimationClip jump;
        [SerializeField] private AnimationClip guard;
        [SerializeField] private AnimationClip dashSlash;
        [SerializeField] private AnimationClip shieldBash;
        [SerializeField] private AnimationClip guardStrafeLeft;
        [SerializeField] private AnimationClip guardStrafeRight;
        [SerializeField] private AnimationClip guardHit;
        [SerializeField] private AnimationClip comboChop;

        private const int IdleIndex = 0;
        private const int RunIndex = 1;
        private const int AttackIndex = 2;
        private const int DodgeIndex = 3;
        private const int JumpIndex = 4;
        private const int GuardIndex = 5;
        private const int DashSlashIndex = 6;
        private const int ShieldBashIndex = 7;
        private const int GuardStrafeLeftIndex = 8;
        private const int GuardStrafeRightIndex = 9;
        private const int ComboHorizontalIndex = 10;
        private const int ComboChopIndex = 11;
        private const int ClipCount = 12;

        private const string GuardUpperBodyPath = "Rig/root/hips/spine";
        private const float GuardRunReferenceSpeed = 3.2f;
        private const float GuardStrafeReferenceSpeed = 2.55f;
        private const float GuardHitDuration = 0.26f;

        // These poses mark the in-place takeoff, descent, and contact in Jump_Full_Short.
        private const float JumpTakeoffPose = 0.23f;
        private const float JumpFallPose = 0.47f;
        private const float JumpLandingPose = 0.60f;

        // Normalized times where each authored blade crosses the forward center and finishes its swing.
        private const float AttackContactPose = 0.397f;
        private const float AttackRecoveryPose = 0.48f;
        private const float DashSlashContactPose = 0.241f;
        private const float DashSlashRecoveryPose = 0.16f;
        private const float SwordParryPose = 0.40f;

        private PlayerCombat combat;
        private PlayerHealth health;
        private PlayerMotor motor;
        private CharacterController movement;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationLayerMixerPlayable guardLayers;
        private AnimationClipPlayable upperGuard;
        private AnimationMixerPlayable guardTorsoMixer;
        private AnimationClipPlayable guardHitPlayback;
        private AvatarMask guardMask;
        private readonly AnimationClipPlayable[] playbacks = new AnimationClipPlayable[ClipCount];
        private readonly float[] weights = new float[ClipCount];
        private float guardLayerWeight;
        private float guardHitRemaining;
        private int previousIndex;

        private void OnEnable()
        {
            combat = GetComponentInParent<PlayerCombat>();
            health = GetComponentInParent<PlayerHealth>();
            motor = GetComponentInParent<PlayerMotor>();
            movement = GetComponentInParent<CharacterController>();
            if (combat == null || motor == null || movement == null ||
                idle == null || run == null || attack == null || dodge == null)
            {
                Debug.LogError("PlayerVisualAnimation requires a player parent and idle, run, attack, and dodge clips.", this);
                enabled = false;
                return;
            }

            Animator animator = GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.fireEvents = false;

            graph = PlayableGraph.Create(nameof(PlayerVisualAnimation));
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, playbacks.Length);
            AnimationPlayableOutput.Create(graph, "Player animation", animator).SetSourcePlayable(CreateGuardOutput());

            AnimationClip[] clips =
            {
                idle, run, attack, dodge, jump, guard, dashSlash, shieldBash,
                guardStrafeLeft, guardStrafeRight, dashSlash, comboChop
            };
            for (int index = 0; index < clips.Length; index++)
            {
                weights[index] = index == IdleIndex ? 1f : 0f;
                AnimationClip clip = clips[index];
                if (clip == null)
                    continue;

                playbacks[index] = AnimationClipPlayable.Create(graph, clip);
                graph.Connect(playbacks[index], 0, mixer, index);
                mixer.SetInputWeight(index, weights[index]);
            }

            previousIndex = IdleIndex;
            guardHitRemaining = 0f;
            if (health != null && guardHitPlayback.IsValid())
                health.DefenseContact += OnDefenseContact;
            graph.Play();
            graph.Evaluate();
        }

        private Playable CreateGuardOutput()
        {
            guardLayerWeight = 0f;
            Transform upperBody = transform.Find(GuardUpperBodyPath);
            if (guard == null || upperBody == null)
                return mixer;

            // The KayKit rig is Generic. The guard layer may animate the spine and arms,
            // while the hips and legs continue to take their motion from the locomotion clip.
            Transform[] bones = GetComponentsInChildren<Transform>(true);
            guardMask = new AvatarMask { transformCount = bones.Length };
            for (int index = 0; index < bones.Length; index++)
            {
                Transform bone = bones[index];
                guardMask.SetTransformPath(index, RelativePath(bone));
                guardMask.SetTransformActive(index, bone == upperBody || bone.IsChildOf(upperBody));
            }

            upperGuard = AnimationClipPlayable.Create(graph, guard);
            guardLayers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(mixer, 0, guardLayers, 0);
            graph.Connect(CreateGuardTorso(), 0, guardLayers, 1);
            guardLayers.SetInputWeight(0, 1f);
            guardLayers.SetInputWeight(1, 0f);
            guardLayers.SetLayerMaskFromAvatarMask(1, guardMask);
            return guardLayers;
        }

        private Playable CreateGuardTorso()
        {
            if (guardHit == null)
                return upperGuard;

            guardHitPlayback = AnimationClipPlayable.Create(graph, guardHit);
            guardTorsoMixer = AnimationMixerPlayable.Create(graph, 2);
            graph.Connect(upperGuard, 0, guardTorsoMixer, 0);
            graph.Connect(guardHitPlayback, 0, guardTorsoMixer, 1);
            guardTorsoMixer.SetInputWeight(0, 1f);
            return guardTorsoMixer;
        }

        private string RelativePath(Transform bone)
        {
            if (bone == transform)
                return string.Empty;

            return bone.parent == transform ? bone.name : RelativePath(bone.parent) + "/" + bone.name;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            AdvanceLoop(IdleIndex, deltaTime);

            Vector3 velocity = movement.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            bool moving = speed > 0.1f;
            PlayerCombat.ActionPhase phase = combat.Phase;
            bool movingGuard = phase == PlayerCombat.ActionPhase.Block && moving && upperGuard.IsValid();
            Vector3 localVelocity = movingGuard ? motor.transform.InverseTransformDirection(velocity) : Vector3.zero;
            int activeIndex = phase switch
            {
                PlayerCombat.ActionPhase.AttackStartup or PlayerCombat.ActionPhase.AttackActive
                    or PlayerCombat.ActionPhase.AttackRecovery => AttackIndex,
                PlayerCombat.ActionPhase.DashSlashStartup or PlayerCombat.ActionPhase.DashSlashActive
                    or PlayerCombat.ActionPhase.DashSlashRecovery => dashSlash != null ? DashSlashIndex : AttackIndex,
                PlayerCombat.ActionPhase.SkillStartup or PlayerCombat.ActionPhase.SkillActive
                    or PlayerCombat.ActionPhase.SkillRecovery => combat.ActiveSkill.Kind switch
                    {
                        WeaponSkill.Technique.Area when shieldBash != null => ShieldBashIndex,
                        WeaponSkill.Technique.Counter when comboChop != null
                            && combat.ActiveSkill.CounterType == EnemyAttackType.Yellow => ComboChopIndex,
                        WeaponSkill.Technique.Counter when guard != null => GuardIndex,
                        WeaponSkill.Technique.Melee => ComboPoseIndex(),
                        _ => AttackIndex
                    },
                PlayerCombat.ActionPhase.Dodge => DodgeIndex,
                PlayerCombat.ActionPhase.Block when movingGuard => GuardGaitIndex(localVelocity),
                PlayerCombat.ActionPhase.Block when guard != null => GuardIndex,
                _ when jump != null && !motor.IsGrounded => JumpIndex,
                _ => moving ? RunIndex : IdleIndex
            };

            float runRate = movingGuard ? Mathf.Clamp01(speed / GuardRunReferenceSpeed) : 1f;
            if (localVelocity.z < -0.1f)
                runRate = -runRate;
            AdvanceLoop(RunIndex, deltaTime * runRate);

            switch (activeIndex)
            {
                case ComboChopIndex when combat.ActiveSkill.Kind == WeaponSkill.Technique.Counter:
                    SamplePose(ComboChopIndex, SwordParryPose);
                    break;
                case AttackIndex or DashSlashIndex or ShieldBashIndex or ComboHorizontalIndex or ComboChopIndex:
                    SampleStrikePose(activeIndex, phase);
                    break;
                case DodgeIndex:
                    SamplePose(activeIndex, combat.ActionProgress);
                    break;
                case JumpIndex:
                    float jumpPose = motor.IsJumping
                        ? Mathf.Lerp(JumpTakeoffPose, JumpLandingPose, motor.JumpProgress)
                        : JumpFallPose;
                    SamplePose(JumpIndex, jumpPose);
                    break;
                case GuardStrafeLeftIndex or GuardStrafeRightIndex:
                    AdvanceLoop(activeIndex, deltaTime * Mathf.Clamp01(speed / GuardStrafeReferenceSpeed));
                    break;
            }

            if (activeIndex == GuardIndex || movingGuard)
            {
                AdvanceLoop(GuardIndex, deltaTime);
                if (upperGuard.IsValid())
                    upperGuard.SetTime(playbacks[GuardIndex].GetTime());
            }

            if (previousIndex == JumpIndex && motor.IsGrounded)
                SamplePose(JumpIndex, JumpLandingPose);

            previousIndex = activeIndex;
            float blend = 1f - Mathf.Exp(-25f * deltaTime);
            UpdateGuardLayer(phase == PlayerCombat.ActionPhase.Block, movingGuard, deltaTime, blend);

            for (int index = 0; index < playbacks.Length; index++)
            {
                weights[index] = Mathf.Lerp(weights[index], index == activeIndex ? 1f : 0f, blend);
                mixer.SetInputWeight(index, weights[index]);
            }

            // Combat time and movement have both advanced by the time this pose is sampled.
            graph.Evaluate();
        }

        private void OnDisable()
        {
            if (health != null)
                health.DefenseContact -= OnDefenseContact;
            if (graph.IsValid())
                graph.Destroy();
            if (guardMask != null)
                Destroy(guardMask);
        }

        private void OnDefenseContact(DefenseOutcome outcome, Vector3 source)
        {
            if (outcome == DefenseOutcome.Block)
                guardHitRemaining = GuardHitDuration;
        }

        private void UpdateGuardLayer(bool guarding, bool movingGuard, float deltaTime, float blend)
        {
            if (!guardLayers.IsValid())
                return;

            bool reacting = guarding && guardHitRemaining > 0f;
            if (guardTorsoMixer.IsValid())
            {
                float hitWeight = 0f;
                if (reacting)
                {
                    guardHitRemaining = Mathf.Max(0f, guardHitRemaining - deltaTime);
                    float time = 1f - guardHitRemaining / GuardHitDuration;
                    guardHitPlayback.SetTime(time * guardHitPlayback.GetAnimationClip().length);
                    hitWeight = Mathf.Min(Mathf.Clamp01(time * 8f), Mathf.Clamp01((1f - time) * 3f));
                }
                else
                {
                    guardHitRemaining = 0f;
                }

                guardTorsoMixer.SetInputWeight(0, 1f - hitWeight);
                guardTorsoMixer.SetInputWeight(1, hitWeight);
            }

            guardLayerWeight = Mathf.Lerp(guardLayerWeight, movingGuard || reacting ? 1f : 0f, blend);
            guardLayers.SetInputWeight(1, guardLayerWeight);
        }

        private int GuardGaitIndex(Vector3 localVelocity)
        {
            if (Mathf.Abs(localVelocity.x) > Mathf.Abs(localVelocity.z))
            {
                if (localVelocity.x < 0f && guardStrafeLeft != null)
                    return GuardStrafeLeftIndex;
                if (localVelocity.x > 0f && guardStrafeRight != null)
                    return GuardStrafeRightIndex;
            }

            return RunIndex;
        }

        private int ComboPoseIndex() => combat.CurrentStrikeIndex switch
        {
            1 when dashSlash != null => ComboHorizontalIndex,
            2 when comboChop != null => ComboChopIndex,
            _ => AttackIndex
        };

        private void AdvanceLoop(int index, float deltaTime)
        {
            AnimationClipPlayable playback = playbacks[index];
            double length = playback.GetAnimationClip().length;
            if (length > 0d)
            {
                double time = (playback.GetTime() + deltaTime) % length;
                playback.SetTime(time < 0d ? time + length : time);
            }
        }

        private void SamplePose(int index, float progress)
        {
            AnimationClipPlayable playback = playbacks[index];
            playback.SetTime(progress * playback.GetAnimationClip().length);
        }

        private void SampleStrikePose(int index, PlayerCombat.ActionPhase phase)
        {
            // Reversing the authored horizontal slice gives the skill a right-side draw-back before contact.
            (float start, float contact, float recovery, float finish) = index switch
            {
                DashSlashIndex => (1f, DashSlashContactPose, DashSlashRecoveryPose, 0f),
                ShieldBashIndex => (0f, 0.40f, 0.60f, 1f),
                ComboHorizontalIndex => (0f, DashSlashContactPose, 0.40f, 1f),
                ComboChopIndex => (0f, 0.553f, 0.64f, 1f),
                _ => (0f, AttackContactPose, AttackRecoveryPose, 1f)
            };
            float progress = combat.PhaseProgress;

            float pose = phase switch
            {
                PlayerCombat.ActionPhase.AttackStartup or PlayerCombat.ActionPhase.DashSlashStartup or PlayerCombat.ActionPhase.SkillStartup
                    => Mathf.Lerp(start, contact, progress),
                PlayerCombat.ActionPhase.AttackActive or PlayerCombat.ActionPhase.DashSlashActive or PlayerCombat.ActionPhase.SkillActive
                    => Mathf.Lerp(contact, recovery, progress),
                _ => Mathf.Lerp(recovery, finish, progress)
            };
            SamplePose(index, pose);
        }
    }
}

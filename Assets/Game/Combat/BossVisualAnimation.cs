using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Game.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class BossVisualAnimation : MonoBehaviour
    {
        [SerializeField] private AnimationClip idle;
        [SerializeField] private AnimationClip run;
        [SerializeField] private AnimationClip lightAttack;
        [SerializeField] private AnimationClip heavyAttack;
        [SerializeField] private AnimationClip stagger;
        [SerializeField] private AnimationClip hit;
        [SerializeField] private AnimationClip death;

        private const int IdleIndex = 0;
        private const int RunIndex = 1;
        private const int LightAttackIndex = 2;
        private const int HeavyAttackIndex = 3;
        private const int StaggerIndex = 4;
        private const int HitIndex = 5;
        private const int DeathIndex = 6;
        private const float PeakStaggerPose = 0.37f;

        private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[7];
        private TrainingBoss boss;
        private CharacterController movement;
        private AnimationMixerPlayable mixer;
        private PlayableGraph graph;
        private float hitTime;
        private float deathTime;
        private bool wasFlinching;

        private void OnEnable()
        {
            boss = GetComponentInParent<TrainingBoss>();
            movement = GetComponentInParent<CharacterController>();
            if (boss == null || movement == null || idle == null || run == null ||
                lightAttack == null || heavyAttack == null || stagger == null)
                return;

            Animator animator = GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.fireEvents = false;
            graph = PlayableGraph.Create(nameof(BossVisualAnimation));
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            AnimationPlayableOutput.Create(graph, "Boss animation", animator).SetSourcePlayable(mixer);
            AnimationClip[] sources = { idle, run, lightAttack, heavyAttack, stagger, hit, death };
            for (int index = 0; index < sources.Length; index++)
            {
                if (sources[index] == null)
                    continue;

                clips[index] = AnimationClipPlayable.Create(graph, sources[index]);
                graph.Connect(clips[index], 0, mixer, index);
                mixer.SetInputWeight(index, index == IdleIndex ? 1f : 0f);
            }
            hitTime = float.PositiveInfinity;
            deathTime = 0f;
            wasFlinching = false;
            graph.Play();
        }

        private void LateUpdate()
        {
            if (!graph.IsValid())
                return;

            float deltaTime = Time.deltaTime;
            int index = SamplePose(deltaTime);
            float blend = 1f - Mathf.Exp(-22f * deltaTime);
            for (int input = 0; input < clips.Length; input++)
            {
                if (clips[input].IsValid())
                    mixer.SetInputWeight(input, Mathf.Lerp(mixer.GetInputWeight(input), input == index ? 1f : 0f, blend));
            }
            graph.Evaluate();
        }

        private int SamplePose(float deltaTime)
        {
            bool telegraphing = boss.Telegraph.HasValue;
            bool flinching = boss.IsFlinching;
            if (telegraphing || boss.IsStaggered || !boss.IsAlive)
                hitTime = float.PositiveInfinity;
            else if (flinching && !wasFlinching)
                hitTime = 0f;
            wasFlinching = flinching;

            if (!boss.IsAlive)
            {
                if (death == null)
                {
                    SetNormalizedPose(StaggerIndex, PeakStaggerPose);
                    return StaggerIndex;
                }

                SetOneShotTime(DeathIndex, deathTime);
                deathTime += deltaTime;
                return DeathIndex;
            }

            deathTime = 0f;
            if (boss.IsStaggered)
            {
                float progress = boss.PhaseProgress;
                // Enter the recoil, hold the vulnerable pose, then play its authored recovery.
                float pose = progress <= 0.12f
                    ? Mathf.Lerp(0f, PeakStaggerPose, progress / 0.12f)
                    : Mathf.Lerp(PeakStaggerPose, 1f, Mathf.InverseLerp(0.78f, 1f, progress));
                SetNormalizedPose(StaggerIndex, pose);
                return StaggerIndex;
            }

            bool canFlinch = hit != null && hitTime < hit.length
                && (!boss.IsRecovering || boss.PhaseProgress >= 0.12f);
            if (canFlinch)
            {
                SetOneShotTime(HitIndex, hitTime);
                hitTime += deltaTime;
                return HitIndex;
            }

            if (telegraphing || boss.IsRecovering)
            {
                bool heavy = boss.CurrentAttack == EnemyAttackType.Red;
                int attack = heavy ? HeavyAttackIndex : LightAttackIndex;
                float contact = heavy ? 0.41f : 0.397f;
                float sample = boss.IsRecovering
                    ? Mathf.Lerp(contact, 1f, boss.PhaseProgress)
                    : Mathf.Lerp(0f, contact, boss.PhaseProgress);
                SetNormalizedPose(attack, sample);
                return attack;
            }

            Vector3 velocity = movement.velocity;
            int locomotion = velocity.x * velocity.x + velocity.z * velocity.z > 0.04f ? RunIndex : IdleIndex;
            double length = clips[locomotion].GetAnimationClip().length;
            if (length > 0d)
                clips[locomotion].SetTime((clips[locomotion].GetTime() + deltaTime) % length);
            return locomotion;
        }

        private void SetNormalizedPose(int index, float progress)
        {
            SetOneShotTime(index, progress * clips[index].GetAnimationClip().length);
        }

        private void SetOneShotTime(int index, float time)
        {
            float end = Mathf.Max(0f, clips[index].GetAnimationClip().length - 0.001f);
            clips[index].SetTime(Mathf.Min(time, end));
        }

        private void OnDisable()
        {
            if (graph.IsValid())
                graph.Destroy();
        }
    }
}

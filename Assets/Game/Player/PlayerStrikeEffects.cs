using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerCombat), typeof(PlayerHealth))]
    public sealed class PlayerStrikeEffects : MonoBehaviour
    {
        [SerializeField] private GameObject slashPrefab;
        [SerializeField] private GameObject hitPrefab;
        [SerializeField] private Material slashMaterial;
        [SerializeField] private GameObject shockwavePrefab;

        [Header("Sword")]
        [SerializeField] private Vector3 slashOffset = new(0f, 1.06f, 0.88f);
        [SerializeField] private Vector3 slashAngles = new(26f, -15f, 23f);
        [SerializeField, Min(0.01f)] private float slashScale = 0.57f;
        [SerializeField, Min(0.01f)] private float slashPlaybackSpeed = 4.4f;
        [SerializeField] private Color slashTint = new(1f, 0.94f, 0.77f, 0.85f);
        [SerializeField] private Color dashTint = new(1f, 0.64f, 0.36f, 1f);

        [Header("Contact")]
        [SerializeField, Min(0.01f)] private float hitScale = 0.24f;
        [SerializeField, Min(0.01f)] private float hitPlaybackSpeed = 5.2f;
        [SerializeField] private Color hitTint = new(1f, 0.76f, 0.35f, 1f);
        [SerializeField] private Color shieldTint = new(0.52f, 0.8f, 1f, 1f);
        [SerializeField, Min(0.01f)] private float slamScale = 3.6f;
        [SerializeField, Min(0.01f)] private float shieldContactScale = 1.60f;

        private PlayerCombat combat;
        private PlayerHealth health;

        private void OnEnable()
        {
            combat = GetComponent<PlayerCombat>();
            health = GetComponent<PlayerHealth>();
            combat.StrikeBegan += PlaySlash;
            combat.HitLanded += PlayHit;
            health.DefenseContact += PlayDefenseContact;
        }

        private void OnDisable()
        {
            combat.StrikeBegan -= PlaySlash;
            combat.HitLanded -= PlayHit;
            health.DefenseContact -= PlayDefenseContact;
        }

        private void PlaySlash(PlayerCombat.AttackKind kind)
        {
            bool area = combat.ActiveSkill != null && combat.ActiveSkill.Kind == WeaponSkill.Technique.Area;
            if (area)
            {
                PlayPackEffect(shockwavePrefab, transform.position + Vector3.up * 0.13f,
                    transform.rotation, slamScale, shieldTint);
                return;
            }

            if (slashPrefab == null)
                return;

            bool dash = kind == PlayerCombat.AttackKind.DashSlash;
            int strikeIndex = combat.CurrentStrikeIndex;
            Vector3 angles = dash ? new Vector3(66f, 0f, -10f) : strikeIndex switch
            {
                1 => new Vector3(62f, 0f, 170f),
                2 => new Vector3(12f, 45f, -65f),
                _ => slashAngles
            };
            Vector3 offset = dash ? slashOffset + Vector3.forward * 0.22f : slashOffset;
            GameObject arc = Instantiate(slashPrefab, transform.TransformPoint(offset),
                transform.rotation * Quaternion.Euler(angles), dash ? transform : null);
            PlaySprite(arc, slashScale * (dash ? 1.25f : 1f), slashPlaybackSpeed,
                dash ? dashTint : slashTint, oriented: true);
        }

        private void PlayHit(PlayerCombat.AttackKind kind, Vector3 point, Vector3 normal)
        {
            bool area = combat.ActiveSkill != null && combat.ActiveSkill.Kind == WeaponSkill.Technique.Area;
            PlaySpark(point + normal * 0.05f, hitScale * (kind == PlayerCombat.AttackKind.DashSlash ? 1.25f : 1f),
                area ? shieldTint : hitTint);
        }

        private void PlayDefenseContact(DefenseOutcome outcome, Vector3 source)
        {
            Vector3 direction = Vector3.ProjectOnPlane(source - transform.position, Vector3.up);
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
            bool sword = outcome == DefenseOutcome.SwordParry;
            // Offset from the body so the flash is visible at the raised weapon.
            Vector3 point = transform.position + Vector3.up * (sword ? 1.23f : 1.15f)
                + direction * 0.58f - transform.right * (sword ? 0f : 0.49f);
            PlaySpark(point + direction * 0.07f, hitScale * 1.45f, sword ? hitTint : shieldTint);
            if (sword)
                return;

            float scale = shieldContactScale * (outcome == DefenseOutcome.ShieldCounter ? 1.6f : 1f);
            Quaternion facing = Quaternion.LookRotation(-direction) * Quaternion.Euler(90f, 0f, 0f);
            PlayPackEffect(shockwavePrefab, point, facing, scale, shieldTint);
        }

        private void PlaySpark(Vector3 point, float scale, Color tint)
        {
            if (hitPrefab == null)
                return;

            GameObject spark = Instantiate(hitPrefab, point, Quaternion.identity);
            PlaySprite(spark, scale, hitPlaybackSpeed, tint, oriented: false);
        }

        private void PlaySprite(GameObject effect, float scale, float playbackSpeed, Color tint, bool oriented)
        {
            effect.transform.localScale *= scale;
            var particles = effect.GetComponent<ParticleSystem>();
            if (particles == null)
            {
                Destroy(effect, 1f);
                return;
            }

            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var settings = particles.main;
            settings.simulationSpeed = playbackSpeed;
            settings.startColor = tint;
            settings.stopAction = ParticleSystemStopAction.Destroy;
            if (oriented && effect.TryGetComponent(out ParticleSystemRenderer renderer))
            {
                settings.simulationSpace = ParticleSystemSimulationSpace.Local;
                renderer.alignment = ParticleSystemRenderSpace.Local;
                if (slashMaterial != null)
                    renderer.sharedMaterial = slashMaterial;
            }
            particles.Play(true);
        }

        private void PlayPackEffect(GameObject prefab, Vector3 position, Quaternion rotation, float scale, Color tint)
        {
            if (prefab == null)
                return;

            GameObject effect = Instantiate(prefab, position, rotation);
            effect.transform.localScale *= scale;
            var root = effect.GetComponent<ParticleSystem>();
            if (root != null)
                root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (ParticleSystem particles in effect.GetComponentsInChildren<ParticleSystem>())
            {
                var settings = particles.main;
                settings.startColor = tint;
            }
            if (root != null)
                root.Play(true);
            Destroy(effect, 2f);
        }
    }
}

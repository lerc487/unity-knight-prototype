using Game.Combat;
using Game.Player;
using UnityEngine;

namespace Game.UI
{
    [DisallowMultipleComponent]
    public sealed class CombatHud : MonoBehaviour
    {
        [SerializeField] private PlayerResources player;
        [SerializeField] private PlayerLoadout loadout;
        [SerializeField] private TrainingBoss boss;

        private static readonly Color Panel = new(0.04f, 0.06f, 0.09f, 0.90f);
        private static readonly Color Surface = new(0.10f, 0.13f, 0.17f, 0.96f);
        private static readonly Color Track = new(0.17f, 0.21f, 0.26f, 1f);
        private static readonly Color Paper = new(0.94f, 0.96f, 0.98f, 1f);
        private static readonly Color Muted = new(0.65f, 0.72f, 0.78f, 1f);
        private static readonly Color Red = new(1f, 0.36f, 0.36f, 1f);
        private static readonly Color Blue = new(0.33f, 0.73f, 1f, 1f);
        private static readonly Color Green = new(0.53f, 0.84f, 0.55f, 1f);
        private static readonly Color Amber = new(1f, 0.79f, 0.35f, 1f);

        private Camera gameplayCamera;
        private Font font;
        private GUIStyle label;
        private GUIStyle rightLabel;
        private GUIStyle title;
        private GUIStyle centered;
        private GUIStyle centeredTitle;
        private GUIStyle result;

        private void Start()
        {
            if (player == null)
                player = FindFirstObjectByType<PlayerResources>();
            if (loadout == null)
                loadout = FindFirstObjectByType<PlayerLoadout>();
            if (boss == null)
                boss = FindFirstObjectByType<TrainingBoss>();

            gameplayCamera = Camera.main;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei" }, 16);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || player == null)
                return;

            if (label == null)
                CreateStyles();

            Rect viewport = Screen.safeArea;
            if (gameplayCamera != null)
            {
                Rect cameraRect = gameplayCamera.pixelRect;
                viewport = Rect.MinMaxRect(
                    Mathf.Max(viewport.xMin, cameraRect.xMin), Mathf.Max(viewport.yMin, cameraRect.yMin),
                    Mathf.Min(viewport.xMax, cameraRect.xMax), Mathf.Min(viewport.yMax, cameraRect.yMax));
            }

            if (viewport.width <= 0f || viewport.height <= 0f)
                return;

            float scale = Mathf.Min(viewport.width / 1200f, viewport.height / 680f);
            float width = viewport.width / scale;
            float height = viewport.height / scale;
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(viewport.xMin, Screen.height - viewport.yMax, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));

            DrawPlayer();
            DrawBoss(width);
            DrawBossStagger(viewport, scale);
            DrawSkills(width, height);
            DrawEncounterResult(width, height);

            GUI.matrix = previousMatrix;
        }

        private void DrawPlayer()
        {
            Fill(new Rect(24f, 24f, 254f, 160f), Panel);
            float healthFraction = (float)player.Health / player.MaxHealth;
            DrawMeter(38f, 34f, 226f, "生命", $"{player.Health} / {player.MaxHealth}", healthFraction, Red);
            DrawMeter(38f, 70f, 226f, "体力", Percent(player.StaminaFraction), player.StaminaFraction, Green);
            DrawMeter(38f, 106f, 226f, "法力", Percent(player.ManaFraction), player.ManaFraction, Blue);
            DrawMeter(38f, 142f, 106f, "红充能", Percent(player.RedChargeFraction), player.RedChargeFraction, Red);
            DrawMeter(158f, 142f, 106f, "蓝充能", Percent(player.BlueChargeFraction), player.BlueChargeFraction, Blue);
        }

        private void DrawBoss(float width)
        {
            if (boss == null)
                return;

            const float panelWidth = 440f;
            float x = (width - panelWidth) * 0.5f;
            Fill(new Rect(x, 24f, panelWidth, 75f), Panel);

            Write(new Rect(x + 14f, 29f, panelWidth - 28f, 28f), "训练首领", centeredTitle, Paper);
            DrawMeter(x + 14f, 57f, panelWidth - 28f, "生命", Percent(boss.HealthFraction), boss.HealthFraction, Red);
            if (!boss.IsAlive)
                return;

            Color cue = boss.Telegraph switch
            {
                EnemyAttackType.Yellow => Amber,
                EnemyAttackType.Red => Red,
                _ => boss.IsStaggered ? Green : Muted
            };
            Fill(new Rect(x + 40f, 106f, panelWidth - 80f, 34f), Panel);
            Write(new Rect(x + 46f, 106f, panelWidth - 92f, 34f), boss.StatePrompt, centeredTitle, cue);
        }

        private void DrawBossStagger(Rect viewport, float scale)
        {
            if (boss == null || !boss.IsAlive || !boss.IsEngaged || gameplayCamera == null)
                return;

            Vector3 anchor = boss.transform.position + Vector3.up * 2.38f;
            Vector3 point = gameplayCamera.WorldToScreenPoint(anchor);
            if (point.z <= 0f || !viewport.Contains(new Vector2(point.x, point.y)))
                return;

            float x = Mathf.Clamp((point.x - viewport.xMin) / scale - 78f, 4f, viewport.width / scale - 160f);
            float y = Mathf.Max(144f, (viewport.yMax - point.y) / scale - 42f);
            Fill(new Rect(x, y, 156f, 37f), Panel);
            DrawMeter(x + 8f, y + 1f, 140f, "失衡", boss.IsStaggered ? "踉跄" : Percent(boss.StaggerFraction),
                boss.StaggerFraction, Amber);
        }

        private void DrawSkills(float width, float height)
        {
            if (loadout == null)
                return;

            const float panelWidth = 660f;
            float x = (width - panelWidth) * 0.5f;
            float y = height - 128f;
            bool sword = loadout.Mode == WeaponMode.Sword;
            Color accent = sword ? Red : Blue;
            Fill(new Rect(x, y, panelWidth, 103f), Panel);
            Fill(new Rect(x, y, panelWidth, 2f), accent);
            Write(new Rect(x + 14f, y + 7f, 160f, 23f), sword ? "红 · 剑式" : "蓝 · 盾式", title, accent);
            Write(new Rect(x + 310f, y + 7f, 336f, 23f), "左 Alt 切换姿态    按住右键举盾", rightLabel, Muted);

            var set = loadout.CurrentSet;
            const float slotGap = 8f;
            const float slotWidth = (panelWidth - 28f - (WeaponSkillSet.SlotCount - 1) * slotGap)
                / WeaponSkillSet.SlotCount;
            for (int index = 0; index < WeaponSkillSet.SlotCount; index++)
            {
                Rect card = new(x + 14f + index * (slotWidth + slotGap), y + 38f, slotWidth, 52f);
                var skill = set != null ? set.GetSkill(index) : null;
                string name = skill != null ? skill.DisplayName : "未装配";
                string state = string.Empty;
                bool available = false;

                if (skill != null)
                {
                    float cooldown = loadout.GetCooldownRemaining(index);
                    bool hasMana = player.Mana >= skill.ManaCost;
                    available = player.IsAlive && cooldown <= 0f && hasMana;
                    state = cooldown > 0f ? $"冷却 {Mathf.Ceil(cooldown * 10f) / 10f:0.0} 秒"
                        : hasMana ? $"法力 {skill.ManaCost:0}" : "法力不足";
                }

                Fill(card, Surface);
                Fill(new Rect(card.x + 8f, card.y + 8f, 22f, 22f), Track);
                Write(new Rect(card.x + 8f, card.y + 8f, 22f, 22f), (index + 1).ToString(), centered, accent);
                Write(new Rect(card.x + 39f, card.y + 5f, card.width - 45f, 23f), name, label, available ? Paper : Muted);
                Write(new Rect(card.x + 39f, card.y + 25f, card.width - 45f, 23f), state, label, available ? Muted : Amber);
            }

            if (!string.IsNullOrEmpty(loadout.LastNotice))
            {
                Fill(new Rect(x + 102f, y - 43f, panelWidth - 204f, 32f), Panel);
                Write(new Rect(x + 111f, y - 43f, panelWidth - 222f, 32f), loadout.LastNotice, centered, Amber);
            }
        }

        private void DrawEncounterResult(float width, float height)
        {
            bool won = boss != null && !boss.IsAlive;
            if (player.IsAlive && !won)
                return;

            float x = (width - 380f) * 0.5f;
            float y = (height - 106f) * 0.5f;
            Fill(new Rect(x, y, 380f, 106f), Panel);
            Write(new Rect(x, y + 13f, 380f, 48f), won ? "挑战成功" : "挑战失败", result, won ? Green : Red);
            Write(new Rect(x, y + 65f, 380f, 26f), "按 R 重新挑战", centered, Paper);
        }

        private void DrawMeter(float x, float y, float width, string name, string value, float fraction, Color tint)
        {
            Write(new Rect(x, y, width, 22f), name, label, Paper);
            Write(new Rect(x, y, width, 22f), value, rightLabel, tint);
            Rect track = new(x, y + 22f, width, 7f);
            Fill(track, Track);
            track.width *= Mathf.Clamp01(fraction);
            if (track.width > 0f)
                Fill(track, tint);
        }

        private void CreateStyles()
        {
            label = CreateStyle(15, TextAnchor.MiddleLeft, FontStyle.Normal);
            rightLabel = CreateStyle(15, TextAnchor.MiddleRight, FontStyle.Normal);
            title = CreateStyle(19, TextAnchor.MiddleLeft, FontStyle.Bold);
            centered = CreateStyle(15, TextAnchor.MiddleCenter, FontStyle.Normal);
            centeredTitle = CreateStyle(18, TextAnchor.MiddleCenter, FontStyle.Bold);
            result = CreateStyle(29, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        private GUIStyle CreateStyle(int size, TextAnchor alignment, FontStyle weight)
        {
            return new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = size,
                fontStyle = weight,
                alignment = alignment,
                clipping = TextClipping.Clip,
                padding = new RectOffset()
            };
        }

        private static string Percent(float fraction) => $"{Mathf.RoundToInt(Mathf.Clamp01(fraction) * 100f)}%";

        private static void Write(Rect bounds, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(bounds, text, style);
        }

        private static void Fill(Rect bounds, Color color)
        {
            Color previousColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        private void OnDestroy()
        {
            if (font != null)
                Destroy(font);
        }
    }
}

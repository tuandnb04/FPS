using Combat;
using Core;
using Data;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    [CustomEditor(typeof(ShootingRangeController))]
    public sealed class ShootingRangeControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            var ctrl = (ShootingRangeController)target;
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Shooting Range Actions", EditorStyles.boldLabel);

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    $"Hits: {ctrl.TotalHits} | Knockdowns: {ctrl.TotalKnockdowns} | Total DMG: {Mathf.RoundToInt(ctrl.TotalDamage)}",
                    MessageType.Info);

                if (GUILayout.Button("Reset Targets & Physics [T]"))
                {
                    ctrl.ResetRange();
                }

                if (GUILayout.Button("Cycle Attachment Preset [B]"))
                {
                    ctrl.CycleAttachmentPreset();
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Enter PlayMode to trigger runtime range actions.", MessageType.None);
            }

            if (GUILayout.Button("Rebuild Shooting Range Scene"))
            {
                SceneSetupBuilder.BuildShootingRangeScene();
            }
        }
    }

    [CustomEditor(typeof(WeaponController))]
    public sealed class WeaponControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            var wc = (WeaponController)target;
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Live Arsenal Diagnostics", EditorStyles.boldLabel);

            var stats = wc.GetActiveWeaponStats();
            EditorGUILayout.HelpBox(
                $"State Machine: {wc.ActiveStateName}\nPreset: {wc.ActiveAttachmentPresetName}\n" +
                $"Stats: {stats.BuildSummary()}\nDMG {stats.Damage:F1} | RPM {Mathf.RoundToInt(60f / stats.FireInterval)} | CAP {stats.MagazineCapacity} | SPREAD {stats.BaseSpreadDeg:F2}°",
                MessageType.Info);

            if (!Application.isPlaying) return;

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Equip Next Weapon"))
            {
                var next = ((int)wc.CurrentWeapon + 1) % SaveManager.WeaponCount;
                wc.EquipWeapon((WeaponType)next);
            }
            if (GUILayout.Button("Force Reload"))
            {
                wc.StartReload();
            }
            if (GUILayout.Button("Instant Refill"))
            {
                wc.InstantRefillCurrentMagazine();
            }
            EditorGUILayout.EndHorizontal();
        }
    }

    [CustomEditor(typeof(WeaponDefinitionSO))]
    public sealed class WeaponDefinitionSOEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            var def = (WeaponDefinitionSO)target;
            EditorGUILayout.Space(8f);

            var valid = def.Validate(out var report);
            EditorGUILayout.HelpBox(report, valid ? MessageType.Info : MessageType.Error);

            if (GUILayout.Button("Validate Weapon Config"))
            {
                Debug.Log(valid
                    ? $"[WeaponDefinitionSO] VALID: {report}"
                    : $"[WeaponDefinitionSO] INVALID ({def.name}): {report}", def);
            }
        }
    }
}

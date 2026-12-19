using System.IO;
using MechVR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MechVR.EditorTools
{

    public static class MechModelStyleMenu
    {
        [MenuItem("MechVR/Стиль врагов и оружия/Стилизованные 3D-модели", priority = 10)]
        public static void UseStylizedMeshy()
        {
            ApplyStyleAcrossProject(useStylized: true);
        }

        [MenuItem("MechVR/Стиль врагов и оружия/Классические процедурные (СТАРЫЕ)", priority = 11)]
        public static void UseClassicOriginal()
        {
            ApplyStyleAcrossProject(useStylized: false);
        }

        private static void ApplyStyleAcrossProject(bool useStylized)
        {
            MechModelStyleManager.UseStylizedModels = useStylized;

            string prevScene = EditorSceneManager.GetActiveScene().path;
            string[] scenes = new[]
            {
                "Assets/Scenes/CyberTrainingBay.unity",
                "Assets/Scenes/NeoCityBattle.unity"
            };

            foreach (string scenePath in scenes)
            {
                if (!File.Exists(Path.GetFullPath(scenePath))) continue;
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

                var weapons = Object.FindObjectsByType<MechWeapon>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var w in weapons)
                {
                    var arch = MechWeaponFactory.GuessArchetype(w);
                    MechWeaponFactory.RebuildWeaponVisuals(w, arch, useStylized);
                }

                var switcher = Object.FindFirstObjectByType<MechVisualSwitcher>();
                if (switcher != null)
                {
                    var so = new SerializedObject(switcher);
                    var p = so.FindProperty("useStylizedEnemiesAndWeapons");
                    if (p != null)
                    {
                        p.boolValue = useStylized;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(Path.GetFullPath(prevScene)))
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            string label = useStylized ? "Стилизованные 3D-модели" : "Классические процедурные";
            Debug.Log($"[MechVR] Все враги и оружия переключены на: {label}");
            EditorUtility.DisplayDialog("MechVR — Стиль моделей", $"Успешно переключено на:\n{label}\n\nОбе сцены сохранены!", "OK");
        }
    }
}


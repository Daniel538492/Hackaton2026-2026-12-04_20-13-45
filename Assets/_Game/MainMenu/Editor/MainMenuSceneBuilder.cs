#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SantaHeist.MainMenu.Editor
{
    /// Pomocnicze narzędzia edytora dla sceny MainMenu (nie modyfikują sceny Game).
    public static class MainMenuSceneTools
    {
        const string MainMenuScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        const string GameScenePath = "Assets/_Game/Scenes/Game_BlenderHouse.unity";

        [MenuItem("Tools/Santa Heist/Open Main Menu Scene")]
        public static void OpenMainMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        }

        [MenuItem("Tools/Santa Heist/Sync Build Settings (MainMenu -> Game)")]
        public static void SyncBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
            };
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[MainMenu] Zaktualizowano Build Settings: 0 = MainMenu, 1 = Game.");
        }
    }
}
#endif

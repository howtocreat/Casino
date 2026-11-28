using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Casino
{
    public static class CasinoPlay
    {
        private const string LobbyPath = "Assets/Casino/Scenes/Lobby.unity";

        [MenuItem("Casino/Play Lobby")]
        public static void StartLobby()
        {
            EditorApplication.delayCall -= OpenLobbyAndPlay;
            EditorApplication.delayCall += OpenLobbyAndPlay;
            EditorApplication.update -= PumpStartLobby;
            EditorApplication.update += PumpStartLobby;
        }

        private static void PumpStartLobby()
        {
            EditorApplication.update -= PumpStartLobby;
            EditorApplication.delayCall -= OpenLobbyAndPlay;
            OpenLobbyAndPlay();
        }

        private static void OpenLobbyAndPlay()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().path != LobbyPath)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LobbyPath) == null)
                {
                    Debug.LogError($"Casino lobby scene was not found at {LobbyPath}.");
                    return;
                }

                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;

                EditorSceneManager.OpenScene(LobbyPath, OpenSceneMode.Single);
            }

            EditorApplication.ExecuteMenuItem("Window/General/Game");
            EditorApplication.EnterPlaymode();
        }
    }
}

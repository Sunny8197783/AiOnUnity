// Play always starts from Boot.unity, whatever scene the editor has open. Without it, an editor that opened on an
// empty (Untitled) scene, or on a level scene, played nothing but the sky: the story only starts from Boot.
using UnityEditor;
using UnityEditor.SceneManagement;

namespace AiOn.EditorTools
{
    [InitializeOnLoad]
    public static class PlayFromBoot
    {
        public const string BootPath = "Assets/_AiOn/Scenes/Boot.unity";

        static PlayFromBoot() => EditorApplication.delayCall += Apply;

        static void Apply()
        {
            var boot = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootPath);
            if (boot) EditorSceneManager.playModeStartScene = boot;
        }
    }
}

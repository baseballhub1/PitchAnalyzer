using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PitchAnalyzer.Unity.Pose
{
    public static class MediaPipeTestSceneBuilder
    {
        public const string ScenePath = "Assets/PitchAnalyzer/Scenes/MediaPipeTestScene.unity";

        [MenuItem("Pitch Analyzer/Create MediaPipe Test Scene")]
        public static void Create()
        {
            if (File.Exists(ScenePath)) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var backdrop = new GameObject("Preview Camera", typeof(Camera));
            var camera = backdrop.GetComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.05f, .09f, .16f);
            camera.cullingMask = 0;
            new GameObject("MediaPipe Pose Test", typeof(PoseTestController));
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Unable to save MediaPipeTestScene.");
            AssetDatabase.SaveAssets();
            Debug.Log("PITCH_ANALYZER_MEDIAPIPE_SCENE_CREATED");
        }
    }
}

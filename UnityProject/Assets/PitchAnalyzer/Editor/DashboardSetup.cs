using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace PitchAnalyzer.Unity.Editor
{
    public static class DashboardSetup
    {
        [MenuItem("Pitch Analyzer/Stage 8/Prepare Dashboard")]
        public static void Prepare()
        {
            var owner=Object.FindFirstObjectByType<AppController>();
            if(!owner)throw new System.InvalidOperationException("Open MainScene first. Existing scene references are required.");
            if(!owner.GetComponent<DashboardUI>())Undo.AddComponent<DashboardUI>(owner.gameObject);
            EditorSceneManager.MarkSceneDirty(owner.gameObject.scene);
            Debug.Log("Stage 8 Dashboard attached. AppController binds retained slots/table at runtime. Save scene, then perform PendingUnityTests; this is not a Play Mode test.");
        }
    }
}

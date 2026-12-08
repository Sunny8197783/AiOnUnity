using AiOn.UI;
using UnityEditor;
using UnityEngine;

namespace AiOn.EditorTools
{
    /// <summary>AiOn/QA/Readability Audit: logs ReadabilityAudit for the screens open now (in play mode).</summary>
    public static class ReadabilityAuditMenu
    {
        [MenuItem("AiOn/QA/Readability Audit")]
        static void Run()
        {
            if (!Application.isPlaying)
                Debug.LogWarning("Readability audit: enter play mode and open a screen first; scanning the edit-mode scene anyway.");
            var problems = ReadabilityAudit.Scan();
            if (problems.Count == 0) { Debug.Log("Readability audit: no problems on the open screens."); return; }
            Debug.LogWarning($"Readability audit: {problems.Count} problem(s)\n- " + string.Join("\n- ", problems));
        }
    }
}

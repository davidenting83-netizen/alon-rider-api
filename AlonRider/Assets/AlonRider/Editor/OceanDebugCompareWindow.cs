using UnityEditor;
using UnityEngine;
using AlonRider.Ocean;

namespace AlonRider.EditorTools
{
    /// <summary>Menu: Alon Rider > Debug > CPU vs GPU Compare. Play mode only.</summary>
    public sealed class OceanDebugCompareWindow : EditorWindow
    {
        private OceanDebugCompare _target;
        private Vector2 _scroll;

        [MenuItem("Alon Rider/Debug/CPU vs GPU Compare")]
        public static void Open()
        {
            GetWindow<OceanDebugCompareWindow>("CPU vs GPU");
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Samples N random points (half of them on the wave faces and lips) with the C# OceanMath and with the same HLSL code the water shader uses (compute shader), and prints the largest difference. Needs Play mode.",
                MessageType.Info);

            if (!Application.isPlaying)
            {
                EditorGUILayout.LabelField("Enter Play mode in the Part1_OceanTest scene.");
                return;
            }

            if (_target == null)
            {
#if UNITY_6000_0_OR_NEWER
                _target = Object.FindFirstObjectByType<OceanDebugCompare>();
#else
                _target = Object.FindObjectOfType<OceanDebugCompare>();
#endif
            }
            if (_target == null)
            {
                EditorGUILayout.HelpBox("No OceanDebugCompare in the scene (it lives on the DebugTools object).", MessageType.Warning);
                return;
            }

            if (GUILayout.Button("Run comparison", GUILayout.Height(32)))
            {
                _target.Run();
            }

            OceanDebugCompare.Result r = _target.LastResult;
            if (r.valid)
            {
                var style = new GUIStyle(EditorStyles.boldLabel);
                style.normal.textColor = r.pass ? new Color(0.2f, 0.75f, 0.3f) : new Color(0.9f, 0.25f, 0.2f);
                EditorGUILayout.LabelField(r.pass ? "PASS" : "FAIL", style);
            }
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (!string.IsNullOrEmpty(r.summary)) EditorGUILayout.SelectableLabel(r.summary, EditorStyles.textArea, GUILayout.MinHeight(110));
            EditorGUILayout.EndScrollView();
        }
    }
}

#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PlayerJson))]
public class PlayerJsonEditor : Editor
{
  public override void OnInspectorGUI()
  {
    DrawDefaultInspector();

    EditorGUILayout.Space();
    EditorGUILayout.LabelField("Debug Progress", EditorStyles.boldLabel);

    using (new EditorGUI.DisabledScope(!Application.isPlaying))
    {
      if (GUILayout.Button("Unlock All Games and Islands"))
        ((PlayerJson)target).DebugUnlockAllGamesAndIslands();
    }

    if (!Application.isPlaying)
      EditorGUILayout.HelpBox("Enter Play mode to unlock progress in player.json.", MessageType.Info);
  }
}
#endif

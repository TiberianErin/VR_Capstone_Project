using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(Item))]
[CanEditMultipleObjects]
public class ItemEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawPropertiesExcluding(
            serializedObject,
            "m_Script",
            "emitHandheldLight",
            "lightLocalPosition",
            "lightColor",
            "lightRange",
            "lightIntensity",
            "lightFlickerAmount",
            "lightFlickerSpeed");

        if (GUILayout.Button("Convert Hold Offsets to Grab Point"))
        {
            serializedObject.ApplyModifiedProperties();
            for (int i = 0; i < targets.Length; i++)
            {
                Item item = (Item)targets[i];
                Undo.RecordObject(item, "Convert Hold Offsets to Grab Point");
                Quaternion offsetRotation = Quaternion.Euler(item.holdRotationOffset);
                GameObject pointObject = new GameObject("Grab Point");
                Undo.RegisterCreatedObjectUndo(pointObject, "Create Grab Point");
                Undo.SetTransformParent(pointObject.transform, item.transform, "Parent Grab Point");
                pointObject.transform.localPosition = Quaternion.Inverse(offsetRotation) * -item.holdPositionOffset;
                pointObject.transform.localRotation = Quaternion.Inverse(offsetRotation);
                if (item.grabPoints == null) item.grabPoints = new System.Collections.Generic.List<Transform>();
                item.grabPoints.Add(pointObject.transform);
                item.holdPositionOffset = Vector3.zero;
                item.holdRotationOffset = Vector3.zero;
                EditorUtility.SetDirty(item);
            }
            serializedObject.Update();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Quest Handheld Light", EditorStyles.boldLabel);

        SerializedProperty emitHandheldLight = serializedObject.FindProperty("emitHandheldLight");
        EditorGUILayout.PropertyField(emitHandheldLight, new GUIContent(
            "Emit Handheld Light",
            "Creates a short-range, shadow-free realtime point light for this item."));

        if (emitHandheldLight.boolValue || emitHandheldLight.hasMultipleDifferentValues)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lightLocalPosition"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lightColor"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lightRange"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lightIntensity"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lightFlickerAmount"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lightFlickerSpeed"));
            EditorGUI.indentLevel--;
        }

        serializedObject.ApplyModifiedProperties();
    }
}

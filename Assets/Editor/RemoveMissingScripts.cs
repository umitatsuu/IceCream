using UnityEngine;
using UnityEditor;

public class RemoveMissingScripts : MonoBehaviour
{
    [MenuItem("Tools/Cleanup/Remove Missing Scripts from Selected GameObjects")]
    private static void RemoveMissingScriptsInSelection()
    {
        GameObject[] selectedObjects = Selection.gameObjects;

        int totalRemoved = 0;

        foreach (GameObject go in selectedObjects)
        {
            int count = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            totalRemoved += count;

            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                totalRemoved += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(child.gameObject);
            }
        }

        Debug.Log($"Removed {totalRemoved} missing scripts from selected GameObjects and their children.");
    }
}
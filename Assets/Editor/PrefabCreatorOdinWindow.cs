#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;

using System.Text.RegularExpressions;


#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using System.Collections.Generic;

public class PrefabCreatorOdinWindow : OdinEditorWindow
{
    // Danh sách prefab để bạn kéo vào trong cửa sổ
    [ListDrawerSettings(Expanded = true, DraggableItems = false)]
    public Material rampBody;
    public Material rampBorder;
    public Material rampSupport;
    [MenuItem("Tools/Prefab Creator")]
    private static void Open()
    {
        var w = GetWindow<PrefabCreatorOdinWindow>("Prefab Creator");
        w.minSize = new Vector2(400, 300);
    }

    [Button(ButtonSizes.Large), GUIColor(0.2f, 0.7f, 0.3f)]
    public void UpdateRamp()
    {
        // Bạn sẽ tự viết logic tạo instance ở đây
        var RampCreators = GameObject.FindObjectsByType<RampCreator>(FindObjectsSortMode.None);
        for (int i = 0; i < RampCreators.Length; i++)
        {
            var rampCreator = RampCreators[i];
            if (rampCreator == null) continue;
            rampCreator.UpdateRampParams(rampBody, 2f);
            rampCreator.UpdateRampBorder(rampBorder, 0.25f, 0.2f);
            rampCreator.UpdateRampEnd(rampSupport, 0.5f, 0.1f);
            rampCreator.UpdateSupportBeamParams(rampSupport, 0.2f, 0.2f);
            rampCreator.Create();
        }
    }

    public List<GameObject> startPrefabs, endPrefabs;
    public List<GameObject> prefabs = new List<GameObject>();

    [Button(ButtonSizes.Large)]
    public void ReplaceStartPoint() {
        Replace(startPrefabs);
    }

    [Button(ButtonSizes.Large)]
    public void ReplaceEndPoint() {
        Replace(endPrefabs);
    }



    [Button(ButtonSizes.Large)]
    public void ReplaceItems() {
  
        Replace(prefabs);
    }

    void Replace(GameObject pPrefab)
    {
        if (pPrefab == null)
        {
            Debug.LogWarning("Replace: pPrefab null.");
            return;
        }

        string keyword = pPrefab.name;
        List<GameObject> targets = new List<GameObject>();

        // Quét tất cả scene đang mở
        for (int si = 0; si < SceneManager.sceneCount; si++)
        {
            var scene = SceneManager.GetSceneAt(si);
            if (!scene.isLoaded) continue;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.gameObject.name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (!EditorUtility.IsPersistent(t.gameObject)) // loại bỏ asset
                            targets.Add(t.gameObject);
                    }
                }
            }
        }

        if (targets.Count == 0)
        {
            Debug.Log($"Replace: Không tìm thấy GameObject nào có tên chứa \"{keyword}\".");
            return;
        }

        int replaced = 0;
        foreach (var oldObj in targets)
        {
            if (oldObj == null) continue;
            var scene = oldObj.scene;
            if (!scene.IsValid() || !scene.isLoaded) continue;

            Transform oldTr = oldObj.transform;
            Transform oldParent = oldTr.parent;
            int oldSibling = oldTr.GetSiblingIndex();

            // Lưu local transform
            Vector3 localPos = oldTr.localPosition;
            Quaternion localRot = oldTr.localRotation;
            Vector3 localScale = oldTr.localScale;
            bool wasActive = oldObj.activeSelf;
            string oldName = oldObj.name;

            // Tạo instance prefab
            GameObject newObj = (GameObject)PrefabUtility.InstantiatePrefab(pPrefab, scene);
            Undo.RegisterCreatedObjectUndo(newObj, "Replace With Prefab");

            // Giữ parent + local transform
            if (oldParent != null)
                Undo.SetTransformParent(newObj.transform, oldParent, "Set Parent");
            newObj.transform.SetSiblingIndex(oldSibling);

            newObj.transform.localPosition = localPos;
            newObj.transform.localRotation = localRot;
            newObj.transform.localScale = localScale;
            newObj.SetActive(wasActive);
            newObj.name = oldName; // giữ lại tên cũ để dễ tracking

            Undo.DestroyObjectImmediate(oldObj);
            replaced++;
        }

        Debug.Log($"Replace: Đã thay thế {replaced} object bằng prefab '{pPrefab.name}'.");
        SceneView.RepaintAll();
    }
    static string NormalizeName(string name)
    {
        // Bỏ "(Clone)" ở cuối
        name = Regex.Replace(name, @"\s*\(Clone\)$", "", RegexOptions.IgnoreCase);
        // Bỏ " (123)" ở cuối
        name = Regex.Replace(name, @"\s*\(\d+\)$", "");
        return name;
    }

    void Replace(List<GameObject> prefabs)
    {
        if (prefabs == null || prefabs.Count == 0)
        {
            Debug.LogWarning("Replace: mảng prefabs rỗng.");
            return;
        }

        // 1) Build map baseName → prefab (lowercase, unique)
        var nameToPrefab = new Dictionary<string, GameObject>();
        foreach (var pf in prefabs)
        {
            if (pf == null) continue;
            var key = NormalizeName(pf.name).ToLowerInvariant();
            if (string.IsNullOrEmpty(key)) continue;
            // nếu trùng tên, ưu tiên phần tử sau cùng (có thể đổi ngược tùy ý)
            nameToPrefab[key] = pf;
        }

        if (nameToPrefab.Count == 0)
        {
            Debug.LogWarning("Replace: không có prefab hợp lệ trong mảng.");
            return;
        }

        // Để “best match” (prefix dài hơn ưu tiên trước)
        var keysByLenDesc = nameToPrefab.Keys.OrderByDescending(k => k.Length).ToArray();

        // 2) Quét tất cả scene đang mở **một lần**, gom target → prefab cần thay
        var replacements = new List<(GameObject target, GameObject prefab)>();

        for (int si = 0; si < SceneManager.sceneCount; si++)
        {
            var scene = SceneManager.GetSceneAt(si);
            if (!scene.isLoaded) continue;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    var go = t.gameObject;
                    if (EditorUtility.IsPersistent(go)) continue; // bỏ asset
                    if (!go.scene.IsValid() || !go.scene.isLoaded) continue;

                    var baseObj = NormalizeName(go.name).ToLowerInvariant();
                    if (string.IsNullOrEmpty(baseObj)) continue;

                    // Tìm prefab có prefix khớp dài nhất
                    GameObject matchPrefab = null;
                    foreach (var key in keysByLenDesc)
                    {
                        if (baseObj.StartsWith(key))
                        {
                            matchPrefab = nameToPrefab[key];
                            break;
                        }
                    }

                    if (matchPrefab == null) continue;

                    // Bỏ qua nếu đã là instance của đúng prefab
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
                    if (src == matchPrefab) continue;

                    replacements.Add((go, matchPrefab));
                }
            }
        }

        if (replacements.Count == 0)
        {
            Debug.Log("Replace: không có đối tượng nào cần thay.");
            return;
        }

        // 3) Thực hiện thay thế
        int replaced = 0;
        foreach (var (oldObj, prefab) in replacements)
        {
            if (oldObj == null || prefab == null) continue;
            var scene = oldObj.scene;
            if (!scene.IsValid() || !scene.isLoaded) continue;

            var oldTr = oldObj.transform;
            var oldParent = oldTr.parent;
            int oldSibling = oldTr.GetSiblingIndex();

            // Lưu local transform + trạng thái
            Vector3 localPos = oldTr.localPosition;
            Quaternion localRot = oldTr.localRotation;
            Vector3 localScale = oldTr.localScale;
            bool wasActive = oldObj.activeSelf;
            string oldName = oldObj.name;

            // Tạo instance prefab giữ link
            var newObj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            if (newObj == null) continue;

            Undo.RegisterCreatedObjectUndo(newObj, "Replace With Prefab");
            Undo.SetTransformParent(newObj.transform, oldParent, "Set Parent");
            newObj.transform.SetSiblingIndex(oldSibling);

            newObj.transform.localPosition = localPos;
            newObj.transform.localRotation = localRot;
            newObj.transform.localScale = localScale;
            newObj.SetActive(wasActive);
            newObj.name = oldName;

            Undo.DestroyObjectImmediate(oldObj);
            replaced++;
        }

        Debug.Log($"Replace: đã thay {replaced}/{replacements.Count} đối tượng trong {SceneManager.sceneCount} scene đang mở.");
        SceneView.RepaintAll();
    }
}
#endif
#endif
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ============================================================
// Falcon mesh cutter (Sans, 2026-12-22, round 100) - EDITOR ONLY.
//
// The level geometry is merged into combined meshes, so a piece
// of wall/rock can't be selected or deleted on its own. This
// cuts a hole instead:
//
//   1. Create a GameObject named CUTOBJ (a cube works best -
//      you can see it). Position and scale it over the part of
//      the mesh you want gone. Its world bounds are the cut box.
//   2. Select the mesh object to cut (e.g. the forest combined
//      mesh).
//   3. Apply FalconMod > Cut Mesh (CUTOBJ), hit Cut.
//
// Triangles whose center falls inside CUTOBJ's bounds are
// removed. The result is saved as a NEW mesh asset under
// Assets/FalconMod/CutMeshes and assigned to the object - the
// original combined mesh is untouched, so the cut is
// recoverable by reassigning it. Vertices, UVs and lightmap
// UVs are kept exactly; only index buffers shrink, so the
// rest of the map's lighting does not change.
//
// Collision: if the target object has a MeshCollider it gets
// the cut mesh too. If it doesn't (the combined meshes are
// visual-only), the collider covering the spot is a different
// object and still blocks the hole until dealt with.
// ============================================================
public class FalconMeshCutWindow : EditorWindow
{
    private string report = "Place CUTOBJ, select the mesh object, then Cut.";

    [MenuItem("Apply FalconMod/Cut Mesh (CUTOBJ)")]
    public static void Open()
    {
        GetWindow<FalconMeshCutWindow>("Cut Mesh (CUTOBJ)");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Cut Mesh (CUTOBJ)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Place a GameObject named CUTOBJ over the part of the mesh you want gone " +
            "(scale it to the hole size), select the mesh object, then Cut. " +
            "Triangles inside CUTOBJ's bounds are removed. The cut mesh saves as a " +
            "new asset; the original is untouched. Save the scene yourself (Ctrl+S).",
            MessageType.Info);

        var cut = GameObject.Find("CUTOBJ");
        var sel = Selection.activeGameObject;
        var mf = sel != null ? sel.GetComponent<MeshFilter>() : null;

        EditorGUILayout.LabelField("CUTOBJ: " + (cut != null
            ? "found at " + cut.transform.position.ToString("F2")
            : "NOT FOUND - create a GameObject named CUTOBJ"));
        EditorGUILayout.LabelField("Target: " + (mf != null && mf.sharedMesh != null
            ? sel.name + " (" + mf.sharedMesh.name + ")"
            : "select a mesh object"));

        if (GUILayout.Button("Cut", GUILayout.Height(36f)))
            Cut(cut, sel, mf);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Last run:", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(report, EditorStyles.wordWrappedLabel);
    }

    private void Cut(GameObject cut, GameObject sel, MeshFilter mf)
    {
        if (cut == null) { report = "No CUTOBJ in the scene. Create a GameObject named CUTOBJ first."; return; }
        if (mf == null || mf.sharedMesh == null) { report = "Select the mesh object to cut first."; return; }

        Mesh src = mf.sharedMesh;
        // Combined meshes ship with Read/Write off. Flip it on via
        // the serialized asset for the cut, then flip it back so
        // the original asset (and build memory) is unchanged.
        bool flippedReadable = false;
        if (!src.isReadable)
        {
            var so = new SerializedObject(src);
            var prop = so.FindProperty("m_IsReadable");
            if (prop == null) { report = "Mesh " + src.name + " is not readable and has no m_IsReadable to flip."; return; }
            prop.boolValue = true;
            so.ApplyModifiedProperties();
            flippedReadable = true;
            if (!src.isReadable) { report = "Mesh " + src.name + " still not readable after flip."; return; }
        }

        var rend = cut.GetComponent<Renderer>();
        Bounds box = rend != null
            ? rend.bounds
            : new Bounds(cut.transform.position, cut.transform.lossyScale);

        Vector3[] verts = src.vertices;
        Matrix4x4 m = sel.transform.localToWorldMatrix;

        var kept = new List<int>[src.subMeshCount];
        int removed = 0, total = 0;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            int[] tris = src.GetTriangles(s);
            kept[s] = new List<int>(tris.Length);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                total++;
                Vector3 c = (verts[tris[i]] + verts[tris[i + 1]] + verts[tris[i + 2]]) / 3f;
                Vector3 w = m.MultiplyPoint3x4(c);
                if (box.Contains(w)) { removed++; continue; }
                kept[s].Add(tris[i]);
                kept[s].Add(tris[i + 1]);
                kept[s].Add(tris[i + 2]);
            }
        }

        if (flippedReadable)
        {
            var so = new SerializedObject(src);
            so.FindProperty("m_IsReadable").boolValue = false;
            so.ApplyModifiedProperties();
        }

        if (removed == 0)
        {
            report = "Cut removed 0 of " + total + " triangles - CUTOBJ does not overlap " +
                     sel.name + ". Move/scale CUTOBJ so it covers the part to remove.";
            return;
        }

        var dst = new Mesh();
        dst.name = src.name + "_cut";
        dst.indexFormat = src.indexFormat;
        dst.vertices = verts;
        if (src.normals.Length == verts.Length) dst.normals = src.normals;
        if (src.tangents.Length == verts.Length) dst.tangents = src.tangents;
        if (src.uv.Length == verts.Length) dst.uv = src.uv;
        if (src.uv2.Length == verts.Length) dst.uv2 = src.uv2;
        if (src.uv3.Length == verts.Length) dst.uv3 = src.uv3;
        if (src.uv4.Length == verts.Length) dst.uv4 = src.uv4;
        if (src.colors32.Length == verts.Length) dst.colors32 = src.colors32;
        dst.subMeshCount = src.subMeshCount;
        for (int s = 0; s < src.subMeshCount; s++)
            dst.SetTriangles(kept[s], s);
        dst.RecalculateBounds();

        if (!AssetDatabase.IsValidFolder("Assets/FalconMod/CutMeshes"))
            AssetDatabase.CreateFolder("Assets/FalconMod", "CutMeshes");
        string path = AssetDatabase.GenerateUniqueAssetPath(
            "Assets/FalconMod/CutMeshes/" + dst.name + ".asset");
        AssetDatabase.CreateAsset(dst, path);
        AssetDatabase.SaveAssets();

        Undo.RecordObject(mf, "Cut Mesh (CUTOBJ)");
        mf.sharedMesh = dst;

        string colliderNote = " No MeshCollider on the target - collision there is a " +
                              "different object and still blocks the hole.";
        var mc = sel.GetComponent<MeshCollider>();
        if (mc != null)
        {
            Undo.RecordObject(mc, "Cut Mesh (CUTOBJ)");
            mc.sharedMesh = dst;
            colliderNote = " MeshCollider updated to the cut mesh too.";
        }

        EditorUtility.SetDirty(sel);
        EditorSceneManager.MarkSceneDirty(sel.scene);

        report = "Cut " + removed + " of " + total + " triangles from " + sel.name +
                 ". Saved " + path + " and assigned it." + colliderNote +
                 " Ctrl+S to save the scene.";
    }
}

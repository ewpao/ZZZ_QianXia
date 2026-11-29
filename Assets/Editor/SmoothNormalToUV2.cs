using UnityEngine;
using UnityEditor;
using System.Collections.Generic;


public class SmoothNormalToUV2
{
    [MenuItem("Tools/Write Smooth Normal To UV2")]
    static void WriteSmoothNormal()
    {
        GameObject obj = Selection.activeGameObject;

        if(obj == null)
        {
            Debug.LogError("请选择模型，主人");
            return;
        }

        // 兼容 MeshFilter 与 SkinnedMeshRenderer（MMD 等角色模型多为 SkinnedMeshRenderer）
        MeshFilter mf = obj.GetComponent<MeshFilter>();
        SkinnedMeshRenderer smr = obj.GetComponent<SkinnedMeshRenderer>();
        Mesh sourceMesh = mf != null ? mf.sharedMesh : (smr != null ? smr.sharedMesh : null);


        if(sourceMesh == null)
        {
            Debug.LogError("未找到 MeshFilter / SkinnedMeshRenderer 或其 sharedMesh 为空");
            return;
        }


        // 复制 mesh，避免直接修改导入的原始资产
        Mesh mesh = Object.Instantiate(sourceMesh);
        mesh.name = sourceMesh.name + "_SmoothNormal";


        Vector3[] vertices = mesh.vertices;

        if(vertices.Length == 0)
        {
            Debug.LogError("Mesh 没有顶点数据");
            return;
        }

        Vector3[] normals = mesh.normals;

        if(normals == null || normals.Length != vertices.Length)
        {
            mesh.RecalculateNormals();
            normals = mesh.normals;
        }


        Vector3[] smoothNormals = new Vector3[vertices.Length];


        // 1. 按位置量化分桶焊接：同一位置的拆分副本（硬边/UV缝合/材质边界）视为一个顶点。
        //    用 Vector3Int 做 key，避免浮点 Dictionary key 的精度问题导致同位副本分不到一组
        const float quantize = 1e5f; // 合并 1e-5 米以内的同位副本
        Dictionary<Vector3Int, List<int>> groups = new Dictionary<Vector3Int, List<int>>();


        for(int i = 0; i < vertices.Length; i++)
        {
            Vector3 pos = vertices[i];
            Vector3Int key = new Vector3Int(
                Mathf.RoundToInt(pos.x * quantize),
                Mathf.RoundToInt(pos.y * quantize),
                Mathf.RoundToInt(pos.z * quantize));


            if(!groups.TryGetValue(key, out List<int> group))
            {
                group = new List<int>();
                groups.Add(key, group);
            }


            group.Add(i);
        }


        // 2. 组内平均法线，写回每个副本（保证硬边两侧副本拿到同一个平滑法线）
        foreach(var group in groups.Values)
        {
            Vector3 avg = Vector3.zero;


            foreach(int index in group)
            {
                avg += normals[index];
            }


            if(avg.sqrMagnitude > 1e-8f)
                avg.Normalize();


            foreach(int index in group)
            {
                smoothNormals[index] = avg;
            }
        }


        // 3. 写入 UV 通道 1（SetUVs(1) -> TEXCOORD1，Unity 旧 API 称为 uv2），xyz 存平滑法线，w 留空。
        //    与 ZZZ_body / ZZZ_face shader 中 float3 uv1 : TEXCOORD1 对应；描边 pass 从此通道取平滑法线

        Vector4[] uv2 = new Vector4[vertices.Length];


        for(int i = 0; i < vertices.Length; i++)
        {
            Vector3 n = smoothNormals[i];


            uv2[i] = new Vector4(
                n.x,
                n.y,
                n.z,
                0f
            );
        }


        mesh.SetUVs(1, uv2);


        // 4. 保存为新 mesh 资产（兼容源 mesh 来自 FBX 或不在 asset 中的情况：
        //    不再用 Replace(".asset",...)——对 .fbx 源会失效，对空路径会报错）

        string srcPath = AssetDatabase.GetAssetPath(sourceMesh);
        string dir = string.IsNullOrEmpty(srcPath) ? "Assets" : System.IO.Path.GetDirectoryName(srcPath);

        if(string.IsNullOrEmpty(dir))
            dir = "Assets";

        string assetPath = AssetDatabase.GenerateUniqueAssetPath(
            System.IO.Path.Combine(dir, mesh.name + ".asset"));


        AssetDatabase.CreateAsset(mesh, assetPath);
        AssetDatabase.SaveAssets();


        // 5. 挂回 renderer（记录 Undo 便于撤销）

        Component target = mf != null ? (Component)mf : smr;
        Undo.RecordObject(target, "Write Smooth Normal To UV2");

        if(mf != null)
            mf.sharedMesh = mesh;
        else
            smr.sharedMesh = mesh;

        EditorUtility.SetDirty(target);


        Debug.Log("Smooth Normal 已写入 UV2 (TEXCOORD1): " + assetPath);
    }
}

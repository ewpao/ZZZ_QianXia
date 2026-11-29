using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class SmoothNormalTool : EditorWindow
{
    Mesh sourcemesh;

    float smoothangle = 60f;
    
    [MenuItem("Tools/Smooth Normal Tool")]
    static void OpenWindows()
    {  
        GetWindow<SmoothNormalTool>();  
    }

    void OnGUI()
    {
        GUILayout.Label("Smooth Normal Tool", EditorStyles.boldLabel);
        sourcemesh = EditorGUILayout.ObjectField("Mesh", sourcemesh, typeof(Mesh), false) as Mesh;
        smoothangle = EditorGUILayout.Slider("Angle", smoothangle, 0f, 180f);

        GUILayout.Space(10f);

        if (GUILayout.Button("Smooth Normals"))
        {
            if (sourcemesh != null)
            {
                Generate();
            }
            else
            {
                Debug.LogError("No mesh selected");
            }
        }
    }

    void Generate()// 生成平滑法线
    {
        Mesh newMesh = Instantiate(sourcemesh);

        // 获取顶点和三角形数据
        Vector3[] vertices = newMesh.vertices;
        int[] triangles = newMesh.triangles;
        
        // 计算平滑法线
        Vector3[] normals = CalculateSmoothNormals(vertices,triangles,smoothangle);

        newMesh.normals = normals;

        SaveMesh(newMesh);

        Debug.Log("Smooth Normal Complete");
    }

    Vector3[] CalculateSmoothNormals(Vector3[] vertices, int[] triangles, float angle)
    {
        int vertexCount = vertices.Length; // 顶点数量
        int faceCount = triangles.Length / 3; // 三角形数量

        Vector3[] faceNormals = new Vector3[faceCount]; // 存储每个面的法线

        // 记录每个顶点关联的面
        List<int>[] vertexFaces = new List<int>[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            vertexFaces[i] = new List<int>();
        }

        // 计算每个面的法线，并建立顶点->面映射
        for (int i = 0; i < faceCount; i++)
        {
            int a = triangles[i * 3];
            int b = triangles[i * 3 + 1];
            int c = triangles[i * 3 + 2];

            faceNormals[i] = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).normalized;

            vertexFaces[a].Add(i);
            vertexFaces[b].Add(i);
            vertexFaces[c].Add(i);
        }

        // 按位置量化分桶焊接：同一位置的所有拆分顶点副本（硬边/UV缝合/材质边界）视为一个顶点。
        // 平滑结果写回桶内每个副本后严格一致，back-facing 描边在拆分处才不会开裂
        const float quantize = 1e5f; // 合并 1e-5 米以内的同位副本（拆分副本通常是逐位相同的坐标）
        Dictionary<Vector3Int, List<int>> weldGroups = new Dictionary<Vector3Int, List<int>>();
        for (int i = 0; i < vertexCount; i++)
        {
            Vector3 p = vertices[i];
            Vector3Int key = new Vector3Int(
                Mathf.RoundToInt(p.x * quantize),
                Mathf.RoundToInt(p.y * quantize),
                Mathf.RoundToInt(p.z * quantize));

            if (!weldGroups.TryGetValue(key, out List<int> group))
            {
                group = new List<int>();
                weldGroups.Add(key, group);
            }
            group.Add(i);
        }

        Vector3[] result = new Vector3[vertexCount]; // 存储每个顶点的法线

        // 以焊接组为单位做角度筛选与法线累加
        foreach (List<int> group in weldGroups.Values)
        {
            // 汇总组内所有副本关联的面（去重：一个面可能同时引用组内多个副本）
            HashSet<int> faceSet = new HashSet<int>();
            for (int i = 0; i < group.Count; i++)
            {
                List<int> faces = vertexFaces[group[i]];
                for (int j = 0; j < faces.Count; j++)
                {
                    faceSet.Add(faces[j]);
                }
            }
            List<int> groupFaces = new List<int>(faceSet);

            // 角度筛选：与组内任意面夹角超过阈值的面不参与平滑（保留原有语义）
            Vector3 normal = Vector3.zero;
            for (int j = 0; j < groupFaces.Count; j++)
            {
                Vector3 faceNormalA = faceNormals[groupFaces[j]];

                bool allow = true;
                for (int k = 0; k < groupFaces.Count; k++)
                {
                    if (Vector3.Angle(faceNormalA, faceNormals[groupFaces[k]]) > angle)
                    {
                        allow = false;
                        break;
                    }
                }

                if (allow)
                {
                    normal += faceNormalA;
                }
            }

            // 兜底：互相超角（如锐角拐角）导致全被剔除时，退化为组内全部面平均，
            // 保证组内副本仍拿到同一个非零法线，拐角处描边也不裂
            if (normal.sqrMagnitude < 1e-8f)
            {
                for (int j = 0; j < groupFaces.Count; j++)
                {
                    normal += faceNormals[groupFaces[j]];
                }
            }

            // 组内所有副本写回同一个法线
            Vector3 n = normal.normalized;
            for (int i = 0; i < group.Count; i++)
            {
                result[group[i]] = n;
            }
        }

        return result; // 返回计算得到的平滑法线数组
    }

    // 将平滑后的模型空间法线按 UV0 烘焙为一张纹理
    void SaveMesh(Mesh mesh)
    {
        if (mesh == null)
        {
            Debug.LogError("SaveMesh: mesh is null");
            return;
        }

        if (mesh.uv == null || mesh.uv.Length == 0)
        {
            Debug.LogError("SaveMesh: mesh 没有 UV0 数据，无法烘焙法线贴图");
            return;
        }

        int size = 1024;
        RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Linear);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;

        // 背景填充中性灰 (0.5,0.5,0.5) = (0,0,0) 法线，避免未覆盖区域异常
        GL.Clear(true, true, new Color(0.5f, 0.5f, 0.5f, 1f));

        Shader bakeShader = Shader.Find("Hidden/BakeSmoothNormalObjectSpace");
        if (bakeShader == null)
        {
            Debug.LogError("SaveMesh: 找不到 Hidden/BakeSmoothNormalObjectSpace Shader");
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            return;
        }

        Material bakeMat = new Material(bakeShader);

        // 确保有 normals 供 shader 使用
        if (mesh.normals == null || mesh.normals.Length == 0)
        {
            mesh.RecalculateNormals();
        }

        bakeMat.SetPass(0);
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            Graphics.DrawMeshNow(mesh, Matrix4x4.identity, i);
        }

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();

        Object.DestroyImmediate(bakeMat);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        byte[] png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);

        string dir = "Assets/TEXTURES";
        if (!System.IO.Directory.Exists(dir))
        {
            System.IO.Directory.CreateDirectory(dir);
        }

        string path = System.IO.Path.Combine(dir, mesh.name + "_SmoothNormal_OS.png");
        System.IO.File.WriteAllBytes(path, png);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.sRGBTexture = false;      // 法线为数据，必须线性
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureType = TextureImporterType.Default;
            importer.SaveAndReimport();
        }
        
        Debug.Log("Smooth Normal 贴图已保存到: " + path);
    }
}
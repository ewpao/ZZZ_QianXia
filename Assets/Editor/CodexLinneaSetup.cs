using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Xml.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

// Rebuilds the imported FBX materials from its original MMD material index.
public static class CodexLinneaSetup
{
    const string Folder = "Assets/Models/莉奈娅_by_原神_d0ffdfb8fb6867faa48665ce4767108a";
    const string Output = "C:/Users/Qian Yukang/Documents/Codex/2026-11-04/c/outputs";
    [Serializable] public class Entry
    {
        public string material, part, texture, normal, surface, shader, referenceMaterial;
        public float alpha;
        public bool doubleSided;
    }
    [Serializable] public class Report
    {
        public string scene, prefab;
        public int rendererCount, materialSlotCount;
        public Vector3 position, boundsCenter, boundsSize;
        public List<Entry> materials = new List<Entry>();
    }
    static float Number(XElement e) => float.Parse(e.Value, CultureInfo.InvariantCulture);

    [MenuItem("Tools/Codex/Configure Linnea Textures")]
    public static void Configure()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before configuring assets.");
        var root = GameObject.Find("莉奈娅");
        if (!root) throw new InvalidOperationException("莉奈娅 is not in the active scene.");
        var xml = XDocument.Load(Folder + "/莉奈娅.xml").Root;
        var textures = xml.Element("textureList").Elements("Texture").Select(t => t.Element("fileName").Value.Replace('\\', '/')).ToArray();
        var entries = xml.Element("materialList").Elements("Material").ToArray();
        var report = new Report();
        var byName = new Dictionary<string, Material>();

        // Import colour and normal textures with their correct colour spaces.
        foreach (string texture in entries.Select(e => textures[int.Parse(e.Element("textureID").Value)]).Distinct())
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + "/" + texture);
            if (!importer) throw new FileNotFoundException(texture);
            if (importer.textureType != TextureImporterType.Default || !importer.sRGBTexture || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
        }
        foreach (string normal in new[] { "Body.png", "Crystal.png" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + "/normalmap/" + normal);
            if (!importer) throw new FileNotFoundException(normal);
            if (importer.textureType != TextureImporterType.NormalMap || importer.sRGBTexture)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
        }

        var referenceRoot = GameObject.Find("千夏 (1)") ?? GameObject.Find("千夏");
        if (!referenceRoot) throw new InvalidOperationException("Qianxia reference is not in the scene.");
        var referenceMaterials = referenceRoot.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
        Material Reference(string shader, string preferredName = null)
        {
            return referenceMaterials.FirstOrDefault(m => m.shader.name == shader && (preferredName == null || m.name == preferredName))
                ?? referenceMaterials.FirstOrDefault(m => m.shader.name == shader)
                ?? throw new InvalidOperationException("Qianxia does not use " + shader);
        }
        var faceSkin = Reference("ZZZ/ZZZ_face_sdf");
        var faceDetail = Reference("ZZZ/ZZZ_face", "8.me");
        var body = Reference("ZZZ/ZZZ_body", "15.karada");
        var hair = Reference("ZZZ/ZZZ_body", "12._");
        var skin = Reference("ZZZ/ZZZ_body", "16.hada");
        int index = 0;
        foreach (var e in entries)
        {
            string name = e.Element("materialName").Value;
            string path = Folder + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) throw new FileNotFoundException(path);
            Undo.RecordObject(material, "Configure Linnea material");
            bool facePart = index >= 1 && index <= 6 || index == 30;
            bool hairPart = index >= 7 && index <= 10 || index == 15 || index == 17 || index == 18 || index >= 24 && index <= 28 || index == 31;
            var template = index == 0 ? faceSkin : facePart ? faceDetail : index == 12 ? skin : hairPart ? hair : body;
            material.shader = template.shader;
            material.CopyPropertiesFromMaterial(template);
            material.shaderKeywords = template.shaderKeywords;
            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = -1;
            for (int p = 0; p < material.passCount; p++) material.SetShaderPassEnabled(material.GetPassName(p), true);
            string texture = Folder + "/" + textures[int.Parse(e.Element("textureID").Value)];
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
            if (!tex) throw new FileNotFoundException(texture);
            var d = e.Element("diffuse");
            float alpha = Number(d.Element("a"));
            var color = new Color(Number(d.Element("r")), Number(d.Element("g")), Number(d.Element("b")), alpha);
            material.SetTexture("_BaseMap", tex);
            bool transparent = alpha < .999f || index == 20 || index == 29 || index == 31;
            var ti = (TextureImporter)AssetImporter.GetAtPath(texture);
            bool clip = !transparent && ti.DoesSourceTextureHaveAlpha();
            bool twoSided = e.Element("isDrawBothFaces").Value == "1";
            // Character-specific masks cannot be reused across different UV layouts.
            if (material.HasProperty("_AOMap")) material.SetTexture("_AOMap", Texture2D.whiteTexture);
            if (material.HasProperty("_UseAOMap")) material.SetFloat("_UseAOMap", 0);
            if (material.HasProperty("_RampID")) material.SetTexture("_RampID", Texture2D.whiteTexture);
            if (material.HasProperty("_UseFaceSDF")) material.SetFloat("_UseFaceSDF", 0);
            if (material.HasProperty("_UseFaceShadowMask")) material.SetFloat("_UseFaceShadowMask", 0);
            if (material.HasProperty("_FaceSDF")) material.SetTexture("_FaceSDF", Texture2D.whiteTexture);
            if (material.HasProperty("_FaceShadowMask")) material.SetTexture("_FaceShadowMask", Texture2D.whiteTexture);
            material.DisableKeyword("_USE_FACE_SDF");
            material.DisableKeyword("_USE_FACE_SHADOW_MASK");
            string normal = null;
            if (index == 11 || index == 12 || index == 13 || index == 14 || index == 16) normal = Folder + "/normalmap/Body.png";
            if (index == 19 || index == 20) normal = Folder + "/normalmap/Crystal.png";
            if (material.HasProperty("_NormalMap"))
            {
                material.SetTexture("_NormalMap", normal == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                material.SetFloat("_UseNormalMap", normal == null ? 0 : 1);
                material.SetFloat("_NormalMapIntensity", .5f);
                if (normal == null) material.DisableKeyword("_USE_NORMAL_MAP"); else material.EnableKeyword("_USE_NORMAL_MAP");
            }
            if (material.HasProperty("_SpecularPower")) material.SetFloat("_SpecularPower", 0);
            if (material.HasProperty("_SpecularMap")) material.SetTexture("_SpecularMap", null);
            if (material.HasProperty("_DebugMode")) material.SetFloat("_DebugMode", 0);
            if (material.shader.name == "ZZZ/ZZZ_body")
            {
                material.SetFloat("_Opacity", alpha);
                material.SetFloat("_AlphaClip", clip ? 1 : 0);
                material.SetFloat("_Cutoff", .33f);
                material.SetFloat("_SrcBlend", transparent ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : (float)UnityEngine.Rendering.BlendMode.One);
                material.SetFloat("_DstBlend", transparent ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : (float)UnityEngine.Rendering.BlendMode.Zero);
                material.SetFloat("_ZWrite", transparent ? 0 : 1);
                material.renderQueue = transparent ? 3000 : clip ? 2450 : 2000;
                material.SetOverrideTag("RenderType", transparent ? "Transparent" : clip ? "TransparentCutout" : "Opaque");
                if (transparent || clip) material.SetShaderPassEnabled("Outline", false);
            }
            // Original material morphs with zero opacity must remain hidden, including outlines.
            if (alpha <= 0)
                for (int p = 0; p < material.passCount; p++) material.SetShaderPassEnabled(material.GetPassName(p), false);
            material.doubleSidedGI = twoSided;
            EditorUtility.SetDirty(material);
            byName.Add(name, material);
            report.materials.Add(new Entry { material = path, part = e.Element("nameJp").Value, texture = texture, normal = normal, alpha = alpha, doubleSided = twoSided, surface = alpha <= 0 ? "Hidden" : transparent ? "Transparent" : clip ? "AlphaClip" : "Opaque", shader = material.shader.name, referenceMaterial = AssetDatabase.GetAssetPath(template) });
            index++;
        }
        var renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (var renderer in renderers)
        {
            Undo.RecordObject(renderer, "Assign Linnea materials");
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (!materials[i] || !byName.TryGetValue(materials[i].name, out var replacement))
                    throw new InvalidOperationException("Unmapped material slot on " + renderer.name + ": " + i);
                materials[i] = replacement;
                report.materialSlotCount++;
            }
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        report.rendererCount = renderers.Length;
        report.position = root.transform.position;
        report.prefab = Folder + "/莉奈娅_已配贴图.prefab";
        AssetDatabase.SaveAssets();
        PrefabUtility.SaveAsPrefabAsset(root, report.prefab);
        var scene = root.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the scene.");
        report.scene = scene.path;
        Bounds bounds = renderers[0].bounds;
        foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
        report.boundsCenter = bounds.center;
        report.boundsSize = bounds.size;
        Directory.CreateDirectory(Output);
        File.WriteAllText(Output + "/莉奈娅_材质配置记录.json", JsonUtility.ToJson(report, true));
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.Frame(bounds, false);
        Debug.Log("[CodexLinnea] Configured " + entries.Length + " materials, " + renderers.Length + " renderers, " + report.materialSlotCount + " slots; saved " + report.scene);
    }

    [MenuItem("Tools/Codex/Render Linnea Preview")]
    public static void RenderPreview()
    {
        var root = GameObject.Find("莉奈娅");
        if (!root) throw new InvalidOperationException("莉奈娅 is not in the scene.");
        var renderers = root.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
        var go = new GameObject("Linnea Preview Camera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        var rt = new RenderTexture(1000, 1200, 24);
        var image = new Texture2D(1000, 1200, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.targetTexture = rt;
            cam.fieldOfView = 30;
            cam.aspect = 1000f / 1200;
            cam.nearClipPlane = .01f;
            cam.farClipPlane = 1000;
            float distance = Mathf.Max(bounds.size.y * .5f, bounds.size.x * .5f / cam.aspect) / Mathf.Tan(15 * Mathf.Deg2Rad) * 1.15f;
            go.transform.position = bounds.center + new Vector3(0, bounds.size.y * .03f, -distance);
            go.transform.LookAt(bounds.center);
            cam.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, 1000, 1200), 0, 0);
            image.Apply();
            File.WriteAllBytes(Output + "/莉奈娅_场景预览.png", image.EncodeToPNG());
            Debug.Log("[CodexLinnea] Rendered Linnea preview.");
        }
        finally
        {
            RenderTexture.active = previous;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}

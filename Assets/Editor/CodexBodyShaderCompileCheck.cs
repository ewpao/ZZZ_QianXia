using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class CodexBodyShaderCompileCheck
{
    static CodexBodyShaderCompileCheck()
    {
        if (!File.Exists("Temp/CodexBodyShaderCompileCheck.json"))
            EditorApplication.delayCall += Run;
    }

    [Serializable]
    private class Result
    {
        public string project;
        public string graphicsDevice;
        public bool supported;
        public int compiledPasses;
        public List<string> errors = new List<string>();
        public List<string> warnings = new List<string>();
    }

    [MenuItem("Tools/Codex/Temporary Body Shader Compile Check")]
    public static void Run()
    {
        const string path = "Assets/Shader/ZZZ_body.shader";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
        var result = new Result { project = Application.dataPath, graphicsDevice = SystemInfo.graphicsDeviceType.ToString() };
        var material = new Material(shader);
        string[] features = { "_USE_NORMAL_MAP", "_USE_OUTLINE_NOISE", "_USE_RAMPMAP", "_USE_RIM_LIGHT" };
        try
        {
            for (int mask = 0; mask < (1 << features.Length); mask++)
            {
                var keywords = new List<string>();
                for (int bit = 0; bit < features.Length; bit++)
                    if ((mask & (1 << bit)) != 0) keywords.Add(features[bit]);
                material.shaderKeywords = keywords.ToArray();
                for (int pass = 0; pass < material.passCount; pass++)
                {
                    ShaderUtil.CompilePass(material, pass, true);
                    result.compiledPasses++;
                }
            }
            result.supported = shader.isSupported;
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
            {
                string text = message.severity + " at " + message.file + ":" + message.line + " " + message.message;
                if (message.severity.ToString() == "Error") result.errors.Add(text);
                else result.warnings.Add(text);
            }
        }
        catch (Exception exception) { result.errors.Add(exception.ToString()); }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
            File.WriteAllText("Temp/CodexBodyShaderCompileCheck.json", JsonUtility.ToJson(result, true));
        }
    }
}

using Microsoft.Unity.VisualStudio.Editor;
using UnityEditor;
using UnityEngine;

public class RampGeneratorWindow : EditorWindow
{
    float width = 0.5f;
    float softness = 0.1f;

    Color lightColor = Color.white;
    Color shadowColor = Color.gray;

    int resolution = 256;
    
    [MenuItem("Tools/Ramp Generator")]
    static void Open()
    {
        GetWindow<RampGeneratorWindow>();
    }

    void OnGUI()
    {
        GUILayout.Label("Ramp Generator");

        width = EditorGUILayout.Slider("Width",width,0,1);
        softness = EditorGUILayout.Slider("Softness",softness,0,1);

        lightColor = EditorGUILayout.ColorField("Light",lightColor);
        shadowColor = EditorGUILayout.ColorField("Shadow",shadowColor);

        resolution = EditorGUILayout.IntSlider("Resolution",resolution,32,1024);

        if (GUILayout.Button("Generate"))
        {
            GenerateRamp();
        }
    }

    private void GenerateRamp()
    {
        Texture2D tex = new Texture2D(resolution,1,TextureFormat.RGBA32,false);

        for(int x = 0; x < resolution; x++)
        {
            float t = x / (float)(resolution - 1);

            float value = Mathf.SmoothStep(width - softness, width + softness, t);

            Color c = Color.Lerp(shadowColor, lightColor, value);

            tex.SetPixel(x,0,c);
        }

        byte[] png = tex.EncodeToPNG();

        System.IO.File.WriteAllBytes("Assets/TEXTURES/ramp.png", png);

        AssetDatabase.Refresh();
    }
}
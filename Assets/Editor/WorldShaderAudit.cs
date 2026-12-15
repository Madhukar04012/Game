using UnityEngine;
using UnityEditor;

// Compile representative URP variants in the editor without opening a scene or entering play mode.
public static class WorldShaderAudit
{
    [MenuItem("Apex Coast/Check world shaders")]
    public static void Check()
    {
        int errors = 0, passes = 0;
        foreach (string name in new[] { "Sky", "Road", "Ground", "Foliage", "Water", "LightPool" })
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/" + name + ".shader");
            if (!shader) throw new System.Exception("Missing shader " + name);
            foreach (string tier in new[] { "APEX_PLAIN", "", "APEX_FINE", "APEX_ULTRA" })
            {
                var mat = new Material(shader);
                try
                {
                    if (tier.Length > 0) mat.EnableKeyword(tier);
                    if (tier == "APEX_ULTRA") mat.EnableKeyword("APEX_FINE");
                    foreach (var keyword in new[] { "FOG_LINEAR", "_ADDITIONAL_LIGHTS", "_MAIN_LIGHT_SHADOWS", "_SCREEN_SPACE_REFLECTION" })
                        mat.EnableKeyword(keyword);
                    for (int i = 0; i < mat.passCount; i++)
                    {
                        ShaderUtil.CompilePass(mat, i, true);
                        passes++;
                    }
                }
                finally { Object.DestroyImmediate(mat); }
            }
            foreach (var msg in ShaderUtil.GetShaderMessages(shader))
                if (msg.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                {
                    Debug.LogError($"World audit {name} line {msg.line}: {msg.message}");
                    errors++;
                }
        }
        Debug.Log($"World audit requested {passes} passes, {errors} errors");
        if (errors > 0 || passes == 0) throw new System.Exception("World shader audit failed");
    }
}

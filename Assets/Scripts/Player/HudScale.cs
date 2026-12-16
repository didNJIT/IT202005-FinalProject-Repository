
using UnityEngine;
 
public static class HudScale
{
    public const float ReferenceHeight = 1080f;
    public const float Extra = 1f;
 
    static Matrix4x4 saved;
 
    public static float Factor => Mathf.Max(1f, Screen.height / ReferenceHeight) * Extra;
 
    public static void Begin()
    {
        saved = GUI.matrix;
        float s = Factor;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
    }
 
    public static void End() => GUI.matrix = saved;
}

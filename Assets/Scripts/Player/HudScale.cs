using UnityEngine;

/// <summary>
/// Makes OnGUI elements (health bar, holy water counter) scale with the screen,
/// so they look the same size in the Editor and in a full-resolution web build.
///
/// Usage inside any OnGUI():
///     HudScale.Begin();
///     ... draw ...
///     HudScale.End();
/// </summary>
public static class HudScale
{
    /// <summary>Screen height (in pixels) at which the HUD is drawn at its original size.</summary>
    public static float ReferenceHeight = 1080f;

    /// <summary>Extra multiplier if you want the whole HUD bigger or smaller (1 = normal).</summary>
    public static float Extra = 1f;

    static Matrix4x4 saved;

    public static float Factor => Mathf.Max(1f, Screen.height / ReferenceHeight) * Extra;

    public static void Begin()
    {
        saved = GUI.matrix;
        float s = Factor;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
    }

    public static void End()
    {
        GUI.matrix = saved;
    }
}

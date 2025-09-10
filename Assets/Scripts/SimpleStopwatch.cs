using System.Diagnostics;
using UnityEngine;

public static class SimpleStopwatch
{
    static Stopwatch sw = new Stopwatch();
    static string tag;

    public static void Start(string newTag = "")
    {
        tag = newTag;
        sw.Restart();
    }

    public static void Restart(string newTag = "")
    {
        sw.Stop();
        if (!string.IsNullOrEmpty(tag))
            UnityEngine.Debug.Log($"[{tag}] {sw.Elapsed.TotalMilliseconds:F2} ms");
        tag = newTag;
        Start(newTag);
    }

    public static void End()
    {
        if (!string.IsNullOrEmpty(tag))
            UnityEngine.Debug.Log($"[{tag}] {sw.Elapsed.TotalMilliseconds:F2} ms");
        sw.Stop();
    }
}

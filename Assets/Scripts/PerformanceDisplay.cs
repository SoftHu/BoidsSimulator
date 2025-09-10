using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.Profiling;


#if UNITY_EDITOR
using UnityEditor;
#endif

public class PerformanceDisplay : MonoBehaviour
{
    private GUIStyle labelStyle;
    private GUIStyle valueStyle;
    private float updateInterval = 0.5f;
    private float lastUpdateTime = 0f;
    private Queue<float> frameTimes = new Queue<float>();
    private const int FRAME_COUNT = 16; // 用于计算平均帧率的帧数

    private List<string> labels = new List<string>();
    private List<string> values = new List<string>();

    void OnEnable()
    {
        // 初始化帧时间队列
        for (int i = 0; i < FRAME_COUNT; i++)
        {
            frameTimes.Enqueue(1f / 60f); // 初始假设为60FPS
        }

        // 创建标签样式 - 绿色文字
        labelStyle = new GUIStyle();
        labelStyle.normal.textColor = Color.white;
        labelStyle.fontSize = 12;
        labelStyle.alignment = TextAnchor.UpperLeft;

        // 创建数值样式 - 红色文字
        valueStyle = new GUIStyle();
        valueStyle.normal.textColor = Color.red;
        valueStyle.fontSize = 12;
        valueStyle.fontStyle = FontStyle.Bold;
        valueStyle.alignment = TextAnchor.UpperLeft;

#if UNITY_EDITOR
        // 添加更新委托（仅在编辑器中）
        EditorApplication.update += EditorUpdate;
#endif
    }

    void OnDisable()
    {
#if UNITY_EDITOR
        // 移除更新委托（仅在编辑器中）
        EditorApplication.update -= EditorUpdate;
#endif
    }

    void Update()
    {
        // 在非编辑器环境中使用常规Update
#if !UNITY_EDITOR
        // 记录当前帧的时间
        frameTimes.Enqueue(Time.unscaledDeltaTime);
        
        // 保持队列长度为FRAME_COUNT
        while (frameTimes.Count > FRAME_COUNT)
        {
            frameTimes.Dequeue();
        }
        
        float timeNow = Time.realtimeSinceStartup;
        if (timeNow > lastUpdateTime + updateInterval)
        {
            lastUpdateTime = timeNow;
            UpdateDisplayData();
        }
#endif
    }

#if UNITY_EDITOR
    void EditorUpdate()
    {
        // 记录当前帧的时间
        frameTimes.Enqueue(Time.unscaledDeltaTime);

        // 保持队列长度为FRAME_COUNT
        while (frameTimes.Count > FRAME_COUNT)
        {
            frameTimes.Dequeue();
        }

        float timeNow = (float)EditorApplication.timeSinceStartup;
        if (timeNow > lastUpdateTime + updateInterval)
        {
            lastUpdateTime = timeNow;
            UpdateDisplayData();
        }
    }
#endif

    void UpdateDisplayData()
    {
        labels.Clear();
        values.Clear();

        // 计算平滑帧率（最近16帧平均值）
        float totalTime = 0f;
        foreach (float frameTime in frameTimes)
        {
            totalTime += frameTime;
        }
        float avgFrameTime = totalTime / frameTimes.Count;
        float smoothFPS = 1f / avgFrameTime;
        float frameTimeMs = avgFrameTime * 1000f; // 转换为毫秒



        // 获取当前渲染统计
        int drawCalls = 0;
        int triangles = 0;
        int vertices = 0;
        int usedTextureMemory = 0;
        int batchedDrawCalls = 0;

#if UNITY_EDITOR
        if (UnityStats.usedTextureMemorySize >= 0) // 检查是否在播放模式下
        {
            drawCalls = UnityStats.drawCalls;
            triangles = UnityStats.triangles;
            vertices = UnityStats.vertices;
            usedTextureMemory = UnityStats.usedTextureMemorySize / 1024; // 转换为KB
            batchedDrawCalls = UnityStats.batches;
        }
#else
        // 在非编辑器环境中，可以使用其他方式获取渲染统计
        // 这里简单设置为0，你可以根据需要添加实现
        drawCalls = 0;
        triangles = 0;
        vertices = 0;
        usedTextureMemory = 0;
        batchedDrawCalls = 0;
#endif

        labels.Add("FPS:");
        values.Add($"{smoothFPS:0.0}");

        labels.Add("Cpu Time:");
        values.Add($"{frameTimeMs:0.0}ms");

        labels.Add("drawCalls:");
        values.Add($"{drawCalls}");

        labels.Add("batchedDC");
        values.Add($"{batchedDrawCalls}");

        labels.Add("三角形:");
        values.Add($"{triangles / 1000} K");

        labels.Add("定点数:");
        values.Add($"{vertices / 1000} K");


        long totalReserved = Profiler.GetTotalReservedMemoryLong() / 1024 / 1024;
        long totalAllocated = Profiler.GetTotalAllocatedMemoryLong() / 1024 / 1024;
        long monoUsed = Profiler.GetMonoUsedSizeLong() / 1024 / 1024;
        long monoHeap = Profiler.GetMonoHeapSizeLong() / 1024 / 1024;

        labels.Add("内存(总预留):");
        values.Add($"{totalReserved} MB");

        labels.Add("内存(已分配):");
        values.Add($"{totalAllocated} MB");

        labels.Add("Mono使用:");
        values.Add($"{monoUsed} MB");

        labels.Add("Mono堆:");
        values.Add($"{monoHeap} MB");


        // 添加CPU信息
        labels.Add("CPU:");
        values.Add($"{SystemInfo.processorType}");

        labels.Add("CPU核心 X 频率:");
        values.Add($"{SystemInfo.processorCount}  {SystemInfo.processorFrequency} MHz");

        // 获取渲染信息
        string gpuName = SystemInfo.graphicsDeviceName;
        labels.Add("GPU:");
        values.Add(gpuName);

        int gpuMemory = SystemInfo.graphicsMemorySize; // MB
        labels.Add("显存:");
        values.Add($"{gpuMemory} MB");
    }

    void OnGUI()
    {
        // 绘制背景框
        GUI.Box(new Rect(10, 10, 350, 300), "");

        // 绘制标签和值
        float yPos = 15;
        for (int i = 0; i < labels.Count; i++)
        {
            GUI.Label(new Rect(15, yPos, 100, 20), labels[i], labelStyle);
            GUI.Label(new Rect(115, yPos, 230, 20), values[i], valueStyle);
            yPos += 20;
        }
    }
}
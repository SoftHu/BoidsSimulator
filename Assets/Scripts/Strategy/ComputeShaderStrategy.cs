using UnityEngine;
using Unity.Collections;
using System.Collections;
using Unity.Mathematics;

public class ComputeShaderStrategy : DotsStrategy
{
    public override BoidsStrategy BoidsStrategy => BoidsStrategy.ComputeShader;

    [Header("Compute Shader")]
    public ComputeShader seqDotsShader;

    private ComputeBuffer boidsNextBuffer;
    private ComputeBuffer boidSequenceBuffer;
    private ComputeBuffer gridOffsetsBuffer;
    private ComputeBuffer gridOffsetsAtomicBuffer;
    private ComputeBuffer gridPrefixBuffer;
    private ComputeBuffer teamConfigBuffer;

    private int boidCount;
    private int gridMaxX, gridMaxY, gridMaxZ, gridTotalCells;
    private float gridCellSize;
    private float viewRange;
    private float avoidanceRange;

    int threadPoolSize = 128;
    int batchCount;

    protected override void OnInit(BoidsContext context)
    {
        base.OnInit(context);
        boidCount = settings.boidCount;
        batchCount = Mathf.CeilToInt(boidCount / threadPoolSize);
        gridCellSize = settings.viewRange;
        viewRange = settings.viewRange;
        avoidanceRange = settings.avoidanceRange;

        gridMaxX = Mathf.CeilToInt(halfWorldSize.x * 2 / gridCellSize) + 2;
        gridMaxY = Mathf.CeilToInt(halfWorldSize.y * 2 / gridCellSize) + 2;
        gridMaxZ = Mathf.CeilToInt(halfWorldSize.z * 2 / gridCellSize) + 2;
        gridTotalCells = gridMaxX * gridMaxY * gridMaxZ;


        boidsNextBuffer = new ComputeBuffer(boidCount, 32);
        boidSequenceBuffer = new ComputeBuffer(boidCount, 32);

        gridOffsetsBuffer = new ComputeBuffer(gridTotalCells, sizeof(int));
        gridOffsetsAtomicBuffer = new ComputeBuffer(gridTotalCells, sizeof(int));
        gridPrefixBuffer = new ComputeBuffer(gridTotalCells, sizeof(int));

        teamConfigBuffer = new ComputeBuffer(settings.teams.Length, sizeof(float) * 2);
        InitBuffer();
        boidBuffer.SetData(boidDataArray);
        teamConfigBuffer.SetData(teamConfigArray);

        InitComputeShader();
    }

    protected override void OnUpdate(float deltaTime)
    {
        UpdateBoidsGPU(deltaTime);
    }

    private void InitComputeShader()
    {
        int kernel;

        seqDotsShader = Resources.Load<ComputeShader>("BoidComputeShader");

        // --- ResetGridOffsets ---
        kernel = seqDotsShader.FindKernel("ResetGridOffsets");
        seqDotsShader.SetBuffer(kernel, "gridOffsets", gridOffsetsBuffer);
        seqDotsShader.SetBuffer(kernel, "gridOffsetsAtomic", gridOffsetsAtomicBuffer);
        seqDotsShader.SetInt("gridTotalCells", gridTotalCells);

        // --- CalcAllGridOffsets ---
        kernel = seqDotsShader.FindKernel("CalcAllGridOffsets");
        seqDotsShader.SetBuffer(kernel, "boids", boidBuffer);
        seqDotsShader.SetBuffer(kernel, "gridOffsets", gridOffsetsBuffer);
        seqDotsShader.SetFloat("gridCellSize", gridCellSize);
        seqDotsShader.SetInt("gridMaxX", gridMaxX);
        seqDotsShader.SetInt("gridMaxY", gridMaxY);
        seqDotsShader.SetInt("gridMaxZ", gridMaxZ);
        seqDotsShader.SetFloats("halfWorldSize", halfWorldSize.x, halfWorldSize.y, halfWorldSize.z);
        seqDotsShader.SetInt("boidCount", boidCount);

        // --- PrefixSumGridOffsets ---
        kernel = seqDotsShader.FindKernel("PrefixSumGridOffsets");
        seqDotsShader.SetBuffer(kernel, "gridOffsets", gridOffsetsBuffer);
        seqDotsShader.SetBuffer(kernel, "gridOffsetsPrefix", gridPrefixBuffer);
        seqDotsShader.SetInt("gridTotalCells", gridTotalCells);

        // --- BuildSequenceBoids ---
        kernel = seqDotsShader.FindKernel("BuildSequenceBoids");
        seqDotsShader.SetBuffer(kernel, "boids", boidBuffer);
        seqDotsShader.SetBuffer(kernel, "boidDataSequence", boidSequenceBuffer);
        seqDotsShader.SetBuffer(kernel, "gridOffsetsPrefix", gridPrefixBuffer);
        seqDotsShader.SetBuffer(kernel, "gridOffsetsAtomic", gridOffsetsAtomicBuffer);
        seqDotsShader.SetFloat("gridCellSize", gridCellSize);
        seqDotsShader.SetInt("gridMaxX", gridMaxX);
        seqDotsShader.SetInt("gridMaxY", gridMaxY);
        seqDotsShader.SetInt("gridMaxZ", gridMaxZ);
        seqDotsShader.SetFloats("halfWorldSize", halfWorldSize.x, halfWorldSize.y, halfWorldSize.z);
        seqDotsShader.SetInt("boidCount", boidCount);

        // --- UpdateBoids ---
        kernel = seqDotsShader.FindKernel("UpdateBoids");
        seqDotsShader.SetBuffer(kernel, "teamConfigs", teamConfigBuffer);
        seqDotsShader.SetFloats("halfWorldSize", halfWorldSize.x, halfWorldSize.y, halfWorldSize.z);
        seqDotsShader.SetFloat("gridCellSize", gridCellSize);
        seqDotsShader.SetInt("gridMaxX", gridMaxX);
        seqDotsShader.SetInt("gridMaxY", gridMaxY);
        seqDotsShader.SetInt("gridMaxZ", gridMaxZ);
        seqDotsShader.SetInt("boidCount", boidCount);
        seqDotsShader.SetFloat("viewRange", viewRange);
        seqDotsShader.SetFloat("viewRangeSqr", viewRange * viewRange);
        seqDotsShader.SetFloat("avoidanceRangeSqr", avoidanceRange * avoidanceRange);
        seqDotsShader.SetFloat("matchRate", settings.matchRate);
        seqDotsShader.SetFloat("coherenceRate", settings.coherenceRate);
        seqDotsShader.SetFloat("avoidanceRate", settings.avoidanceRate);
        seqDotsShader.SetBuffer(kernel, "boidDataSequence", boidSequenceBuffer);
        seqDotsShader.SetBuffer(kernel, "gridOffsetsPrefix", gridPrefixBuffer);
    }


    private void UpdateBoidsGPU(float deltaTime)
    {
        int kernel;

        // --- ResetGridOffsets ---
        kernel = seqDotsShader.FindKernel("ResetGridOffsets");
        seqDotsShader.Dispatch(kernel, batchCount, 1, 1);

        // --- CalcAllGridOffsets ---
        kernel = seqDotsShader.FindKernel("CalcAllGridOffsets");
        seqDotsShader.Dispatch(kernel, batchCount, 1, 1);

        // --- PrefixSumGridOffsets ---
        kernel = seqDotsShader.FindKernel("PrefixSumGridOffsets");
        seqDotsShader.Dispatch(kernel, 1, 1, 1);

        // --- BuildSequenceBoids ---
        kernel = seqDotsShader.FindKernel("BuildSequenceBoids");
        seqDotsShader.Dispatch(kernel, batchCount, 1, 1);

        // --- UpdateBoids ---
        kernel = seqDotsShader.FindKernel("UpdateBoids");
        seqDotsShader.SetBuffer(kernel, "boids", boidBuffer);
        seqDotsShader.SetBuffer(kernel, "boidDataNext", boidsNextBuffer);
        seqDotsShader.SetFloat("deltaTime", deltaTime);

        seqDotsShader.Dispatch(kernel, batchCount, 1, 1);

        // swap
        var tmp = boidBuffer;
        boidBuffer = boidsNextBuffer;
        boidsNextBuffer = tmp;
    }

    protected override void OnApply()
    {
        CpuFastApply(boidBuffer);
    }

    protected override void OnCleanup()
    {
        boidBuffer?.Release();
        boidsNextBuffer?.Release();
        boidSequenceBuffer?.Release();
        gridOffsetsBuffer?.Release();
        gridOffsetsAtomicBuffer?.Release();
        gridPrefixBuffer?.Release();
        teamConfigBuffer?.Release();
        Resources.UnloadAsset(seqDotsShader);
        seqDotsShader = null;
        base.OnCleanup();
    }
}

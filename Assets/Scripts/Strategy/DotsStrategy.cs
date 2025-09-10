using UnityEngine;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Burst;
using System.Collections;

public class DotsStrategy : AbsStrategy
{
    protected NativeArray<int3> cellIndicesArray;
    protected NativeParallelMultiHashMap<int3, int> cellMap;

    public override BoidsStrategy BoidsStrategy => BoidsStrategy.DOTS;
    //public override bool MonoBoids => false;
    public override bool MonoBoids => BoidsStrategy == BoidsStrategy.DOTS && dtosTag == DTOSTag.DOTSMono;
    public override bool DefaultPrefab => BoidsStrategy == BoidsStrategy.DOTS && (dtosTag == DTOSTag.DOTSMono || dtosTag == DTOSTag.DOTSSlowRender);

    private DTOSTag dtosTag;
    #region NoMono

    protected ComputeBuffer boidBuffer;
    private ComputeBuffer argsBuffer;
    private ComputeBuffer colorBuffer;
    private Dictionary<int, List<Matrix4x4>> teamMatrices = new Dictionary<int, List<Matrix4x4>>();
    #endregion


    [BurstCompile]
    public struct ComputeCellJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<BoidData> boids;
        public float invCellSize;
        public NativeArray<int3> cellIndices;

        public void Execute(int i)
        {
            float3 pos = boids[i].position;
            int3 cell = new int3(
                (int)math.floor(pos.x * invCellSize),
                (int)math.floor(pos.y * invCellSize),
                (int)math.floor(pos.z * invCellSize)
            );
            cellIndices[i] = cell;
        }
    }

    [BurstCompile]
    public struct BuildCellHashMapJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int3> cellIndices;
        public NativeParallelMultiHashMap<int3, int>.ParallelWriter cellMap;

        public void Execute(int i)
        {
            cellMap.Add(cellIndices[i], i);
        }
    }

    [BurstCompile]
    public struct NeighborJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<BoidData> boids;
        public NativeArray<BoidData> nextBoids;
        [ReadOnly] public NativeArray<int3> cellIndices;
        [ReadOnly] public NativeParallelMultiHashMap<int3, int> cellMap;
        public float viewRange;
        public float minDistSqr;
        public float deltaTime;
        public float matchRate;
        public float coherenceRate;
        public float avoidanceRate;
        public float3 halfWorldSize;
        [ReadOnly] public NativeArray<float2> teamConfig;
        public void Execute(int i)
        {
            BoidData boid = boids[i];
            float3 velocity = boid.velocity;
            float3 position = boid.position;
            int3 cell = cellIndices[i];

            NeighborResultData neighbor = new NeighborResultData();
            var viewRangeSqr = viewRange * viewRange;

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int3 neighborCell = cell + new int3(dx, dy, dz);
                        NativeParallelMultiHashMapIterator<int3> it;
                        int otherIndex;

                        if (cellMap.TryGetFirstValue(neighborCell, out otherIndex, out it))
                        {
                            do
                            {
                                if (otherIndex == i) continue;

                                BoidData other = boids[otherIndex];
                                float3 delta = boid.position - other.position;
                                float distSq = math.lengthsq(delta);

                                if (distSq < viewRangeSqr)
                                {
                                    if (distSq > 0 && distSq < minDistSqr)
                                    {
                                        float invDist = math.rsqrt(distSq);
                                        neighbor.allTeamStep += delta * invDist;
                                    }

                                    if (boid.teamIndex == other.teamIndex)
                                    {
                                        neighbor.accumulatedSameTeamPosition += other.position;
                                        neighbor.accumulatedSameTeamVelocity += other.velocity;
                                        neighbor.sameTeamCount++;
                                    }
                                }
                            } while (cellMap.TryGetNextValue(out otherIndex, ref it));
                        }
                    }
                }
            }

            velocity = AvoidInsideBoundsOfCube(velocity, position, halfWorldSize, viewRange, deltaTime);
            velocity = MatchVelocity(velocity, neighbor, matchRate * deltaTime);
            velocity = UpdateCoherence(velocity, position, neighbor, coherenceRate * deltaTime);
            velocity = AvoidOthers(velocity, neighbor, avoidanceRate * deltaTime);

            float speedSq = math.lengthsq(velocity);
            if (speedSq > 0f)
            {
                float invLength = math.rsqrt(speedSq);
                float3 dir = velocity * invLength;
                velocity += dir * (teamConfig[boid.teamIndex].x * deltaTime);
            }
            velocity *= 1.0f - 30.0f * teamConfig[boid.teamIndex].y * deltaTime;

            BoidData next = boid;
            next.velocity = velocity;
            next.position = position + velocity * deltaTime;
            nextBoids[i] = next;
        }
    }

    protected override void OnInit(BoidsContext context)
    {
        // other tags for temp profile      
        //dtosTag = DTOSTag.DOTSMono;
        //dtosTag = DTOSTag.DOTSSlowRender;
        dtosTag = DTOSTag.DOTSFastRender;

        base.OnInit(context);

        if (BoidsStrategy == BoidsStrategy.DOTS)
        {
            cellIndicesArray = new NativeArray<int3>(settings.boidCount, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            cellMap = new NativeParallelMultiHashMap<int3, int>(settings.boidCount, Allocator.Persistent);
        }
        InitBuffer();
    }

    protected override void OnUpdate(float deltaTime)
    {
        var batchsize = 16;
        var computeCellJob = new ComputeCellJob { boids = boidDataArray, invCellSize = 1f / settings.viewRange, cellIndices = cellIndicesArray };
        JobHandle cellHandle = computeCellJob.Schedule(settings.boidCount, batchsize);
        cellMap.Clear();

        var buildMapJob = new BuildCellHashMapJob { cellIndices = cellIndicesArray, cellMap = cellMap.AsParallelWriter() };
        JobHandle mapHandle = buildMapJob.Schedule(settings.boidCount, batchsize, cellHandle);
        var neighborJob = new NeighborJob
        {
            boids = boidDataArray,
            nextBoids = boidDataNextArray,
            cellIndices = cellIndicesArray,
            cellMap = cellMap,
            matchRate = settings.matchRate,
            coherenceRate = settings.coherenceRate,
            avoidanceRate = settings.avoidanceRate,
            halfWorldSize = halfWorldSize,
            viewRange = settings.viewRange,
            minDistSqr = avoidanceRangeSqr,
            deltaTime = Time.deltaTime,
            teamConfig = teamConfigArray
        };
        JobHandle neighborHandle = neighborJob.Schedule(settings.boidCount, batchsize, mapHandle);

        neighborHandle.Complete();

        var tmp = boidDataArray;
        boidDataArray = boidDataNextArray;
        boidDataNextArray = tmp;
    }

    protected override void OnApply()
    {
        switch (dtosTag)
        {
            case DTOSTag.DOTSMono:
                {
                    for (int i = 0; i < settings.boidCount; i++)
                        boids[i].nApplyCalculatedValues(boidDataArray[i].velocity, boidDataArray[i].position);
                    break;
                }
            case DTOSTag.DOTSSlowRender:
                {
                    CpuApply();
                    break;
                }

            case DTOSTag.DOTSFastRender:
                {
                    CpuFastApply();
                    break;
                }
        }
    }

    public void InitBuffer()
    {
        int boidDataStride = System.Runtime.InteropServices.Marshal.SizeOf(typeof(BoidData));
        if (boidBuffer == null)
            boidBuffer = new ComputeBuffer(boidDataArray.Length, boidDataStride);

        if (argsBuffer == null)
        {
            uint[] args = new uint[5] { boidMesh.GetIndexCount(0), (uint)boidDataArray.Length, boidMesh.GetIndexStart(0), boidMesh.GetBaseVertex(0), 0 };
            argsBuffer = new ComputeBuffer(1, args.Length * sizeof(uint), ComputeBufferType.IndirectArguments);
            argsBuffer.SetData(args);
        }

        if (colorBuffer == null)
        {
            var teamColors = new Color[settings.teams.Length];
            for (int i = 0; i < settings.teams.Length; i++)
                teamColors[i] = settings.teams[i].color;

            colorBuffer = new ComputeBuffer(teamColors.Length, sizeof(float) * 4);
            colorBuffer.SetData(teamColors);
            boidMaterial.SetBuffer("_TeamColors", colorBuffer);
        }
    }

    public void CpuApply()
    {
        if (boidMesh == null || boidMaterial == null || boidDataArray.Length == 0)
            return;

        foreach (var kv in teamMatrices)
        {
            kv.Value.Clear();
        }

        for (int i = 0; i < boidDataArray.Length; i++)
        {
            var data = boidDataArray[i];
            Vector3 dir = math.lengthsq(data.velocity) > 0f
                ? math.normalize(data.velocity)
                : Vector3.forward;

            Matrix4x4 matrix = Matrix4x4.TRS(data.position, Quaternion.LookRotation(dir), Vector3.one);

            if (!teamMatrices.TryGetValue(data.teamIndex, out var list))
            {
                list = new List<Matrix4x4>();
                teamMatrices[data.teamIndex] = list;
            }
            list.Add(matrix);
        }

        foreach (var kv in teamMatrices)
        {
            int teamIndex = kv.Key;
            List<Matrix4x4> matrices = kv.Value;
            _materialProperties.SetColor("_Color", settings.teams[teamIndex].color);

            int total = matrices.Count;
            for (int i = 0; i < total; i += MaxInstancesPerBatch)
            {
                int batchCount = Mathf.Min(MaxInstancesPerBatch, total - i);
                Matrix4x4[] batchMatrices = new Matrix4x4[batchCount];
                matrices.CopyTo(i, batchMatrices, 0, batchCount);
                Graphics.DrawMeshInstanced(boidMesh, 0, boidMaterial, batchMatrices, batchCount, _materialProperties);
            }
        }
    }

    public void CpuFastApply(ComputeBuffer boidSrcBuff = null)
    {
        if (boidMesh == null || boidMaterial == null || boidDataArray.Length == 0)
            return;

        if (boidSrcBuff == null)
        {
            boidBuffer.SetData(boidDataArray);
            boidMaterial.SetBuffer("_BoidDataBuffer", boidBuffer);
        }
        else
        {
            boidMaterial.SetBuffer("_BoidDataBuffer", boidSrcBuff);
        }
        Graphics.DrawMeshInstancedIndirect(
           boidMesh,
           0,
           boidMaterial,
           new Bounds(Vector3.zero, Vector3.one * 10000),
           argsBuffer
       );
    }


    protected override void OnCleanup()
    {
        if (cellIndicesArray.IsCreated)
            cellIndicesArray.Dispose();

        if (cellMap.IsCreated)
            cellMap.Dispose();


        boidBuffer?.Dispose();
        boidBuffer = null;
        colorBuffer?.Dispose();
        colorBuffer = null;

        argsBuffer?.Dispose();
        argsBuffer = null;
        _materialProperties = null;

        foreach (var kv in teamMatrices)
            kv.Value.Clear();
        teamMatrices.Clear();

        base.OnCleanup();

    }
}
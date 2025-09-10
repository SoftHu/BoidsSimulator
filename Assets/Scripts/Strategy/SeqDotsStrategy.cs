using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Burst;
using System;
using System.Collections;

public class SeqDotsStrategy : DotsStrategy
{
    private NativeArray<BoidData> boidDataSquenceArray;
    public override BoidsStrategy BoidsStrategy => BoidsStrategy.SeqDOTS;

    // x-> cell grid id, y -> cell offset
    private int2[] grids;
    // cell total offset
    private static int[] gridOffsets;
    // max cell 
    private static int gridMaxX, gridMaxY, gridMaxZ, gridTotalCells, gridBlocks;
    private static float gridCellSize;

    private NativeArray<int> tGridOffsets;

    protected override void OnInit(BoidsContext context)
    {
        base.OnInit(context);
        boidDataSquenceArray = new NativeArray<BoidData>(settings.boidCount, Allocator.Persistent, NativeArrayOptions.ClearMemory);
        InitCellParams();
    }

    protected override void OnUpdate(float deltaTime)
    {
        UpdateBoid(deltaTime);
    }

    protected override void OnApply()
    {
        CpuFastApply();
    }

    void InitCellParams()
    {
        gridCellSize = settings.viewRange;
        gridMaxX = Mathf.CeilToInt(settings.worldSize.x / gridCellSize) + 2;
        gridMaxY = Mathf.CeilToInt(settings.worldSize.y / gridCellSize) + 2;
        gridMaxZ = Mathf.CeilToInt(settings.worldSize.z / gridCellSize) + 2;
        gridTotalCells = gridMaxX * gridMaxY * gridMaxZ;
        gridOffsets = new int[gridTotalCells];
        grids = new int2[settings.boidCount];
        tGridOffsets = new NativeArray<int>(gridTotalCells, Allocator.Persistent, NativeArrayOptions.ClearMemory);
    }

    void UpdateBoid(float deltaTime)
    {
        UpdateSquenceBoids();
        for (int i = 0; i < gridOffsets.Length; i++)
            tGridOffsets[i] = gridOffsets[i];

        var neighborJob = new SeqNeighborJob
        {
            boids = boidDataArray,
            boidDataSquenceArray = boidDataSquenceArray,
            nextBoids = boidDataNextArray,
            matchRate = settings.matchRate,
            coherenceRate = settings.coherenceRate,
            avoidanceRate = settings.avoidanceRate,
            tHalfWorldSize = halfWorldSize,
            tGridCellSize = gridCellSize,
            viewRange = settings.viewRange,
            gridMaxX = gridMaxX,
            gridMaxY = gridMaxY,
            tGridTotalCells = gridTotalCells,
            nGridOffsets = tGridOffsets,
            viewRangeSqr = settings.viewRange * settings.viewRange,
            minDistSqr = avoidanceRangeSqr,
            deltaTime = Time.deltaTime,
            teamConfig = teamConfigArray
        };

        JobHandle neighborHandle = neighborJob.Schedule(settings.boidCount, 64);

        neighborHandle.Complete();

        //UpdateALL(deltaTime);       
        var tmp = boidDataArray;
        boidDataArray = boidDataNextArray;
        boidDataNextArray = tmp;
    }

    // reserver for  cpu test
    public void UpdateALL(float deltaTime)
    {
        for (int i = 0; i < settings.boidCount; i++)
        {
            BoidData boid = boidDataArray[i];
            float3 velocity = boid.velocity;
            float3 position = boid.position;

            NeighborResultData neighbor = new NeighborResultData();

            var gridCell = GridID(boid);
            int zStep = gridMaxX * gridMaxY;

            int startZ = Math.Max(0, gridCell - zStep);
            for (int z = startZ; z <= gridCell + zStep; z += zStep)
            {
                int startY = Math.Max(1, z - gridMaxX);
                for (int y = startY; y <= z + gridMaxX; y += gridMaxX)
                {
                    int start = gridOffsets[Mathf.Max(y + 1, 0)];
                    int end = gridOffsets[Mathf.Min(y + 2, gridTotalCells - 1)];
                    for (int index = start; index < end; index++)
                    {
                        BoidData other = boidDataSquenceArray[index];
                        float3 delta = boid.position - other.position;
                        float distSq = math.lengthsq(delta);

                        if (distSq < viewRangeSqr)
                        {
                            if (distSq > 0 && distSq < avoidanceRangeSqr)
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
                    }
                }
            }

            velocity = AvoidInsideBoundsOfCube(velocity, position, halfWorldSize, settings.viewRange, deltaTime);
            velocity = MatchVelocity(velocity, neighbor, settings.matchRate * deltaTime);
            velocity = UpdateCoherence(velocity, position, neighbor, settings.coherenceRate * deltaTime);
            velocity = AvoidOthers(velocity, neighbor, settings.avoidanceRate * deltaTime);


            float speedSq = math.lengthsq(velocity);
            if (speedSq > 0f)
            {
                float invLength = math.rsqrt(speedSq);
                float3 dir = velocity * invLength;
                velocity += dir * (settings.teams[boid.teamIndex].acceleration * deltaTime);
            }
            velocity *= 1.0f - 30.0f * settings.teams[boid.teamIndex].drag * deltaTime;
            BoidData next = boid;
            next.velocity = velocity;
            next.position = KeepInBounds(position + velocity * deltaTime, halfWorldSize);
            boidDataNextArray[i] = next;
        }
    }

    [BurstCompile]
    public struct SeqNeighborJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<BoidData> boids;
        [ReadOnly] public NativeArray<BoidData> boidDataSquenceArray;
        public NativeArray<BoidData> nextBoids;
        [ReadOnly] public float viewRange;
        [ReadOnly] public float viewRangeSqr;
        [ReadOnly] public float minDistSqr;
        [ReadOnly] public float deltaTime;
        [ReadOnly] public float matchRate;
        [ReadOnly] public float coherenceRate;
        [ReadOnly] public float avoidanceRate;
        [ReadOnly] public float3 tHalfWorldSize;
        [ReadOnly] public float tGridCellSize;
        [ReadOnly] public int gridMaxX, gridMaxY, tGridTotalCells;
        [ReadOnly] public NativeArray<float2> teamConfig;
        [ReadOnly] public NativeArray<int> nGridOffsets;


        public void Execute(int i)
        {
            BoidData boid = boids[i];
            float3 velocity = boid.velocity;
            float3 position = boid.position;

            NeighborResultData neighbor = new NeighborResultData();

            int boidx = Mathf.FloorToInt((boid.position.x + tHalfWorldSize.x) / tGridCellSize);
            int boidy = Mathf.FloorToInt((boid.position.y + tHalfWorldSize.y) / tGridCellSize);
            int boidz = Mathf.FloorToInt((boid.position.z + tHalfWorldSize.z) / tGridCellSize);

            var gridCell = (gridMaxY * gridMaxX * boidz) + (gridMaxX * boidy) + boidx;
            int zStep = gridMaxX * gridMaxY;

            int startZ = Math.Max(0, gridCell - zStep);
            for (int z = startZ; z <= gridCell + zStep; z += zStep)
            {
                int startY = Math.Max(1, z - gridMaxX);
                for (int y = startY; y <= z + gridMaxX; y += gridMaxX)
                {
                    int start = nGridOffsets[Math.Max(y + 1, 0)];
                    int end = nGridOffsets[Math.Min(y + 2, tGridTotalCells - 1)];
                    for (int index = start; index < end; index++)
                    {
                        BoidData other = boidDataSquenceArray[index];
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
                    }
                }
            }

            velocity = AvoidInsideBoundsOfCube(velocity, position, tHalfWorldSize, viewRange, deltaTime);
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
            next.position = KeepInBounds(position + velocity * deltaTime, tHalfWorldSize);
            nextBoids[i] = next;
        }
    }


    #region  CellFuncion

    static int GridID(BoidData boid)
    {
        int boidx = Mathf.CeilToInt((boid.position.x + halfWorldSize.x) / gridCellSize);
        int boidy = Mathf.CeilToInt((boid.position.y + halfWorldSize.y) / gridCellSize);
        int boidz = Mathf.CeilToInt((boid.position.z + halfWorldSize.z) / gridCellSize);

        var cell = (gridMaxY * gridMaxX * boidz) + (gridMaxX * boidy) + boidx;
        //Debug.Log($"pos  {boid.position} => {cell} boidx {boidx} boidy {boidy} boidz {boidz}");
        return cell;
    }

    static int3 GetGridCellLoc(BoidData boid)
    {
        int boidx = Mathf.CeilToInt((boid.position.x + halfWorldSize.x) / gridCellSize);
        int boidy = Mathf.CeilToInt((boid.position.y + halfWorldSize.y) / gridCellSize);
        int boidz = Mathf.CeilToInt((boid.position.z + halfWorldSize.z) / gridCellSize);

        return new int3(boidx, boidy, boidz);
    }

    static int GetGridIDCellIndex(int3 index)
    {
        return (gridMaxY * gridMaxX * index.z) + (gridMaxX * index.y) + index.x;
    }

    void GridOffsetInit()
    {
        for (int i = 0; i < gridTotalCells; i++)
        {
            gridOffsets[i] = 0;
        }
    }

    //figure out each boid and set (cellID, cellOffset), gridOffsets store the boids count for the each cell
    void CaclAllGridAndOffset()
    {
        for (int i = 0; i < settings.boidCount; i++)
        {
            int cell = GridID(boidDataArray[i]);
            grids[i].x = cell;
            grids[i].y = gridOffsets[cell];
            gridOffsets[cell]++;
        }
    }
    // figure out the global offfset for squence cell 
    void UpdateGridOffsets()
    {
        var running = 0;
        for (int i = 1; i < gridTotalCells; i++)
        {
            var count = gridOffsets[i];
            gridOffsets[i] = running;
            running += count;
        }
    }

    void BuildSequencenBoids()
    {
        for (int i = 0; i < settings.boidCount; i++)
        {
            int gridID = grids[i].x;
            int cellOffset = grids[i].y;
            int index = gridOffsets[gridID] + cellOffset;
            boidDataSquenceArray[index] = boidDataArray[i];
        }
    }

    void UpdateSquenceBoids()
    {
        GridOffsetInit();
        CaclAllGridAndOffset();
        UpdateGridOffsets();
        BuildSequencenBoids();
    }
    #endregion
  

    protected override void OnCleanup()
    {
        boidDataSquenceArray.Dispose();
        tGridOffsets.Dispose();
        gridOffsets = null;
        grids = null;
        base.OnCleanup();
    }
}
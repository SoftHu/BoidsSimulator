using UnityEngine;
using System.Runtime.InteropServices;
using System;
using Unity.Mathematics;
[StructLayout(LayoutKind.Sequential)]
public struct BoidData
{
    public int teamIndex;
    public float3 position;
    public float3 velocity;
    public int padding;
}

[StructLayout(LayoutKind.Sequential)]
public struct NeighborResultData
{
    public float3 accumulatedSameTeamPosition;
    public float3 accumulatedSameTeamVelocity;
    public float3 allTeamStep;
    public int sameTeamCount;
    //padding
    public int allTeamCount;
}

public struct Neighbor
{
    public Vector3 accumulatedSameTeamPosition;
    public Vector3 accumulatedSameTeamVelocity;
    public Vector3 allTeamStep;
    public int sameTeamCount;
    public int allTeamCount;
}

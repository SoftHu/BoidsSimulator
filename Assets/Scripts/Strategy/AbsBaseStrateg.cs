using UnityEngine;
using Unity.Mathematics;
using System.Collections;
using System.Runtime.CompilerServices;

public abstract class AbsBaseStrateg : IBoidsStrategy
{
    protected BoidsSettings settings;
    protected float viewRangeSqr;
    protected float avoidanceRangeSqr;
    protected static Vector3 halfWorldSize;
    protected int MaxInstancesPerBatch = 1023;

    public abstract BoidsStrategy BoidsStrategy { get; }

    void IBoidsStrategy.Initialize(BoidsContext context)
    {
        Init(context);
    }

    void IBoidsStrategy.Update(float deltaTime)
    {
        Update(deltaTime);
    }

    IEnumerator IBoidsStrategy.CleanupCoroutine()
    {
        yield return CleanupCoroutine();
    }

    void Init(BoidsContext context)
    {
        settings = context._settings;
        halfWorldSize = settings.worldSize * 0.5f;
        viewRangeSqr = settings.viewRange * settings.viewRange;
        avoidanceRangeSqr = settings.avoidanceRange * settings.avoidanceRange;
        OnInit(context);
    }

    void Update(float deltaTime)
    {
        OnUpdate(deltaTime);
        OnApply();
    }

    IEnumerator CleanupCoroutine()
    {
        yield return OnCleanupCoroutine();
    }

    public void Cleanup()
    {
        OnCleanup();
    }

    protected virtual void OnInit(BoidsContext context) { }
    protected virtual void OnUpdate(float deltaTime) { }
    protected virtual void OnApply() { }
    protected virtual IEnumerator OnCleanupCoroutine() { yield return null; }
    protected virtual void OnCleanup() { }


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float3 KeepInBounds(float3 position, float3 halfWorldSize)
    {
        float x = Mathf.Clamp(position.x, -halfWorldSize.x, halfWorldSize.x);
        float y = Mathf.Clamp(position.y, -halfWorldSize.y, halfWorldSize.y);
        float z = Mathf.Clamp(position.z, -halfWorldSize.z, halfWorldSize.z);

        return new float3(x, y, z);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float3 UpdateCoherence(float3 velocity, float3 position, NeighborResultData neighbor, float coherenceRate)
    {
        if (neighbor.sameTeamCount > 0)
        {
            float3 centerOfMass = neighbor.accumulatedSameTeamPosition / neighbor.sameTeamCount;
            return velocity + (centerOfMass - position) * coherenceRate;
        }
        return velocity;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float3 AvoidOthers(float3 velocity, NeighborResultData neighbor, float avoidanceRate)
    {
        return velocity + neighbor.allTeamStep * avoidanceRate;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float3 MatchVelocity(float3 velocity, NeighborResultData neighbor, float matchRate)
    {
        if (neighbor.sameTeamCount > 0)
        {
            float3 averageVelocity = neighbor.accumulatedSameTeamVelocity / neighbor.sameTeamCount;
            return velocity + (averageVelocity - velocity) * matchRate;
        }
        return velocity;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float3 AvoidInsideBoundsOfCube(float3 velocity, float3 position, float3 halfCubeSize, float avoidRange, float dt)
    {
        float3 absPos = new float3(Mathf.Abs(position.x), Mathf.Abs(position.y), Mathf.Abs(position.z));
        float3 avoidForce = math.max(absPos - halfCubeSize + new float3(avoidRange), float3.zero);
        avoidForce.x *= Mathf.Sign(position.x);
        avoidForce.y *= Mathf.Sign(position.y);
        avoidForce.z *= Mathf.Sign(position.z);
        return velocity - avoidForce * 5f * dt;
    }
}
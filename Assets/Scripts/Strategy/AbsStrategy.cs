using UnityEngine;
using Unity.Collections;
using Unity.Mathematics;
using Random = UnityEngine.Random;
using System.Collections;
using System.Collections.Generic;

public abstract class AbsStrategy : AbsBaseStrateg
{
    protected NativeArray<BoidData> boidDataArray;
    protected NativeArray<BoidData> boidDataNextArray;
    protected NativeArray<float2> teamConfigArray;

    protected Mesh boidMesh;
    protected Material boidMaterial;
    protected MaterialPropertyBlock _materialProperties;
    protected List<Boid> boids = new();

    public abstract bool MonoBoids { get; }
    public abstract bool DefaultPrefab { get; }

    void SpawnBoids(bool withMono)
    {
        for (int i = 0; i < settings.boidCount; i++)
        {
            // Random position within world bounds
            Vector3 randomPos = new Vector3(
                Random.Range(-halfWorldSize.x, halfWorldSize.x),
                Random.Range(-halfWorldSize.y, halfWorldSize.y),
                Random.Range(-halfWorldSize.z, halfWorldSize.z)
            );

            // Random initial velocity
            Vector3 randomVel = Random.insideUnitSphere * 5f;

            // Assign random team
            int teamIndex = Random.Range(0, settings.teams.Length);

            // Fill data
            BoidData boidData = new BoidData
            {
                teamIndex = teamIndex,
                position = new float3(randomPos),
                velocity = new float3(randomVel)
            };
            boidDataArray[i] = boidData;

            if (withMono)
            {
                GameObject boidGO = UnityEngine.Object.Instantiate(settings.boidPrefab);
                Boid boid = boidGO.GetComponent<Boid>() ?? boidGO.AddComponent<Boid>();
                boid.Initialize(randomPos, randomVel, teamIndex);
                boids.Add(boid);

                // Set visual color based on team
                Renderer renderer = boidGO.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.material.color = settings.teams[teamIndex].color;
                }
            }
        }
    }


    protected override void OnInit(BoidsContext context)
    {
        base.OnInit(context);
        InitMeshAndMaterail();
        InitNativeArray();
        SpawnBoids(MonoBoids);
    }
    protected override void OnCleanup()
    {
        if (boidDataArray.IsCreated)
            boidDataArray.Dispose();

        if (boidDataNextArray.IsCreated)
            boidDataNextArray.Dispose();

        if (teamConfigArray.IsCreated)
            teamConfigArray.Dispose();

        _materialProperties = null;

    }
    protected override IEnumerator OnCleanupCoroutine()
    {
        if (MonoBoids)
        {
            Debug.Log($" Mono CleanUp Begin");
            var allBoids = GameObject.FindObjectsOfType<Boid>();
            foreach (var b in allBoids)
            {
                if (b != null)
                    Object.Destroy(b.gameObject);
            }
            boids.Clear();
            yield return null;
            yield return null;
            yield return new WaitUntil(() => GameObject.FindObjectsOfType<Boid>().Length == 0);
            Debug.Log($" Mono CleanUp End");
        }

        yield return base.OnCleanupCoroutine();
    }

    void InitMeshAndMaterail()
    {
        var srcPrefab = settings.boidShaderPrefab;
        if (DefaultPrefab)
            srcPrefab = settings.boidPrefab;
        MeshFilter mf = srcPrefab.GetComponent<MeshFilter>();
        if (mf != null)
            boidMesh = mf.sharedMesh;
        else
            Debug.LogWarning("boidPrefab 没有 MeshFilter！");

        Renderer renderer = srcPrefab.GetComponent<Renderer>();
        if (renderer != null)
        {
            boidMaterial = renderer.sharedMaterial;
            boidMaterial.enableInstancing = true;
        }
        else
            Debug.LogWarning("boidPrefab 没有 Renderer 或 Material！");

        if (_materialProperties == null)
            _materialProperties = new MaterialPropertyBlock();

    }

    void InitNativeArray()
    {
        boidDataArray = new NativeArray<BoidData>(settings.boidCount, Allocator.Persistent, NativeArrayOptions.ClearMemory);
        boidDataNextArray = new NativeArray<BoidData>(settings.boidCount, Allocator.Persistent, NativeArrayOptions.ClearMemory);
        teamConfigArray = new NativeArray<float2>(settings.teams.Length, Allocator.Persistent, NativeArrayOptions.ClearMemory);
        for (int i = 0; i < settings.teams.Length; i++)
            teamConfigArray[i] = new float2(settings.teams[i].acceleration, settings.teams[i].drag);
    }
}
using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using Unity.Collections;
using Unity.Mathematics;

public enum BoidsStrategy
{
    Default = 0,
    DOTS,
    SeqDOTS,
    ComputeShader,
}

public enum DTOSTag
{
    DOTSMono = 0,
    DOTSSlowRender,
    DOTSFastRender,
}

[System.Serializable]
public class Team
{
    public float acceleration = 10f;
    public float drag = 0.1f;
    public Color color = Color.white;
}

public class BoidsSettings
{
    public DTOSTag dtosTag;
    public GameObject boidPrefab;
    public GameObject boidShaderPrefab;
    public int boidCount = 100;
    public float matchRate = 1f;
    public float coherenceRate = 1f;
    public float avoidanceRate = 5f;
    public float avoidanceRange = 2f;
    public float viewRange = 10f;
    public Vector3 worldSize = new Vector3(50, 50, 50);
    public Team[] teams;
}

public class BoidSimulator : MonoBehaviour
{

    [Header("Boid Prefab")]
    public GameObject boidPrefab;

    [Header("Boid Shader Prefab")]
    public GameObject boidShaderPrefab;

    [Header("Boids Strategy")]
    public BoidsStrategy boidsStrategy;

    [Header("DTOSTag, Only Work On DTOS Mode")]
    private DTOSTag dtosTag;


    [Header("Simulation Parameters")]
    public int boidCount = 100;
    public float matchRate = 1f;
    public float coherenceRate = 1f;
    public float avoidanceRate = 5f;
    public float avoidanceRange = 2f;
    public float viewRange = 10f;
    public Vector3 worldSize = new Vector3(50, 50, 50);

    [Header("Teams")]
    public Team[] teams = new Team[] {
        new Team { acceleration = 10f, drag = 0.1f, color = Color.red },
        new Team { acceleration = 12f, drag = 0.15f, color = Color.blue }
    };


    private static BoidsContext boidsContext;
    private BoidsStrategy lastBoidsStrategy;

    void Start()
    {
        Init();
    }

    void Init()
    {
        BoidsSettings boidsSettings = new BoidsSettings();
        boidsSettings.dtosTag = dtosTag;
        boidsSettings.boidPrefab = boidPrefab;
        boidsSettings.boidShaderPrefab = boidShaderPrefab;
        boidsSettings.boidCount = boidCount;
        boidsSettings.matchRate = matchRate;
        boidsSettings.coherenceRate = coherenceRate;
        boidsSettings.avoidanceRate = avoidanceRate;
        boidsSettings.avoidanceRange = avoidanceRange;
        boidsSettings.viewRange = viewRange;
        boidsSettings.worldSize = worldSize;
        boidsSettings.teams = teams;
        boidsContext = new BoidsContext(boidsSettings);
        StartCoroutine(boidsContext.SetStrategy(boidsStrategy));
        lastBoidsStrategy = boidsStrategy;
    }

    void Update()
    {
        if (lastBoidsStrategy != boidsStrategy)
        {
            StartCoroutine(boidsContext.SetStrategy(boidsStrategy));
            lastBoidsStrategy = boidsStrategy;
        }
        boidsContext.Update(Time.deltaTime);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(Vector3.zero, worldSize);
    }

    void OnDisable()
    {
        boidsContext.Cleanup();
    }
}
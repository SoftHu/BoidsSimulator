using UnityEngine;
using System.Collections.Generic;
using Unity.VisualScripting;
using System.Collections;


public class DefaultStrategy : IBoidsStrategy
{
    private BoidsSettings settings;
    private Vector3 halfWorldSize;
    private List<Boid> boids = new();
    private BoidsContext context;
    public BoidsStrategy BoidsStrategy => BoidsStrategy.Default;

    void SpawnBoids()
    {
        for (int i = 0; i < settings.boidCount; i++)
        {
            GameObject boidGO = Object.Instantiate(settings.boidPrefab);
            Boid boid = boidGO.GetComponent<Boid>();

            if (boid == null)
            {
                boid = boidGO.AddComponent<Boid>();
            }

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

    void UpdateBoid(Boid boid, float deltaTime)
    {
        Vector3 velocity = boid.velocity;
        Vector3 position = boid.transform.position;
        Team team = settings.teams[boid.teamIndex];

        // Find neighbors
        Neighbor neighbor = FindNeighbors(boid, settings.viewRange, settings.avoidanceRange);

        // Apply behaviors
        velocity = AvoidInsideBoundsOfCube(velocity, position, halfWorldSize, settings.viewRange, deltaTime);
        velocity = MatchVelocity(velocity, neighbor, settings.matchRate * deltaTime);
        velocity = UpdateCoherence(velocity, position, neighbor, settings.coherenceRate * deltaTime);
        velocity = AvoidOthers(velocity, neighbor, settings.avoidanceRate * deltaTime);

        // Apply acceleration and drag
        if (velocity.magnitude > 0)
        {
            velocity += velocity.normalized * (team.acceleration * deltaTime);
        }
        velocity *= 1.0f - 30.0f * team.drag * deltaTime;

        // Store calculated values
        boid.nextVelocity = velocity;
        boid.nextPosition = position + velocity * deltaTime;
    }

    Neighbor FindNeighbors(Boid sourceBoid, float radius, float minDist)
    {
        Vector3 myPosition = sourceBoid.transform.position;
        int myTeam = sourceBoid.teamIndex;

        Neighbor neighbor = new Neighbor();

        foreach (Boid otherBoid in boids)
        {
            if (otherBoid == sourceBoid) continue;

            Vector3 neighborPosition = otherBoid.transform.position;
            int neighborTeam = otherBoid.teamIndex;
            float distance = Vector3.Distance(neighborPosition, myPosition);

            if (distance < radius)
            {
                neighbor.allTeamCount++;

                Vector3 delta = myPosition - neighborPosition;
                float deltaLength = delta.magnitude;

                if (deltaLength > 0 && deltaLength < minDist)
                {
                    neighbor.allTeamStep += delta / deltaLength;
                }

                if (myTeam == neighborTeam)
                {
                    neighbor.accumulatedSameTeamPosition += neighborPosition;
                    neighbor.accumulatedSameTeamVelocity += otherBoid.velocity;
                    neighbor.sameTeamCount++;
                }
            }
        }

        return neighbor;
    }

    Vector3 UpdateCoherence(Vector3 velocity, Vector3 position, Neighbor neighbor, float coherenceRate)
    {
        if (neighbor.sameTeamCount > 0)
        {
            Vector3 centerOfMass = neighbor.accumulatedSameTeamPosition / neighbor.sameTeamCount;
            return velocity + (centerOfMass - position) * coherenceRate;
        }
        return velocity;
    }

    Vector3 AvoidOthers(Vector3 velocity, Neighbor neighbor, float avoidanceRate)
    {
        return velocity + neighbor.allTeamStep * avoidanceRate;
    }

    Vector3 MatchVelocity(Vector3 velocity, Neighbor neighbor, float matchRate)
    {
        if (neighbor.sameTeamCount > 0)
        {
            Vector3 averageVelocity = neighbor.accumulatedSameTeamVelocity / neighbor.sameTeamCount;
            return velocity + (averageVelocity - velocity) * matchRate;
        }
        return velocity;
    }

    Vector3 AvoidInsideBoundsOfCube(Vector3 velocity, Vector3 position, Vector3 halfCubeSize, float avoidRange, float dt)
    {
        Vector3 absPos = new Vector3(Mathf.Abs(position.x), Mathf.Abs(position.y), Mathf.Abs(position.z));
        Vector3 avoidForce = Vector3.Max(absPos - halfCubeSize + Vector3.one * avoidRange, Vector3.zero);
        avoidForce.x *= Mathf.Sign(position.x);
        avoidForce.y *= Mathf.Sign(position.y);
        avoidForce.z *= Mathf.Sign(position.z);
        return velocity - avoidForce * 5f * dt;
    }

    void IBoidsStrategy.Initialize(BoidsContext context)
    {
        settings = context._settings;
        halfWorldSize = settings.worldSize * 0.5f;
        SpawnBoids();
    }

    void IBoidsStrategy.Update(float deltaTime)
    {
        // Calculate new velocities for all boids
        foreach (Boid boid in boids)
        {
            UpdateBoid(boid, deltaTime);
        }

        // Apply the calculated velocities and positions
        foreach (Boid boid in boids)
        {
            boid.ApplyCalculatedValues();
        }
    }

    IEnumerator IBoidsStrategy.CleanupCoroutine()
    {
        Debug.Log($" Defaut CleanUp Begin");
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
        Debug.Log($" Defaut CleanUp End");
    }

    public void Cleanup()
    {
        
    }
}
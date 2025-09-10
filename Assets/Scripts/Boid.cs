using Unity.Mathematics;
using UnityEngine;

public class Boid : MonoBehaviour
{
    public Vector3 velocity;
    public int teamIndex;

    [HideInInspector]
    public Vector3 nextVelocity;
    [HideInInspector]
    public Vector3 nextPosition;

    public void Initialize(Vector3 position, Vector3 initialVelocity, int team)
    {
        transform.position = position;
        velocity = initialVelocity;
        teamIndex = team;
    }


    public void ApplyCalculatedValues()
    {
        velocity = nextVelocity;
        transform.position = nextPosition;

        // Orient the boid to face its velocity direction
        if (velocity.magnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(velocity.normalized);
        }
    }

    public void nApplyCalculatedValues(float3 nextVelocity, float3 nextPosition)
    {
        velocity = nextVelocity;
        transform.position = nextPosition;

        // Orient the boid to face its velocity direction
        if (velocity.magnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(velocity.normalized);
        }
    }
}
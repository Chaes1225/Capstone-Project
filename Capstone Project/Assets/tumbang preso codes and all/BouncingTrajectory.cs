using System.Collections.Generic;
using UnityEngine;

public class BouncingTrajectory : MonoBehaviour
{
    public LineRenderer lineRenderer;
    public int maxSteps = 100;          // Dami ng tuldok ng linya
    public float timeStep = 0.05f;      // Mas maliit = mas pino ang banggaan
    public LayerMask obstacleLayer;     // Talbogan layer (cylinder, lupa, etc.)

    [Range(0f, 1f)]
    public float bounciness = 0.8f;     // Tugma dapat sa Physic Material

    // startPos = simula ng tsinelas
    // startVelocity = bilis at direksyon
    // extraAcceleration = wind (windForce / mass)
    public void DrawBouncingTrajectory(Vector3 startPos, Vector3 startVelocity, Vector3 extraAcceleration)
    {
        List<Vector3> points = new List<Vector3>();
        points.Add(startPos);

        Vector3 currentPos = startPos;
        Vector3 currentVelocity = startVelocity;

        for (int i = 0; i < maxSteps; i++)
        {
            currentVelocity += (Physics.gravity + extraAcceleration) * timeStep;
            Vector3 nextPos = currentPos + currentVelocity * timeStep;

            if (Physics.Linecast(currentPos, nextPos, out RaycastHit hit, obstacleLayer))
            {
                points.Add(hit.point);
                currentVelocity = Vector3.Reflect(currentVelocity, hit.normal) * bounciness;
                currentPos = hit.point + hit.normal * 0.01f;
            }
            else
            {
                points.Add(nextPos);
                currentPos = nextPos;
            }
        }

        lineRenderer.positionCount = points.Count;
        lineRenderer.SetPositions(points.ToArray());
    }
}
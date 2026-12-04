using System.Collections.Generic;
using UnityEngine;

// Ang linyang preview ng hagis. Tumatalbog lang ito sa mga bagay na nasa layer na "Harang" (gulong, ball).
public class BouncingTrajectory : MonoBehaviour
{
    public LineRenderer lineRenderer;
    public int maxSteps = 100;          // Dami ng tuldok ng linya
    public float timeStep = 0.05f;      // Mas maliit = mas pino ang pag-check ng banggaan

    [Header("Ano ang tatalbugan")]
    [Tooltip("Pangalan ng layer kung saan LANG gagana ang bounce.")]
    public string bounceLayerName = "Harang";

    [Tooltip("Naka-check = hihinto ang linya sa ibang solid colliders (gaya ng lapag), pero sa 'Harang' lang tatalbog.")]
    public bool bounceOnEverything = true;

    [Tooltip("Mga layer na hindi tatamaan ng linya.")]
    public LayerMask ignoreLayers;

    [Tooltip("Gagamitin lang kapag HINDI naka-check ang Bounce On Everything.")]
    public LayerMask obstacleLayer;

    [Range(0f, 1f)]
    public float bounciness = 0.8f;     // Dapat tugma sa Physic Material ng tsinelas

    [Tooltip("Hindi tatalbugan ang mga collider sa ilalim nito (ang player at ang hawak na tsinelas). Kusang hinahanap kung blangko.")]
    public Transform ignoreRoot;

    private RaycastHit[] hitBuffer = new RaycastHit[16];
    private int harangLayer = -1;

    void Awake()
    {
        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();

        harangLayer = LayerMask.NameToLayer(bounceLayerName);

        if (ignoreRoot == null)
        {
            PlayerThrow pt = FindObjectOfType<PlayerThrow>();
            if (pt != null) ignoreRoot = pt.transform;
        }
    }

    // startPos = simula ng tsinelas
    // startVelocity = bilis at direksyon
    // extraAcceleration = wind (windForce / mass). Zero kung ayaw isama ang hangin sa preview
    public void DrawBouncingTrajectory(Vector3 startPos, Vector3 startVelocity, Vector3 extraAcceleration)
    {
        if (lineRenderer == null) return;

        if (harangLayer == -1)
            harangLayer = LayerMask.NameToLayer(bounceLayerName);

        List<Vector3> points = new List<Vector3>();
        points.Add(startPos);

        Vector3 currentPos = startPos;
        Vector3 currentVelocity = startVelocity;

        int mask = bounceOnEverything ? ~ignoreLayers.value : obstacleLayer.value;
        if (harangLayer != -1)
            mask |= (1 << harangLayer); // Siguradong kasama lagi ang 'Harang'

        for (int i = 0; i < maxSteps; i++)
        {
            currentVelocity += (Physics.gravity + extraAcceleration) * timeStep;
            Vector3 nextPos = currentPos + currentVelocity * timeStep;

            Vector3 segment = nextPos - currentPos;
            float distance = segment.magnitude;

            RaycastHit hit;
            if (distance > 0.0001f && TryFindHit(currentPos, segment / distance, distance, mask, out hit))
            {
                points.Add(hit.point);

                // Gagana LANG ang bounce kapag nasa layer na "Harang" ang tinamaan
                if (harangLayer != -1 && hit.collider.gameObject.layer == harangLayer)
                {
                    currentVelocity = Vector3.Reflect(currentVelocity, hit.normal) * bounciness;
                    currentPos = hit.point + hit.normal * 0.01f;
                }
                else
                {
                    // Kapag tumama sa lapag o ibang object na hindi "Harang", ihinto na ang linya
                    break;
                }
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

    // Hinahanap ang pinakamalapit na tinamaan, hindi kasama ang player at mga trigger
    bool TryFindHit(Vector3 origin, Vector3 direction, float distance, int mask, out RaycastHit best)
    {
        best = default(RaycastHit);

        int count = Physics.RaycastNonAlloc(origin, direction, hitBuffer, distance, mask, QueryTriggerInteraction.Ignore);

        float bestDistance = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit h = hitBuffer[i];

            if (ignoreRoot != null && (h.collider.transform == ignoreRoot || h.collider.transform.IsChildOf(ignoreRoot)))
                continue;

            if (h.distance < bestDistance)
            {
                bestDistance = h.distance;
                best = h;
                found = true;
            }
        }

        return found;
    }
}
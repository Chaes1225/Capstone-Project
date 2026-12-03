using UnityEngine;

public class MenuCameraPath : MonoBehaviour
{
    public Transform[] waypoints;
    public float moveSpeed = 2f;
    public float rotateSpeed = 1f;
    int index = 0;

    void Update()
    {
        if (waypoints.Length == 0) return;

        Transform target = waypoints[index];
        transform.position = Vector3.MoveTowards(transform.position, target.position, moveSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, target.rotation, rotateSpeed * Time.deltaTime);

        if (Vector3.Distance(transform.position, target.position) < 0.1f)
            index = (index + 1) % waypoints.Length;
    }
}
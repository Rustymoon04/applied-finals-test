using UnityEngine;

public class PlayerCameraFollow : MonoBehaviour
{
    [Header("Camera Settings")]
    public Vector3 offset = new Vector3(0, 2, -15);
    public float smoothSpeed = 0.125f;

    [Header("Follow Options")]
    public bool followX = true;
    public bool followY = true;
    public bool followZ = false;

    private Vector3 playerPosition;
    private bool hasTarget = false;

    // Called by the game manager to set player position
    public void SetPlayerPosition(Vector3 position)
    {
        playerPosition = position;
        hasTarget = true;
    }

    void LateUpdate()
    {
        if (!hasTarget) return;

        // Desired camera position relative to player
        Vector3 desiredPosition = playerPosition + offset;

        // Only follow on specified axes
        Vector3 targetPosition = transform.position;
        if (followX) targetPosition.x = desiredPosition.x;
        if (followY) targetPosition.y = desiredPosition.y;
        if (followZ) targetPosition.z = desiredPosition.z;

        // Smoothly move camera
        transform.position = Vector3.Lerp(transform.position, targetPosition, smoothSpeed);
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles hull movement only.
/// Turret / gun aiming is handled entirely by TankAutoAim.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed     = 10f;
    public float rotationSpeed = 90f;
    public float acceleration  = 8f;

    private Rigidbody _rb;
    private float     _currentSpeed;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.constraints = RigidbodyConstraints.FreezeRotationX
                        | RigidbodyConstraints.FreezeRotationZ;
    }

    void FixedUpdate()
    {
        float move   = (Keyboard.current.wKey.isPressed ? 1f : 0f)
                     - (Keyboard.current.sKey.isPressed ? 1f : 0f);
        float rotate = (Keyboard.current.dKey.isPressed ? 1f : 0f)
                     - (Keyboard.current.aKey.isPressed ? 1f : 0f);

        _currentSpeed = Mathf.MoveTowards(
            _currentSpeed, move * moveSpeed, acceleration * Time.fixedDeltaTime);

        Vector3 vel = transform.forward * _currentSpeed;
        vel.y = _rb.linearVelocity.y;
        _rb.linearVelocity = vel;

        float rotDelta = rotate * rotationSpeed * Time.fixedDeltaTime;
        _rb.MoveRotation(_rb.rotation * Quaternion.Euler(0f, rotDelta, 0f));
    }
}

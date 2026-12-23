using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class TrayController : MonoBehaviour
{
    [SerializeField] float maxTilt = 14f;
    [SerializeField] float tiltSpeed = 70f;

    Rigidbody trayBody;
    Quaternion neutralRotation;
    Vector2 input;
    [SerializeField] float deadZonePixels = 35f;
    [SerializeField] float fullTiltPixels = 180f; Vector2 dragStart;
    bool isDragging;
    public Vector2 LastTiltDirection { get; private set; } = Vector2.right;

    void Awake()
    {
        trayBody = GetComponent<Rigidbody>();
        neutralRotation = trayBody.rotation;
    }

    void Update()
    {
        input = ReadInput();

        if (input.sqrMagnitude == 0f)
            return;

        // 斜め入力でも、跳ね上げる向きは前後左右のどれかにする。
        if (Mathf.Abs(input.x) >= Mathf.Abs(input.y))
            LastTiltDirection = new Vector2(Mathf.Sign(input.x), 0f);
        else
            LastTiltDirection = new Vector2(0f, Mathf.Sign(input.y));
    }

    void FixedUpdate()
    {
        Quaternion tilt = Quaternion.Euler(
            input.y * maxTilt,
            0f,
            -input.x * maxTilt
        );

        Quaternion target = neutralRotation * tilt;
        Quaternion next = Quaternion.RotateTowards(
            trayBody.rotation,
            target,
            tiltSpeed * Time.fixedDeltaTime
        );

        trayBody.MoveRotation(next);
    }

    Vector2 ReadInput()
    {
        Vector2 mousePosition = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return Vector2.zero;

        mousePosition = mouse.position.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
    mousePosition = Input.mousePosition;
#else
    return Vector2.zero;
#endif

        if (mousePosition.x < 0f || mousePosition.x > Screen.width ||
            mousePosition.y < 0f || mousePosition.y > Screen.height)
            return Vector2.zero;

        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector2 offset = mousePosition - center;
        float distance = offset.magnitude;

        if (distance <= deadZonePixels)
            return Vector2.zero;

        float amount = Mathf.InverseLerp(deadZonePixels, fullTiltPixels, distance);
        return offset.normalized * amount;
    }
}
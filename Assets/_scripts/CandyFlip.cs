using UnityEngine;

public class CandyFlip : MonoBehaviour
{
    [SerializeField] TrayController tray;
    [SerializeField] BoxCollider trayBase;

    [SerializeField, Min(0f)] float rollStartSpeed = 1.6f;
    [SerializeField, Min(0f)] float rollStrength = 2.2f;
    [SerializeField, Min(0f)] float rollAcceleration = 32f;

    Rigidbody candyBody;
    bool touchingTray;

    public bool IsTouchingTray => touchingTray;

    void Awake()
    {
        candyBody = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        if (!touchingTray || tray == null)
            return;

        Vector3 trayUp = tray.transform.up;

        // トレーに沿った速度だけを使う。着地時の下向きの速度は除く。
        Vector3 slideVelocity = Vector3.ProjectOnPlane(
            candyBody.linearVelocity, trayUp
        );

        float speed = slideVelocity.magnitude;
        if (speed < rollStartSpeed || speed < 0.001f)
            return;

        Vector3 rollAxis = Vector3.Cross(trayUp, slideVelocity).normalized;
        float currentSpin = Vector3.Dot(candyBody.angularVelocity, rollAxis);
        float targetSpin = Mathf.Min(speed * rollStrength, candyBody.maxAngularVelocity);

        // 進行方向へ転がる分だけ補助する。すでに勢いがあればそのまま。
        if (currentSpin >= targetSpin)
            return;

        float addedSpin = Mathf.Min(
            targetSpin - currentSpin,
            rollAcceleration * Time.fixedDeltaTime
        );

        candyBody.angularVelocity += rollAxis * addedSpin;
    }

    void OnCollisionEnter(Collision collision)
    {
        CheckTrayContact(collision);
    }

    void OnCollisionStay(Collision collision)
    {
        CheckTrayContact(collision);
    }

    void OnCollisionExit(Collision collision)
    {
        if (collision.collider == trayBase)
            touchingTray = false;
    }

    void CheckTrayContact(Collision collision)
    {
        if (collision.collider != trayBase)
            return;

        touchingTray = false;

        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;

            if (Vector3.Dot(normal, trayBase.transform.up) > 0.7f)
            {
                touchingTray = true;
                break;
            }
        }
    }
}
using UnityEngine;

public class CandyCoating : MonoBehaviour
{
    [SerializeField] TrayController tray;
    [SerializeField] Transform chocolatePool;
    [SerializeField] Renderer[] faces = new Renderer[6];

    [SerializeField] float coatingRadius = 0.65f;
    [SerializeField] float secondsPerFace = 0.85f;
    [SerializeField] Color chocolateColor = new Color(0.30f, 0.12f, 0.06f);

    readonly Vector3[] faceNormals =
    {
        Vector3.right, Vector3.left,
        Vector3.up, Vector3.down,
        Vector3.forward, Vector3.back
    };

    readonly float[] progress = new float[6];
    readonly Material[] faceMaterials = new Material[6];
    readonly Color[] initialColors = new Color[6];

    CandyFlip candyFlip;
    int completedFaces;
    public int CompletedFaces => completedFaces;

    public void ResetCoating()
    {
        completedFaces = 0;

        for (int i = 0; i < progress.Length; i++)
        {
            progress[i] = 0f;

            if (faceMaterials[i] != null)
                faceMaterials[i].color = initialColors[i];
        }
    }

    void Start()
    {
        candyFlip = GetComponent<CandyFlip>();

        if (tray == null || chocolatePool == null ||
            candyFlip == null || faces.Length != 6)
        {
            Debug.LogError("CandyCoatingの参照を確認してください。", this);
            enabled = false;
            return;
        }

        for (int i = 0; i < faces.Length; i++)
        {
            if (faces[i] == null)
            {
                Debug.LogError($"FacesのElement {i}が未設定です。", this);
                enabled = false;
                return;
            }

            // この面専用のマテリアルにする。
            faceMaterials[i] = faces[i].material;
            initialColors[i] = faceMaterials[i].color;
        }
    }

    void FixedUpdate()
    {
        if (!candyFlip.IsTouchingTray)
            return;

        Vector3 candyPosition = tray.transform.InverseTransformPoint(transform.position);
        Vector3 poolPosition = tray.transform.InverseTransformPoint(chocolatePool.position);
        Vector2 offset = new Vector2(
            candyPosition.x - poolPosition.x,
            candyPosition.z - poolPosition.z
        );

        if (offset.sqrMagnitude > coatingRadius * coatingRadius)
            return;

        int bottomFace = FindBottomFace();
        if (bottomFace < 0 || progress[bottomFace] >= 1f)
            return;

        progress[bottomFace] = Mathf.Clamp01(
            progress[bottomFace] + Time.fixedDeltaTime / Mathf.Max(0.01f, secondsPerFace)
        );

        faceMaterials[bottomFace].color = Color.Lerp(
            initialColors[bottomFace], chocolateColor, progress[bottomFace]
        );

        if (progress[bottomFace] >= 1f)
        {
            completedFaces++;
            Debug.Log($"コーティング完了：{completedFaces} / 6面", this);
        }
    }

    int FindBottomFace()
    {
        Vector3 trayDown = -tray.transform.up;
        float bestAlignment = 0.94f;
        int bottomFace = -1;

        for (int i = 0; i < faceNormals.Length; i++)
        {
            Vector3 worldNormal = transform.TransformDirection(faceNormals[i]);
            float alignment = Vector3.Dot(worldNormal, trayDown);

            if (alignment > bestAlignment)
            {
                bestAlignment = alignment;
                bottomFace = i;
            }
        }

        return bottomFace;
    }

    void OnDestroy()
    {
        foreach (Material material in faceMaterials)
        {
            if (material != null)
                Destroy(material);
        }
    }
}
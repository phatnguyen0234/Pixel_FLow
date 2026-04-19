using UnityEngine;

public enum PixelFlowQueueLaneSide
{
    Left = 0,
    Right = 1
}

public class PixelFlowPigPreviewItem : MonoBehaviour
{
    private const float BaseScale = 0.62f;

    [SerializeField] private MeshRenderer bodyRenderer;
    [SerializeField] private TextMesh ammoLabel;
    [SerializeField] private Collider tapCollider;

    public PixelFlowQueueLaneSide LaneSide { get; private set; }
    public int RowIndex { get; private set; }
    public bool IsFrontRow => RowIndex == 0;

    private void Awake()
    {
        EnsureVisuals();
    }

    public void Setup(PigSpawnData data, PixelFlowQueueLaneSide laneSide, int rowIndex)
    {
        EnsureVisuals();

        LaneSide = laneSide;
        RowIndex = rowIndex;

        Shader transparentShader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
        if (bodyRenderer.material == null || bodyRenderer.material.shader != transparentShader)
        {
            bodyRenderer.material = new Material(transparentShader != null ? transparentShader : Shader.Find("Standard"));
        }

        bodyRenderer.material.color = data.color.ToUnityColor();
        ammoLabel.text = data.ammo.ToString();
        ApplyDepthVisual(rowIndex);
    }

    private void ApplyDepthVisual(int rowIndex)
    {
        float alpha = 1f;
        float scale = 1f;

        if (rowIndex == 1)
        {
            alpha = 0.65f;
            scale = 0.92f;
        }
        else if (rowIndex >= 2)
        {
            alpha = 0.35f;
            scale = 0.85f;
        }

        Color bodyColor = bodyRenderer.material.color;
        bodyColor.a = alpha;
        bodyRenderer.material.color = bodyColor;

        Color labelColor = ammoLabel.color;
        labelColor.a = alpha;
        ammoLabel.color = labelColor;

        transform.localScale = Vector3.one * (BaseScale * scale);

        if (tapCollider != null)
        {
            tapCollider.enabled = rowIndex == 0;
        }
    }

    private void EnsureVisuals()
    {
        if (bodyRenderer == null)
        {
            Transform body = transform.Find("Body");
            if (body == null)
            {
                GameObject bodyObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bodyObject.name = "Body";
                bodyObject.transform.SetParent(transform, false);
                bodyObject.transform.localPosition = Vector3.zero;
                bodyObject.transform.localScale = Vector3.one;
                body = bodyObject.transform;
            }

            tapCollider = body.GetComponent<Collider>();
            bodyRenderer = body.GetComponent<MeshRenderer>();
        }

        if (ammoLabel == null)
        {
            Transform label = transform.Find("AmmoLabel");
            if (label == null)
            {
                GameObject labelObject = new("AmmoLabel");
                labelObject.transform.SetParent(transform, false);
                labelObject.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                ammoLabel = labelObject.AddComponent<TextMesh>();
            }
            else
            {
                ammoLabel = label.GetComponent<TextMesh>();
            }

            ammoLabel.anchor = TextAnchor.MiddleCenter;
            ammoLabel.alignment = TextAlignment.Center;
            ammoLabel.characterSize = 0.18f;
            ammoLabel.fontSize = 48;
            ammoLabel.color = Color.white;
        }
    }
}

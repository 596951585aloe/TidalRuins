using UnityEngine;

namespace DiatomDemo.M02
{
    [AddComponentMenu("Diatom/M02/Field Color Response")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Renderer))]
    public sealed class FieldColorResponse : MonoBehaviour
    {
        [SerializeField] private Color restColor = new(0.51f, 0.57f, 0.66f);
        [SerializeField] private Color fullColor = new(1f, 0.30f, 0.55f);
        [SerializeField, Min(0.01f)] private float strengthForFullColor = 0.90f;
        [SerializeField, Min(0.01f)] private float blendSpeed = 7f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int MainColor = Shader.PropertyToID("_Color");
        private Renderer appearance;
        private MaterialPropertyBlock properties;
        private float blend;

        private void Awake()
        {
            appearance = GetComponent<Renderer>();
            properties = new MaterialPropertyBlock();
        }

        private void Update()
        {
            float intensity = SpatialInfluenceField.SampleAll(transform.position).Strength;
            blend = Mathf.Lerp(blend, Mathf.Clamp01(intensity / strengthForFullColor),
                1f - Mathf.Exp(-blendSpeed * Time.deltaTime));
            appearance.GetPropertyBlock(properties);
            Color color = Color.Lerp(restColor, fullColor, blend);
            properties.SetColor(BaseColor, color);
            properties.SetColor(MainColor, color);
            appearance.SetPropertyBlock(properties);
        }
    }
}
